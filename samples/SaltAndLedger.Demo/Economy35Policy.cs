using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;

internal sealed partial class Economy35Policy
{
    internal const string Player = WorldIds.PlayerOwnerId, Ship = WorldIds.PlayerShipId;
    private readonly string policy;
    private readonly ContentCatalog content;
    private readonly string[] industries;
    private readonly HashSet<string> focus;
    internal int Reviews, MissingMaterials, Unaffordable, Idle, NoBuyer, Moves, TargetLoads, Entries;
    internal long? FirstBuild, FirstProfit, Recovery;
    internal long PreBuildCash;
    internal Economy35Policy(string name, ContentCatalog content, bool research = false)
    {
        policy = name;
        access = name == "local" || name == "deficit" || name == "fullbill";
        upgraded = access || research && name != "neutral" && name != "merchant";
        this.content = content;
        industries = policy switch
        {
            "local" or "deficit" or "fullbill" => new[] { "lumber_camp" },
            "specialist" => new[] { "lumber_camp", "lumber_camp", "lumber_camp", "lumber_camp" },
            "integrated" => new[] { "farm", "mill", "bakery" },
            "value" => new[] { "jeweller", "tailor", "furniture_workshop", "cobbler" },
            _ => Array.Empty<string>()
        };
        focus = content.Goods.Where(g => policy switch
        {
            "specialist" => g.Id == "logs",
            "integrated" => new[] { "grain", "flour", "bread", "logs" }.Contains(g.Id),
            "value" => g.Household == "Luxury" || g.Price >= 80 && g.Household != "None",
            _ => false
        }).Select(g => g.Id).ToHashSet();
    }

    private void Build(RegionalWorldState world, Action<RegionalResult> observe)
    {
        var w = world.Snapshot();
        if (Entries >= industries.Length) return;
        Reviews++;
        var eligible = w.IndustryBlueprints.Values.Where(b => policy == "value"
            ? industries.Contains(b.BuildingId) && !w.PrivateFacilities.Values.Any(f => f.OwnerId == Player && f.Blueprint.Id == b.Id)
            : b.BuildingId == industries[Entries]);
        var choices = from b in eligible from town in b.EligiblePortIds
                      let r = content.GetRecipe(b.RecipeId)
                      let bill = w.PreviewBill(Player, town, b.Id)
                      where bill.Available
                      let price = w.GetMarketQuote(town, r.Outputs[0].GoodId).Bid ?? 0
                      where w.Model == SettlementModel.A ? w.Ports[town].MarketCash >= price * r.Outputs[0].Quantity :
                          w.QuoteSale(Player, town, r.Outputs[0].GoodId, r.Outputs[0].Quantity, false).Accepted > 0
                      orderby bill.Payment, price descending, town, b.Id
                      select (b, town, r, bill);
        var best = choices.FirstOrDefault();
        if (best.b == null) { MissingMaterials++; return; }
        if (best.bill.Payment + best.b.WagePerBatch > w.Companies[Player].Cash) { Unaffordable++; return; }
        var result = world.ConstructFacility(Player, best.town, best.b.Id, "policy_site_" + Entries, w);
        observe(result);
        if (ReferenceEquals(result.After, w)) return;
        if (FirstBuild == null) { FirstBuild = w.Day; PreBuildCash = w.Companies[Player].Cash; }
        Entries++;
        var recipes = result.After.PrivateFacilities.Values.Where(f => f.OwnerId == Player && f.PortId == best.town)
            .Select(f => content.GetRecipe(f.Blueprint.RecipeId)).ToArray();
        var rules = new List<WarehouseCommodityRule>();
        foreach (var g in content.Goods)
        {
            var target = recipes.SelectMany(r => r.Inputs).Where(i => i.GoodId == g.Id).Sum(i => i.Quantity) * 2;
            var sell = recipes.Any(r => r.Outputs.Any(o => o.GoodId == g.Id));
            if (target > 0 || sell) rules.Add(new WarehouseCommodityRule(g.Id, target > 0, target, 0, sell, target, 0));
        }
        observe(world.ConfigureWarehouse(Player, best.town, new WarehousePolicy(0, rules), result.After));
    }

