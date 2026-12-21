using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SaltAndLedger.Simulation;

internal static partial class Economy35
{
    private static int Focus(ContentCatalog catalog, string root, SettlementModel model)
    {
        // Run A first so the same D96 snapshot can supply all three quote tests.
        Fish(catalog, root, "partial", model);
        Tailor(catalog, root, model);
        Pottery(catalog, root, model);
        Timber(catalog, root, model);
        if (model == SettlementModel.C)
        {
            Fish(catalog, root, "dump", model);
            Bakery(catalog, root);
        }
        return 0;
    }

    // Distinct Industrial charter, outside the panel. Pay for freight and staff
    // even if the starter Bakery cannot cover the expense with local sales.
    private static void Bakery(ContentCatalog catalog, string root)
    {
        var world = RunScenario.Create(catalog, new RunIdentity(null, RunScenario.IndustrialCharter,
            seed: 42, model: SettlementModel.C, localIncomeRate: 0));
        var s = world.Snapshot();
        var report = new Economy35Metrics(catalog, s, -1);
        var initial = SaveHash(world);
        var home = s.Ships[Hull].DockedPortId!;
        var goods = new[] { "flour", "logs" };
        var orders = goods.Select(g => new WarehouseCommodityRule(g, true, U, 0, false, 0, 0))
            .Append(new WarehouseCommodityRule("bread", false, 0, 0, true, 0, 0));
        report.Observe(world.ConfigureWarehouse(Firm, home, new WarehousePolicy(0, orders), s));
        var trips = new List<object>();
        string? pending = null;
        for (int d = 0; d < 720; d++)
        {
            s = world.Snapshot();
            var ship = s.Ships[Hull];
            var dock = ship.DockedPortId;
            if (dock == home)
            {
                foreach (var g in goods)
                    if (ship.Cargo[g] > 0)
                    {
                        var transfer = world.TransferGoods(Firm, Hull, RunScenario.StarterBakery,
                            TransferDirection.ShipToWarehouse, g, ship.Cargo[g], world.Snapshot());
                        report.Observe(transfer);
                        trips.Add(new { d, unload = transfer.Transfers.Single().TransferredQuantity, g });
                    }
                s = world.Snapshot();
                var pool = s.CompanyStockpiles.Values.Single(store => store.OwnerId == Firm);
                var leg = (from good in goods
                           where pool.Inventory[good] < 2 * U
                           from p in s.Ports.Values
                           where p.Id != home && s.MaximumTradeQuantity(Hull, p.Id, TradeDirection.Buy, good) >= U
                           orderby pool.Inventory[good], s.GetPath(home, p.Id, ship.Configuration.Speed).DurationDays, p.Id
                           select new { good, p.Id }).FirstOrDefault();
                if (leg != null && ship.CargoUnits == 0)
                {
                    pending = leg.good;
                    report.Observe(world.Depart(Hull, leg.Id));
                }
            }
            else if (dock != null && pending != null)
            {
                var qty = Math.Min(3 * U, s.MaximumTradeQuantity(Hull, dock, TradeDirection.Buy, pending));
                if (qty > 0)
                    report.Observe(world.ExecuteTrade(Hull, dock, new TradeCommand(TradeDirection.Buy, pending, qty), s));
                trips.Add(new { d, dock, pending, qty, cost = ship.Cash - world.Snapshot().Companies[Firm].Cash });
                pending = null;
                report.Observe(world.Depart(Hull, home));
            }
            var step = world.AdvanceDay();
            report.Observe(step);
            if (Checkpoints.Contains(d + 1)) report.Record(step.After);
        }
        Write(Path.Combine(root, "bakery.json"), new { initial, final = SaveHash(world), home, trips, report.Checks });
    }

