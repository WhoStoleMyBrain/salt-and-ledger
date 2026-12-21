using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;

// Detached, cumulative observations. No callback into the simulation or planner.
internal sealed class Economy35aPulse
{
    internal sealed class Payroll
    {
        public long Days, Closed, Requested, Unfunded, Vacant, PaidTicks, Wage, IdleWage, WorkedWage,
            InputIdle, SpaceIdle, OtherIdle, Limited, Fractional;
        internal void Add(SiteDay s, bool produced)
        {
            Days++;
            if (s.Requested == 0) Closed++;
            Requested += s.Requested;
            Unfunded += s.Requested - s.Funded;
            Vacant += s.Funded - s.Hired;
            PaidTicks += s.Hired;
            Wage += s.Wage;
            if (s.BaseTicks > 0)
            {
                WorkedWage += s.Wage;
                if (!produced) Fractional++;
                if (s.BaseTicks < 1000000) Limited++;
            }
            else
            {
                IdleWage += s.Wage;
                if (s.Limit.StartsWith("Input", StringComparison.Ordinal)) InputIdle += s.Wage;
                else if (s.Limit.StartsWith("Output", StringComparison.Ordinal) || s.Limit == "Storage") SpaceIdle += s.Wage;
                else OtherIdle += s.Wage;
            }
        }
    }

    internal sealed class Chain
    {
        public long Enabled, Selected, Hired, InputBlocked, OutputBlocked, Potential, Made, WholePortDays,
            BoughtForShip, Dispatches, SoldFromShip, MarketDays, PrivateStockDays, Used, Paid,
            FirstOutput, FirstSale, FirstUse, WithFunds, CashLimited;
    }

    internal sealed class Investment
    {
        public string Owner = "", Id = "", Building = "", Port = "";
        public long Built, PreCash, Payment, FirstWork = -1, FirstPoolSale = -1, FirstCashRecovery = -1, Wages, Output;
    }

    public Dictionary<string, Investment> Builds = new();
    public Dictionary<string, int> IdleReasons = new();

    private void Investments(RegionalResult r)
    {
        var w = r.After;
        foreach (var b in w.PrivateFacilities.Values)
        {
            if (!r.Before.PrivateFacilities.ContainsKey(b.Id))
            {
                if (b.OwnerId == WorldIds.PlayerOwnerId) PlayerNewSites++; else NpcNewSites++;
                Builds.Add(b.Id, new Investment { Owner = b.OwnerId, Id = b.Id, Building = b.Blueprint.BuildingId,
                    Port = b.PortId, Built = w.Day, PreCash = r.Before.Companies[b.OwnerId].Cash,
                    Payment = w.Investments[b.Id].Payment });
            }
            if (!Builds.TryGetValue(b.Id, out var item)) continue;
            if (r.Before.Day != w.Day && w.Sites.TryGetValue(b.Id, out var site))
            {
                item.Wages += site.Wage;
                var output = r.PrivateProduction.Where(p => p.FacilityId == b.Id)
                    .SelectMany(p => p.Changes).Where(p => p.Delta > 0).Sum(p => (long)p.Delta);
                item.Output += output;
                if (site.Wage > 0 && output > 0 && item.FirstWork < 0) item.FirstWork = w.Day;
            }
            if (item.FirstWork >= 0 && item.FirstPoolSale < 0 &&
                r.WarehouseTrades.Any(t => t.OwnerId == b.OwnerId && t.PortId == b.PortId &&
                    t.Trade.Direction == TradeDirection.Sell && t.Trade.ExecutedAmount > 0 &&
                    content.Recipes.Any(mode => mode.BuildingId == item.Building &&
                        mode.Outputs.Any(o => o.GoodId == t.Trade.GoodId)))) item.FirstPoolSale = w.Day;
            if (w.Day > item.Built && item.FirstCashRecovery < 0 &&
                w.Companies[b.OwnerId].Cash >= item.PreCash) item.FirstCashRecovery = w.Day;
        }
        foreach (var f in w.Accounting.Companies.Values)
            if (f.InventoryPurchases != checked(f.CostOfGoodsSold + f.HeldInventoryCost + f.ProjectMaterialCost + f.MintMaterialCost))
                throw new InvalidOperationException("FIFO residual for " + f.OwnerId + " on D" + w.Day);
    }

