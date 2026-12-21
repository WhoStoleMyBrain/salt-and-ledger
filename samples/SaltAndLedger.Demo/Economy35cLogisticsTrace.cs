using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;

internal static partial class Economy35cLanes
{
    private sealed class Utilization
    {
        public int Capacity, Loaded, Empty, Docked, Occupied, CommittedDock, LoadedDays, EmptyDays, DockDays;
        public long Sold, Net, Basis, Spent;
        public long Margin => Net - Basis;
        public long Retained => Spent - Basis;
        public int SpareAtSea => Loaded + Empty - Occupied;
    }

    private sealed partial class Trial
    {
        private Utilization Slots(string id)
        {
            if (!utilization.TryGetValue(id, out var u)) utilization.Add(id, u = new Utilization());
            return u;
        }

        private void Observe(RegionalResult r)
        {
            audit.Observe(r);
            var s = r.After;
            var sales = new Queue<EconomicEvent>(r.EconomicEvents.Where(e =>
                e.Kind == EconomicEventKind.Sale && e.SourceStoreId?.StartsWith("ship:", StringComparison.Ordinal) == true));
            foreach (var t in r.Trades.Where(t => t.Trade.ExecutedQuantity > 0))
            {
                var a = t.Trade;
                var u = Slots(t.ShipId);
                long basis = 0;
                if (a.Direction == TradeDirection.Sell)
                {
                    basis = sales.Dequeue().AllocatedCost;
                    u.Basis += basis;
                    u.Sold += a.ExecutedQuantity;
                    u.Net += a.NetProceeds;
                }
                else u.Spent += a.ExecutedAmount;
                trades.Add(new { s.Day, t.ShipId, t.PortId, a.GoodId, delta = a.MarketInventoryChange.Delta,
                    gross = a.ExecutedAmount, fee = a.ServiceFee, basis, after = a.TraderInventoryChange.After });
            }
            foreach (var d in r.Decisions)
            {
                var cmd = d.ItineraryDetail?.Command;
                if (cmd?.Kind != CargoItineraryCommandKind.SellToMarket) continue;
                var ship = d.Before.Ships[d.ShipId];
                if (ship.DockedPortId == null) continue;
                var held = Math.Min(ship.Cargo[cmd.GoodId], cmd.MaximumQuantity);
                if (held < cmd.MinimumQuantity) continue;
                var quote = d.Before.QuoteSale(ship.OwnerId, ship.DockedPortId, cmd.GoodId, held, true,
                    minimumBid: cmd.MarginalPriceLimit, minimumQuantity: cmd.MinimumQuantity);
                if (d.SelectedQuantity > quote.Accepted || (!cmd.ProtectCostBasis && d.SelectedQuantity != quote.Accepted))
                    throw new InvalidOperationException("Itinerary depth disagrees with dock.");
                if (d.SelectedQuantity > 0)
                {
                    var q = d.Before.QuoteSale(ship.OwnerId, ship.DockedPortId, cmd.GoodId, d.SelectedQuantity, true);
                    if (q.Net != d.Preview!.NetProceeds || q.Gross != d.Preview.ExecutedAmount ||
                        !r.Trades.Any(t => t.ShipId == ship.Id && t.Trade.GoodId == cmd.GoodId &&
                            t.Trade.ExecutedQuantity == q.Accepted && t.Trade.NetProceeds == q.Net))
                        throw new InvalidOperationException("Itinerary proceeds disagree with settlement.");
                    checkedSales++;
                }
                offers.Add(new { s.Day, d.ShipId, ship.DockedPortId, cmd.GoodId, held, quote.Accepted,
                    d.SelectedQuantity, quote.Net, quote.Reason, rule = d.ItineraryDetail!.BlockReason.ToString(), cmd.ProtectCostBasis });
            }
            foreach (var m in r.Movements.Where(m => m.Kind == ShipMovementKind.Departure))
            {
                var h = s.Ships[m.ShipId];
                // The actual pre-departure view includes earlier actions by other owners.
                var view = r.Decisions.LastOrDefault(d => d.ShipId == h.Id &&
                    d.ItineraryDetail?.Departure != null)?.Before ?? r.Before;
                departures.Add(new { s.Day, m.ShipId, m.OriginPortId, m.DestinationPortId, m.RemainingDays,
                    predictions = h.Cargo.Where(g => g.Value > 0).Select(g =>
                    {
                        var q = view.QuoteSale(h.OwnerId, m.DestinationPortId, g.Key, g.Value, true);
                        return new { good = g.Key, held = g.Value, q.Accepted, q.Net, q.Reason, q.Demand };
                    }).ToArray() });
            }
            if (r.Before.Day == s.Day) return;
            foreach (var h in r.Before.Ships.Values)
            {
                var u = Slots(h.Id);
                int capacity = h.CargoCapacity / U;
                u.Capacity += capacity;
                var move = r.Movements.SingleOrDefault(m => m.ShipId == h.Id && m.Kind == ShipMovementKind.Progress);
                if (move == null)
                {
                    u.Docked += capacity;
                    u.DockDays++;
                    if (h.Itinerary != null || h.CargoUnits != 0) u.CommittedDock += capacity;
                }
                else if (s.Ships[h.Id].CargoUnits == 0) { u.Empty += capacity; u.EmptyDays++; }
                else
                {
                    u.Loaded += capacity;
                    u.Occupied += s.Ships[h.Id].CargoUnits / U;
                    u.LoadedDays++;
                }
            }
            days.Add(Trace(r));
        }