    private static void Pottery(ContentCatalog catalog, string root, SettlementModel model)
    {
        var world = RunScenario.Create(catalog, new RunIdentity(null, RunScenario.MerchantCharter, seed: 7, model: model, localIncomeRate: 0));
        var opening = world.Snapshot();
        var report = new Economy35Metrics(catalog, opening, -1);
        var days = new List<object>();
        bool Monitored(string good) => good is "clay" or "logs" or "pottery";
        for (int day = 1; day <= 720; day++)
        {
            var step = world.AdvanceDay();
            report.Observe(step);
            var w = step.After;
            if (Checkpoints.Contains(day)) report.Record(w);
            var shops = step.Production.Where(p => p.RecipeId == "throw_pottery")
                .Select(p =>
                {
                    var site = w.Sites[p.FacilityId];
                    var port = w.Ports[p.PortId];
                    var retail = step.Consumption.Single(c => c.PortId == port.Id && c.GoodId == "pottery");
                    return new { p.PortId, p.FacilityId, site.Requested, site.Hired, site.Wage, site.Limit, site.BaseTicks,
                        p.Changes, clay = port.Inventory["clay"], logs = port.Inventory["logs"], pottery = port.Inventory["pottery"],
                        retail.ConsumedQuantity, retail.Payment, need = w.Towns[p.PortId].Baskets[1].Floor };
                }).ToArray();
            days.Add(new { day, shops,
                trades = step.Trades.Where(t => Monitored(t.Trade.GoodId)).Select(t => new { t.OwnerId, t.PortId, t.ShipId,
                    t.Trade.GoodId, delta = t.Trade.MarketInventoryChange.Delta, t.Trade.ExecutedAmount }).ToArray(),
                flow = step.Production.Where(p => p.RecipeId != "throw_pottery")
                    .SelectMany(p => p.Changes.Where(c => Monitored(c.GoodId) && c.Delta != 0)
                    .Select(c => new { p.PortId, p.RecipeId, c.GoodId, c.Delta })).ToArray(),
                wholeClay = w.Ports.Values.Sum(p => p.Inventory["clay"] / U),
                totalClay = w.Ports.Values.Sum(p => p.Inventory["clay"]),
                cargoClay = w.Ships.Values.Sum(s => s.Cargo["clay"]) });
        }
        Write(Path.Combine(root, "pottery.json"), new { seed = 7, model = model.ToString(),
            initial = opening.Ports.Values.Select(p => new { p.Id, clay = p.Inventory["clay"], logs = p.Inventory["logs"],
                pottery = p.Inventory["pottery"] }), final = SaveHash(world), days, report.Checks });
    }