    public Payroll Public = new(), Private = new();
    public Dictionary<string, Chain> Everyday = new();
    public long FoodOnlyMiss, EverydayOnlyMiss, BothMiss, NeitherMiss, GateOpen, ExtraAllocated,
        ExtraStock, ExtraSpent, EverydayDespiteFood, FoodResidue, EverydayResidue, Need, Ceiling,
        DockIdle, IdleCargo, IdleWait, IdlePaused, NpcSales, NpcGross, NpcNewSites, PlayerNewSites;
    private readonly Dictionary<string, RecipeDefinition[]> modes;
    private readonly ContentCatalog content;
    private readonly HashSet<string> extras;

    internal Economy35aPulse(ContentCatalog catalog)
    {
        content = catalog;
        foreach (var g in catalog.Goods.Where(g => g.Household == "Everyday")) Everyday[g.Id] = new Chain();
        extras = catalog.Goods.Where(g => g.Household == "Comfort" || g.Household == "Luxury").Select(g => g.Id).ToHashSet();
        modes = catalog.Recipes.GroupBy(r => r.BuildingId).ToDictionary(g => g.Key, g =>
            g.Where(r => r.Outputs.Any(o => Everyday.ContainsKey(o.GoodId))).ToArray());
    }

    internal void Observe(RegionalResult r)
    {
        var w = r.After;
        foreach (var trade in r.Trades)
        {
            var a = trade.Trade;
            if (a.ExecutedQuantity == 0) continue;
            if (a.Direction == TradeDirection.Sell && !w.Ships[trade.ShipId].IsPlayer)
            { NpcSales++; NpcGross += a.ExecutedAmount; }
            if (!Everyday.TryGetValue(a.GoodId, out var item)) continue;
            if (a.Direction == TradeDirection.Buy) item.BoughtForShip += a.ExecutedQuantity;
            else
            {
                item.SoldFromShip += a.ExecutedQuantity;
                if (item.FirstSale == 0) item.FirstSale = w.Day;
            }
        }
        Investments(r);
        if (w.Day == r.Before.Day) return;
        void ObserveSite(string id, IReadOnlyList<InventoryChange> changes, Payroll pay)
        {
            var s = w.Sites[id];
            bool produced = changes.Any(c => c.Delta > 0);
            pay.Add(s, produced);
            var recipe = content.GetRecipe(s.Mode);
            long best = 0;
            foreach (var mode in modes[recipe.BuildingId])
            foreach (var o in mode.Outputs)
            {
                if (!Everyday.TryGetValue(o.GoodId, out var chain)) continue;
                chain.Enabled++;
                var value = (long)o.Quantity * content.GetGood(o.GoodId).Price;
                best = Math.Max(best, value);
                chain.Potential += value;
                if (mode.Id != s.Mode) continue;
                chain.Selected++;
                if (s.Hired > 0) chain.Hired++;
                if (s.Limit.StartsWith("Input", StringComparison.Ordinal)) chain.InputBlocked++;
                if (s.Limit == "Storage" || s.Limit.StartsWith("Output", StringComparison.Ordinal)) chain.OutputBlocked++;
                foreach (var c in changes.Where(c => c.GoodId == o.GoodId && c.Delta > 0))
                {
                    chain.Made += c.Delta;
                    if (chain.FirstOutput == 0) chain.FirstOutput = w.Day;
                }
            }
            Ceiling += best;
        }
        foreach (var p in r.Production) ObserveSite(p.FacilityId, p.Changes, Public);
        foreach (var p in r.PrivateProduction) ObserveSite(p.FacilityId, p.Changes, Private);
        foreach (var (id, t) in w.Towns)
        {
            var obs = t.Window.Last();
            bool f = obs.Food < 950000, e = obs.Everyday < 850000;
            if (f && e) BothMiss++; else if (f) FoodOnlyMiss++; else if (e) EverydayOnlyMiss++; else NeitherMiss++;
            var food = t.Baskets[0]; var everyday = t.Baskets[1];
            r.Before.Towns.TryGetValue(id, out var prior);
            var old = prior?.Baskets;
            if (food.Floor != obs.Residents * 1600L + (old?[0].BasicCarry ?? 0) ||
                everyday.Floor != obs.Residents * 400L + (old?[1].BasicCarry ?? 0))
                throw new InvalidOperationException("Bad floor or residual in " + id + " day " + w.Day);
            Need += 400L * obs.Residents;
            if (!food.Covered && everyday.BasicPaid > 0) EverydayDespiteFood++;
            if (food.BasicCarry > 0) FoodResidue++;
            if (everyday.BasicCarry > 0) EverydayResidue++;
            if (food.Covered && everyday.Covered) GateOpen++;
            else if (t.ExtraPool != 0 || t.Baskets.Any(b => b.Allocation != 0 || b.Paid != b.BasicPaid))
                throw new InvalidOperationException("Discretionary purchase before both floors");
            if (t.Baskets.Any(b => b.Allocation > 0)) ExtraAllocated++;
            if (t.Baskets.Any(b => b.Paid > b.BasicPaid)) ExtraSpent++;
            var p = w.Ports[id];
            if (t.ExtraPool > 0 && (t.Baskets[2].Paid + t.Baskets[3].Paid > 0 ||
                extras.Any(g => p.Inventory[g] > 0))) ExtraStock++;
            foreach (var (g, a) in Everyday)
            {
                if (p.Inventory[g] > 0) a.MarketDays++;
                if (p.Inventory[g] >= 10000) a.WholePortDays++;
            }
        }
        foreach (var p in w.CompanyStockpiles.Values)
            foreach (var (g, a) in Everyday) if (p.Inventory[g] > 0) a.PrivateStockDays++;
        foreach (var c in r.Consumption)
        {
            if (c.Kind == ConsumptionKind.Municipal || !Everyday.TryGetValue(c.GoodId, out var a)) continue;
            if (c.UnmetAffordability > 0) a.CashLimited++;
            if (c.ConsumedQuantity == 0) continue;
            a.Used += c.ConsumedQuantity; a.Paid += c.Payment; a.WithFunds++;
            if (a.FirstUse == 0) a.FirstUse = w.Day;
        }
        foreach (var ship in w.Ships.Values)
        {
            if (!r.Before.Ships.TryGetValue(ship.Id, out var start) || start.DockedPortId == null) continue;
            if (start.DockedPortId != ship.DockedPortId)
            {
                foreach (var (g, a) in Everyday) if (ship.Cargo[g] > 0) a.Dispatches++;
            }
            else if (!ship.IsPlayer && !r.Trades.Any(x => x.ShipId == ship.Id && x.Trade.ExecutedAmount > 0))
            {
                DockIdle++;
                var cause = r.Decisions.LastOrDefault(x => x.ShipId == ship.Id)?.Reason ??
                    (ship.AutomationEnabled ? "No dock command" : "No active assignment");
                if (IdleReasons.Count >= 48 && !IdleReasons.ContainsKey(cause)) cause = "Other decision";
                IdleReasons[cause] = IdleReasons.GetValueOrDefault(cause) + 1;
                if (ship.CargoUnits > 0) IdleCargo++;
                else if (!ship.AutomationEnabled) IdlePaused++;
                else if (r.Decisions.Any(d => d.ShipId == ship.Id)) IdleWait++;
            }
        }
    }
}