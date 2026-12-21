using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;

// Detached daily observations. No planner can see this history.
internal sealed class Economy35cPulse
{
    internal sealed class Town
    {
        public long Days, Both, Food, FoodFloor, Everyday, EverydayFloor, Income, Other, Migration, BasicCost,
            Available, Affordable, EarnedEnough, QuotedCost, FundsWhenAvailable, FoodCash, FoodStock, EverydayCash,
            EverydayStock, Wealth, WagesOnly, ComfortOpen, LuxuryOpen, WagesOnlyComfort, WagesOnlyLuxury, ChangedTier,
            SuppliedLowJobs, JobOnlyReview, JobOnlyOutflow, JobOnlyPopulationLoss, JobOnlyGrowth, SavingsAndShortage,
            WholeTools, NoPurchases, EmptyRun, LongestRun, Recoveries;
        public long[] Tiers = new long[6], OldTiers = new long[6];
    }

    internal sealed class Freight
    {
        public long Loaded, Sold, Orders, RepeatNoUse, RepeatUnits, RepeatGross;
    }

    public Dictionary<string, Town> Towns = new();
    public Dictionary<string, Freight> Goods = new();
    public Dictionary<string, object> FirstLimit = new();
    public Dictionary<string, long> Closed = new(), NoWork = new();
    public Dictionary<string, long> FirstShipSale = new();
    public long LoadedDays, EmptyDays, SailingCapacity, FreightWork, Serviceable, Stopped;
    internal readonly Queue<object> Recent = new();
    private readonly HashSet<(string, string)> pending = new();
    private readonly ContentCatalog content;

    public Economy35cPulse(ContentCatalog catalog, RegionalWorldSnapshot start)
    {
        content = catalog;
        foreach (var id in start.Ports.Keys) Towns.Add(id, new Town());
        foreach (var good in catalog.Goods) Goods.Add(good.Id, new Freight());
    }

    public void Observe(RegionalResult r, Economy35aPulse pulse)
    {
        var w = r.After;
        if (Recent.Count == 7) Recent.Dequeue();
        Recent.Enqueue(new { w.Day, w.Revision, Cash = (long)w.TotalCash, Sales = r.Trades.Count,
            Issuance = (long)w.NetIssuance, r.Movements });
        foreach (var trade in r.Trades)
        {
            var t = trade.Trade;
            if (t.ExecutedQuantity == 0) continue;
            var freight = Goods[t.GoodId];
            if (t.Direction == TradeDirection.Buy) { freight.Loaded += t.ExecutedQuantity; continue; }
            freight.Orders++;
            freight.Sold += t.ExecutedQuantity;
            if (!pending.Add((trade.PortId, t.GoodId)))
            {
                freight.RepeatNoUse++;
                freight.RepeatUnits += t.ExecutedQuantity;
                freight.RepeatGross += t.ExecutedAmount;
            }
            foreach (var b in pulse.Builds.Values)
                if (b.Owner == trade.OwnerId && b.FirstWork >= 0 && b.FirstWork < w.Day && b.Port != trade.PortId &&
                    !FirstShipSale.ContainsKey(b.Id) && content.Recipes.Any(mode => mode.BuildingId == b.Building &&
                        mode.Outputs.Any(o => o.GoodId == t.GoodId)))
                    FirstShipSale.Add(b.Id, w.Day);
        }
        foreach (var (asset, bill) in w.Investments)
            if (!r.Before.Investments.ContainsKey(asset))
                foreach (var line in bill.Lines)
                    if (line.Bought + line.Owned > 0) pending.Remove((bill.Port, line.Good));
        if (r.Before.Day == w.Day) return;
        void Work(string id, string port, string recipe, IReadOnlyList<InventoryChange> changes)
        {
            var site = w.Sites[id];
            if (site.BaseTicks == 0)
            {
                NoWork[recipe] = NoWork.GetValueOrDefault(recipe) + 1;
                Closed[site.Limit] = Closed.GetValueOrDefault(site.Limit) + 1;
                FirstLimit.TryAdd(recipe, new { w.Day, port, id, site.Limit });
            }
            foreach (var change in changes)
                if (change.Delta < 0) pending.Remove((port, change.GoodId));
        }
        foreach (var site in r.Production) Work(site.FacilityId, site.PortId, site.RecipeId, site.Changes);
        foreach (var site in r.PrivateProduction) Work(site.FacilityId, site.PortId, site.RecipeId, site.Changes);

        var consumed = new Dictionary<(string, string), int>();
        foreach (var c in r.Consumption)
        {
            if (c.ConsumedQuantity == 0) continue;
            var key = (c.PortId, c.GoodId);
            consumed[key] = checked(consumed.GetValueOrDefault(key) + c.ConsumedQuantity);
            pending.Remove(key);
        }
        foreach (var (id, today) in w.Towns)
            ObserveTown(r, id, today, consumed);

        // Count the last sailing day as well, even if the ship has already docked.
        var sailing = r.Movements.Where(m => m.Kind == ShipMovementKind.Arrival).Select(m => m.ShipId).ToHashSet();
        foreach (var ship in w.Ships.Values)
        {
            if (ship.IsPlayer) continue;
            Serviceable += ship.CargoCapacity;
            if (ship.DockedPortId != null && !sailing.Contains(ship.Id))
            {
                Stopped++;
                continue;
            }
            if (ship.CargoUnits > 0) LoadedDays++; else EmptyDays++;
            SailingCapacity += ship.CargoCapacity;
            FreightWork += ship.CargoUnits;
        }
    }

