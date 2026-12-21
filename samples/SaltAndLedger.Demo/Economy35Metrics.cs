using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;

internal sealed class Economy35Metrics
{
    internal sealed class Good
    {
        public long Opening, Market, Pool, Cargo, Public, Private, Extracted, Input, Boost, Household, Municipal, Construction,
            HouseholdPaid, Bought, Sold, BuyCash, SellCash, EmptyPortDays, BidSum, BidCount, BidSpread;
    }

    internal sealed class Recipe
    {
        public long SiteDays, StaffedDays, OutputDays, Wages, Hired, Requested, BaseTicks, BoostDays, BoostUsed,
            PublicOutput, PrivateOutput, InputLimit, SpaceLimit, PayrollLimit, Disabled, NoMargin;
    }

    internal sealed class Town
    {
        public long PopulationDays, WorkerDays, Hired, Vacancies, Unfunded, Wage, Food, FoodFloor, Everyday, EverydayFloor,
            ComfortPaid, LuxuryPaid, LuxuryBudget, BasicFailures, JobFailures, EmptyFood, CashGap, StockGap, ZeroJobs,
            NoLuxury, Consecutive, Longest, EmptyStreak, MaxEmpty, FirstFailure, FirstRecovery, NoJobStreak, MaxNoJobs,
            FundedGap, MaxFundedGap, Growth, Outflow;
    }

    internal sealed class Company
    {
        public long ShipDays, Sailing, EmptySailing, Carried, Capacity, Docked, Blocked, Reservations, NoCash, FirstSite = -1,
            SecondShip = -1, FirstMargin = -1, PortfolioDays, Changes;
    }

    public Dictionary<string, Good> Goods = new();
    public Dictionary<string, Recipe> Recipes = new();
    public Dictionary<string, Town> Towns = new();
    public Dictionary<string, Company> Firms = new();
    public List<object> Checks = new();
    public List<object> Trace = new();
    public long Widespread, FirstWidespread, LongestWidespread;
    private long widespread;
    private readonly ContentCatalog content;
    private readonly int traceFrom;
    public readonly Economy35aPulse Pulse;
    public readonly Economy35bTrade Trade;
    private readonly Economy35cPulse? income;

    internal Economy35Metrics(ContentCatalog content, RegionalWorldSnapshot w, int traceFrom, bool incomeStudy = false)
    {
        this.content = content;
        Pulse = new Economy35aPulse(content);
        Trade = new Economy35bTrade(w);
        if (incomeStudy) income = new Economy35cPulse(content, w);
        this.traceFrom = traceFrom;
        foreach (var g in content.Goods) Goods.Add(g.Id, new Good());
        foreach (var r in content.Recipes) Recipes.Add(r.Id, new Recipe());
        foreach (var t in w.Ports.Keys) Towns.Add(t, new Town());
        foreach (var c in w.Companies.Keys) Firms.Add(c, new Company());
        Record(w);
    }

    internal object[] FailureTrace() => income?.Recent.ToArray() ?? Array.Empty<object>();

