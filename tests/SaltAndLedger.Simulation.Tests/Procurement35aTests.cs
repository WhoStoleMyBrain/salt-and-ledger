using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using SaltAndLedger.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace SaltAndLedger.Simulation.Tests;

// Isolated two-port probes reuse the daily catalogue, public price curves, capacities,
// circulation, wages and company review settings. No commands from a scripted merchant.
public sealed class Procurement35aTests(ITestOutputHelper log)
{
    private static readonly ContentCatalog Full = ContentLoader.Load(ContentLoaderTests.CanonicalJson()).ForExpandingEconomy();
    private const int U = EconomicUnits.QuantityScale;
    private const string Source = "source", Customer = "customer", Owner = "merchant", Ship = "trader";
    private static RegionalWorldState Probe(bool industrial, bool equalPrices = false, bool tailor = false,
        bool foundry = false)
    {
        var identity = new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, model: SettlementModel.A);
        var reference = RunScenario.Create(Full, identity).Snapshot();
        var original = reference.Ports.Values.First();
        var quotes = original.Quotes.Values.Select(q => equalPrices ? new MarketQuote(q.GoodId,
            Full.GetGood(q.GoodId).Price, Full.GetGood(q.GoodId).Price) : q).ToArray();
        RegionalPortConfiguration Town(string id, Dictionary<string, int> stock, params string[] producers)
        {
            // A large textile market can absorb production within one Everyday floor.
            var residents = tailor && id == Customer ? 1200 : 60;
            if (tailor && id == Customer) stock["cloth"] = 20 * U;
            var sites = producers.Select((r, i) => new ScheduledFacilityConfiguration(
                new BuildingInstance(id + "_" + i + "_" + r, Full.GetRecipe(r).BuildingId, r), 1, outputStockLimit: 20 * U,
                wagePerBatch: Full.GetBuilding(Full.GetRecipe(r).BuildingId).Workers * U / 2)).ToArray();
            return new RegionalPortConfiguration(new PortConfiguration(id, quotes, 1600 * U,
                sites.Select(s => s.Instance), stock), id, 0, 0, sites,
                original.Configuration.Consumption.Where(r => r.Kind != ConsumptionKind.Municipal),
                settlement: new SettlementConfiguration(residents, 30 * residents * U, minimumPopulation: residents,
                    maximumPopulation: residents, quantityScale: U));
        }

