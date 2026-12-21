using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;
using static SaltAndLedger.Simulation.Tests.OpportunityTestWorld;

namespace SaltAndLedger.Simulation.Tests;

public sealed class Economy35PrecisionTests
{
    private static readonly ContentCatalog Full = Content().ForExpandingEconomy();
    private const int Unit = EconomicUnits.QuantityScale;

    private static RecipeDefinition? Work(SiteDay site, string recipe, int ticks,
        Func<string, int>? available = null, int free = int.MaxValue, int ceiling = int.MaxValue)
    {
        long Price(string good, int n) => (long)Full.GetGood(good).Price * n;
        return DailyProduction.Plan(Full.GetRecipe(recipe), site, ticks, available ?? (_ => Unit * 4),
            free, ceiling, Price, Price);
    }

    [Theory]
    [InlineData("catch_fish", 182)]
    [InlineData("mill_flour", 100)]
    [InlineData("weave_hemp", 125)]
    public void FirstRepresentableSubunitAndNoWorkOnBlockedSteps(string recipe, int boundary)
    {
        var site = new SiteDay { Mode = recipe, Policy = BoostPolicy.Off };
        Assert.Null(Work(site, recipe, 0));
        Assert.Empty(site.Work);
        var first = Work(site, recipe, boundary - 1)!;
        Assert.Empty(first.Outputs);
        Assert.Equal(boundary - 1, site.Work[recipe].Ticks);
        Assert.Null(Work(site, recipe, 1, ceiling: 1));
        Assert.Equal(boundary - 1, site.Work[recipe].Ticks);
        var second = Work(site, recipe, 1)!;
        Assert.Equal(1, second.Outputs.Single().Quantity);
        Assert.Equal(boundary, site.Work[recipe].Ticks);
        Assert.Equal(first.Inputs.Sum(i => i.Quantity) + second.Inputs.Sum(i => i.Quantity),
            Work(new SiteDay { Policy = BoostPolicy.Off }, recipe, boundary)!.Inputs.Sum(i => i.Quantity));
    }

    [Theory]
    [InlineData("catch_fish", BoostPolicy.Off)]
    [InlineData("catch_fish", BoostPolicy.On)]
    [InlineData("mill_flour", BoostPolicy.On)]
    [InlineData("weave_hemp", BoostPolicy.Off)]
    [InlineData("raise_cattle", BoostPolicy.On)]
    public void TenThousandTinyStepsAndSingleStepHaveIdenticalMaterialAndOutputTotals(string recipe, BoostPolicy policy)
    {
        static void Accumulate(Dictionary<string, int> totals, RecipeDefinition plan)
        {
            foreach (var q in plan.Inputs.Concat(plan.Outputs))
                totals[q.GoodId] = totals.GetValueOrDefault(q.GoodId) + q.Quantity;
        }
        var site = new SiteDay { Mode = recipe, Policy = policy };
        var split = new Dictionary<string, int>();
        var single = new Dictionary<string, int>();
        for (int n = 0; n < 10000; n++)
            Accumulate(split, Work(site, recipe, 1)!);
        Accumulate(single, Work(new SiteDay { Policy = policy }, recipe, 10000)!);
        Assert.Equal(single.OrderBy(x => x.Key), split.OrderBy(x => x.Key));
        Assert.Equal(10000L, site.Work[recipe].Ticks);
    }

    [Fact]
    public void MissingCapacityOrInputCannotAccumulateFractions()
    {
        var site = new SiteDay { Policy = BoostPolicy.On };
        Assert.Null(Work(site, "raise_cattle", 1, good => good == "hides" ? Unit : 0, ceiling: Unit));
        Assert.Null(Work(site, "catch_fish", 1, free: 0));
        Assert.Null(Work(site, "mill_flour", 1, good => good == "grain" ? 0 : Unit));
        Assert.Empty(site.Work);
        var prefix = Work(site, "mill_flour", 1)!;
        Assert.Equal(1, prefix.Inputs.Single().Quantity);
        Assert.Empty(prefix.Outputs);
        var end = Work(site, "mill_flour", RecipeWork.Day, _ => 0)!;
        Assert.Empty(end.Inputs);
        Assert.Equal(1, end.Outputs.Single().Quantity);
        Assert.Null(Work(site, "mill_flour", 1, _ => 0));
        Assert.Equal(100, site.Work["mill_flour"].Ticks);
    }

