using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;

// Host-only monitors. All counters below are based on committed commands.
// A completed circuit is the return to a loading dock after an actual loaded departure.
// The profit measure is realised FIFO margin after service fees on sold cargo.
internal sealed class Economy35bTrade
{
    internal sealed class Seller
    {
        public long Sales, LastSale, Quantity, Gross, Fees, Basis, Repeats, Cycles, Profitable, CycleMargin;
        public long OperatingDays, ShipOrders;
        public HashSet<string> Visits = new(), Markets = new(), Products = new(), Industries = new();
    }

    private sealed class Circuit
    {
        public string Port;
        public long Margin;
        public Circuit(string port) { Port = port; }
    }

    public Dictionary<string, Seller> Sellers = new();
    public Dictionary<string, long> Orders = new();
    public long EverydayTarget, FoodTarget, PoorRecovered, FirstCostFloor, LuxuryUnits;
    public long BidCeiling, UnfillableCeiling, Inversions, AboveDoubleTarget;
    public long Accepted, Refused, TradedGross, TradedNet, Rejected, PriceSamples;
    private readonly HashSet<(string, string, string)> routes = new();
    private readonly HashSet<string> recovered = new();
    private readonly Dictionary<string, Circuit> trips = new();

    internal Economy35bTrade(RegionalWorldSnapshot opening)
    {
        foreach (var c in opening.Companies.Keys) Sellers.Add(c, new Seller());
        foreach (var s in opening.Ships.Values)
            if (s.DockedPortId != null) Sellers[s.OwnerId].Visits.Add(s.DockedPortId);
    }

    private void RejectedAmount(string key, int amount)
    {
        if (amount <= 0) return;
        Orders[key] = checked(Orders.GetValueOrDefault(key) + amount);
        Refused += amount;
        Rejected++;
    }

    internal void RefusedPlayer(string reason, int quantity) => RejectedAmount("Player " + reason, quantity);

    private void Settlement(TradeAttempt t, string actor)
    {
        if (t.Direction != TradeDirection.Sell) return;
        if (t.ExecutedQuantity == 0) { RejectedAmount(actor + t.Outcome, t.Quantity); return; }
        Orders[actor + "accepted"] = Orders.GetValueOrDefault(actor + "accepted") + t.ExecutedQuantity;
        Accepted += t.ExecutedQuantity;
        TradedGross += t.ExecutedAmount;
        TradedNet += t.NetProceeds;
        if (t.UnitPrice == 1) FirstCostFloor += t.ExecutedQuantity;
    }