        var source = industrial ? Town(Source, new() { ["iron_ore"] = 12 * U, ["planks"] = 4 * U, ["logs"] = 8 * U },
            "forge_tools") : Town(Source, new() { ["grain"] = 10 * U }, "harvest_grain", "harvest_grain");
        var customer = industrial ? Town(Customer, new() { ["planks"] = 4 * U, ["logs"] = 8 * U },
            "smelt_iron") : Town(Customer, new());
        if (foundry)
        {
            source = Town(Source, new() { ["iron"] = U }, "forge_tools");
            customer = Town(Customer, new() { ["iron"] = 3 * U, ["planks"] = 8 * U, ["bricks"] = 8 * U });
        }
        var farm = reference.IndustryBlueprints.Values.Single(b => b.BuildingId ==
            (foundry ? "ironworks" : tailor ? "tailor" : "farm"));
        var plans = industrial || tailor ? new[] { new IndustryBlueprint(farm.Id, farm.BuildingId, farm.RecipeId, farm.ConstructionCost,
            1, farm.WarehouseCapacity, new[] { Customer }, farm.OutputStockLimit, farm.WagePerBatch) } : Array.Empty<IndustryBlueprint>();
        var starters = tailor ? new[] { new PrivateFacilityConfiguration("workshop", Owner, Customer, farm.Id,
            new Dictionary<string, int> { ["cloth"] = 4 * U }) } : null;
        return new RegionalWorldState(Full, new[] { source, customer }, new[] { new SeaRoute(Source, Customer, 110) },
            new[]
            {
                new RegionalShipConfiguration(new ShipConfiguration(WorldIds.PlayerShipId, 12 * U, Source),
                    WorldIds.PlayerOwnerId, "Player", 0, 100, isPlayer: true),
                new RegionalShipConfiguration(new ShipConfiguration(Ship, 6 * U, Source), Owner, "Trader", 0, 100)
            }, companies: new[]
            {
                new CompanyConfiguration(WorldIds.PlayerOwnerId, 1800 * U),
                new CompanyConfiguration(Owner, 1200 * U, new NpcCompanyState("Supplier", NpcCompanyProfile.Industrial,
                    Source, Customer, "grain", null, nextReviewDay: 8, nextStrategyDay: 8))
            }, industryBlueprints: plans, initialFacilities: starters, runIdentity: identity,
            economy: ExpandingEconomyConfiguration.CreateDefault(Customer, Source), circulation: new CirculationConfiguration());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void AutonomousCommercialPathUsesRealMarkets(bool industry, bool tie)
    {
        var world = Probe(industry, tie);
        var start = world.Snapshot();
        var events = new List<object>();
        var deliveries = new List<string>();
        var reviews = new List<object>();
        var company = start.Companies[Owner];
        var supplyDecisions = 0;
        if (industry)
        {
            var trial = ProcurementSearch.Find(start, Ship, Customer, start.IndustryBlueprints.Single().Key, 80 * U, true);
            log.WriteLine("Quote35a=" + JsonConvert.SerializeObject(trial));
            // Timing stays outside the simulation and outside the deterministic evidence.
            var watch = new System.Diagnostics.Stopwatch();
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            watch.Start();
            const int count = 24;
            for (int i = 0; i < count; i++)
                ProcurementSearch.Find(start, Ship, Customer, start.IndustryBlueprints.Single().Key, 80 * U, true);
            watch.Stop();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            log.WriteLine($"PlannerProfile count={count} totalUs={watch.Elapsed.Ticks / 10} bytes={allocated}");
            Assert.Same(start, world.Snapshot());
        }
        for (var day = 0; day < 90; day++)
        {
            var step = world.AdvanceDay();
            Assert.Equal(start.TotalCash, step.After.TotalCash);
            var ai = step.After.Companies[Owner].Npc!;
            if (day > 0 && ai.LastReviewDay == day)
                reviews.Add(new { day, ai.LastInvestment, failed = ai.Decisions.FirstOrDefault(e => e.Reason != "Committed")?.Reason });
            if (ai.LastReviewDay == day && ai.LastInvestment.EndsWith(" for private_farm", StringComparison.Ordinal))
                supplyDecisions++;
            foreach (var e in step.EconomicEvents.Where(e => e.CompanyId == Owner &&
                (e.Kind == EconomicEventKind.Sale || e.Kind == EconomicEventKind.Purchase || e.Kind == EconomicEventKind.Construction)))
            {
                events.Add(new { day, kind = e.Kind.ToString(), e.PortId, e.GoodId, e.Quantity, e.CashTotal });
                if (e.Kind == EconomicEventKind.Sale && e.SourceStoreId == "ship:" + Ship) deliveries.Add(e.GoodId!);
            }
        }
        var end = world.Snapshot();
        var ledger = end.Accounting.Companies[Owner];
        log.WriteLine("Planner35a=" + JsonConvert.SerializeObject(new { industry, tie, reviews, events,
            initial = company.Cash, end.Companies[Owner].Cash, ledger.FeesPaid, ledger.CostOfGoodsSold, ledger.WagesPaid,
            ledger.SalesRevenue, ledger.ConstructionExpenditure, ledger.OperatingSurplusAfterExpenses }));
        if (tie) Assert.Empty(deliveries);
        else if (industry)
        {
            Assert.True(supplyDecisions >= 1);
            Assert.Contains("iron_ore", deliveries);
            Assert.Contains("iron", deliveries);
            Assert.Contains("tools", deliveries);
            Assert.Single(end.PrivateFacilities);
            Assert.True(ledger.ConstructionExpenditure > 0);
            Assert.True(ledger.ProducedQuantities["grain"] > 0);
            Assert.True(ledger.SoldQuantities["grain"] > 0);
        }
        else Assert.True(deliveries.Count(g => g == "grain") >= 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FoundryCannotUseTheSameIronForToolInputsAndConstruction(bool fullBill)
    {
        var world = Probe(true, foundry: true);
        var opening = world.Snapshot();
        var project = opening.IndustryBlueprints.Single().Key;
        var bill = opening.PreviewBill(Owner, Customer, project);
        Assert.Equal(2 * U, bill.Lines.Single(l => l.Good == "iron").Bought);
        Assert.Equal(3 * U, bill.Lines.Single(l => l.Good == "tools").Missing);
        var plan = ProcurementSearch.Find(opening, Ship, Customer, project, 0, fullBill);
        Assert.Contains("iron", plan.Blocker);
        Assert.Equal(3 * U, plan.Legs.Single(l => l.GoodId == "iron").Quantity);
        Assert.Same(opening, world.Snapshot());
    }

    [Fact]
    public void CompetitorCanRemoveUnclaimedInputAfterReview()
    {
        var world = Probe(true);
        var opening = world.Snapshot();
        var project = opening.IndustryBlueprints.Single().Key;
        ProcurementPlan Plan() => ProcurementSearch.Find(world.Snapshot(), Ship, Customer, project, 80 * U, true);
        var trial = Plan();
        Assert.Null(trial.Blocker);
        Assert.Equal(new[] { "iron_ore", "iron", "tools" }, trial.Legs.Select(l => l.GoodId));
        Assert.All(trial.Legs, leg => Assert.Equal(0, leg.Quantity % U));
        Assert.True(trial.Legs[1].WaitDays > 0 && trial.Legs[2].WaitDays > 0);
        Assert.Same(opening, world.Snapshot());
        var supply = opening.Ports[Source].Inventory["iron_ore"];
        OpportunityTestWorld.Buy(world, Source, "iron_ore", supply);
        Assert.Equal(0, world.Snapshot().Ports[Source].Inventory["iron_ore"]);
        Assert.Contains("iron_ore", Plan().Blocker);
        Assert.Equal(opening.Companies[Owner].Cash, world.Snapshot().Companies[Owner].Cash);
        for (var day = 0; day < 30; day++) world.AdvanceDay();
        var close = world.Snapshot();
        Assert.Equal(supply, close.Ships[WorldIds.PlayerShipId].Cargo["iron_ore"]);
        Assert.Empty(close.PrivateFacilities);
        Assert.Equal(0, close.Accounting.Companies[Owner].SoldQuantities.GetValueOrDefault("iron_ore"));
    }

    [Fact]
    public void PaidProcurementInTransitSurvivesNamedWorldReload()
    {
        var world = RunScenario.Create(Full, new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, model: SettlementModel.A));
        const string hull = WorldIds.PlayerShipId;
        string Town(string recipe) => world.Snapshot().Ports.Values.Where(p => p.Facilities.Any(f =>
            f.Configuration.Instance.RecipeId == recipe)).OrderByDescending(p => p.Inventory["logs"])
            .ThenBy(p => p.Id, StringComparer.Ordinal).First().Id;
        var source = Town("mine_iron_ore");
        var smelter = Town("smelt_iron");
        OpportunityTestWorld.Sail(world, source);
        while (world.Snapshot().Day < 31 && world.Snapshot().Ports[source].Inventory["iron_ore"] < 3 * U)
            world.AdvanceDay();
        OpportunityTestWorld.Buy(world, source, "iron_ore", 3 * U);
        world.Depart(hull, smelter);
        var opening = world.Snapshot();
        Assert.Null(opening.Ships[hull].DockedPortId);
        var project = opening.IndustryBlueprints.Values.Single(b => b.BuildingId == "lumber_camp");
        var port = project.EligiblePortIds.OrderByDescending(p => opening.Ports[p].Inventory["planks"])
            .ThenBy(p => p, StringComparer.Ordinal).First();
        var save = WorldSaveCodec.Save(world);
        var restored = WorldSaveCodec.Load(Full, save);
        Assert.Equal(save, WorldSaveCodec.Save(restored));
        foreach (var run in new[] { world, restored })
        {
            while (run.Snapshot().Ships[hull].DockedPortId == null) run.AdvanceDay();
            Assert.Equal(3 * U, run.Snapshot().Ships[hull].Cargo["iron_ore"]);
            var sold = run.ExecuteTrade(hull, smelter, new TradeCommand(TradeDirection.Sell, "iron_ore", 3 * U));
            Assert.Equal(TradeOutcome.Traded, sold.Trades.Single().Trade.Outcome);
            run.AdvanceDay();
        }
        ProcurementPlan Plan(RegionalWorldState run) => ProcurementSearch.Find(run.Snapshot(), hull, port, project.Id, 0, true);
        Assert.Equal(JsonConvert.SerializeObject(Plan(world)), JsonConvert.SerializeObject(Plan(restored)));
        Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(restored));
    }

