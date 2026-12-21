using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;
using static SaltAndLedger.Simulation.Tests.MarketFixture;

namespace SaltAndLedger.Simulation.Tests;

public sealed class Income35cTests
{
    private const SettlementModel C = SettlementModel.C;
    private static Dictionary<string, int> Basics() =>
        new() { ["meat"] = 3200, ["pottery"] = 95, ["clothing"] = 148 };

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(800, 32000, 32000, 0)]
    [InlineData(1200, 48000, 48000, 0)]
    [InlineData(1600, 64000, 64000, 0)]
    [InlineData(2000, 80000, 64000, 16000)]
    public void FlatPricesNoJobsNoOpeningGrant(int rate, long credit, long food, long everyday)
    {
        var world = Create(C, householdCash: 0, stock: Basics(), localIncomeRate: rate);
        var start = world.Snapshot();
        Assert.Equal(0, start.Ports[Town].City!.HouseholdCash);
        Assert.Equal(0, start.Ports[Town].Flows.LocalIncome);
        var result = world.AdvanceDay();
        var end = result.After;
        var town = end.Towns[Town];
        Assert.Equal(0, town.Opening);
        Assert.Equal(0, town.Transfers);
        Assert.Equal(0, town.Window.Single().Pay);
        Assert.Equal(0, town.Hired);
        Assert.Equal(credit, town.LocalIncome);
        Assert.Equal(credit, end.Ports[Town].Flows.LocalIncome);
        Assert.Equal(food, town.Baskets[0].BasicPaid);
        Assert.Equal(everyday, town.Baskets[1].BasicPaid);
        Assert.Equal(0, end.Ports[Town].City!.HouseholdCash);
        Assert.Equal(credit, end.Ports[Other].City!.HouseholdCash);
        Assert.Equal(start.TotalCash + credit, end.TotalCash);
        Assert.Equal(end.TotalCash - start.TotalCash, end.NetIssuance);
        Assert.Equal(rate == 0 ? 0 : 2, result.CashTransfers.Count(t => t.Kind == CityCashTransferKind.LocalIncome));
    }

    [Theory]
    [InlineData(0, 0, 0, 64000)]
    [InlineData(10, 5000, 0, 68950)]
    [InlineData(40, 20000, 4000, 80000)]
    [InlineData(100, 50000, 34000, 80000)]
    public void PaidEmploymentAddsRealSpendingPower(int rate, long wages, long remainder, long basics)
    {
        var world = Create(C, householdCash: 0, companyCash: 50000, stock: Basics(),
            privateRecipe: "smelt_iron", localIncomeRate: 1600);
        world.ConfigureProduction(Owner, "workshop", true, rate, ProductionPriority.Normal, world.Snapshot());
        var end = world.AdvanceDay().After;
        var t = end.Towns[Town];
        Assert.Equal(50000 - wages, end.Companies[Owner].Cash);
        Assert.Equal(wages, t.Window.Single().Pay);
        Assert.Equal(64000, t.LocalIncome);
        Assert.Equal(0, t.Transfers);
        Assert.Equal(basics, t.Baskets.Sum(b => b.BasicPaid));
        Assert.Equal(remainder, t.ExtraPool);
        // One job leaves 50 subunits below the next available Clothing increment.
        Assert.Equal(64000 + wages - basics, end.Ports[Town].City!.HouseholdCash);
        Assert.Equal(0, end.Sites["workshop"].BaseTicks);
    }

    [Fact]
    public void ASharedForecastIsNeitherCashOnHandNorTenCopiesOfTheSameSavings()
    {
        Assert.Equal(640000, DailyRetail.ForecastBudget(0, 0, 64000, 10, false));
        Assert.Equal(640000, DailyRetail.ForecastBudget(64000, 0, 64000, 10, true));
        Assert.Equal(690003, DailyRetail.ForecastBudget(64003, 5000, 64000, 10, true));
        Assert.Equal(long.MaxValue, DailyRetail.ForecastBudget(long.MaxValue, 0, 64000, 10, false));
        var world = Create(C, householdCash: 0, localIncomeRate: 1600,
            cargo: new() { ["fish"] = Unit }, rivalCargo: new() { ["meat"] = 4 * Unit });
        var start = world.Snapshot();
        for (int repeat = 0; repeat < 3; repeat++)
        {
            Assert.Equal(32000, start.PurchaseDemandAt(Town, "meat").Remaining);
            Assert.Equal(4 * Unit, start.PurchaseDemandAt(Town, "meat").WholeLimit);
            Assert.Equal(0, start.PurchaseDemandAt(Town, "pottery").WholeLimit);
            Assert.Equal(0, start.PreviewHouseholdConsumption(Town, "town_needs_meat").Payment);
            Assert.Equal(0, start.Ports[Town].City!.HouseholdCash);
            Assert.Same(start, world.Snapshot());
        }
        var sell = new TradeCommand(TradeDirection.Sell, "fish", Unit);
        Assert.Equal(Unit, start.MaximumTradeQuantity(Ship, Town, TradeDirection.Sell, "fish"));
        var filled = world.ExecuteTrade("rival_ship", Town, new TradeCommand(TradeDirection.Sell, "meat", 4 * Unit)).After;
        Assert.Equal(0, filled.PurchaseDemandAt(Town, "fish").WholeLimit);
        Assert.Equal(0, filled.Ports[Town].Flows.LocalIncome);
        Assert.Same(filled, world.ExecuteTrade(Ship, Town, sell).After);
        Assert.Throws<InvalidOperationException>(() => world.ExecuteTrade(Ship, Town, sell, start));
        Assert.Same(filled, world.Snapshot());
        var first = world.AdvanceDay().After;
        Assert.Equal(64000, first.Towns[Town].Baskets[0].BasicPaid);
        Assert.Equal(64000, first.Ports[Town].Flows.LocalIncome);
    }

    [Fact]
    public void EmptyShelvesAccumulateCashUntilAnActualDelivery()
    {
        var world = Create(C, householdCash: 0, localIncomeRate: 1600, cargo: new() { ["meat"] = Unit });
        var empty = world.AdvanceDay().After;
        Assert.Equal(64000, empty.Ports[Town].City!.HouseholdCash);
        Assert.All(empty.Towns[Town].Baskets, b => Assert.Equal(0, b.Paid));
        Assert.Equal(0, empty.Towns[Town].Baskets[3].Allocation);
        var delivery = world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Sell, "meat", Unit)).After;
        Assert.Equal(Unit, delivery.Ports[Town].Inventory["meat"]);
        Assert.Equal(64000, delivery.Ports[Town].Flows.LocalIncome);
        var day = world.AdvanceDay().After;
        Assert.Equal(64000, day.Towns[Town].Baskets[0].BasicPaid);
        Assert.Equal(delivery.Ports[Town].City!.HouseholdCash, day.Ports[Town].City!.HouseholdCash);
        var everyday = Create(C, householdCash: 0, localIncomeRate: 1600, stock: new() { ["pottery"] = Unit })
            .AdvanceDay().After.Towns[Town];
        Assert.Equal(0, everyday.Baskets[0].Paid);
        Assert.True(everyday.Baskets[1].BasicPaid > 0);
        Assert.Equal(0, everyday.ExtraPool);
    }

    [Theory]
    [InlineData(6, 50, 7, 7, 49)]
    [InlineData(16, 1, 63, 17, 1)]
    public void TheNextDayCountsMigrantsAndGrowth(int residents, int other, int review, int after, int remaining)
    {
        var world = Create(C, residents: residents, otherResidents: other, demographics: true,
            companyCash: 1000 * Unit, privateRecipe: "smelt_iron", localIncomeRate: 1600,
            stock: new() { ["meat"] = 100 * Unit, ["clothing"] = 100 * Unit });
        for (int day = 1; day <= review; day++)
        {
            var end = world.AdvanceDay().After;
            Assert.Equal(1600L * residents, end.Towns[Town].LocalIncome);
            Assert.Equal(1600L * other, end.Towns[Other].LocalIncome);
            Assert.Equal(1600L * (residents + other) * day, end.Ports.Values.Sum(p => p.Flows.LocalIncome));
        }
        var state = world.Snapshot();
        Assert.Equal(after, state.Ports[Town].City!.Population);
        Assert.Equal(remaining, state.Ports[Other].City!.Population);
        var next = world.AdvanceDay().After;
        Assert.Equal(1600L * after, next.Towns[Town].LocalIncome);
        Assert.Equal(1600L * remaining, next.Towns[Other].LocalIncome);
    }

    [Fact]
    public void RollingWealthUsesObservedWagesAndRecurringIncomeExactlyOnce()
    {
        var world = Create(C, localIncomeRate: 1600, otherCash: 1000 * Unit,
            stock: new() { ["meat"] = 100 * Unit, ["pottery"] = 100 * Unit });
        for (int i = 0; i < 28; i++)
        {
            var d = world.AdvanceDay().After.Towns[Town];
            Assert.Equal(d.WagesOnlyWealth, d.Wealth);
        }
        for (int i = 0; i < 3; i++)
        {
            var prior = world.Snapshot().Towns[Town].Window;
            Assert.Equal(28, prior.Count);
            var coverage = Math.Min(prior.Average(o => (decimal)o.Food), prior.Average(o => (decimal)o.Everyday));
            var end = world.AdvanceDay().After;
            var town = end.Towns[Town];
            Assert.Equal(0, town.WagesOnlyWealth);
            Assert.Equal((int)decimal.Round(1200m * coverage / 1000000, 0, MidpointRounding.AwayFromZero), town.Wealth);
            Assert.True(town.Wealth > 1100);
            Assert.Equal(0, end.Towns[Other].Wealth);
            Assert.Equal(0, end.Towns[Other].Window.Last().Pay);
            Assert.True(end.Ports[Other].City!.HouseholdCash > 1000 * Unit);
        }
    }

    [Fact]
    public void NoOpDoesNotIssueIncomeAndJointOutputStillRequiresSpace()
    {
        var world = Create(C, residents: 37, householdCash: 0, localIncomeRate: 1600,
            sites: ["raise_cattle"], privateRecipe: "smelt_iron");
        var before = world.Snapshot();
        var noChange = world.ConfigureProduction(Owner, "workshop", true, 100, ProductionPriority.Normal, before);
        Assert.Same(before, noChange.After);
        Assert.Equal(0, before.Ports[Town].Flows.LocalIncome);
        var paid = world.AdvanceDay();
        Assert.Equal(59200, paid.After.Ports[Town].Flows.LocalIncome);
        Assert.Equal(2000, paid.After.Ports[Town].Inventory["hides"]);
        Assert.True(paid.After.Towns[Town].Baskets[0].BasicPaid > 0);
        Assert.Equal(4 * Unit, paid.After.Towns[Town].Window.Last().Pay);
        var blocked = Create(C, residents: 37, householdCash: 0, localIncomeRate: 1600,
            sites: ["raise_cattle"], stock: new() { ["hides"] = 20 * Unit }).AdvanceDay().After;
        Assert.Equal(0, blocked.Ports[Town].Flows.PublicWages);
        Assert.Equal(0, blocked.Ports[Town].Inventory["meat"]);
        Assert.Equal(59200, blocked.Ports[Town].City!.HouseholdCash);
    }

    [Fact]
    public void InvalidRatesAndOverflowAreAtomic()
    {
        var id = new RunIdentity(null, RunScenario.MerchantCharter, model: C, localIncomeRate: 1600);
        Assert.Equal(0, id.DailyLocalIncome(0));
        Assert.Equal(3435973835200L, id.DailyLocalIncome(int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => id.DailyLocalIncome(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(C, localIncomeRate: 1599));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(SettlementModel.B, localIncomeRate: 1600));
        var world = Create(C, householdCash: long.MaxValue, residents: 37, localIncomeRate: 1600);
        var start = world.Snapshot();
        Assert.Throws<OverflowException>(() => world.AdvanceDay());
        Assert.Same(start, world.Snapshot());
        Assert.Equal(0, start.Ports[Other].Flows.LocalIncome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(800)]
    [InlineData(1200)]
    [InlineData(1600)]
    [InlineData(2000)]
    public void SaveOnBothSidesOfFiscalReviewPreservesPolicyAndPayments(int rate)
    {
        var world = RunScenario.Create(Full, new RunIdentity(null, RunScenario.MerchantCharter, model: C, localIncomeRate: rate));
        for (int day = 0; day <= 4; day++)
        {
            var json = WorldSaveCodec.Save(world);
            var save = JObject.Parse(json);
            Assert.Equal(13, (int)save["SchemaVersion"]!);
            Assert.Equal(rate != 0, save["Identity"]!["LocalIncomeRate"] != null);
            var restored = WorldSaveCodec.Load(Full, json);
            Assert.Equal(rate, restored.Snapshot().RunIdentity!.LocalIncomeRate);
            Assert.Equal(json, WorldSaveCodec.Save(restored));
            var step = world.AdvanceDay();
            foreach (var p in step.Before.Ports.Values)
                Assert.Equal((long)p.City!.Population * rate, step.After.Ports[p.Id].Flows.LocalIncome - p.Flows.LocalIncome);
            restored.AdvanceDay();
            Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(restored));
        }
    }

    [Fact]
    public void RecomputedChecksumCannotChangeTheIncomePolicyOrItsLedger()
    {
        var world = RunScenario.Create(Full, new RunIdentity(null, RunScenario.MerchantCharter, model: C, localIncomeRate: 1600));
        world.AdvanceDay();
        var json = WorldSaveCodec.Save(world);
        foreach (var property in new[] { "IncomeVersion", "LocalIncomeRate", "IncomeResidentDays", "LocalIncome" })
        {
            var data = JObject.Parse(json);
            var field = data.Descendants().OfType<JProperty>().First(p => p.Name == property);
            field.Value = property == "LocalIncomeRate" ? 800 : 2;
            data["StateFingerprint"] = "";
            data["StateFingerprint"] = WorldSaveCodec.Fingerprint(data);
            Assert.Throws<WorldSaveException>(() => WorldSaveCodec.Load(Full, data.ToString(Formatting.None)));
        }
    }

    [Fact]
    public void PaidItinerarySurvivesReloadAndCommissionFreezeStopsPayments()
    {
        var draft = GrandCommissionDraft.Generate(42);
        var world = RunScenario.Create(Full, new RunIdentity(GrandCommission.ChallengeId, RunScenario.MerchantCharter,
            seed: 42, commission: draft.Resolve(draft.Rounds.Select(r => r.Offers[0].TemplateId)), model: C, localIncomeRate: 1600));
        var state = world.AdvanceDay().After;
        var origin = state.Ships[Ship].DockedPortId!;
        var other = state.Ports.Keys.First(id => id != origin);
        var good = state.Ports[origin].Inventory.Keys.OrderBy(id => id, StringComparer.Ordinal).First(id =>
            state.MaximumTradeQuantity(Ship, origin, TradeDirection.Buy, id) >= Unit);
        var policy = new CargoItineraryPolicy("paid_trip", new[]
        {
            new CargoItineraryStop(origin, new[] { new CargoItineraryCommand(CargoItineraryCommandKind.BuyFromMarket, good, Unit) }),
            new CargoItineraryStop(other, new[] { new CargoItineraryCommand(CargoItineraryCommandKind.SellToMarket, good, Unit) })
        });
        world.ConfigureItinerary(Ship, policy, true);
        var purchase = world.RunAutomation(Ship, 1);
        Assert.Equal(Unit, purchase.Trades.Single().Trade.ExecutedQuantity);
        var pending = purchase.After;
        Assert.True(pending.Ports[origin].Flows.LocalIncome > 0);
        Assert.Equal(1, pending.Ships[Ship].ItineraryProgress!.ActionIndex);
        Assert.True(pending.Accounting.Stores["ship:" + Ship].TotalCostBasis > 0);
        var saved = WorldSaveCodec.Save(world);
        var restored = WorldSaveCodec.Load(Full, saved);
        Assert.Equal(saved, WorldSaveCodec.Save(restored));
        world.RunAutomation(Ship);
        restored.RunAutomation(Ship);
        world.AdvanceDay();
        restored.AdvanceDay();
        Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(restored));
        restored.AbandonChallenge();
        var frozen = restored.Snapshot();
        Assert.Throws<InvalidOperationException>(() => restored.AdvanceDay());
        Assert.Same(frozen, restored.Snapshot());
    }
}
