using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;

internal static partial class Economy35
{
    // Fork real serialised worlds. Each test stock list and the absence of NPCs
    // are part of the branch identity, never changes to a measured panel row.
    private static int Shocks(ContentCatalog catalog, string root)
    {
        const string owner = WorldIds.PlayerOwnerId, ship = WorldIds.PlayerShipId;
        const int unit = EconomicUnits.QuantityScale;
        var evidence = new List<object>();

        RegionalWorldState Open(params (string good, int count)[] goods)
        {
            var json = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
            foreach (var key in new[] { "tradersPerTownPermille", "minimumCount", "maximumCount" })
                json["npc"]![key] = 0;
            foreach (var g in goods)
                json["startingInventories"]![g.good] = new JObject { ["min"] = g.count, ["max"] = g.count };
            var settings = WorldGenerationConfiguration.Parse(json.ToString());
            return RunScenario.Create(catalog, new RunIdentity(null, RunScenario.MerchantCharter,
                seed: 42, generationConfiguration: settings, model: SettlementModel.A));
        }

        RegionalWorldState Branch(RegionalWorldState w)
        {
            var branch = WorldSaveCodec.Load(catalog, WorldSaveCodec.Save(w));
            if (SaveHash(w) != SaveHash(branch)) throw new InvalidOperationException("Shock fork differs.");
            return branch;
        }

        void Sail(RegionalWorldState w, string target)
        {
            if (w.Snapshot().Ships[ship].DockedPortId == target) return;
            w.Depart(ship, target);
            var arrival = w.Snapshot().Day + 100;
            while (w.Snapshot().Ships[ship].DockedPortId == null && w.Snapshot().Day < arrival) w.AdvanceDay();
            if (w.Snapshot().Ships[ship].DockedPortId != target) throw new InvalidOperationException("Shock route unreachable.");
        }

        long Trade(RegionalWorldState w, TradeDirection direction, string good, int count)
        {
            var s = w.Snapshot();
            var step = w.ExecuteTrade(ship, s.Ships[ship].DockedPortId!,
                new TradeCommand(direction, good, checked(count * unit)));
            EconomicCirculationExperiments.Audit(step);
            return step.After.Companies[owner].Cash - s.Companies[owner].Cash;
        }

        object Totals(RegionalWorldState w)
        {
            var s = w.Snapshot();
            var firm = s.Accounting.Companies[owner];
            return new { s.Day, Cash = s.Companies[owner].Cash, Value = s.CompanyValue(owner).Total,
                firm.WagesPaid, firm.SalesRevenue, firm.CostOfGoodsSold, firm.FeesPaid, firm.MintMaterialCost,
                firm.HeldInventoryCost, firm.OperatingSurplusAfterExpenses, s.Ships[ship].CargoUnits,
                s.Economy!.MintedCurrency, s.Economy.SilverReserve, s.Economy.TreasuryCash, Hash = SaveHash(w) };
        }

        var silver = Open(("silver", 1));
        var consumer = silver.Snapshot().Ports.Values.First(p =>
            p.Facilities.Any(f => f.Configuration.Instance.RecipeId == "set_jewelry"));
        var supplier = silver.Snapshot().Ports.Keys.First(p => p != consumer.Id &&
            silver.Snapshot().Ports[p].Facilities.All(f => f.Configuration.Instance.RecipeId != "set_jewelry"));
        Sail(silver, supplier);
        var cost = -Trade(silver, TradeDirection.Buy, "silver", 1);
        if (cost <= 0) throw new InvalidOperationException("Silver was not purchased.");
        // Start after the Jeweller has had time to use opening stock.
        while (silver.Snapshot().Day < 24) silver.AdvanceDay();
        foreach (var destination in new[] { "hold", "mint", "jeweller" })
        {
            var w = Branch(silver);
            long receipt = 0, date = 0;
            if (destination == "mint")
            {
                w.CommissionMint(owner);
                Sail(w, w.Snapshot().Economy!.Configuration.MintPortId);
                while (w.Snapshot().Day < 28) w.AdvanceDay();
                var exchange = w.MintSilver(ship);
                receipt = exchange.After.Companies[owner].Cash - exchange.Before.Companies[owner].Cash;
                date = exchange.After.Day;
            }
            if (destination == "jeweller")
            {
                Sail(w, consumer.Id);
                receipt = Trade(w, TradeDirection.Sell, "silver", 1);
                date = w.Snapshot().Day;
            }
            var before = w.Snapshot().Ports[consumer.Id].Inventory["silver"];
            long consumed = 0, output = 0;
            while (w.Snapshot().Day < 60)
            {
                var step = w.AdvanceDay();
                foreach (var change in step.Production.Where(p => p.PortId == consumer.Id && p.RecipeId == "set_jewelry")
                    .SelectMany(p => p.Changes))
                {
                    if (change.GoodId == "silver") consumed -= change.Delta;
                    if (change.GoodId == "jewelry") output += change.Delta;
                }
            }
            evidence.Add(new { scenario = "silver", destination, supplier, jeweller = consumer.Id, cost, date,
                receipt, before, consumed, output, initial = SaveHash(silver), final = Totals(w) });
        }

        var freight = Open(("flour", 10), ("logs", 12), ("furniture", 7));
        var origin = freight.Snapshot().Ships[ship].DockedPortId!;
        var ports = freight.Snapshot().Ports.Keys.Where(p => p != origin)
            .OrderBy(p => freight.Snapshot().GetPath(origin, p, freight.Snapshot().Ships[ship].Configuration.Speed).DurationDays)
            .ThenBy(p => p, StringComparer.Ordinal).ToArray();
        foreach (var target in new[] { ports.First(), ports.Last() })
        foreach (var mixed in new[] { false, true })
        {
            var w = Branch(freight);
            var bill = -Trade(w, TradeDirection.Buy, "logs", 6);
            if (mixed) bill -= Trade(w, TradeDirection.Buy, "flour", 4);
            var loaded = w.Snapshot().Ships[ship].CargoUnits;
            Sail(w, target);
            var arrival = w.Snapshot().Day;
            var net = Trade(w, TradeDirection.Sell, "logs", 6);
            if (mixed) net += Trade(w, TradeDirection.Sell, "flour", 4);
            Sail(w, origin);
            evidence.Add(new { scenario = "route", origin, target, mixed, loaded, bill, arrival, net,
                initial = SaveHash(freight), final = Totals(w) });
        }
        var furniture = Branch(freight);
        Trade(furniture, TradeDirection.Buy, "furniture", 6);
        Sail(furniture, ports.First());
        foreach (var preceding in new[] { 0, 5 })
        {
            var w = Branch(furniture);
            if (preceding > 0) Trade(w, TradeDirection.Sell, "furniture", preceding);
            var inv = w.Snapshot().Ports[ports.First()].Inventory["furniture"];
            var marginal = Trade(w, TradeDirection.Sell, "furniture", 1);
            evidence.Add(new { scenario = "saturation", preceding, inv, marginal,
                initial = SaveHash(furniture), final = Totals(w) });
        }

        var late = Open(("tools", 80), ("planks", 80), ("bricks", 80));
        while (late.Snapshot().Day < 500) late.AdvanceDay();
        var built = LateInvestment(catalog, late, 720);
        var initial = SaveHash(late);
        while (late.Snapshot().Day < 720) late.AdvanceDay();
        evidence.Add(new { scenario = "late", initial, built, hold = Totals(late) });

        Directory.CreateDirectory(root);
        Write(Path.Combine(root, "shocks.json"), evidence);
        Console.WriteLine("Completed " + evidence.Count + " matched physical shock records.");
        return 0;
    }
}
