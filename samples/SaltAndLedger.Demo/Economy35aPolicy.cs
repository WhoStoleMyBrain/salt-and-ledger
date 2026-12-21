using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;

// The research actor keeps a target and one leg, never a claim on public stock.
// A review is allowed every 16 days. Arrival and load checks use current depth.
internal sealed partial class Economy35Policy
{
    private const int Unit = EconomicUnits.QuantityScale;
    private readonly bool access, upgraded;
    private string? target, blueprint, firstSite;
    private ProcurementLeg? pending;
    private long expire, entryRevenue;
    internal string Version => access ? "access-1" : upgraded ? "research-2" : "original-1";
    internal List<object> History { get; } = new();
    private bool producing, received;

    private void Log(long day, string action, object detail)
    {
        if (History.Count < 1536) History.Add(new { day, action, detail });
    }

    private long Payroll(RegionalWorldSnapshot s, string port, IndustryBlueprint b) =>
        (long)decimal.Ceiling(content.GetBuilding(b.BuildingId).Workers * content.Daily!.Labour["base_wage"] *
            Unit * (s.Towns.TryGetValue(port,out var t) ? t.NextFactor : RecipeWork.Day) / RecipeWork.Day);

    private void Select(RegionalWorldSnapshot s)
    {
        if (blueprint != null || Entries >= industries.Length) return;
        var choices = from b in s.IndustryBlueprints.Values
                      where b.BuildingId == industries[Entries]
                      from p in b.EligiblePortIds
                      let bill = s.PreviewBill(Player, p, b.Id)
                      let cash = s.Model == SettlementModel.A ? s.Ports[p].MarketCash : long.MaxValue
                      let good = content.GetRecipe(b.RecipeId).Outputs[0].GoodId
                      let interest = s.GetMarketQuote(p, good).Bid ?? 0
                      let enabled = access || s.Model != SettlementModel.C || s.QuoteSale(Player, p, good, Unit, false).Accepted > 0
                      orderby bill.Lines.Sum(l => l.Missing), access || !enabled ? 0 : -Math.Min(cash, interest * Unit), p, b.Id
                      select (b, p);
        var selected = choices.FirstOrDefault();
        if (selected.b == null) return;
        target = selected.p;
        blueprint = selected.b.Id;
        Log(s.Day, "target", new { target, blueprint });
    }

    private void Configure(RegionalWorldState world, Action<RegionalResult> observe)
    {
        var s = world.Snapshot();
        var recipes = s.PrivateFacilities.Values.Where(f => f.OwnerId == Player && f.PortId == target)
            .Select(f => content.GetRecipe(f.Blueprint.RecipeId)).ToArray();
        var rules = new List<WarehouseCommodityRule>();
        foreach (var g in content.Goods)
        {
            var needed = recipes.SelectMany(r => r.Inputs).Where(i => i.GoodId == g.Id).Sum(i => i.Quantity) * 2;
            var sell = recipes.Any(r => r.Outputs.Any(o => o.GoodId == g.Id));
            if (needed > 0 || sell) rules.Add(new WarehouseCommodityRule(g.Id, needed > 0, needed, 0, sell, needed, 0));
        }
        observe(world.ConfigureWarehouse(Player, target!, new WarehousePolicy(0, rules), s));
    }

