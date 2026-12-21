using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    // A snapshot quote only. No goods, public production or future revenue are reserved.
    public sealed class ProcurementLeg
    {
        public string Source { get; }
        public string Destination { get; }
        public string GoodId { get; }
        public int Quantity { get; }
        public long Cost { get; }
        public long Net { get; }
        public int Days { get; }
        public int WaitDays { get; }

        internal ProcurementLeg(string source, string destination, string goodId, int quantity,
            long cost, long net, int days, int waitDays)
        {
            Source = source; Destination = destination; GoodId = goodId; Quantity = quantity;
            Cost = cost; Net = net; Days = days; WaitDays = waitDays;
        }
    }

    public sealed class ProcurementPlan
    {
        public IReadOnlyList<ProcurementLeg> Legs { get; }
        public string? Blocker { get; }
        public long RequiredCash { get; }
        public int Days { get; }
        public bool Ready { get; }

        internal ProcurementPlan(List<ProcurementLeg> legs, string? blocker, long cash, int days, bool ready)
        {
            Legs = Array.AsReadOnly(legs.ToArray());
            Blocker = blocker;
            RequiredCash = cash;
            Days = days;
            Ready = ready;
        }
    }

    public static class ProcurementSearch
    {
        // Up to four recipe edges, twenty-four transports and sixty-four supply requests.
        // Each request checks current stock first, then one active public provider.
        private const int Unit = EconomicUnits.QuantityScale;

        public static ProcurementPlan Find(RegionalWorldSnapshot world, string shipId, string targetPort,
            string blueprintId, long reserve, bool fullBill) =>
            Find(world, shipId, targetPort, blueprintId, reserve, fullBill, null);

        internal static ProcurementPlan Find(RegionalWorldSnapshot world, string shipId, string targetPort,
            string blueprintId, long reserve, bool fullBill, RegionalEconomicAnalysis? analysis)
        {
            if (reserve < 0) throw new ArgumentOutOfRangeException(nameof(reserve));
            var hull = world.Ships[shipId];
            var owner = world.Companies[hull.OwnerId];
            var bill = world.PreviewBill(owner.Id, targetPort, blueprintId);
            var legs = new List<ProcurementLeg>();
            var location = hull.DockedPortId ?? hull.DestinationPortId!;
            int elapsed = hull.RemainingTravelDays;
            long funds = bill.Cash;
            var resources = new Dictionary<(string, string), int>();
            var payers = new Dictionary<string, long>();
            var attempts = 64;
            var catalogue = world.DailyContent!;
            var capacity = (hull.CargoCapacity - hull.CargoUnits) / Unit * Unit;
            int Stock(string p, string g) => resources.TryGetValue((p, g), out var n) ? n : world.Ports[p].Inventory[g];
            long Cash(string p) => payers.TryGetValue(p, out var c) ? c : world.Ports[p].MarketCash;
            int Travel(string p, string q) => p == q ? 0 : world.GetPath(p, q, hull.Configuration.Speed).DurationDays;
            ProcurementPlan Done(string? reason = null) =>
                new ProcurementPlan(legs, reason, funds, elapsed, bill.Available && reason == null);

            if (bill.Available)
            {
                funds = bill.Payment;
                return Done(funds > owner.Cash - reserve ? "Construction and reserve exceed cash" : null);
            }
            if (capacity < Unit) return Done("No whole slot available");

            string? Supply(string to, string good, int wanted, int depth)
            {
                if (--attempts < 0 || depth > 4 || legs.Count >= 24) return "Search bound at " + good;
                var quantity = checked((int)Math.Min(capacity, ((long)wanted + Unit - 1) / Unit * Unit));
                var target = world.Ports[to];
                var src = world.Ports.Values.Where(p => p.Id != to && Stock(p.Id, good) >= Unit)
                    .OrderByDescending(p => Stock(p.Id, good) >= quantity)
                    .ThenBy(p => p.Quotes[good].AtStock(Stock(p.Id, good)).Ask)
                    .ThenBy(p => Travel(location, p.Id) + Travel(p.Id, to))
                    .ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();

                var wait = 0;
                if (src == null)
                {
                    var providers = (from p in world.Ports.Values
                                     from f in p.Facilities
                                     where f.Enabled
                                     let r = catalogue.GetRecipe(f.Configuration.Instance.RecipeId)
                                     let output = r.Outputs.FirstOrDefault(o => o.GoodId == good)
                                     where output != null && (world.Model == SettlementModel.C || Cash(p.Id) > 0) && p.City!.Population >= 2 &&
                                         (long)Stock(p.Id, good) + quantity <= (f.Configuration.OutputStockLimit ?? int.MaxValue)
                                     select (p, r, output))
                                         .OrderBy(t => t.r.Inputs.Count(i => Stock(t.p.Id, i.GoodId) < i.Quantity))
                                         .ThenBy(t => Travel(location, t.p.Id) + Travel(t.p.Id, to))
                                         .ThenBy(t => t.p.Id, StringComparer.Ordinal)
                                         .ThenBy(t => t.r.Id, StringComparer.Ordinal).Take(1).ToArray();
                    if (providers.Length == 0) return "No stocked supplier or operating source for " + good;
                    var producer = providers[0];
                    src = producer.p;
                    var recipe = producer.r;
                    var outputUnits = producer.output!.Quantity;
                    var deficit = src.Id == to ? wanted : quantity - Stock(src.Id, good);
                    var deliveries = new Dictionary<string, int>();
                    foreach (var input in recipe.Inputs)
                    {
                        var needed = (int)decimal.Ceiling((decimal)deficit * input.Quantity / outputUnits);
                        var missing = needed - Stock(src.Id, input.GoodId);
                        if (missing > 0)
                        {
                            var reason = Supply(src.Id, input.GoodId, missing, depth + 1);
                            if (reason != null) return reason;
                        }
                        var available = Stock(src.Id, input.GoodId);
                        if (available < needed) return "Competing processing demand for " + input.GoodId;
                        var increase = (available - src.Inventory[input.GoodId]) / Unit * Unit;
                        if (increase > 0) deliveries[input.GoodId] = increase;
                        resources[(src.Id, input.GoodId)] = available - needed;
                    }
                    var horizon = Math.Min(30, world.RunIdentity!.GenerationConfiguration.Npc.MediumObservationDays);
                    analysis ??= RegionalEconomicAnalysis.Build(world, catalogue);
                    var produced = analysis.EstimatePublicOutput(src.Id, recipe.Id, good, deliveries, horizon);
                    if (produced < deficit) return "Insufficient staffed output within horizon for " + good;
                    wait = Math.Max(1, (int)decimal.Ceiling((decimal)deficit * horizon / produced));
                    resources[(src.Id, good)] = checked(Stock(src.Id, good) + deficit);
                    if (src.Id == to)
                    {
                        elapsed = checked(elapsed + wait);
                        return null;
                    }
                }
                var destinationStock = Stock(to, good);
                var stock = Stock(src.Id, good);
                quantity = Math.Min(quantity, stock / Unit * Unit);
                if (quantity == 0 || destinationStock > int.MaxValue - quantity) return "Market stock bound for " + good;
                var sell = target.Quotes[good];
                var room = world.SaleLimit(to, good, TradeDirection.Sell, true);
                if (world.Model == SettlementModel.C)
                    quantity = Math.Min(quantity, Math.Max(0, room - Math.Max(0, destinationStock - target.Inventory[good])));
                var affordable = world.Model != SettlementModel.A ? quantity / Unit : DailyProduction.Maximum(quantity / Unit,
                    n => sell.FitsBudget(TradeDirection.Sell, destinationStock, n * Unit, Cash(to)));
                if (affordable == 0) return "Destination cannot buy a whole " + good + " at " + to;
                quantity = affordable * Unit;
                var gross = sell.Price(new TradeCommand(TradeDirection.Sell, good, quantity), destinationStock).TotalAmount;
                var purchase = src.Quotes[good].Price(new TradeCommand(TradeDirection.Buy, good, quantity), stock).TotalAmount;
                var fee = world.Circulation?.Configuration.FeesEnabled == true ? (gross - 1) / CirculationConfiguration.FeeDenominator + 1 : 0;
                var duration = checked(Math.Max(Travel(location, src.Id), wait) + Travel(src.Id, to));
                legs.Add(new ProcurementLeg(src.Id, to, good, quantity, purchase, gross - fee, duration, wait));
                location = to;
                elapsed = checked(elapsed + duration);
                funds = checked(funds + purchase);
                if (world.Model == SettlementModel.A) payers[to] = Cash(to) - gross;
                resources[(src.Id, good)] = stock - quantity;
                resources[(to, good)] = destinationStock + quantity;
                return quantity < wanted ? Supply(to, good, wanted - quantity, depth) : null;
            }

            // Deep dependencies first. The same vessel can reuse its slots only after unloading.
            foreach (var line in bill.Lines.OrderBy(l => world.Ports.Values.Sum(p => (long)p.Inventory[l.Good])))
            {
                var units = line.Missing + line.Bought;
                // Earlier stages can consume a material also present in the bill.
                var deficit = units - Stock(targetPort, line.Good);
                if (deficit <= 0) continue;
                var blocked = Supply(targetPort, line.Good, fullBill ? units : deficit, 0);
                if (blocked != null) return Done(blocked);
            }
            // Price every line together on the final projected stock. A later
            // processor may also have drawn from an earlier line's supply.
            foreach (var line in bill.Lines)
            {
                var units = line.Missing + line.Bought;
                if (units > 0)
                {
                    var stock = Stock(targetPort, line.Good);
                    if (stock < units) return Done("Competing processing demand for " + line.Good);
                    funds = checked(funds + world.Ports[targetPort].Quotes[line.Good].Price(
                        new TradeCommand(TradeDirection.Buy, line.Good, units), stock).TotalAmount);
                }
            }
            return Done(funds > owner.Cash - reserve ? "Working capital, complete bill and reserve exceed cash" : null);
        }
    }
}