    private void ObserveTown(RegionalResult r, string id, TownDay today,
        Dictionary<(string, string), int> consumed)
    {
        var w = r.After;
        var earlier = r.Before.Ports[id];
        var port = w.Ports[id];
        var day = today.Window.Last();
        var prior = r.Before.Towns.TryGetValue(id, out var previous) ? previous : new TownDay();
        var migration = today.MigrationCash - prior.MigrationCash;
        var rate = w.RunIdentity!.LocalIncomeRate;
        var actual = checked((long)earlier.City!.Population * rate);
        var funds = checked(today.Opening + today.Transfers + actual + day.Pay);
        var paid = today.Baskets.Sum(b => b.Paid);
        if (day.Residents != earlier.City.Population || today.LocalIncome != actual ||
            port.Flows.LocalIncome - earlier.Flows.LocalIncome != actual ||
            today.Opening != earlier.City.HouseholdCash || day.Savings != funds - paid ||
            port.City!.HouseholdCash != day.Savings + migration ||
            (rate == 0 && today.Wealth != today.WagesOnlyWealth))
            throw new InvalidOperationException($"Household bridge failed at {id} D{w.Day}.");
        var t = Towns[id];
        t.Income += actual;
        t.Other += today.Transfers;
        t.Migration += migration;
        if (day.Residents <= 0) return;
        t.Days++;
        var f = today.Baskets[0];
        var e = today.Baskets[1];
        t.Food += Math.Min(f.Basic, f.Floor);
        t.FoodFloor += f.Floor;
        t.Everyday += Math.Min(e.Basic, e.Floor);
        t.EverydayFloor += e.Floor;
        t.BasicCost += f.BasicPaid + e.BasicPaid;
        if (f.Covered && e.Covered) t.Both++;
        // Separate the basic-stage gap from discretionary unmet desire in the same basket.
        void Gap(Basket b, ref long stock, ref long cash)
        {
            if (b.Covered) return;
            var missing = b.Floor - b.Basic;
            cash += Math.Min(missing, b.CashGap);
            stock += Math.Max(0, missing - b.CashGap);
        }
        Gap(f, ref t.FoodStock, ref t.FoodCash);
        Gap(e, ref t.EverydayStock, ref t.EverydayCash);
        if (paid == 0)
        {
            t.NoPurchases++;
            t.LongestRun = Math.Max(t.LongestRun, ++t.EmptyRun);
        }
        else
        {
            if (t.EmptyRun >= 7) t.Recoveries++;
            t.EmptyRun = 0;
        }
        if (day.Savings > today.Opening && (!f.Covered && f.StockGap > 0 || !e.Covered && e.StockGap > 0))
            t.SavingsAndShortage++;

        // The purchase phase follows all production and precedes next-day quotes.
        // Add actual removals back to end stock, and use the exact pre-review price curves.
        var quote = TownDay.BasicQuote(content, day.Residents, today.Wealth, earlier.Quotes,
            good => checked(port.Inventory[good] + consumed.GetValueOrDefault((id, good))), prior);
        if (quote.Available)
        {
            t.Available++;
            t.QuotedCost += quote.Cost;
            t.FundsWhenAvailable += funds;
            if (funds >= quote.Cost) t.Affordable++;
            if (day.Pay + actual >= quote.Cost) t.EarnedEnough++;
        }
        if (Goods.ContainsKey("tools") && port.Inventory["tools"] >= 10000) t.WholeTools++;
        t.Wealth += today.Wealth;
        t.WagesOnly += today.WagesOnlyWealth;
        t.Tiers[today.Wealth / 1000]++;
        t.OldTiers[today.WagesOnlyWealth / 1000]++;
        if (today.Wealth / 1000 != today.WagesOnlyWealth / 1000) t.ChangedTier++;
        if (today.Wealth > 1000) t.ComfortOpen++;
        if (today.Wealth > 2000) t.LuxuryOpen++;
        if (today.WagesOnlyWealth > 1000) t.WagesOnlyComfort++;
        if (today.WagesOnlyWealth > 2000) t.WagesOnlyLuxury++;
        var l = content.Daily!.Labour;
        var period = (int)l["migration_review"];
        bool Supplied(WelfareDay s) => s.Food >= l["food_coverage_floor"] * 1000000 &&
            s.Everyday >= l["everyday_coverage_floor"] * 1000000;
        bool Underemployed(WelfareDay s) => s.Employment < l["jobs_coverage_floor"] * 1000000;
        if (Supplied(day) && Underemployed(day)) t.SuppliedLowJobs++;
        if (w.Day % period == 0 && today.Window.Count >= period)
        {
            var review = today.Window.Skip(today.Window.Count - period);
            if (review.All(Supplied) && review.Any(Underemployed))
            {
                t.JobOnlyReview++;
                var delta = port.City.Population - day.Residents;
                if (delta < 0) { t.JobOnlyOutflow++; t.JobOnlyPopulationLoss -= delta; }
                if (delta > 0) t.JobOnlyGrowth += delta;
            }
        }
    }
}
