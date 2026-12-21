using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;
using static SaltAndLedger.Simulation.Tests.MarketFixture;

namespace SaltAndLedger.Simulation.Tests;

public sealed class Demand35bTests
{
    private const SettlementModel C = SettlementModel.C;
    private const int Day = RecipeWork.Day;

    [Fact]
    public void IsolatedTenDayInputUsesStockOnceAndReopensOnlyAfterConsumption()
    {
        // Synthetic one-Log/day press. This is the isolated numerical fixture,
        // never used to generate a world or replace the canonical Bakery.
        var doc = JObject.Parse(ContentLoaderTests.CanonicalJson());
        var press = doc["daily"]!["recipes"]!.Single(r => (string?)r["id"] == "bake_bread");
        press["inputs"] = new JArray(new JObject { ["goodId"] = "logs", ["quantity"] = "1" });
        var catalogue = ContentLoader.Load(doc.ToString()).ForExpandingEconomy();
        var world = Create(C, residents: 300, stock: new() { ["logs"] = 8 * Unit },
            cargo: new() { ["logs"] = 6 * Unit }, sites: ["bake_bread"], catalogue: catalogue);
        var before = world.Snapshot();
        var demand = before.PurchaseDemandAt(Town, "logs");
        Assert.Equal(10 * Unit, demand.Industry);
        Assert.Equal(2 * Unit, demand.Remaining);
        Assert.Equal(2 * Unit, before.MaximumTradeQuantity(Ship, Town, TradeDirection.Sell, "logs"));
        var excess = new TradeCommand(TradeDirection.Sell, "logs", 6 * Unit);
        Assert.Same(before, world.ExecuteTrade(Ship, Town, excess).After);
        var filled = world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "logs", 2 * Unit)).After;
        Assert.Equal(4 * Unit, filled.Ships[Ship].Cargo["logs"]);
        Assert.Equal(0, filled.PurchaseDemandAt(Town, "logs").WholeLimit);
        var consumed = world.AdvanceDay().After;
        Assert.Equal(9 * Unit, consumed.Ports[Town].Inventory["logs"]);
        Assert.Equal(Unit, consumed.PurchaseDemandAt(Town, "logs").Remaining);
        Assert.Equal(2 * Unit, before.PurchaseDemandAt(Town, "logs").Remaining);
    }

    [Fact]
    public void FoodSubstitutesUseOneSharedReferenceBalance()
    {
        var world = Create(C, stock: new() { ["meat"] = 2 * Unit }, cargo: new() { ["grapes"] = Unit, ["fish"] = Unit });
        var before = world.Snapshot();
        Assert.Equal(24 * Unit / 30, before.PurchaseDemandAt(Town, "fish").Remaining);
        Assert.Equal(Unit, before.PurchaseDemandAt(Town, "grapes").Remaining);
        var filled = world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "grapes", Unit)).After;
        Assert.Equal(0, filled.PurchaseDemandAt(Town, "fish").Remaining);
        Assert.Equal(0, filled.PurchaseDemandAt(Town, "bread").WholeLimit);
        Assert.Same(filled, world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "fish", Unit)).After);
    }

    [Fact]
    public void WholeCrateExceptionDoesNotMultiplyBySubstituteOrOrder()
    {
        var world = Create(C, cargo: new() { ["pottery"] = 2 * Unit, ["clothing"] = Unit });
        var state = world.Snapshot();
        Assert.Equal(4444, state.PurchaseDemandAt(Town, "pottery").Remaining);
        Assert.Equal(Unit, state.PurchaseDemandAt(Town, "pottery").WholeLimit);
        var sold = world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "pottery", Unit)).After;
        foreach (var id in new[] { "pottery", "clothing", "shoes", "soap" })
            Assert.Equal(0, sold.PurchaseDemandAt(Town, id).WholeLimit);
        for (int d = 0; d < 10; d++) world.AdvanceDay();
        Assert.Equal(0, world.Snapshot().PurchaseDemandAt(Town, "clothing").WholeLimit);
    }

    [Fact]
    public void PoolSalesStopAtTheExactRepresentableAmountAcrossSplitOrders()
    {
        var world = Create(C, privateRecipe: "smelt_iron", privateStock: new() { ["pottery"] = Unit });
        var state = world.Snapshot();
        Assert.Equal(4444, state.MaximumWarehouseTradeQuantity(Owner, "workshop", TradeDirection.Sell, "pottery"));
        foreach (var n in new[] { 2000, 2444 })
            world.ExecuteWarehouseTrade(Owner, "workshop", new TradeCommand(TradeDirection.Sell, "pottery", n));
        var filled = world.Snapshot();
        Assert.Equal(4444, filled.Ports[Town].Inventory["pottery"]);
        Assert.Equal(0, filled.PurchaseDemandAt(Town, "pottery").Remaining);
        Assert.Equal(0, filled.PurchaseDemandAt(Town, "pottery").WholeLimit);
        Assert.Same(filled, world.ExecuteWarehouseTrade(Owner, "workshop", new TradeCommand(TradeDirection.Sell, "pottery", 1)).After);
    }

    [Fact]
    public void FlourExportsPullGrainWithoutReusingTheFoodStock()
    {
        var world = Create(C, stock: new() { ["meat"] = 2 * Unit, ["grain"] = Unit },
            sites: ["mill_flour"], otherSites: ["bake_bread"], otherResidents: 500);
        var demand = world.Snapshot().PurchaseDemandAt(Town, "grain");
        Assert.Equal(2 * Unit, demand.Household);
        Assert.Equal(10 * Unit, demand.Industry);
        Assert.Equal(11 * Unit, demand.Remaining);
        Assert.Equal(4000, world.Snapshot().PurchaseDemandAt(Town, "fish").Remaining);
    }

    [Fact]
    public void AlternativeInputsCanArriveInEitherOrderAndRegionalWorkStopsAfterOneLoad()
    {
        var world = Create(C, stock: new() { ["pottery"] = 2 * Unit }, sites: ["dig_clay", "dig_clay"], otherSites: ["throw_pottery"]);
        var opening = world.Snapshot();
        Assert.Equal(Unit, opening.PurchaseDemandAt(Other, "logs").WholeLimit);
        Assert.Equal(Unit, opening.PurchaseDemandAt(Other, "clay").WholeLimit);
        var first = world.AdvanceDay().After;
        Assert.Equal(Unit, first.Ports[Town].Inventory["clay"]);
        Assert.True(first.Sites["town_0"].Hired > 0);
        Assert.Equal(0, first.Sites["town_1"].Requested);
        Assert.Equal(0, first.Sites["other_0"].Requested);
        var second = world.AdvanceDay().After;
        Assert.Equal(Unit, second.Ports[Town].Inventory["clay"]);
        Assert.Equal(0, second.Sites["town_0"].Wage);
        Assert.Equal(0, second.Sites["town_1"].Wage);
        Assert.Equal(0, Create(C, sites: ["dig_clay"], otherSites: ["throw_pottery"], distance: 2000)
            .AdvanceDay().After.Sites["town_0"].Requested);
    }

    [Fact]
    public void CompetingClaimsAndResupplyArePlannedAgainstOneInventory()
    {
        var world = Create(C, residents: 800, sites: ["throw_pottery", "throw_pottery"],
            stock: new() { ["clay"] = 15450, ["logs"] = 4500 }, cargo: new() { ["clay"] = 2 * Unit, ["logs"] = Unit });
        var paid = world.AdvanceDay().After;
        Assert.Equal(6 * Day, paid.Sites["town_0"].Requested);
        Assert.Equal(3 * Day, paid.Sites["town_1"].Hired);
        Assert.Equal(Day / 2, paid.Sites["town_1"].BaseTicks);
        Assert.Equal(45000, paid.Towns[Town].Window.Last().Pay);
        Assert.Equal(0, paid.Ports[Town].Inventory["clay"]);
        var empty = world.AdvanceDay().After;
        Assert.Equal(0, empty.Towns[Town].Window.Last().Pay);
        Assert.StartsWith("Input ", empty.Sites["town_0"].Limit);
        world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "logs", Unit));
        world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "clay", 2 * Unit));
        Assert.Equal(Day, world.AdvanceDay().After.Sites["town_0"].BaseTicks);
    }

    [Fact]
    public void AFullJointStoreSuppressesWorkButAnEmptyMarketRestartsWithNoRetailRecord()
    {
        var blocked = Create(C, householdCash: 0, stock: new() { ["hides"] = 20 * Unit }, sites: ["raise_cattle"]);
        var first = blocked.AdvanceDay().After;
        Assert.Equal(0, first.Sites["town_0"].Requested);
        Assert.Equal("Output hides", first.Sites["town_0"].Limit);
        Assert.Equal(0, first.Towns[Town].Window.Last().Pay);
        var start = Create(C, householdCash: 0, sites: ["raise_cattle"]);
        Assert.Equal(0, start.Snapshot().PurchaseDemandAt(Town, "meat").WholeLimit);
        var produced = start.AdvanceDay().After;
        Assert.Equal(Day, produced.Sites["town_0"].BaseTicks);
        Assert.Equal(4 * Unit, produced.Towns[Town].Window.Last().Pay);
        Assert.Equal(4 * Unit, produced.Ports[Town].City!.LastRetailSpend);
        Assert.Equal(2000, produced.Ports[Town].Inventory["hides"]);
        Assert.True(produced.PurchaseDemandAt(Town, "fish").Remaining > 0);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(0, 0, 0, 1600)]
    [InlineData(1200000, 10000000, 50000, 0)]
    [InlineData(1200000, 10000000, 50000, 1600)]
    public void PrivateIdlePayrollStillRequiresTheEmployersOwnMoney(long cash, int hired, long wages, int income)
    {
        var world = Create(C, companyCash: cash, privateRecipe: "smelt_iron", localIncomeRate: income);
        var state = world.AdvanceDay().After;
        Assert.Equal(hired, state.Sites["workshop"].Hired);
        Assert.Equal(wages, state.Sites["workshop"].Wage);
        Assert.Equal(0, state.Sites["workshop"].BaseTicks);
        Assert.Equal(cash - wages, state.Companies[Owner].Cash);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1600)]
    public void PublicAndPrivateBidsShareFiniteWorkers(int income)
    {
        var world = Create(C, residents: 20, companyCash: 100 * Unit,
            sites: ["catch_fish"], privateRecipe: "smelt_iron", localIncomeRate: income);
        var paid = world.AdvanceDay().After;
        Assert.Equal(10 * Day, paid.Towns[Town].Hired);
        Assert.Equal(17 * Day, paid.Towns[Town].Funded);
        Assert.InRange(paid.Sites["town_0"].Hired, 1, 7 * Day - 1);
        Assert.InRange(paid.Sites["workshop"].Hired, 1, 10 * Day - 1);
    }

    [Fact]
    public void OnlyTheEligibleFundedBillCountsAndSettlementConsumesIt()
    {
        var world = Create(C, companyCash: 500 * Unit, privateRecipe: "harvest_logs", starter: false,
            stock: new() { ["planks"] = 4 * Unit }, cargo: new() { ["tools"] = Unit });
        Assert.Equal(Unit, world.Snapshot().PurchaseDemandAt(Town, "tools").Construction);
        Assert.Equal(0, world.Snapshot().PurchaseDemandAt(Other, "tools").Construction);
        world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "tools", Unit));
        var assembly = world.Snapshot();
        Assert.True(assembly.PreviewBill(Owner, Town, "private").Available);
        var built = world.ConstructFacility(Owner, Town, "private", "camp", assembly).After;
        Assert.Equal(0, built.Ports[Town].Inventory["tools"]);
        Assert.Equal(0, built.Ports[Town].Inventory["planks"]);
        Assert.Equal(0, built.PurchaseDemandAt(Town, "tools").Construction);
        Assert.Equal(0, Create(C, companyCash: 10 * Unit, privateRecipe: "harvest_logs", starter: false)
            .Snapshot().PurchaseDemandAt(Town, "tools").Remaining);
    }

    [Fact]
    public void ActiveMintPullsARealExportAtTheMineWithoutAuthorizingLocalSales()
    {
        var world = Create(C, sites: ["mine_silver"], companyCash: 1200 * Unit);
        var before = world.AdvanceDay().After;
        Assert.Equal(0, before.Sites["town_0"].Requested);
        world.CommissionMint(Owner);
        for (int i = 0; i < 4; i++) world.AdvanceDay();
        Assert.Equal(0, world.Snapshot().Ports[Town].Inventory["silver"]);
        for (int i = 0; i < 30; i++) world.AdvanceDay();
        var saturated = world.Snapshot();
        Assert.Equal(3 * Unit, saturated.Ports[Town].Inventory["silver"]);
        Assert.Equal(0, saturated.Sites["town_0"].Requested);
        Assert.Equal(0, saturated.PurchaseDemandAt(Other, "silver").Remaining);
        Assert.Equal(0, saturated.Economy!.MintBatches);
    }

    [Theory]
    [InlineData(10, 5000, 50000, 0)]
    [InlineData(20, 8000, 80000, 80000)]
    public void WagesFundHouseholdFloorsBeforeDiscretionaryAllocations(int jobs, int wage, long basicCost, long extra)
    {
        var site = new SiteDay();
        var requests = new[] { new Job("sample", Town, Owner, jobs, 100, 0, wage, site) };
        Job.Allocate(requests, _ => 20 * Unit, _ => 20);
        Assert.Equal(jobs * wage, site.Wage);
        var quotes = Full.Goods.ToDictionary(g => g.Id, g => new MarketQuote(g.Id, g.Price, g.Price));
        int Stock(string id) => id switch { "meat" => 3200, "pottery" => 95, "clothing" => 148, "jewelry" => Unit, _ => 0 };
        var town = new TownDay();
        DailyRetail.Shop(Full, 40, 4000, site.Wage, quotes, Stock, new TownDay(), town);
        Assert.Equal(8 * Unit, town.Baskets.Sum(b => b.Floor));
        Assert.Equal(basicCost, town.Baskets.Sum(b => b.BasicPaid));
        Assert.Equal(extra, town.ExtraPool);
        Assert.Equal(extra > 0, town.Baskets.Single(b => b.Category == "Luxury").Paid > 0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1600)]
    public void OnePaidTinyPublicStepKeepsItsPrefixesAndCannotRepeatWithoutNewMaterial(int income)
    {
        var world = Create(C, sites: ["throw_pottery"], stock: new() { ["clay"] = 1, ["logs"] = 1 },
            cargo: new() { ["clay"] = Unit }, localIncomeRate: income);
        var began = world.AdvanceDay().After;
        var site = began.Sites["town_0"];
        Assert.Equal(97, site.BaseTicks);
        Assert.Equal(582, site.Requested);
        Assert.Equal(2, site.Wage);
        Assert.Equal(2, began.Ports[Town].Flows.PublicWages);
        Assert.Equal(ScheduledProductionOutcome.FractionalWork, began.Ports[Town].Facilities[0].LastOutcome);
        Assert.Equal(0, began.Ports[Town].Inventory["pottery"]);
        var blocked = world.AdvanceDay().After;
        Assert.Equal(0, blocked.Sites["town_0"].Hired);
        Assert.Equal(2, blocked.Ports[Town].Flows.PublicWages);
        world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "clay", Unit));
        var resumed = world.AdvanceDay();
        // One paid Logs subunit supports floor(1,000,000/3,000)
        // ticks in total. The first 97 included no visible output.
        Assert.Equal(236, resumed.After.Sites["town_0"].BaseTicks);
        Assert.Equal(333, resumed.After.Sites["town_0"].Work["throw_pottery"].Ticks);
        Assert.Equal(2, resumed.Production.Single().Changes.Single(c => c.GoodId == "pottery").Delta);
    }

    [Fact]
    public void AHighValueCrateAgainstOneSubunitClosesTheWholePoolToBothCompanies()
    {
        var world = Create(C, stock: new() { ["pottery"] = 4441 },
            cargo: new() { ["shoes"] = 2 * Unit }, rivalCargo: new() { ["clothing"] = Unit });
        var start = world.Snapshot();
        // 16 - 0.4441 x 36 = 0.0124 reference. Only one subunit
        // of Shoes (0.0093) or Clothing (0.0085) is locally usable.
        Assert.Equal(1, start.PurchaseDemandAt(Town, "shoes").Remaining);
        Assert.Equal(Unit, start.MaximumTradeQuantity("rival_ship", Town, TradeDirection.Sell, "clothing"));
        var first = world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "shoes", Unit)).After;
        Assert.Equal(Unit - 1, first.Ports[Town].Flows.OvershootUnits);
        Assert.Equal(93 * (Unit - 1), first.Ports[Town].Flows.OvershootCost);
        for (int day = 0; day < 40; day++)
        {
            var state = world.Snapshot();
            Assert.Same(state, world.ExecuteTrade("rival_ship", Town, new TradeCommand(TradeDirection.Sell, "clothing", Unit)).After);
            Assert.Same(state, world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "shoes", Unit)).After);
            world.AdvanceDay();
        }
        var end = world.Snapshot();
        Assert.Equal(1, end.Ports[Town].Flows.OvershootCount);
        Assert.Equal(93 * Unit, end.Ports[Town].Flows.MarketPayouts);
        Assert.Equal(Unit, end.Ships["rival_ship"].CargoUnits);
        Assert.Equal(0, end.Companies["rival"].Cash);
    }

    [Fact]
    public void ForecastCannotAllocateTheSameHouseholdSavingsToSeveralFloorsOrDays()
    {
        var state = Create(C, householdCash: 4 * Unit).Snapshot();
        Assert.Equal(2000, state.PurchaseDemandAt(Town, "meat").Remaining);
        Assert.Equal(0, state.PurchaseDemandAt(Town, "pottery").Remaining);
        Assert.Equal(0, state.PurchaseDemandAt(Town, "jewelry").WholeLimit);
        Assert.Equal(4 * Unit, state.Ports[Town].City!.HouseholdCash);
    }

    [Theory]
    [InlineData(SettlementModel.A, 50003, 0, -28500)]
    [InlineData(SettlementModel.B, 50003, 0, -28500)]
    [InlineData(SettlementModel.A, 50004, 300, 7500)]
    [InlineData(SettlementModel.B, 50004, 300, 7500)]
    public void InternalPublicBoosterKeepsTheOriginalValuationInBothControls(
        SettlementModel model, long openingCash, int used, long value)
    {
        // D1 households spend 6.3996 after 4 wages. D2 pays 3.8, leaving
        // either 3.5999 or 3.6000 against 0.3 extra Grain worth 3.6.
        // A public Farm evaluating its own production makes no firm sale.
        var world = Create(model, marketCash: openingCash, residents: 40,
            sites: ["harvest_grain"], stock: new() { ["tools"] = 300 });
        var first = world.AdvanceDay().After;
        Assert.Equal(63996, first.Ports[Town].City!.TotalRetailSpend);
        Assert.Equal(40000, first.Sites["town_0"].Wage);
        Assert.Equal(0, first.Sites["town_0"].BoostUsed);
        var next = world.AdvanceDay().After;
        var farm = next.Sites["town_0"];
        Assert.Equal(38000, farm.Wage);
        Assert.Equal(used, farm.BoostUsed);
        Assert.Equal(value, farm.BoostValue);
        Assert.Equal(300 - used, next.Ports[Town].Inventory["tools"]);
        Assert.Equal(0, next.Ports[Town].Flows.Shortfalls);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(300, 300)]
    public void PublicBoostIsOptionalAndFeasibleUsagePaysItsActualOpportunityCost(int stock, int used)
    {
        var world = Create(C, residents: 300, sites: ["harvest_grain"], stock: new() { ["tools"] = stock });
        var next = world.AdvanceDay().After;
        Assert.Equal(Day, next.Sites["town_0"].BaseTicks);
        Assert.Equal(used, next.Sites["town_0"].BoostUsed);
        Assert.Equal(0, next.Ports[Town].Inventory["tools"]);
        Assert.Equal(4 * Unit, next.Ports[Town].Flows.PublicWages);
    }
}