    [Fact]
    public void PaidHempIsChargedOnceAndRetainsCostAcrossSaveAndModeChanges()
    {
        const string site = "precision_site";
        var world = RunScenario.Create(Full, new RunIdentity(null, RunScenario.MerchantCharter,
            seed: 42, generationConfiguration: DailyFixture.Stocked("hemp", "wool"), model: SettlementModel.A));
        var plan = world.Snapshot().IndustryBlueprints.Values.Single(b => b.BuildingId == "weavery");
        Assert.Equal(ConstructionOutcome.Built, world.ConstructFacility(Owner, plan.EligiblePortIds[0], plan.Id, site)
            .Construction.Single().Outcome);
        void Select(string mode) => world.ConfigureMode(Owner, site, mode, BoostPolicy.Off, 0, world.Snapshot());
        long BuyRaw(string good) => world.ExecuteWarehouseTrade(Owner, site,
            new TradeCommand(TradeDirection.Buy, good, 1)).WarehouseTrades.Single().Trade.ExecutedAmount;
        Select("weave_hemp");
        world.ConfigureProduction(Owner, site, true, 20, ProductionPriority.Normal);
        var first = BuyRaw("hemp");
        Assert.True(first > 0);
        var before = world.Snapshot();
        var preview = EconomicSignals.PrivateProduction(before, Full, site);
        Assert.Equal(before.Day + 1, preview.NextRateAdmittedDay);
        Assert.Equal(ScheduledProductionOutcome.FractionalWork, preview.NextDayOutcome);
        Assert.Same(before, world.Snapshot());
        var step = world.AdvanceDay();
        Assert.Equal(ScheduledProductionOutcome.FractionalWork, step.PrivateProduction.Single(p => p.FacilityId == site).Outcome);
        var current = step.After;
        var stream = current.Sites[site].Work["weave_hemp"];
        Assert.Equal(80, stream.Ticks);
        Assert.Equal(first, stream.PendingBasis);
        Assert.Equal(first, current.Accounting.Companies[Owner].PendingProductionCost);
        Assert.Equal(0, current.GetFacilityStorage(site).Inventory["hemp"]);
        Assert.Equal(0, current.PrivateFacilities[site].BatchesProduced);
        Assert.Equal(before.Accounting.Companies[Owner].HeldInventoryCost, current.Accounting.Companies[Owner].HeldInventoryCost);
        var tampered = JObject.Parse(WorldSaveCodec.Save(world));
        tampered["Sites"]![site]!["Work"]!["weave_hemp"]!["PendingBasis"] = 0;
        tampered["StateFingerprint"] = "";
        tampered["StateFingerprint"] = WorldSaveCodec.Fingerprint(tampered);
        Assert.Throws<WorldSaveException>(() => WorldSaveCodec.Load(Full, tampered.ToString()));
        Select("weave_wool");
        world = Reload(world);
        world.AdvanceDay();
        Assert.Equal(80, world.Snapshot().Sites[site].Work["weave_hemp"].Ticks);
        Select("weave_hemp");
        var second = BuyRaw("hemp");
        Assert.Equal(ScheduledProductionOutcome.Produced, world.Snapshot().PreviewFacilityProduction(site, Full));
        var copy = Reload(world);
        world.AdvanceDay();
        copy.AdvanceDay();
        Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(copy));
        var after = world.Snapshot();
        Assert.Equal(0, after.Accounting.Companies[Owner].PendingProductionCost);
        Assert.Equal(1, after.GetFacilityStorage(site).Inventory["cloth"]);
        Assert.Equal(first + second, after.Accounting.Stores[after.GetFacilityStorage(site).Id].GetCostBasis("cloth"));
        Assert.Equal(first, stream.PendingBasis);
        Audit(after, before.TotalCash);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ForecastAndFirstSettlementAgreeForEnablingAndBlockedOreDelivery(bool fuel)
    {
        const string mode = "smelt_iron";
        var config = Configuration(json =>
            json["startingInventories"]!["logs"] = new JObject { ["min"] = fuel ? 10 : 0, ["max"] = fuel ? 10 : 0 });
        var start = Create(configuration: config).Snapshot();
        var target = start.Ports.Values.First(p => p.Facilities.Any(f => f.Configuration.Instance.RecipeId == mode));
        var cargo = new Dictionary<string, int> { ["iron_ore"] = 2 * Unit };
        var ship = new RegionalShipConfiguration(new ShipConfiguration(Ship, 10 * Unit, target.Id, cargo),
            Owner, Ship, 0, 100, isPlayer: true);
        var w = new RegionalWorldState(Full, start.Ports.Values.Select(p => p.Configuration), start.Routes,
            new[] { ship }, companies: new[] { new CompanyConfiguration(Owner, 1800 * Unit) },
            industryBlueprints: start.IndustryBlueprints.Values, runIdentity: start.RunIdentity,
            circulation: start.Circulation!.Configuration, economy: start.Economy!.Configuration);
        var before = w.Snapshot();
        var estimate = RegionalEconomicAnalysis.Build(before, Full);
        Assert.Equal(0, estimate.EstimatePublicOutput(target.Id, mode, "iron", new Dictionary<string, int>(), 1));
        var predicted = estimate.EstimatePublicOutput(target.Id, mode, "iron", cargo, 1);
        Assert.Same(before, w.Snapshot());
        Assert.Equal(TradeOutcome.Traded, w.ExecuteTrade(Ship, target.Id,
            new TradeCommand(TradeDirection.Sell, "iron_ore", 2 * Unit)).Trades.Single().Trade.Outcome);
        var smelter = target.Facilities.First(f => f.Configuration.Instance.RecipeId == mode);
        var preview = EconomicSignals.PublicProduction(w.Snapshot(), Full, target.Id, smelter.Configuration.Instance.Id);
        Assert.Equal(fuel, preview.NextDayOutcome == ScheduledProductionOutcome.Produced);
        var settled = w.AdvanceDay().Production.Where(p => p.PortId == target.Id && p.RecipeId == mode)
            .SelectMany(p => p.Changes).Where(c => c.GoodId == "iron").Sum(c => c.Delta);
        Assert.Equal(fuel, settled > 0);
        Assert.Equal(settled, predicted);
    }
}
