using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using SaltAndLedger.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace SaltAndLedger.Simulation.Tests;

// Controlled research exposure only. The existing policy chooses, pays, builds and sets the rules.
// Opening market goods are explicit fixture inventory. No policy receives a site or company stock.
public sealed class ResearchExposure35aTests(ITestOutputHelper log)
{
    private static readonly ContentCatalog Full = ContentLoader.Load(ContentLoaderTests.CanonicalJson()).ForExpandingEconomy();
    private const int U = EconomicUnits.QuantityScale;
    private const string Player = WorldIds.PlayerOwnerId, Ship = WorldIds.PlayerShipId;
    private const string Home = "home", Away = "away";

    private static RegionalWorldState Probe(bool complete = true)
    {
        var identity = new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, model: SettlementModel.A);
        var reference = RunScenario.Create(Full, identity).Snapshot();
        var referencePort = reference.Ports.Values.First();
        RegionalPortConfiguration Town(string id)
        {
            var inventory = new Dictionary<string, int>
            {
                ["planks"] = 12 * U, ["tools"] = complete ? 4 * U : 0, ["bricks"] = 8 * U,
                ["silver"] = 4 * U, ["grain"] = id == Away ? 40 * U : 0
            };
            return new RegionalPortConfiguration(new PortConfiguration(id, referencePort.Quotes.Values, 5000 * U,
                Array.Empty<BuildingInstance>(), inventory), id, 0, 0, Array.Empty<ScheduledFacilityConfiguration>(),
                referencePort.Configuration.Consumption
                    .Where(r => r.Kind != ConsumptionKind.Municipal),
                settlement: new SettlementConfiguration(60, 1800 * U, minimumPopulation: 60,
                    maximumPopulation: 60, quantityScale: U));
        }