    internal void Observe(RegionalResult r, ContentCatalog content)
    {
        var w = r.After;
        foreach (var move in r.Movements.Where(m => m.Kind == ShipMovementKind.Departure))
        {
            var ship = w.Ships[move.ShipId];
            if (ship.CargoUnits > 0) trips.TryAdd(ship.Id, new Circuit(move.OriginPortId));
        }
        foreach (var item in r.WarehouseTrades) Settlement(item.Trade, "Store ");
        var sales = new Queue<EconomicEvent>(r.EconomicEvents.Where(a => a.Kind == EconomicEventKind.Sale &&
            a.SourceStoreId?.StartsWith("ship:", StringComparison.Ordinal) == true));
        foreach (var item in r.Trades)
        {
            var t = item.Trade;
            var ship = w.Ships[item.ShipId];
            Settlement(t, ship.IsPlayer ? "Player " : "NPC ");
            if (t.Direction != TradeDirection.Sell || t.ExecutedQuantity == 0) continue;
            var entry = sales.Dequeue();
            if (entry.SourceStoreId != "ship:" + ship.Id || entry.GoodId != t.GoodId ||
                entry.Quantity != t.Quantity || entry.CashTotal != t.ExecutedAmount)
                throw new InvalidOperationException("Sale event and FIFO evidence disagree.");
            var seller = Sellers[item.OwnerId];
            seller.Sales++;
            seller.LastSale = w.Day;
            seller.Quantity += t.Quantity;
            seller.Gross += t.ExecutedAmount;
            seller.Fees += t.ServiceFee;
            seller.Basis += entry.AllocatedCost;
            seller.Markets.Add(item.PortId);
            seller.Products.Add(t.GoodId);
            if (!routes.Add((item.OwnerId, item.PortId, t.GoodId))) seller.Repeats++;
            if (trips.TryGetValue(item.ShipId, out var cycle))
                cycle.Margin += t.NetProceeds - entry.AllocatedCost;
        }
        if (sales.Count != 0) throw new InvalidOperationException("Unobserved sale.");
        foreach (var d in r.Decisions)
        {
            var cmd = d.ItineraryDetail?.Command;
            if (cmd?.Kind != CargoItineraryCommandKind.SellToMarket) continue;
            var ship = d.Before.Ships[d.ShipId];
            var held = Math.Min(cmd.MaximumQuantity, ship.Cargo[cmd.GoodId]);
            if (d.SelectedQuantity >= held || ship.DockedPortId == null) continue;
            var reason = d.ItineraryDetail!.BlockReason.ToString();
            if (reason == "None")
            {
                var quote = d.Before.QuoteSale(ship.OwnerId, ship.DockedPortId, cmd.GoodId, held, true);
                reason = quote.Accepted > d.SelectedQuantity ? "Marginal or FIFO limit" : quote.Reason;
            }
            RejectedAmount((ship.IsPlayer ? "Player " : "NPC ") + reason, held - d.SelectedQuantity);
        }
        foreach (var move in r.Movements.Where(m => m.Kind == ShipMovementKind.Arrival))
        {
            var seller = Sellers[w.Ships[move.ShipId].OwnerId];
            seller.Visits.Add(move.DestinationPortId);
            if (!trips.TryGetValue(move.ShipId, out var cycle) || cycle.Port != move.DestinationPortId) continue;
            seller.Cycles++;
            if (cycle.Margin > 0) seller.Profitable++;
            seller.CycleMargin += cycle.Margin;
            trips.Remove(move.ShipId);
        }
        foreach (var (asset, bill) in w.Investments)
            if (!r.Before.Investments.ContainsKey(asset) && !w.PrivateFacilities.ContainsKey(asset))
                Sellers[bill.Owner].ShipOrders++;

        if (w.Day == r.Before.Day) return;
        foreach (var p in r.PrivateProduction)
            if (w.Sites[p.FacilityId].BaseTicks > 0)
            {
                Sellers[p.OwnerId].OperatingDays++;
                Sellers[p.OwnerId].Industries.Add(p.RecipeId);
            }
        foreach (var (id, t) in w.Towns)
        {
            FoodTarget += t.Baskets[0].Target;
            EverydayTarget += t.Baskets[1].Target;
            if (t.Baskets[0].Basic > 0 && gaps.GetValueOrDefault(id) >= 7 && recovered.Add(id)) PoorRecovered++;
            gaps[id] = t.Baskets[0].Basic > 0 ? 0 : gaps.GetValueOrDefault(id) + 1;
        }
        foreach (var c in r.Consumption)
            if (c.ConsumedQuantity > 0 && content.GetGood(c.GoodId).Household == "Luxury")
                LuxuryUnits += c.ConsumedQuantity;
    }
    private readonly Dictionary<string, int> gaps = new();

    internal void Price(RegionalWorldSnapshot w, RegionalPortSnapshot p, MarketPrice market)
    {
        var curve = p.Quotes[market.GoodId].Pricing!;
        PriceSamples++;
        if (market.Ask.HasValue && market.Bid > market.Ask) Inversions++;
        if (market.MarketStock >= 2L * curve.TargetStock) AboveDoubleTarget++;
        if (market.Bid != curve.MaxPrice) return;
        BidCeiling++;
        if (w.Model == SettlementModel.C && w.PurchaseDemandAt(p.Id, market.GoodId).WholeLimit == 0 ||
            w.Model == SettlementModel.A && curve.Quote(TradeDirection.Sell, market.MarketStock,
                EconomicUnits.QuantityScale).TotalAmount > p.MarketCash)
            UnfillableCeiling++;
    }
}