        private object Lane(string from, string to, string good)
        {
            // Fixed vessel benchmark. These are mutually exclusive single-lane
            // opportunities at the close, before positioning and rival changes.
            var h = S.Ships[chain.Ship];
            int stock = S.Ports[from].Inventory[good];
            int transferable = Math.Min(stock / U * U, h.CargoCapacity);
            var q = S.QuoteSale(h.OwnerId, to, good, transferable, true);
            long cost = q.Accepted == 0 ? 0 : S.Ports[from].Quotes[good].Pricing!
                .Quote(TradeDirection.Buy, stock, q.Accepted).TotalAmount;
            var demand = S.PurchaseDemandAt(to, good);
            int travel = S.GetPath(from, to, h.Configuration.Speed).DurationDays;
            var free = S.Ships.Values.Where(x => !x.IsPlayer && x.DockedPortId == from && !x.AutomationEnabled &&
                x.Itinerary == null && x.CargoUnits == 0).Sum(x => x.CargoCapacity / U);
            return new { from, to, good, travel, sourceStock = stock, destinationStock = demand.Stock, demand.Remaining, demand.WholeLimit,
                q.Accepted, cost, q.Net, free, h.Cash, demand.Reason };
        }

        private object Trace(RegionalResult r)
        {
            var s = r.After;
            bool Relevant(string g) => chain.Seed == 7 ? g is "clay" or "logs" or "pottery" :
                g is "logs" or "iron_ore" or "iron" or "tools" or "planks";
            bool Watch(string p) => p == chain.Target || p == chain.Next ||
                chain.Seed == 42 && p is "town_005" or "town_008";
            var lanes = new List<object> { Lane(chain.Source, chain.Target, chain.Good) };
            if (chain.Seed == 7)
            {
                lanes.Add(Lane("town_011", chain.Target, "logs"));
                lanes.Add(Lane("town_003", chain.Next, "clay"));
                lanes.Add(Lane(chain.Source, chain.Target, "logs"));
            }
            else
            {
                lanes.Add(Lane(chain.Target, chain.Next, "iron"));
                lanes.Add(Lane("town_005", chain.Target, "logs"));
                lanes.Add(Lane(chain.Next, "town_005", "tools"));
                lanes.Add(Lane("town_004", "town_005", "fish"));
            }
            return new
            {
                s.Day, lanes,
                shops = r.Production.Where(p => p.RecipeId is "throw_pottery" or "smelt_iron" or "forge_tools")
                    .Select(p =>
                    {
                        var j = s.Sites[p.FacilityId];
                        return new { p.PortId, p.RecipeId, j.BaseTicks, j.Limit, j.Requested, j.Hired, j.Wage,
                            changes = p.Changes.ToDictionary(c => c.GoodId, c => c.Delta) };
                    }).ToArray(),
                competing = r.Production.Where(p => p.RecipeId is not ("throw_pottery" or "smelt_iron" or "forge_tools"))
                    .SelectMany(p => p.Changes.Where(c => Relevant(c.GoodId) && c.Delta != 0)
                        .Select(c => new { p.PortId, p.RecipeId, c.GoodId, c.Delta })).ToArray(),
                towns = s.Ports.Values.Where(p => Watch(p.Id)).Select(p => new
                {
                    p.Id, p.City!.HouseholdCash, wages = s.Towns[p.Id].Window.Last().Pay, s.Towns[p.Id].LocalIncome,
                    bread = p.Inventory["bread"], fish = p.Inventory["fish"],
                    food = s.Towns[p.Id].Baskets[0].Basic, daily = s.Towns[p.Id].Baskets[1].Basic,
                    paid = r.Consumption.Where(x => x.PortId == p.Id && x.ConsumedQuantity > 0 &&
                        (x.GoodId is "pottery" or "fish" or "bread" || x.Kind == ConsumptionKind.Municipal))
                        .Select(x => new { x.GoodId, x.ConsumedQuantity, x.Payment }).ToArray()
                }).ToArray(),
                privateStock = s.CompanyStockpiles.Values.Where(p => p.Inventory.Any(g => Relevant(g.Key) && g.Value != 0))
                    .Select(p => new { p.OwnerId, p.PortId, stock = p.Inventory.Where(g => Relevant(g.Key) && g.Value != 0).ToArray() }).ToArray(),
                player = new
                {
                    S.Companies[Player].Cash, value = s.CompanyValue(Player).Total,
                    plant = r.PrivateProduction.Where(x => x.OwnerId == Player).Select(x => new
                    {
                        x.PortId, x.RecipeId, x.Changes, s.Sites[x.FacilityId].Wage, s.Sites[x.FacilityId].Limit
                    }).ToArray(),
                    orders = r.WarehouseTrades.Where(x => x.OwnerId == Player).Select(x => new
                    {
                        x.Trade.GoodId, delta = x.Trade.TraderInventoryChange.Delta, x.Trade.ExecutedAmount, x.Trade.ServiceFee
                    }).ToArray()
                },
                kits = chain.Seed == 42 ? Bill() : null,
                builds = s.Investments.Where(x => !r.Before.Investments.ContainsKey(x.Key)).ToArray(),
                tools = new { market = s.Ports.Values.Sum(p => p.Inventory["tools"]), cargo = s.Ships.Values.Sum(h => h.Cargo["tools"]),
                    whole = s.Ports.Values.Sum(p => p.Inventory["tools"] / U) },
                reviews = s.Companies.Values.Where(c => c.Npc != null && c.Npc.LastReviewDay != r.Before.Companies[c.Id].Npc!.LastReviewDay)
                    .SelectMany(c => c.Npc!.Decisions.Where(d => d.Selected || Relevant(d.GoodId))
                        .Select(d => new { c.Id, d.ShipId, d.SourcePortId, d.DestinationPortId, d.GoodId, d.ProfitPerDay,
                            d.Selected, d.Reason })).ToArray()
            };
        }
    }
}