    // Review the project on its fixed calendar even during voyages. In-flight goods
    // have no value towards a bill. Recheck any unpaid leg before committing cash.
    private bool Review(RegionalWorldState world, Action<RegionalResult> observe)
    {
        var s = world.Snapshot();
        var ship = s.Ships[Ship];
        var day = s.Day;
        if (day % 16 != 0 || Entries >= industries.Length) return false;
        Reviews++;
        Select(s);
        if (blueprint == null)
        {
            Log(day, "no_location", industries[Entries]);
            return false;
        }
        var bill = s.PreviewBill(Player, target!, blueprint);
        var b = s.IndustryBlueprints[blueprint];
        var reserve = Payroll(s, target!, b) + ExistingPayroll(s);
        var busy = ship.CargoUnits != 0 || ship.DockedPortId == null;
        if (bill.Available)
        {
            if (ship.CargoUnits == 0) pending = null;
            if (bill.Payment + reserve > ship.Cash)
            {
                Unaffordable++;
                Log(day, "cash", new { bill.Payment, reserve, ship.Cash });
                return false;
            }
            var output = content.GetRecipe(b.RecipeId).Outputs[0];
            var buyer = s.Ports[target!];
            var quote = buyer.Quotes[output.GoodId];
            var gross = quote.Pricing?.Quote(TradeDirection.Sell, buyer.Inventory[output.GoodId], output.Quantity)
                .TotalAmount ?? checked(quote.Bid * output.Quantity);
            var net = s.Circulation?.Configuration.FeesEnabled == true ? gross - (gross + 49) / 50 : gross;
            if (s.Model == SettlementModel.C)
            {
                var possible = s.QuoteSale(Player, target!, output.GoodId, output.Quantity, false);
                gross = possible.Gross;
                net = possible.Net;
            }
            if (!access && (s.Model == SettlementModel.A && buyer.MarketCash < gross || net <= Payroll(s, target!, b)))
            {
                NoBuyer++;
                Log(day, "buyer", new { buyer.MarketCash, gross, net });
                blueprint = null;
                return false;
            }
            var key = "policy_site_" + Entries;
            var step = world.ConstructFacility(Player, target!, blueprint, key, s);
            observe(step);
            if (step.After == s) { Log(day, "declined", bill); return false; }
            if (firstSite == null)
            {
                firstSite = key;
                FirstBuild = day;
                PreBuildCash = ship.Cash;
                entryRevenue = s.Accounting.Companies[Player].SalesRevenue;
            }
            Log(day, "built", new { key, blueprint, target, bill.Payment, ship.Cash });
            Entries++;
            Configure(world, observe);
            blueprint = null;
            return true;
        }

        MissingMaterials++;
        var missing = bill.Lines.Select(l => new { l.Good, l.Missing }).ToArray();
        if (policy == "local" || busy)
        {
            Log(day, "review", new { target, blueprint, missing, ship.Cash, ship.CargoUnits,
                Blocker = busy ? "Vessel already committed" : "Missing local materials, no shipping" });
            return false;
        }
        var plan = ProcurementSearch.Find(s, Ship, target!, blueprint, reserve, policy != "deficit");
        Log(day, "review", new { target, blueprint, missing, plan.Blocker, plan.RequiredCash,
            ship.Cash, reserve, plan.Days, next = plan.Legs.FirstOrDefault() });
        pending = null;
        if (plan.RequiredCash + reserve > ship.Cash || day + plan.Days > 720)
        {
            Unaffordable++;
            Log(day, "bound", new { plan.RequiredCash, reserve, day, plan.Days });
            return false;
        }
        // Supporting a processor can be worthwhile even if the remaining links
        // are uncertain. Keep a partial search distinct from a funded full chain.
        pending = plan.Legs.FirstOrDefault();
        if (pending == null && !access && plan.Blocker != null) blueprint = null;
        if (pending != null && plan.Blocker != null) Log(day, "exploratory", plan.Blocker);
        expire = day + 16 + (pending?.WaitDays ?? 0);
        return false;
    }

    private long ExistingPayroll(RegionalWorldSnapshot s) => s.PrivateFacilities.Values
        .Where(f => f.OwnerId == Player).Sum(f => Payroll(s, f.PortId, f.Blueprint));