    internal void Observe(RegionalResult r)
    {
        var w = r.After;
        Pulse.Observe(r);
        Trade.Observe(r, content);
        income?.Observe(r, Pulse);
        if (w.TotalCash - r.Before.TotalCash != w.NetIssuance - r.Before.NetIssuance +
            w.Economy!.MintedCurrency - r.Before.Economy!.MintedCurrency)
            throw new InvalidOperationException("Money mismatch at D" + w.Day + " revision " + w.Revision);
        foreach (var e in r.EconomicEvents)
        {
            if (e.GoodId == null) continue;
            var g = Goods[e.GoodId];
            if (e.Kind == EconomicEventKind.Sale) { g.Sold += e.Quantity; g.SellCash += e.CashTotal; }
            if (e.Kind == EconomicEventKind.Purchase) { g.Bought += e.Quantity; g.BuyCash += e.CashTotal; }
        }
        foreach (var b in w.Investments.Where(p => !r.Before.Investments.ContainsKey(p.Key)))
            foreach (var line in b.Value.Lines) Goods[line.Good].Construction += line.Bought + line.Owned;
        if (w.Day == r.Before.Day) { Audit(w); return; }
        foreach (var c in r.Consumption)
        {
            var g = Goods[c.GoodId];
            if (c.Kind == ConsumptionKind.Municipal) g.Municipal += c.ConsumedQuantity;
            else { g.Household += c.ConsumedQuantity; g.HouseholdPaid += c.Payment; }
        }
        void Production(string id, string mode, bool owned, IReadOnlyList<InventoryChange> changes)
        {
            var recipe = content.GetRecipe(mode);
            var data = Recipes[mode];
            var site = w.Sites[id];
            data.SiteDays++; data.Hired += site.Hired; data.Requested += site.Requested;
            data.Wages += site.Wage; data.BaseTicks += site.BaseTicks;
            if (site.Hired > 0) data.StaffedDays++;
            if (site.BaseTicks > 0) data.OutputDays++;
            if (site.BoostUsed > 0) { data.BoostDays++; data.BoostUsed += site.BoostUsed; }
            if (site.BoostReason == "No positive margin") data.NoMargin++;
            if (site.Limit.StartsWith("Input", StringComparison.Ordinal)) data.InputLimit++;
            if (site.Limit.StartsWith("Output", StringComparison.Ordinal) || site.Limit == "Storage") data.SpaceLimit++;
            if (site.Requested == 0) data.Disabled++;
            if (site.Funded < site.Requested) data.PayrollLimit++;
            foreach (var change in changes)
            {
                var g = Goods[change.GoodId];
                if (change.Delta > 0)
                {
                    if (owned) { g.Private += change.Delta; data.PrivateOutput += change.Delta; }
                    else { g.Public += change.Delta; data.PublicOutput += change.Delta; }
                    if (recipe.Kind == RecipeKind.Extraction) g.Extracted += change.Delta;
                }
                else if (change.GoodId == recipe.Optional?.GoodId) g.Boost -= change.Delta;
                else g.Input -= change.Delta;
            }
        }
        foreach (var p in r.Production) Production(p.FacilityId, p.RecipeId, false, p.Changes);
        foreach (var p in r.PrivateProduction) Production(p.FacilityId, p.RecipeId, true, p.Changes);
        int failed = 0;
        foreach (var pair in w.Towns)
        {
            var t = Towns[pair.Key];
            var today = pair.Value;
            var sample = today.Window.Last();
            var food = today.Baskets[0]; var everyday = today.Baskets[1];
            t.PopulationDays += sample.Residents; t.WorkerDays += today.Workers; t.Hired += today.Hired;
            t.Vacancies += today.Funded - today.Hired; t.Unfunded += today.Requested - today.Funded;
            t.Wage += sample.Pay;
            t.Food += food.Basic; t.FoodFloor += food.Floor; t.Everyday += everyday.Basic; t.EverydayFloor += everyday.Floor;
            t.ComfortPaid += today.Baskets[2].Paid; t.LuxuryPaid += today.Baskets[3].Paid; t.LuxuryBudget += today.Baskets[3].Allocation;
            if (today.Baskets[3].Allocation > 0 && today.Baskets[3].Paid == 0 &&
                content.Goods.Any(g => g.Household == "Luxury" && w.Ports[pair.Key].Inventory[g.Id] > 0)) t.NoLuxury++;
            if (sample.Food < 950000 || sample.Everyday < 850000)
            {
                t.BasicFailures++; t.Consecutive++; t.Longest = Math.Max(t.Longest, t.Consecutive);
                if (t.Consecutive >= 7) { failed++; if (t.FirstFailure == 0) t.FirstFailure = w.Day; }
            }
            else
            {
                if (t.FirstFailure > 0 && t.FirstRecovery == 0) t.FirstRecovery = w.Day;
                t.Consecutive = 0;
            }
            if (sample.Employment < 900000) t.JobFailures++;
            if (today.Hired == 0) { t.ZeroJobs++; t.NoJobStreak++; } else t.NoJobStreak = 0;
            t.MaxNoJobs = Math.Max(t.MaxNoJobs, t.NoJobStreak);
            if (food.Basic == 0) { t.EmptyFood++; t.EmptyStreak++; } else t.EmptyStreak = 0;
            t.MaxEmpty = Math.Max(t.MaxEmpty, t.EmptyStreak);
            t.CashGap += food.CashGap + everyday.CashGap; t.StockGap += food.StockGap + everyday.StockGap;
            if (food.StockGap + everyday.StockGap > 0 && sample.Savings > 0) t.FundedGap++; else t.FundedGap = 0;
            t.MaxFundedGap = Math.Max(t.MaxFundedGap, t.FundedGap);
            var change = w.Ports[pair.Key].City!.Population - sample.Residents;
            if (change > 0) t.Growth += change; else t.Outflow -= change;
        }
        if (2 * failed >= Towns.Count)
        {
            if (FirstWidespread == 0) FirstWidespread = w.Day;
            Widespread++; LongestWidespread = Math.Max(LongestWidespread, ++widespread);
        }
        else widespread = 0;
        foreach (var item in Goods)
        {
            long min = long.MaxValue, max = 0;
            foreach (var p in w.Ports.Values)
            {
                if (p.Inventory[item.Key] == 0) item.Value.EmptyPortDays++;
                var quote = w.GetMarketQuote(p.Id, item.Key);
                Trade.Price(w, p, quote);
                var bid = quote.Bid;
                if (!bid.HasValue) continue;
                min = Math.Min(min, bid.Value); max = Math.Max(max, bid.Value);
                item.Value.BidCount++; item.Value.BidSum += bid.Value;
            }
            if (max > 0) item.Value.BidSpread += max - min;
        }
        foreach (var c in w.Companies.Values)
        {
            var firm = Firms[c.Id];
            if (c.Cash == 0) firm.NoCash++;
            if (c.Npc?.ReservationId != null) firm.Reservations++;
            if (c.Npc != null) firm.PortfolioDays += c.Npc.Businesses.Count;
            if (c.Npc?.LastInvestment != r.Before.Companies[c.Id].Npc?.LastInvestment) firm.Changes++;
            if (firm.FirstSite < 0 && w.PrivateFacilities.Values.Any(f => f.OwnerId == c.Id)) firm.FirstSite = w.Day;
            if (firm.SecondShip < 0 && w.Ships.Values.Count(s => s.OwnerId == c.Id) > 1) firm.SecondShip = w.Day;
            if (firm.FirstMargin < 0 && w.Accounting.Companies[c.Id].OperatingSurplusAfterExpenses > 0) firm.FirstMargin = w.Day;
        }
        foreach (var ship in w.Ships.Values)
        {
            var firm = Firms[ship.OwnerId];
            firm.ShipDays++; firm.Capacity += ship.CargoCapacity; firm.Carried += ship.CargoUnits;
            if (ship.DockedPortId == null) { firm.Sailing++; if (ship.CargoUnits == 0) firm.EmptySailing++; }
            else firm.Docked++;
            if (ship.ItineraryProgress?.LastDecision == CargoItineraryDecisionKind.Wait) firm.Blocked++;
        }
        Audit(w);
        if (traceFrom >= 0 && w.Day >= traceFrom && w.Day < traceFrom + 14)
            Trace.Add(new { w.Day, w.Revision, r.Production, r.PrivateProduction, r.Consumption, r.Trades, r.WarehouseTrades, r.Movements,
                Public = w.Ports.Values.Select(p => new { p.Id, p.Flows, p.MarketCash, p.Inventory, State = w.Towns[p.Id] }).ToArray(),
                Sites = w.Sites,
                Firms = w.Companies.Values.Select(c => new { c.Id, c.Cash, Investment = c.Npc?.LastInvestment }) });
    }