        var projects = reference.IndustryBlueprints.Values.Where(b =>
            new[] { "farm", "mill", "lumber_camp", "jeweller" }.Contains(b.BuildingId))
            .Select(b => new IndustryBlueprint(b.Id, b.BuildingId, b.RecipeId, b.ConstructionCost, 1, b.WarehouseCapacity,
                new[] { b.BuildingId == "mill" ? Away : Home }, b.OutputStockLimit, b.WagePerBatch)).ToArray();
        return new RegionalWorldState(Full, new[] { Town(Home), Town(Away) }, new[] { new SeaRoute(Home, Away, 110) },
            new[] { new RegionalShipConfiguration(new ShipConfiguration(Ship, 6 * U, Home),
                Player, "Merchant", 0, 100, isPlayer: true) },
            companies: new[] { new CompanyConfiguration(Player, 1800 * U) }, industryBlueprints: projects,
            runIdentity: identity, economy: ExpandingEconomyConfiguration.CreateDefault(Away, Home),
            circulation: new CirculationConfiguration());
    }

    [Theory]
    [InlineData("specialist", "lumber_camp", "logs")]
    [InlineData("integrated", "farm", "grain")]
    [InlineData("value", "jeweller", "jewelry")]
    public void ResearchStartsProductionThroughPaidWarehouseSettlement(string strategy, string industry, string output)
    {
        var world = Probe();
        var policy = new Economy35Policy(strategy, Full, research: true);
        var opening = world.Snapshot();
        var blueprint = opening.IndustryBlueprints.Values.Single(b => b.BuildingId == industry);
        var bill = opening.PreviewBill(Player, Home, blueprint.Id);
        Assert.True(bill.Available);
        Assert.All(bill.Lines, line => Assert.True(line.Owned == 0 && line.Bought > 0 && line.Cost > 0));
        Assert.Empty(opening.PrivateFacilities);
        policy.Act(world, _ => { });
        var built = world.Snapshot();
        Assert.Equal(1, policy.Entries);
        Assert.Equal(industry, Assert.Single(built.PrivateFacilities.Values).Blueprint.BuildingId);
        Assert.Equal(bill.Payment, opening.Companies[Player].Cash - built.Companies[Player].Cash);
        var store = CompanyStockpileSnapshot.StoreId(Player, Home);
        var step = world.AdvanceDay();
        var after = step.After;
        Assert.Equal(opening.TotalCash, after.TotalCash);
        var ledger = after.Accounting.Companies[Player];
        Assert.True(ledger.WagesPaid > 0 && ledger.ProducedQuantities[output] > 0);
        var sale = Assert.Single(step.EconomicEvents, e => e.CompanyId == Player &&
            e.Kind == EconomicEventKind.Sale && e.SourceStoreId == store && e.GoodId == output);
        Assert.Equal(ledger.SalesRevenue, sale.CashTotal);
        Assert.True(sale.CashTotal > ledger.FeesPaid && ledger.FeesPaid > 0);
        var materials = step.EconomicEvents.Where(e => e.CompanyId == Player &&
            e.Kind == EconomicEventKind.Purchase && e.DestinationStoreId == store).ToArray();
        if (strategy == "value")
            Assert.Contains(materials, e => e.GoodId == "silver" && e.CashTotal > 0 && e.Quantity > 0);
        var paidInputs = materials.Sum(e => e.CashTotal);
        Assert.Equal(built.Companies[Player].Cash - ledger.WagesPaid - paidInputs + ledger.SalesRevenue - ledger.FeesPaid,
            after.Companies[Player].Cash);
        policy.Act(world, _ => { });
        log.WriteLine("Research35a=" + JsonConvert.SerializeObject(new { strategy, policy.Version, industry, output,
            bill.Payment, firstOutput = ledger.ProducedQuantities[output], ledger.WagesPaid, paidInputs,
            sale.Quantity, ledger.SalesRevenue, ledger.FeesPaid, cash = after.Companies[Player].Cash, policy.History }));
    }

    [Fact]
    public void ReviewAtSeaPreservesPartiallyLoadedCargo()
    {
        var world = Probe(complete: false);
        var policy = new Economy35Policy("deficit", Full, research: true);
        while (world.Snapshot().Day < 15) world.AdvanceDay();
        OpportunityTestWorld.Buy(world, Home, "planks", U);
        world.Depart(Ship, Away);
        var atSea = world.AdvanceDay().After;
        Assert.Equal(16, atSea.Day);
        Assert.Null(atSea.Ships[Ship].DockedPortId);
        Assert.Equal(U, atSea.Ships[Ship].CargoUnits);
        policy.Act(world, _ => { });
        Assert.Equal(1, policy.Reviews);
        Assert.Equal(1, policy.MissingMaterials);
        Assert.Same(atSea, world.Snapshot());
        var docked = world.AdvanceDay().After;
        Assert.Equal(Away, docked.Ships[Ship].DockedPortId);
        Assert.Equal(U, docked.Ships[Ship].Cargo["planks"]);
    }

    [Theory]
    [InlineData("deficit")]
    [InlineData("fullbill")]
    public void FreshRemoteSupplierSurvivesFirstReviewAndSettles(string strategy)
    {
        var world = RunScenario.Create(Full, new RunIdentity(null, RunScenario.MerchantCharter,
            seed: 42, livingPricingMode: LivingPricingMode.StockOnly, model: SettlementModel.A));
        var opening = world.Snapshot();
        Assert.Contains(opening.Companies.Values, c => c.Npc != null);
        var policy = new Economy35Policy(strategy, Full, research: true);
        var project = opening.IndustryBlueprints.Values.Single(b => b.BuildingId == "lumber_camp");
        var target = project.EligiblePortIds.OrderBy(p => opening.PreviewBill(Player, p, project.Id)
            .Lines.Sum(l => l.Missing)).ThenBy(p => p, StringComparer.Ordinal).First();
        var leg = ProcurementSearch.Find(opening, Ship, target, project.Id, 0, strategy == "fullbill").Legs.First();
        Assert.NotEqual(opening.Ships[Ship].DockedPortId, leg.Source);
        policy.Act(world, _ => { });
        var departed = world.Snapshot();
        Assert.Equal(leg.Source, departed.Ships[Ship].DestinationPortId);
        Assert.Equal(0, departed.Ships[Ship].CargoUnits);
        var loaded = 0;
        for (var day = 1; day < 16; day++)
        {
            var before = world.AdvanceDay().After;
            policy.Act(world, _ => { });
            var after = world.Snapshot();
            Assert.Equal(before.TotalCash, after.TotalCash);
            Assert.True(after.Companies[Player].Cash > 0);
            var cargo = after.Ships[Ship].Cargo[leg.GoodId];
            if (loaded == 0 && cargo > 0)
            {
                Assert.Equal(leg.Source, before.Ships[Ship].DockedPortId);
                Assert.Equal(leg.Destination, after.Ships[Ship].DestinationPortId);
                Assert.Equal(0, cargo % U);
                Assert.Equal(cargo, before.Ports[leg.Source].Inventory[leg.GoodId] -
                    after.Ports[leg.Source].Inventory[leg.GoodId]);
                Assert.True(after.Companies[Player].Cash < before.Companies[Player].Cash);
                loaded = cargo;
            }
            else if (loaded > 0 && cargo == 0)
            {
                Assert.Equal(leg.Destination, before.Ships[Ship].DockedPortId);
                Assert.Equal(loaded, after.Ports[leg.Destination].Inventory[leg.GoodId] -
                    before.Ports[leg.Destination].Inventory[leg.GoodId]);
                Assert.True(after.Companies[Player].Cash > before.Companies[Player].Cash);
                log.WriteLine("Remote35a=" + JsonConvert.SerializeObject(new { strategy, loaded, day, policy.History }));
                return;
            }
        }
        Assert.Fail("Expected a paid first delivery before the second project review.");
    }
}