    // Repeat the paid "industrial_buffer" experiment. A shortage is evidence.
    private static void Timber(ContentCatalog catalog, string root, SettlementModel model)
    {
        var world = RunScenario.Create(catalog, new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, model: model, localIncomeRate: 0));
        var report = new Economy35Metrics(catalog, world.Snapshot(), -1);
        var initial = SaveHash(world);
        var actions = new List<object>();
        var steps = new List<object>();
        var checkpoints = new List<object>();
        RegionalWorldSnapshot State() => world.Snapshot();
        string Dock() => State().Ships[Hull].DockedPortId!;
        void Advance()
        {
            var r = world.AdvanceDay();
            report.Observe(r);
            var s = r.After;
            if (Checkpoints.Contains((int)s.Day))
            {
                report.Record(s);
                checkpoints.Add(new { s.Day, cash = s.Companies[Firm].Cash, value = s.CompanyValue(Firm).Total });
            }
            if (s.Day <= 100)
                steps.Add(new { s.Day, publicWork = r.Production.Where(p => p.RecipeId is "smelt_iron" or "forge_tools")
                    .Select(p => new { p.PortId, p.RecipeId, p.Changes, s.Sites[p.FacilityId].Limit }).ToArray(),
                    lumber = r.PrivateProduction.Where(p => p.OwnerId == Firm).ToArray() });
        }
        void Visit(string port)
        {
            if (Dock() == port) return;
            var day = State().Day;
            var from = Dock();
            report.Observe(world.Depart(Hull, port));
            while (Dock() == null && State().Day < day + 100) Advance();
            if (Dock() != port) throw new InvalidOperationException("Failed to reach site.");
            actions.Add(new { day, from, port, arrival = State().Day, cargo = State().Ships[Hull].CargoUnits });
        }
        int Trade(string good, TradeDirection side, int crates)
        {
            var s = State();
            var port = Dock();
            var amount = Math.Min(crates * U, s.MaximumTradeQuantity(Hull, port, side, good));
            var offer = side == TradeDirection.Sell && crates > 0 ? s.QuoteSale(Firm, port, good, crates * U, true) : null;
            if (amount > 0)
            {
                var step = world.ExecuteTrade(Hull, port, new TradeCommand(side, good, amount), s);
                report.Observe(step);
                if (step.Trades.Single().Trade.ExecutedQuantity != amount)
                    throw new InvalidOperationException("Quoted depth differed at settlement.");
            }
            actions.Add(new { s.Day, port, good, side = side.ToString(), crates, amount, offer,
                cashChange = State().Companies[Firm].Cash - s.Companies[Firm].Cash, local = s.Ports[port].Inventory[good] });
            return amount / U;
        }
        string Town(string recipe) => State().Ports.Values.Where(p => p.Facilities.Any(f =>
            f.Configuration.Instance.RecipeId == recipe)).OrderByDescending(p => p.Inventory["logs"])
            .ThenBy(p => p.Id, StringComparer.Ordinal).First().Id;
        int WaitFor(string good, int crates)
        {
            var start = State().Day;
            while (State().Day < start + 14 && State().Ports[Dock()].Inventory[good] < crates * U) Advance();
            return Trade(good, TradeDirection.Buy, crates);
        }
        var smelter = Town("smelt_iron");
        var shop = Town("forge_tools");
        Visit(Town("mine_iron_ore"));
        var ore = WaitFor("iron_ore", 5);
        var fuel = State().Ports[smelter].Inventory["logs"] < 3 * U ? Trade("logs", TradeDirection.Buy, 3) : 0;
        Visit(smelter);
        Trade("iron_ore", TradeDirection.Sell, ore);
        if (fuel > 0) Trade("logs", TradeDirection.Sell, fuel);
        var metal = WaitFor("iron", 3);
        Visit(shop);
        Trade("iron", TradeDirection.Sell, metal);
        var tools = WaitFor("tools", 1);
        var choices = (from b in State().IndustryBlueprints.Values
                       where b.BuildingId == "lumber_camp"
                       from p in b.EligiblePortIds
                       let stock = State().Ports[p].Inventory["planks"]
                       let depth = State().MaximumTradeQuantity(Hull, p, TradeDirection.Sell, "tools")
                       orderby depth >= U descending, stock descending, p
                       select new { b.Id, p, stock, depth }).ToArray();
        var site = choices.First();
        if (tools > 0)
        {
            var kit = State().PreviewBill(Firm, site.p, site.Id);
            var line = kit.Lines.Single(l => l.Good == "planks");
            var source = State().Ports.Values.Where(p => p.Id != site.p && p.Inventory["planks"] >= U)
                .OrderByDescending(p => p.Inventory["planks"]).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
            if (source != null && line.Missing > 0)
            {
                Visit(source.Id);
                var boards = Trade("planks", TradeDirection.Buy, (line.Missing + line.Owned + line.Bought + U - 1) / U);
                Visit(site.p);
                Trade("planks", TradeDirection.Sell, boards);
            }
            Visit(site.p);
            Trade("tools", TradeDirection.Sell, tools);
        }
        var start = State();
        var bill = start.PreviewBill(Firm, site.p, site.Id);
        var result = world.ConstructFacility(Firm, site.p, site.Id, "freight_camp", start);
        report.Observe(result);
        var built = result.After != start;
        if (built && (!bill.Available || start.Companies[Firm].Cash - State().Companies[Firm].Cash != bill.Payment))
            throw new InvalidOperationException("Paid kit mismatch.");
        while (State().Day < 720) Advance();
        Write(Path.Combine(root, "timber.json"), new { initial, final = SaveHash(world), model = model.ToString(), actions,
            steps, choices, site, checkpoints, start.Day, bill, bill.Payment, built, report.Checks });
    }
}