    private void Audit(RegionalWorldSnapshot w)
    {
        foreach (var item in Goods)
        {
            var g = item.Value;
            g.Market = w.Ports.Values.Sum(p => (long)p.Inventory[item.Key]);
            g.Cargo = w.Ships.Values.Sum(s => (long)s.Cargo[item.Key]);
            g.Pool = w.CompanyStockpiles.Values.Sum(s => (long)s.Inventory[item.Key]);
            if (w.Day == 0 && Checks.Count == 0) g.Opening = g.Market + g.Pool + g.Cargo;
            if (g.Market + g.Pool + g.Cargo != g.Opening + g.Public + g.Private - g.Input - g.Boost - g.Household - g.Municipal - g.Construction)
                throw new InvalidOperationException($"Panel goods residual in {item.Key} at D{w.Day}/{w.Revision}.");
        }
    }

    internal void Record(RegionalWorldSnapshot w)
    {
        Audit(w);
        var e = w.Economy!;
        Checks.Add(new
        {
            w.Day, w.Revision, e.TreasuryCash, e.ExternalCash, e.ExternalNetInflow, e.MintedCurrency,
            Escrow = w.Opportunities!.ReservedCash, Total = (long)w.TotalCash, Regional = (long)w.RegionalCash, Widespread,
            Towns = w.Ports.Values.Select(p =>
            {
                w.Towns.TryGetValue(p.Id, out var t);
                var city = p.City!;
                var fiscal = w.Circulation!.Towns[p.Id];
                return new { p.Id, p.MarketCash, p.Flows, city.Population, city.HouseholdCash, city.Prosperity,
                    Wealth = t?.Wealth ?? city.Prosperity * 50, Workers = t?.Workers, Factor = t?.Factor, ExtraPool = t?.ExtraPool,
                    fiscal.TotalLevy, fiscal.TotalRelief, Fees = w.Circulation.HouseholdFeesReceived(p.Id), Flow = Towns[p.Id] };
            }).ToArray(),
            Companies = w.Companies.Values.Select(c =>
            {
                var f = w.Accounting.Companies[c.Id];
                var v = w.CompanyValue(c.Id);
                return new { c.Id, c.Cash, v.Total, v.Goods, v.Facilities, v.Ships, v.PendingCapital, f.OperatingSurplusAfterExpenses,
                    f.SalesRevenue, f.InventoryPurchases, f.CostOfGoodsSold, f.HeldInventoryCost, f.WagesPaid, f.FeesPaid,
                    f.ConstructionExpenditure, f.ProjectMaterialCost, f.MintMaterialCost, Flow = Firms[c.Id],
                    Cargo = w.Ships.Values.Where(s => s.OwnerId == c.Id).Sum(s => s.CargoUnits),
                    Fleet = w.Ships.Values.Count(s => s.OwnerId == c.Id),
                    Sites = w.PrivateFacilities.Values.Count(fa => fa.OwnerId == c.Id) };
            }).ToArray(),
            Goods, Recipes, Pulse, Trade
        });
        // A checkpoint is a detached record. Subsequent host aggregation cannot change it.
        var copy = Newtonsoft.Json.Linq.JObject.FromObject(Checks[^1]);
        if (income != null) copy["Income"] = Newtonsoft.Json.Linq.JObject.FromObject(income);
        Checks[^1] = copy;
    }
}