    private bool Operate(RegionalWorldState world, Action<RegionalResult> observe)
    {
        var s = world.Snapshot();
        var day = s.Day;
        var ship = s.Ships[Ship];
        var dock = ship.DockedPortId;
        if (firstSite != null)
        {
            if (!producing && s.Sites.TryGetValue(firstSite, out var site) && site.BaseTicks > 0 && site.Wage > 0)
            { producing = true; Log(day, "paid_work", site.Mode); }
            var finance = s.Accounting.Companies[Player];
            if (!received && finance.SalesRevenue > entryRevenue)
            { received = true; Log(day, "company_receipt", finance.SalesRevenue - entryRevenue); }
            if (Recovery == null && s.Companies[Player].Cash >= PreBuildCash) Recovery = day;
        }
        if (Review(world, observe)) return true;
        if (dock == null) return true;
        if (pending != null && ship.CargoUnits != 0)
        {
            var good = pending.GoodId;
            var quantity = s.MaximumTradeQuantity(Ship,dock,TradeDirection.Sell,good);
            ObserveLimit(s, dock, good, ship.Cargo[good], quantity);
            if (quantity > 0)
            {
                var quote = s.PreviewTrade(Ship,dock,new TradeCommand(TradeDirection.Sell,good,quantity));
                var sale = world.ExecuteTrade(Ship,dock,new TradeCommand(TradeDirection.Sell,good,quantity),s);
                observe(sale);
                Log(day,"deliver",new { dock, good, quantity, quote.NetProceeds, quote.ServiceFee });
                if (sale.After.Ships[Ship].CargoUnits == 0) pending = null;
                return true;
            }
            Log(day,"stranded",new { dock, good, s.Ports[dock].MarketCash,
                limit = s.QuoteSale(Player, dock, good, ship.Cargo[good], true).Reason });
            pending = null;
        }
        if (ship.CargoUnits != 0)
        {
            if (!access) return false;
            var stranded = ship.Cargo.First(g => g.Value > 0).Key;
            var buyer = s.Ports.Keys.Where(p => s.MaximumTradeQuantity(Ship,p,TradeDirection.Sell,stranded) > 0)
                .OrderBy(p => p == dock ? 0 : s.GetPath(dock,p,ship.Configuration.Speed).DurationDays)
                .ThenBy(p => p,StringComparer.Ordinal).FirstOrDefault();
            if (buyer == dock)
            {
                var n = s.MaximumTradeQuantity(Ship,dock,TradeDirection.Sell,stranded);
                observe(world.ExecuteTrade(Ship,dock,new TradeCommand(TradeDirection.Sell,stranded,n),s));
                Log(day,"unwind",new { dock, stranded,n });
            }
            else if (buyer != null) { observe(world.Depart(Ship,buyer)); Moves++; }
            else Idle++;
            return true;
        }
        // Being away from a newly chosen supplier requires positioning the vessel.
        if (pending != null && day > expire)
        {
            Log(day, "stale", pending);
            pending = null;
        }
        if (pending == null)
        {
            if (access) Idle++;
            return access;
        }
        var leg = pending;
        if (blueprint == null || target == null || s.PreviewBill(Player,target,blueprint).Available ||
            s.Companies[Player].Cash < s.IndustryBlueprints[blueprint].ConstructionCost + Payroll(s,target,s.IndustryBlueprints[blueprint]))
        { pending = null; Log(day,"reconsider",leg.GoodId); return true; }
        if (dock != leg.Source)
        {
            observe(world.Depart(Ship, leg.Source)); Moves++;
            return true;
        }
        var qty = Math.Min(leg.Quantity,s.MaximumTradeQuantity(Ship,dock,TradeDirection.Buy,leg.GoodId));
        var port = s.Ports[leg.Destination];
        if (qty > 0 && s.Model == SettlementModel.C)
            qty = s.QuoteSale(Player, leg.Destination, leg.GoodId, qty, true).Accepted;
        while (qty > 0)
        {
            var cmd = new TradeCommand(TradeDirection.Buy,leg.GoodId,qty);
            var ask = s.PreviewTrade(Ship,dock,cmd);
            var gross = port.Quotes[leg.GoodId].Pricing!.Quote(TradeDirection.Sell,port.Inventory[leg.GoodId],qty).TotalAmount;
            var buffer = ExistingPayroll(s) + s.PreviewBill(Player, target, blueprint).Payment +
                Payroll(s, target, s.IndustryBlueprints[blueprint]);
            if ((s.Model != SettlementModel.A || gross <= port.MarketCash) && ask.ExecutedAmount + buffer <= ship.Cash &&
                (access || ask.ExecutedAmount <= leg.Cost && gross > 0))
            {
                observe(world.ExecuteTrade(Ship,dock,cmd,s));
                observe(world.Depart(Ship,leg.Destination)); Moves++; TargetLoads++;
                Log(day,"dispatch",new { dock, leg.Destination,leg.GoodId,qty,ask.ExecutedAmount,gross });
                return true;
            }
            qty -= Unit;
        }
        if (day >= expire) { Log(day,"stale",leg); pending = null; }
        Idle++;
        return true;
    }
}