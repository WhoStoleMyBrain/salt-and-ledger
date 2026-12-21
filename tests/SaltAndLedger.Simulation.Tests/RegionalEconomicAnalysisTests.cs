using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;

namespace SaltAndLedger.Simulation.Tests;

public sealed class RegionalEconomicAnalysisTests
{
    private const int Unit = EconomicUnits.QuantityScale;
    private static ContentCatalog Content() => OpportunityTestWorld.Content().ForBatchFixtures();

    [Fact]
    public void AShortedPrivateFactoryStillRepresentsFundedDemandUntilItIsSuspended()
    {
        var world = Fixture(flour: 0, privateSite: true);
        var flour = Economy(world)["town", "flour"];
        Assert.Equal(Unit / 2m, flour.IndustrialDemandPerDay);
        Assert.Equal(Unit / 2m, flour.EffectiveIndustrialDemandPerDay);
        Assert.Equal(Unit / 2m, flour.UnservedDemandPerDay);
        Assert.Equal(0, flour.ActualDemandPerDay);
        Assert.Equal(0, Economy(world)["town", "bread"].SustainableSupplyPerDay);

        world.AdvanceDay();
        world.AdvanceDay();
        Assert.Equal(ScheduledProductionOutcome.InputShortage, world.Snapshot().PrivateFacilities["bakery"].LastOutcome);
        Assert.Equal(1, Economy(world)["town", "flour"].Medium.InputFailures);
        world.SetFacilityEnabled("owner", "bakery", false);
        Assert.Equal(0, Economy(world)["town", "flour"].EffectiveIndustrialDemandPerDay);
        Assert.Equal(Unit, Economy(world)["town", "bread"].InstalledProductionPerDay);
    }

    [Fact]
    public void PotentialDemandAndInstalledSupplyDoNotPromisePurchasingPowerOrPayroll()
    {
        var world = Fixture(flour: Unit * 30, privateSite: true, companyCash: 0, marketCash: 0,
            householdCash: 0, publicSite: true);
        var before = world.Snapshot();
        var analysis = Economy(world);
        var flour = analysis["town", "flour"];
        Assert.Equal(Unit, flour.IndustrialDemandPerDay);
        Assert.Equal(0, flour.EffectiveDemandPerDay);
        Assert.Equal(0, flour.ActualDemandPerDay);
        var bread = analysis["town", "bread"];
        Assert.Equal(2 * Unit, bread.InstalledProductionPerDay);
        Assert.Equal(0, bread.SustainableSupplyPerDay);
        Assert.True(bread.HouseholdDemandPerDay > 0);
        Assert.Equal(0, bread.EffectiveDemandPerDay);
        Assert.Same(before, world.Snapshot());
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(0, false)]
    public void PendingCapacityRequiresInputsAndNeverCountsAsActualProduction(int flour, bool supplied)
    {
        var world = Fixture(flour: flour * Unit, difficulty: RunDifficulty.SlowFoundations);
        world.ConstructFacility("owner", "town", "bakery_blueprint", "new_site");
        var row = Economy(world)["town", "bread"];
        Assert.Equal(supplied, row.PendingSupplyPerDay > 0);
        Assert.Equal(0, row.SustainableSupplyPerDay);
        Assert.Equal(0, row.ActualProductionPerDay);
        Assert.Equal(0, Economy(world)["town", "flour"].ActualDemandPerDay);
    }

    [Fact]
    public void MarketPurchasesAndLongDistanceDeliveriesAreNotConsumption()
    {
        var world = Fixture();
        world.ExecuteTrade("ship", "town", new TradeCommand(TradeDirection.Buy, "grain", Unit));
        world.ExecuteTrade("ship", "town", new TradeCommand(TradeDirection.Sell, "grain", Unit));
        world.ExecuteTrade("ship", "town", new TradeCommand(TradeDirection.Buy, "grain", Unit));
        world.Depart("ship", "other");
        world.AdvanceDay();
        world.ExecuteTrade("ship", "other", new TradeCommand(TradeDirection.Sell, "grain", Unit));
        world.AdvanceDay();
        var analysis = Economy(world);
        var town = analysis["town", "grain"].Short;
        var other = analysis["other", "grain"].Short;
        Assert.Equal(Unit, town.PurchasesPerDay);
        Assert.Equal(Unit / 2m, town.SalesPerDay);
        Assert.Equal(0, town.DeliveredPerDay);
        Assert.Equal(Unit / 2m, other.DeliveredPerDay);
        Assert.Equal(Unit / 2m, other.LandedCargoPerDay);
        Assert.Equal(0, town.ConsumptionPerDay + other.ConsumptionPerDay);
        Assert.Equal(0, town.ProductionPerDay + other.ProductionPerDay);
    }

