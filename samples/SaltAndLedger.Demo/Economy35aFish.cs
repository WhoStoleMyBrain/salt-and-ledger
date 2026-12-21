using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using SaltAndLedger.Simulation;

internal static partial class Economy35
{
    private const int U = EconomicUnits.QuantityScale;
    private const string Hull = WorldIds.PlayerShipId, Firm = WorldIds.PlayerOwnerId;
    private const string Source = "town_004", Target = "town_005";
    private static long Gross(RegionalPortSnapshot p, string good, int units) =>
        p.Quotes[good].Pricing!.Quote(TradeDirection.Sell, p.Inventory[good], units).TotalAmount;
    private static long AfterFee(RegionalWorldSnapshot s, string owner, string port, long gross)
    {
        var prefix = s.Circulation!.Commercial[CommercialCirculationSnapshot.Key(owner, port)];
        var accrued = prefix.GrossLocalSales * 2 - prefix.DiscountedGrossSales;
        return gross - ((accrued + gross * 2) / 100 - accrued / 100);
    }

    private static void Fish(ContentCatalog catalog, string root, string arm, SettlementModel model = SettlementModel.A)
    {
        var actions = new List<object>();
        var ledger = new List<object>();
        var totals = new Economy35Metrics(catalog, Start(), -1);
        RegionalWorldSnapshot Start() => RunScenario.Create(catalog, new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, model: model, localIncomeRate: 0)).Snapshot();
        var w = RunScenario.Create(catalog, new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, model: model, localIncomeRate: 0));
        string initial = SaveHash(w), fork = "";
        var trips = 0;
        long cost = 0, loadedOn = 0;
        bool hold = arm == "passive" || arm == "release";
        var dump = arm == "dump";
        var until = dump ? 719 : 180;
        for (int day = 0; day < 720; day++)
        {
            var start = w.Snapshot();
            var events = new List<EconomicEvent>();
            void Measure(RegionalResult r)
            {
                totals.Observe(r);
                events.AddRange(r.EconomicEvents);
            }
            if (day == 54)
            {
                fork = SaveHash(w);
                w = WorldSaveCodec.Load(catalog, WorldSaveCodec.Save(w));
                if (SaveHash(w) != fork) throw new InvalidOperationException("D54 fork differs");
                if (arm == "release")
                {
                    var blocked = w.Snapshot().Ports[Target].Facilities
                        .Select(f => f.Configuration.Instance.Id).Where(id => sAtFork(id).Limit.StartsWith("Input", StringComparison.Ordinal))
                        .OrderByDescending(id => sAtFork(id).Wage).ThenBy(id => id, StringComparer.Ordinal).FirstOrDefault();
                    SiteDay sAtFork(string id) => w.Snapshot().Sites[id];
                    if (blocked != null)
                    {
                        actions.Add(new { day, blocked, previous = sAtFork(blocked).Limit });
                        Measure(w.SetProductionEnabled(Target, blocked, false));
                    }
                }
                if (!hold) Measure(w.Depart(Hull, Source));
            }
            var s = w.Snapshot();
            var ship = s.Ships[Hull];
            var dest = s.Ports[Target];
            var source = s.Ports[Source];
            if (day > 54 && day <= until && !hold && ship.DockedPortId != null)
            {
                if (ship.DockedPortId == Source)
                {
                    var qty = Math.Min(dump ? ship.CargoCapacity : 6 * U, s.MaximumTradeQuantity(Hull, Source, TradeDirection.Buy, "fish"));
                    var q = qty > 0 ? s.PreviewTrade(Hull, Source, new TradeCommand(TradeDirection.Buy, "fish", qty)) : null;
                    var estimate = qty > 0 ? AfterFee(s, Firm, Target, Gross(dest, "fish", qty)) : 0;
                    var days = s.GetPath(Source, Target, ship.Configuration.Speed).DurationDays;
                    var load = q != null && (dump || trips == 0 || q.ExecutedAmount < estimate) && day + days <= until;
                    actions.Add(new { day, port = Source, trip = trips + 1, stock = source.Inventory["fish"],
                        capacity = ship.CargoCapacity, qty, cost = q?.ExecutedAmount, estimate, earliest = day + days,
                        reason = load ? "buy" : qty == 0 ? "stock or cash" : day + days > until ? "horizon" : "margin" });
                    if (load)
                    {
                        cost = q!.ExecutedAmount;
                        loadedOn = day;
                        trips++;
                        Measure(w.ExecuteTrade(Hull, Source, new TradeCommand(TradeDirection.Buy, "fish", qty), s));
                        Measure(w.Depart(Hull, Target));
                    }
                }
                else if (ship.DockedPortId == Target)
                {
                    var cargo = ship.Cargo["fish"];
                    var cap = s.MaximumTradeQuantity(Hull, Target, TradeDirection.Sell, "fish");
                    var offer = s.QuoteSale(Firm, Target, "fish", cargo, true);
                    if (model == SettlementModel.A && arm == "partial" && day == 96)
                    {
                        var hash = SaveHash(w);
                        var comparison = Enum.GetValues<SettlementModel>().Select(policy => new
                        {
                            policy = policy.ToString(),
                            offer = s.QuoteSale(Firm, Target, "fish", cargo, true, policy)
                        }).ToArray();
                        Write(Path.Combine(root, "d96.json"), new { hash, day, cargo, dest.Inventory, dest.MarketCash,
                            gross = Gross(dest, "fish", cargo), comparison });
                        if (hash != SaveHash(w) || !ReferenceEquals(w.Snapshot(), s))
                            throw new InvalidOperationException("D96 fixture changed state.");
                    }
                    var quote = s.PreviewTrade(Hull, Target, new TradeCommand(TradeDirection.Sell, "fish", cargo));
                    var sell = cap > 0 ? s.PreviewTrade(Hull, Target, new TradeCommand(TradeDirection.Sell, "fish", cap)) : null;
                    var back = s.GetPath(Target, Source, ship.Configuration.Speed).DurationDays;
                    var basis = s.Accounting.Stores["ship:" + Hull].TotalCostBasis;
                    if (cap < cargo)
                    {
                        var refused = w.ExecuteTrade(Hull, Target, new TradeCommand(TradeDirection.Sell, "fish", cargo), s);
                        if (!ReferenceEquals(refused.After, s)) throw new InvalidOperationException("Rejected order changed the fork");
                    }
                    var executed = cap == cargo || (arm == "partial" || dump) && cap > 0;
                    if (executed) Measure(w.ExecuteTrade(Hull, Target, new TradeCommand(TradeDirection.Sell, "fish", cap), s));
                    var remaining = w.Snapshot().Ships[Hull].Cargo["fish"];
                    var consumed = basis - w.Snapshot().Accounting.Stores["ship:" + Hull].TotalCostBasis;
                    var net = executed ? sell!.NetProceeds : 0;
                    actions.Add(new { day, port = Target, trip = trips, cargo, cash = dest.MarketCash, required = Gross(dest,"fish",cargo),
                        cap, accepted = cargo - remaining, remaining, reason = quote.Outcome.ToString(), cost, consumed,
                        limit = offer.Reason, offer.Gross, offer.Shortfall, marginalBid = s.GetMarketQuote(Target, "fish").Bid,
                        competingBread = dest.Inventory["bread"],
                        fee = executed ? sell!.ServiceFee : 0, net, margin = net - consumed, elapsed = day - loadedOn,
                        cycleDays = day - loadedOn + back, nextArrival = day + back + s.GetPath(Source, Target, ship.Configuration.Speed).DurationDays });
                    if (remaining == 0)
                    {
                        hold = arm == "once";
                        if (!hold) Measure(w.Depart(Hull, Source));
                    }
                }
            }
            var next = w.AdvanceDay();
            Measure(next);
            var end = next.After;
            if (Checkpoints.Contains(day + 1)) totals.Record(end);
            foreach (var id in new[] { Source, Target })
            {
                var a = start.Ports[id]; var b = end.Ports[id];
                var pre = start.Circulation!; var post = end.Circulation!;
                var fiscal = post.Towns[id];
                var levy = fiscal.TotalLevy - pre.Towns[id].TotalLevy;
                var relief = fiscal.TotalRelief - pre.Towns[id].TotalRelief;
                var marketFee = post.MarketFeesReceived(id) - pre.MarketFeesReceived(id);
                var householdFee = post.HouseholdFeesReceived(id) - pre.HouseholdFeesReceived(id);
                var town = end.Towns[id];
                var retail = town.Baskets.Sum(x => x.Paid);
                var migration = town.MigrationCash - (start.Towns.TryGetValue(id, out var old) ? old.MigrationCash : 0);
                var buildings = next.Production.Where(p => p.PortId == id).Select(p => end.Sites[p.FacilityId]).ToArray();
                var payroll = buildings.Sum(x => x.Wage);
                var idle = buildings.Where(x => x.BaseTicks == 0).Sum(x => x.Wage);
                var employed = town.Window.Last().Pay;
                long Flow(EconomicEventKind kind) => events.Where(e => e.PortId == id && e.Kind == kind).Sum(e => e.CashTotal);
                var buys = Flow(EconomicEventKind.Purchase); var gross = Flow(EconomicEventKind.Sale);
                var capital = Flow(EconomicEventKind.Construction);
                var boundary = b.Flows.Shortfalls - a.Flows.Shortfalls +
                    b.Flows.MarketPayouts - a.Flows.MarketPayouts + b.Flows.PublicWages - a.Flows.PublicWages -
                    (b.Flows.FirmPurchases - a.Flows.FirmPurchases) - (b.Flows.Retail - a.Flows.Retail);
                var marketResidual = b.MarketCash - (a.MarketCash + boundary + buys - gross + marketFee + levy - relief - payroll + retail + capital);
                var householdResidual = b.City!.HouseholdCash - (a.City!.HouseholdCash + householdFee - levy + relief + employed - retail + migration);
                if (marketResidual != 0 || householdResidual != 0)
                    throw new InvalidOperationException($"D{day+1} {id} unexplained market {marketResidual}, households {householdResidual}");
                ledger.Add(new { day = day + 1, id, open = a.MarketCash, close = b.MarketCash, householdOpen = a.City.HouseholdCash,
                    householdClose = b.City.HouseholdCash, migration, levy, relief, marketFee, householdFee, payroll, idle,
                    privatePay = employed - payroll, buys, gross, capital, retail, food = town.Baskets[0].Basic,
                    paidFood = town.Baskets[0].Paid, need = town.Baskets[0].Floor, fish = b.Inventory["fish"],
                    one = Gross(b,"fish",U), six = Gross(b,"fish",6*U), fiscal.LastReviewDay, fiscal.PayrollReserve, fiscal.FoodReserve,
                    marketResidual, householdResidual, boundary, b.Flows, employment = town.Window.Last().Employment,
                    town.Wealth, everyday = town.Baskets[1].Basic, everydayNeed = town.Baskets[1].Floor,
                    rivalFish = next.Trades.Where(t => t.PortId == id && t.Trade.GoodId == "fish" && t.OwnerId != Firm)
                        .Sum(t => t.Trade.MarketInventoryChange.Delta),
                    retailFish = next.Consumption.Where(c => c.PortId == id && c.GoodId == "fish").Sum(c => c.ConsumedQuantity),
                    retailBread = next.Consumption.Where(c => c.PortId == id && c.GoodId == "bread").Sum(c => c.ConsumedQuantity),
                    firms = events.Where(e => e.PortId == id && e.CompanyCashDelta != 0)
                        .GroupBy(e => (e.CompanyId,e.Kind)).Select(g => new { g.Key.CompanyId, kind = g.Key.Kind.ToString(), amount = g.Sum(e => e.CompanyCashDelta) }).ToArray() });
            }
        }
        Write(Path.Combine(root, arm + ".json"), new { arm, model = model.ToString(), initial, fork, final = SaveHash(w), actions, ledger, totals.Checks });
    }

    private static int Investigate(ContentCatalog catalog, string root)
    {
        Directory.CreateDirectory(root);
        Tailor(catalog, root);
        var tasks = new[] { "passive", "once", "repeat", "partial", "release", "42", "48" };
        System.Threading.Tasks.Parallel.ForEach(tasks, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, id =>
        {
            if (int.TryParse(id, out var seed)) Scout(catalog, root, seed);
            else Fish(catalog, root, id);
            Console.WriteLine("Finished " + id);
        });
        return 0;
    }
}