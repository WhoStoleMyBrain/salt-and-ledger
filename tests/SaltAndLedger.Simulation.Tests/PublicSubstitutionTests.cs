using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;
using Xunit;
using static SaltAndLedger.Simulation.Tests.MarketFixture;

namespace SaltAndLedger.Simulation.Tests;

public sealed class PublicSubstitutionTests
{
    private const SettlementModel C = SettlementModel.C;
    private const int Day = RecipeWork.Day;

    private static int Output(RegionalResult result, string good) => result.Production
        .SelectMany(p => p.Changes).Where(c => c.GoodId == good && c.Delta > 0).Sum(c => c.Delta);

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1600, false)]
    [InlineData(1600, true)]
    public void MissingMilkLeavesFoodWorkForTheGroveInEitherSiteOrder(int income, bool reverse)
    {
        var world = Create(C, residents: 42, localIncomeRate: income, stock: new() { ["salt"] = Unit },
            sites: reverse ? ["grow_olives", "make_cheese"] : ["make_cheese", "grow_olives"]);
        var before = world.Snapshot();
        var forecast = RegionalEconomicAnalysis.Build(before, Full);
        Assert.Equal(9000, forecast.EstimatePublicOutput(Town, "grow_olives", "olives", new Dictionary<string, int>(), 1));
        Assert.Same(before, world.Snapshot());
        var result = world.AdvanceDay();
        var cheese = result.After.Sites[reverse ? "town_1" : "town_0"];
        var grove = result.After.Sites[reverse ? "town_0" : "town_1"];
        Assert.Equal("Input milk", cheese.Limit);
        Assert.Equal(0, cheese.Wage);
        Assert.Equal(7 * Day, grove.Hired);
        Assert.Equal(9000, Output(result, "olives"));
        Assert.Equal(grove.Wage, result.After.Ports[Town].Flows.PublicWages);
        Assert.True(result.After.Towns[Town].Baskets.Single(b => b.Category == "Food").BasicPaid > 0);
    }

    [Fact]
    public void ARealMilkDeliveryRestartsCheeseAndOnlyTheRoundingResidualGoesToOlives()
    {
        var world = Create(C, residents: 42, sites: ["make_cheese", "grow_olives"],
            stock: new() { ["salt"] = Unit }, cargo: new() { ["milk"] = 2 * Unit });
        Assert.Equal(9000, Output(world.AdvanceDay(), "olives"));
        var before = world.Snapshot();
        Assert.True(before.PurchaseDemandAt(Town, "milk").Industry > 0);
        var sale = world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "milk", 2 * Unit));
        Assert.Equal(2 * Unit, sale.After.Ports[Town].Inventory["milk"]);
        Assert.True(sale.After.Companies[Owner].Cash > before.Companies[Owner].Cash);
        // Milk and yesterday's unsold Olives also count towards the Food floor.
        var demand = sale.After.PurchaseDemandAt(Town, "cheese").Remaining;
        Assert.InRange(demand, 1, 6000);
        var result = world.AdvanceDay();
        Assert.Equal(demand, Output(result, "cheese"));
        // The remainder after whole Cheese subunits can buy at most two Olive subunits.
        Assert.InRange(Output(result, "olives"), 0, (52 - 1) / 18);
    }

    [Fact]
    public void PartialMilkOnlyReleasesTheUnfilledShareAndTwoGrovesCannotSpendItTwice()
    {
        // 67.2 Food less 40 Meat and 9.1 Milk leaves 18.1. Half a Cheese shift
        // supplies 15.6. Both groves together have at most 2.5 / 18 crates left.
        var world = Create(C, residents: 42, sites: ["make_cheese", "grow_olives", "grow_olives"],
            stock: new() { ["meat"] = 2 * Unit, ["milk"] = 6500, ["salt"] = Unit });
        var result = world.AdvanceDay();
        Assert.Equal(Day / 2, result.After.Sites["town_0"].BaseTicks);
        Assert.Equal(3000, Output(result, "cheese"));
        Assert.InRange(Output(result, "olives"), 1385, 1388);
        Assert.Equal(0, result.After.Sites["town_2"].Hired);
    }

    [Theory]
    [InlineData(false, 9000)]
    [InlineData(true, 0)]
    public void OnlyBlockedForecastExportsReleaseTheReceivingTownsFoodClaim(bool supplied, int olives)
    {
        // The Bakery can cover both towns on paper. Its final shipment would round up
        // to two crates. A forecast of Bread without Flour must not idle the receiving grove.
        var world = Create(C, residents: 42, sites: ["grow_olives"],
            otherSites: ["bake_bread"], otherStock: supplied ? new() { ["flour"] = 10 * Unit, ["logs"] = 2 * Unit } : null);
        var before = world.Snapshot();
        var forecast = RegionalEconomicAnalysis.Build(before, Full);
        Assert.Equal(olives, forecast.EstimatePublicOutput(Town, "grow_olives", "olives", new Dictionary<string, int>(), 1));
        var result = world.AdvanceDay();
        Assert.Equal(olives, Output(result, "olives"));
        Assert.Equal(supplied ? Unit : 0, Output(result, "bread"));
        Assert.Equal(0, result.After.Ports[Town].Inventory["bread"]);
    }

    [Fact]
    public void StockAlreadyAvailableForExportStillCoversTheDestination()
    {
        var world = Create(C, residents: 42, sites: ["grow_olives"], otherSites: ["bake_bread"],
            otherStock: new() { ["bread"] = 4 * Unit });
        var result = world.AdvanceDay();
        Assert.Equal(0, Output(result, "olives"));
        Assert.Equal(0, Output(result, "bread"));
        Assert.Equal(0, result.After.Ports[Town].Inventory["bread"]);
    }

    [Fact]
    public void MissingLeatherReleasesEverydayDemandWithoutCreatingFoodWork()
    {
        var world = Create(C, residents: 42, sites: ["make_shoes", "throw_pottery", "grow_olives"],
            stock: new() { ["meat"] = 4 * Unit, ["clay"] = 2 * Unit, ["logs"] = Unit });
        var before = world.Snapshot();
        Assert.True(before.PurchaseDemandAt(Town, "leather").Industry > 0);
        var result = world.AdvanceDay();
        Assert.True(Output(result, "pottery") > 0);
        Assert.Equal(0, Output(result, "olives"));
        Assert.Equal(0, result.After.Sites["town_0"].Hired);
    }

    [Fact]
    public void ExistingFoodAndJointOutputCeilingsStillBind()
    {
        var full = Create(C, residents: 42, sites: ["make_cheese", "grow_olives"],
            stock: new() { ["meat"] = 4 * Unit });
        Assert.Equal(0, full.AdvanceDay().After.Towns[Town].Hired);
        var limited = Create(C, residents: 42, sites: ["make_cheese", "raise_cattle", "grow_olives"],
            stock: new() { ["hides"] = 20 * Unit });
        var result = limited.AdvanceDay();
        Assert.Equal("Output hides", result.After.Sites["town_1"].Limit);
        Assert.Equal(0, Output(result, "meat"));
        Assert.Equal(9000, Output(result, "olives"));
    }
}