    [Fact]
    public void WarehouseProcurementIsSeparateFromGrossRecipeUseAndOutput()
    {
        var world = Fixture(privateSite: true);
        var before = world.Snapshot();
        world.ConfigureWarehouse("owner", "town", new WarehousePolicy(0, new[]
        {
            new WarehouseCommodityRule("flour", true, Unit, 0, false, 0, 0),
            new WarehouseCommodityRule("logs", true, Unit, 0, false, 0, 0),
            new WarehouseCommodityRule("bread", false, 0, 0, true, 0, 0)
        }), before);
        world.AdvanceDay();
        world.AdvanceDay();
        var analysis = Economy(world);
        var flour = analysis["town", "flour"];
        Assert.Equal(Unit / 2m, flour.Medium.PurchasesPerDay);
        Assert.Equal(Unit / 2m, flour.Medium.IndustrialConsumptionPerDay);
        Assert.Equal(Unit / 2m, flour.ActualDemandPerDay);
        var bread = analysis["town", "bread"];
        Assert.Equal(Unit, bread.ActualProductionPerDay);
        Assert.Equal(Unit, bread.Medium.SalesPerDay);
        Assert.Equal(0, bread.ActualDemandPerDay);
    }

    [Fact]
    public void ResearchWindowsAreBoundedAndInstantCommerceSurvivesExactSaveContinuation()
    {
        var config = OpportunityTestWorld.Configuration(json =>
        {
            json["npc"]!["shortObservationDays"] = 5;
            json["npc"]!["mediumObservationDays"] = 9;
            json["npc"]!["longObservationDays"] = 13;
        });
        var world = OpportunityTestWorld.Create(configuration: config);
        var port = world.Snapshot().Ships[OpportunityTestWorld.Ship].DockedPortId!;
        var good = world.Snapshot().Ports[port].Quotes.Keys.First(g => world.Snapshot().Ports[port].Inventory[g] >= Unit);
        world.ExecuteTrade(OpportunityTestWorld.Ship, port, new TradeCommand(TradeDirection.Buy, good, Unit));
        var restored = OpportunityTestWorld.Reload(world);
        Assert.Equal(0, Economy(restored)[port, good].Short.Days);
        world.AdvanceDay();
        restored.AdvanceDay();
        Assert.Equal(Unit, Economy(restored)[port, good].Short.PurchasesPerDay);
        Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(restored));
        for (var day = 1; day < 31; day++) restored.AdvanceDay();
        var row = Economy(restored)[port, good];
        Assert.Equal(5, row.Short.Days);
        Assert.Equal(9, row.Medium.Days);
        Assert.Equal(13, row.Long.Days);
        Assert.Equal(0, row.Long.PurchasesPerDay);
        Assert.InRange(restored.Snapshot().EconomicHistory!.BucketCount, 4, 5);
        var invalid = JObject.Parse(WorldSaveCodec.Save(restored));
        invalid["EconomicHistory"]!["Buckets"]!.First!["Rows"]![0] = "";
        invalid["StateFingerprint"] = "";
        invalid["StateFingerprint"] = WorldSaveCodec.Fingerprint(invalid);
        Assert.Throws<WorldSaveException>(() => WorldSaveCodec.Load(OpportunityTestWorld.Content(), invalid.ToString(Newtonsoft.Json.Formatting.None)));
    }

    [Fact]
    public void ExactGrainFlowIsAllocatedToTheExistingMillBeforeNewCapacity()
    {
        var content = Content();
        var farm = new ScheduledFacilityConfiguration(new BuildingInstance("farm", "farm", "harvest_grain"),
            2, outputStockLimit: 80 * Unit);
        RegionalPortConfiguration Port(string id, bool growing) => new(
            new PortConfiguration(id, content.Goods.Select(g => new MarketQuote(g.Id, g.Id == "flour" ? 40 : 3,
                g.Id == "flour" ? 41 : 4)), 4000 * Unit, growing ? new[] { farm.Instance } : Array.Empty<BuildingInstance>()),
            id, 0, 0, growing ? new[] { farm } : Array.Empty<ScheduledFacilityConfiguration>(),
            new[] { new ConsumptionConfiguration("food", "bread", Unit, 4, kind: ConsumptionKind.Essential) },
            settlement: new SettlementConfiguration(30, 500 * Unit, quantityScale: Unit));
        var mill = new IndustryBlueprint("mill_site", "mill", "mill_flour", 100 * Unit, 1, 32 * Unit,
            new[] { "town" }, wagePerBatch: 2 * Unit);
        var world = new RegionalWorldState(content, new[] { Port("town", true), Port("other", false) },
            new[] { new SeaRoute("town", "other", 100) },
            new[] { new RegionalShipConfiguration(new ShipConfiguration("ship", 6 * Unit, "town"), "owner", "Player", 0, 100, isPlayer: true) },
            companies: new[] { new CompanyConfiguration("owner", 1000 * Unit) }, industryBlueprints: new[] { mill },
            initialFacilities: new[] { new PrivateFacilityConfiguration("mill", "owner", "town", mill.Id) },
            runIdentity: new RunIdentity(null, RunScenario.MerchantCharter, economicRulesVersion: 0,
                generationConfiguration: DiagnosticGenerationSettings.AllowLocalSupplyChains, model: SettlementModel.A),
            economy: ExpandingEconomyConfiguration.CreateDefault("town", "other"));
        world.ConfigureWarehouse("owner", "town", new WarehousePolicy(0, new[]
        {
            new WarehouseCommodityRule("grain", true, 4 * Unit, 0, false, 0, 0),
            new WarehouseCommodityRule("flour", false, 0, 0, true, 0, 0)
        }), world.Snapshot());

        var before = Economy(world);
        Assert.Equal(Unit, before["town", "flour"].SustainableSupplyPerDay);
        Assert.Equal(2 * Unit, before["town", "grain"].EffectiveIndustrialDemandPerDay);
        Assert.Equal(1, before.EstimateExistingSupply("mill", 100));
        Assert.Equal(0.5m, before.EstimateExistingSupply("mill", 50));
        Assert.Equal(0, before.EstimateNewSupply("town", content.GetRecipe("mill_flour"), 1, 100));
        for (var day = 0; day < 24; day++) world.AdvanceDay();
        Assert.True(world.Snapshot().PrivateFacilities["mill"].BatchesProduced > 0);
        Assert.True(world.Snapshot().Accounting.Companies["owner"].OperatingSurplusAfterExpenses > 0);
    }

    private static RegionalEconomicAnalysis Economy(RegionalWorldState world) =>
        RegionalEconomicAnalysis.Build(world.Snapshot(), world.Snapshot().Ports.Count > 2 ? OpportunityTestWorld.Content().ForExpandingEconomy() : Content());

    private static RegionalWorldState Fixture(int flour = 30 * Unit, bool privateSite = false, bool publicSite = false,
        long companyCash = 500 * Unit, long householdCash = 1000 * Unit, long marketCash = 1000 * Unit,
        RunDifficulty difficulty = RunDifficulty.Normal)
    {
        var content = Content();
        var factory = new ScheduledFacilityConfiguration(new BuildingInstance("public_bakery", "bakery", "bake_bread"),
            2, wagePerBatch: 6 * Unit);
        var provisions = new[] { new ConsumptionConfiguration("food", "bread", Unit, 4,
            kind: ConsumptionKind.Essential, populationPerUnit: 10, proportional: true) };
        RegionalPortConfiguration Port(string id, bool bake) => new(new PortConfiguration(id,
            content.Goods.Select(g => new MarketQuote(g.Id, 5, 6)), marketCash,
            bake ? new[] { factory.Instance } : Array.Empty<BuildingInstance>(),
            new Dictionary<string, int> { ["flour"] = flour, ["logs"] = 100 * Unit, ["grain"] = 20 * Unit }),
            id, id == "town" ? 0 : 100, 0, bake ? new[] { factory } : Array.Empty<ScheduledFacilityConfiguration>(),
            provisions, settlement: new SettlementConfiguration(30, householdCash, initialProsperity: 70,
                minimumPopulation: 30, maximumPopulation: 30, quantityScale: Unit));

        var blueprint = new IndustryBlueprint("bakery_blueprint", "bakery", "bake_bread", 100 * Unit, 2, 100 * Unit,
            new[] { "town" }, wagePerBatch: 6 * Unit);
        return new RegionalWorldState(content, new[] { Port("town", publicSite), Port("other", false) },
            new[] { new SeaRoute("town", "other", 100) }, new[] { new RegionalShipConfiguration(
                new ShipConfiguration("ship", 10 * Unit, "town"), "owner", "Player", 0, 100, isPlayer: true) },
            companies: new[] { new CompanyConfiguration("owner", companyCash) }, industryBlueprints: new[] { blueprint },
            initialFacilities: privateSite ? new[] { new PrivateFacilityConfiguration("bakery", "owner", "town", blueprint.Id) } : null,
            difficulty: difficulty, runIdentity: new RunIdentity(null, RunScenario.MerchantCharter, difficulty: difficulty,
                economicRulesVersion: 0, generationConfiguration: DiagnosticGenerationSettings.AllowLocalSupplyChains, model: SettlementModel.A),
            economy: ExpandingEconomyConfiguration.CreateDefault("town", "other"));
    }
}