    internal Action<string, int>? SalesRefused { get; set; }
    private void ObserveLimit(RegionalWorldSnapshot s, string dock, string good, int held, int sold)
    {
        if (held > sold && SalesRefused != null)
            SalesRefused(s.QuoteSale(Player, dock, good, held, true).Reason, held - sold);
    }

    internal void Act(RegionalWorldState world, Action<RegionalResult> observe)
    {
        var w = world.Snapshot();
        if (policy == "neutral") return;
        if (upgraded)
        {
            if (Operate(world, observe)) return;
        }
        else if (w.Day % 16 == 0 || policy == "late" && w.Day == 500) Build(world, observe);
        w = world.Snapshot();
        if (FirstBuild.HasValue && w.Day > FirstBuild && w.Companies[Player].Cash >= PreBuildCash) Recovery ??= w.Day;
        var ship = w.Ships[Ship];
        var dock = ship.DockedPortId;
        if (dock == null) return;
        var cargo = ship.Cargo.FirstOrDefault(p => p.Value > 0);
        if (cargo.Value != 0)
        {
            var n = w.MaximumTradeQuantity(Ship, dock, TradeDirection.Sell, cargo.Key);
            ObserveLimit(w, dock, cargo.Key, cargo.Value, n);
            if (n > 0)
            {
                observe(world.ExecuteTrade(Ship, dock, new TradeCommand(TradeDirection.Sell, cargo.Key, n), w));
                w = world.Snapshot();
                if (w.Accounting.Companies[Player].OperatingSurplusAfterExpenses > 0) FirstProfit ??= w.Day;
            }
            if (w.Ships[Ship].CargoUnits > 0)
            {
                var alternative = w.Ports.Keys.Where(k => k != dock && w.MaximumTradeQuantity(Ship, k, TradeDirection.Sell, cargo.Key) > 0)
                    .OrderByDescending(k => w.GetMarketQuote(k, cargo.Key).Bid).ThenBy(k => k).FirstOrDefault();
                if (alternative == null) { Idle++; return; }
                observe(world.Depart(Ship, alternative)); Moves++; return;
            }
        }
        // Only current public depth and path lengths. One load and one departure per dock review.
        var port = w.Ports[dock];
        decimal score = 0;
        string? destination = null, good = null;
        int quantity = 0;
        foreach (var target in w.Ports.Values.Where(p => p.Id != dock))
        {
            var days = w.GetPath(dock, target.Id, ship.Configuration.Speed).DurationDays;
            foreach (var g in content.Goods)
            {
                var stock = port.Inventory[g.Id];
                var ask = w.GetMarketQuote(dock, g.Id).Ask;
                var bid = w.GetMarketQuote(target.Id, g.Id).Bid;
                if (stock < 10000 || !ask.HasValue || !bid.HasValue || bid <= ask || w.Model == SettlementModel.A && target.MarketCash < 10000) continue;
                int cap = Math.Min(stock, ship.CargoCapacity) / 10000;
                if (w.Model == SettlementModel.C)
                    cap = w.QuoteSale(Player, target.Id, g.Id, cap * Unit, true).Accepted / Unit;
                for (int k = 1; k <= cap; k++)
                {
                    var q = k * 10000;
                    var buy = w.PreviewTrade(Ship, dock, new TradeCommand(TradeDirection.Buy, g.Id, q));
                    if (buy.Outcome != TradeOutcome.Traded) break;
                    var revenue = target.Quotes[g.Id].Pricing!.Quote(TradeDirection.Sell, target.Inventory[g.Id], q).TotalAmount;
                    if (w.Model == SettlementModel.A && revenue > target.MarketCash) break;
                    var net = revenue - (revenue + 49) / 50 - buy.ExecutedAmount;
                    var rating = net / (2m * days) * (focus.Contains(g.Id) ? 2 : 1);
                    if (rating <= score) continue;
                    score = rating; destination = target.Id; quantity = q; good = g.Id;
                }
            }
        }
        if (destination == null) { Idle++; NoBuyer++; return; }
        if (focus.Contains(good!)) TargetLoads++;
        observe(world.ExecuteTrade(Ship, dock, new TradeCommand(TradeDirection.Buy, good!, quantity), w));
        observe(world.Depart(Ship, destination)); Moves++;
    }
}