    [Fact]
    public void AutonomousPrivateTailorCanSelectStockedMode()
    {
        var world = Probe(false, tailor: true);
        var opening = world.Snapshot();
        Assert.Equal("dye_fine_garments", opening.PrivateFacilities["workshop"].Blueprint.RecipeId);
        for (var day = 0; day < 8; day++) world.AdvanceDay();
        Assert.Equal("dye_fine_garments", world.Snapshot().Sites["workshop"].Mode);
        var review = world.AdvanceDay().After;
        log.WriteLine("Mode35a=" + JsonConvert.SerializeObject(new { review.Sites["workshop"].Mode,
            review.Sites["workshop"].Wage, made = review.Accounting.Companies[Owner].ProducedQuantities.GetValueOrDefault("clothing"),
            employed = review.Towns[Customer].Workers, demand = review.Towns[Customer].Baskets.Single(b => b.Category == "Everyday").Floor }));
        Assert.Equal("sew_clothing", review.Sites["workshop"].Mode);
        Assert.Equal("clothing", review.Companies[Owner].Npc!.Businesses.Single(b => b.AssetId == "workshop").GoodId);
        Assert.True(review.Accounting.Companies[Owner].ProducedQuantities["clothing"] > 0);
        Assert.Equal(0, review.Accounting.Companies[Owner].ProducedQuantities.GetValueOrDefault("fine_garments"));
    }
}
