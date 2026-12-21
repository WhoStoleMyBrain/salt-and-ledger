using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;
using static SaltAndLedger.Simulation.Tests.MarketFixture;

namespace SaltAndLedger.Simulation.Tests;

public sealed class ModelCSettlementTests
{
    private static TradeCommand Sell(string good, int crates = 1) => new(TradeDirection.Sell, good, crates * Unit);

    [Theory]
    [InlineData(SettlementModel.B, CirculationMode.None)]
    [InlineData(SettlementModel.C, CirculationMode.None)]
    [InlineData(SettlementModel.B, CirculationMode.MunicipalOnly)]
    [InlineData(SettlementModel.C, CirculationMode.MunicipalOnly)]
    public void FeeDisabledDiagnosticsAreRejectedBeforePlay(SettlementModel model, CirculationMode mode)
    {
        var id = new RunIdentity(null, RunScenario.MerchantCharter, model: model);
        var exception = Assert.Throws<ArgumentException>(() => ExpandingEconomyScenario.Create(
            Full, id, circulation: new CirculationConfiguration(mode: mode)));
        Assert.Equal("circulation", exception.ParamName);
        Assert.Contains("commercial fees", exception.Message);
    }

    [Theory]
    [InlineData(SettlementModel.A, 0, 0)]
    [InlineData(SettlementModel.B, 0, 100)]
    [InlineData(SettlementModel.B, 30, 70)]
    [InlineData(SettlementModel.B, 100, 0)]
    [InlineData(SettlementModel.C, 0, 100)]
    [InlineData(SettlementModel.C, 30, 100)]
    public void FlatSalePaysGrossOnceWithExactPrefixAndFiniteBuyer(SettlementModel model, int balance, int issued)
    {
        var world = Create(model, balance * Unit, cargo: new() { ["pottery"] = 2 * Unit },
            prices: new() { ["pottery"] = 100 });
        var start = world.Snapshot();
        var blocked = world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Buy, "fish", Unit));
        Assert.Same(start, blocked.After);
        var sale = Sell("pottery");
        var quote = start.QuoteSale(Owner, Town, "pottery", Unit, true);
        var preview = start.PreviewTrade(Ship, Town, sale);
        Assert.Same(start, world.Snapshot());
        var result = world.ExecuteTrade(Ship, Town, sale, start);
        var trade = result.Trades.Single().Trade;
        Assert.Equal(JsonConvert.SerializeObject(preview), JsonConvert.SerializeObject(trade));
        var port = result.After.Ports[Town];
        if (model == SettlementModel.A)
        {
            Assert.Equal(0, quote.Accepted);
            Assert.Equal(TradeOutcome.InsufficientMarketFunds, trade.Outcome);
            Assert.Same(start, result.After);
            return;
        }
        Assert.Equal(Unit, quote.Accepted);
        Assert.Equal(100 * Unit, quote.Gross);
        Assert.Equal(98 * Unit, quote.Net);
        Assert.Equal(2 * Unit, trade.ServiceFee);
        Assert.Equal(Unit, trade.MarketServiceFee);
        Assert.Equal(Unit, trade.HouseholdServiceFee);
        Assert.Equal(Unit, port.City!.HouseholdCash - start.Ports[Town].City!.HouseholdCash);
        Assert.Equal((model == SettlementModel.C ? balance + 1 : 1) * Unit, port.MarketCash);
        Assert.Equal(quote.Net, result.After.Companies[Owner].Cash);
        Assert.Equal(issued * Unit, (long)(result.After.TotalCash - start.TotalCash));
        Assert.Equal(model == SettlementModel.B ? issued * Unit : 0, port.Flows.Shortfalls);
        Assert.Equal(quote.Shortfall, port.Flows.Shortfalls);
        Assert.Equal(model == SettlementModel.C ? issued * Unit : 0, port.Flows.MarketPayouts);
        Assert.Throws<InvalidOperationException>(() => world.ExecuteTrade(Ship, Town, sale, start));
        Assert.Same(result.After, world.Snapshot());
        var cannotBuyBack = world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Buy, "pottery", Unit));
        Assert.Equal(TradeOutcome.InsufficientTraderFunds, cannotBuyBack.Trades.Single().Trade.Outcome);
        Assert.Same(result.After, cannotBuyBack.After);
    }

    [Fact]
    public void FinalCrateIsSharedAcrossSellersAndSubstitutesAndDoesNotSplitLocalSales()
    {
        var world = Create(SettlementModel.C, cargo: new() { ["pottery"] = 6 * Unit, ["shoes"] = Unit });
        var start = world.Snapshot();
        var q = start.QuoteSale(Owner, Town, "pottery", 6 * Unit, true);
        Assert.Equal(Unit, q.Accepted);
        Assert.Equal(4444, q.Demand!.Value.Remaining);
        Assert.Equal(0, start.QuoteSale(Owner, Town, "pottery", 6 * Unit, true, minimumQuantity: 2 * Unit).Accepted);
        Assert.Equal(0, start.QuoteSale(Owner, Town, "pottery", 6 * Unit, true, minimumBid: 37).Accepted);
        Assert.Equal(TradeOutcome.InsufficientDemand, world.ExecuteTrade(Ship, Town, Sell("pottery", 2)).Trades.Single().Trade.Outcome);
        Assert.Same(start, world.Snapshot());
        var filled = world.ExecuteTrade(Ship, Town, Sell("pottery")).After;
        Assert.Equal(5 * Unit, filled.Ships[Ship].Cargo["pottery"]);
        Assert.Equal(1, filled.Ports[Town].Flows.OvershootCount);
        Assert.Equal(5556, filled.Ports[Town].Flows.OvershootUnits);
        Assert.Equal(5556 * 36, filled.Ports[Town].Flows.OvershootCost);
        foreach (var id in new[] { "shoes", "pottery", "pottery" })
        {
            Assert.Equal(0, filled.MaximumTradeQuantity(Ship, Town, TradeDirection.Sell, id));
            Assert.Same(filled, world.ExecuteTrade(Ship, Town, Sell(id)).After);
        }

        var local = Create(SettlementModel.C, privateRecipe: "mill_flour", privateStock: new() { ["pottery"] = 2 * Unit });
        foreach (var units in new[] { 1, 2000, 2443 })
        {
            var trade = local.ExecuteWarehouseTrade(Owner, "workshop", new TradeCommand(TradeDirection.Sell, "pottery", units));
            Assert.Equal(units, trade.WarehouseTrades.Single().Trade.ExecutedQuantity);
        }
        var end = local.Snapshot();
        Assert.Equal(0, end.MaximumWarehouseTradeQuantity(Owner, "workshop", TradeDirection.Sell, "pottery"));
        Assert.Equal(0, end.Ports[Town].Flows.OvershootCount);
        Assert.Equal(36 * 4444 / 50, end.Accounting.Companies[Owner].FeesPaid);
        Assert.Equal(36 * 4444, end.Ports[Town].Flows.MarketPayouts);
        Assert.Equal(0, end.QuoteSale(Owner, Town, "pottery", 2 * Unit, true).Accepted);
    }

    [Fact]
    public void FloorsAndRepeatedWashTradesNeverCreateCompanyProfit()
    {
        var world = Create(SettlementModel.C, companyCash: 20 * Unit, stock: new() { ["fish"] = Unit },
            prices: new() { ["fish"] = 1 });
        var opening = world.Snapshot();
        for (int i = 0; i < 12; i++)
        {
            var bought = world.ExecuteTrade(Ship, Town, new TradeCommand(TradeDirection.Buy, "fish", Unit));
            Assert.Equal(Unit, bought.Trades.Single().Trade.ExecutedAmount);
            Assert.Equal(Unit, (long)(bought.Before.TotalCash - bought.After.TotalCash));
            var sale = world.ExecuteTrade(Ship, Town, Sell("fish"));
            Assert.Equal(TradeOutcome.Traded, sale.Trades.Single().Trade.Outcome);
        }
        var end = world.Snapshot();
        Assert.Equal(opening.TotalCash, end.TotalCash);
        Assert.Equal(opening.Companies[Owner].Cash - 12 * Unit / 50, end.Companies[Owner].Cash);
        Assert.Equal(0, end.Accounting.Companies[Owner].RealizedGrossMargin);
        Assert.Equal(0, end.Ships[Ship].CargoUnits);
        Assert.Equal(Unit, end.Ports[Town].Inventory["fish"]);
        Assert.Equal(opening.PurchaseDemandAt(Town, "fish").Remaining, end.PurchaseDemandAt(Town, "fish").Remaining);
    }

    [Fact]
    public void ItinerarySellsTwoOfSixIntoSharedFoodDeficitAndWaitsWithoutPayingAgain()
    {
        var world = Create(SettlementModel.C, stock: new() { ["meat"] = 2 * Unit },
            cargo: new() { ["grain"] = 6 * Unit, ["fish"] = Unit });
        var route = new CargoItineraryPolicy("finite_food", new[]
        {
            new CargoItineraryStop(Town, new[] {
                new CargoItineraryCommand(CargoItineraryCommandKind.SellToMarket, "grain", 6 * Unit),
                new CargoItineraryCommand(CargoItineraryCommandKind.SellToMarket, "fish", Unit,
                    shortagePolicy: CargoItineraryShortagePolicy.Wait) }),
            new CargoItineraryStop(Other, new[] {
                new CargoItineraryCommand(CargoItineraryCommandKind.BuyFromMarket, "fish", Unit) })
        });
        world.ConfigureItinerary(Ship, route, true);
        var view = world.Snapshot();
        Assert.Equal(2 * Unit, view.PurchaseDemandAt(Town, "grain").Remaining);
        var first = world.RunAutomation(Ship);
        Assert.Equal(2 * Unit, first.Trades.Single().Trade.ExecutedQuantity);
        Assert.Equal(4 * Unit, first.After.Ships[Ship].Cargo["grain"]);
        Assert.Equal(CargoItineraryBlockReason.Demand, first.Decisions.Last().ItineraryDetail!.BlockReason);
        Assert.Empty(world.RunAutomation(Ship).Trades);
        Assert.Equal(first.After.TotalCash, world.Snapshot().TotalCash);
        Assert.Equal(24 * Unit, world.Snapshot().Ports[Town].Flows.MarketPayouts);
    }

    [Theory]
    [InlineData(SettlementModel.A, 12)]
    [InlineData(SettlementModel.B, 13)]
    [InlineData(SettlementModel.C, 13)]
    public void SaveIdentityAndLedgerCannotBeReinterpreted(SettlementModel model, int schema)
    {
        var id = new RunIdentity(null, RunScenario.MerchantCharter, model: model);
        var world = RunScenario.Create(Full, id);
        for (int i = 0; i < 4; i++) world.AdvanceDay();
        var saved = WorldSaveCodec.Save(world);
        var data = JObject.Parse(saved);
        Assert.Equal(schema, (int)data["SchemaVersion"]!);
        var loaded = WorldSaveCodec.Load(Full, saved);
        Assert.Equal(model, loaded.Snapshot().Model);
        Assert.Equal(saved, WorldSaveCodec.Save(loaded));
        data["Identity"]!["Model"] = (int)(model == SettlementModel.C ? SettlementModel.B : SettlementModel.C);
        data["StateFingerprint"] = "";
        data["StateFingerprint"] = WorldSaveCodec.Fingerprint(data);
        Assert.Throws<WorldSaveException>(() => WorldSaveCodec.Load(Full, data.ToString(Formatting.None)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RunIdentity(null, RunScenario.MerchantCharter, replenishmentDays: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RunIdentity(null, RunScenario.MerchantCharter, replenishmentDays: 31));
    }

    [Fact]
    public void CIsDefaultAndPublicPayrollAndRetailAreRealSeparateFlows()
    {
        var id = new RunIdentity(null, RunScenario.MerchantCharter);
        var world = RunScenario.Create(Full, id);
        var day = world.AdvanceDay();
        var after = day.After;
        Assert.Equal(SettlementModel.C, after.Model);
        Assert.Equal(10, id.ReplenishmentDays);
        Assert.Equal(0, id.LocalIncomeRate);
        Assert.Equal(0, id.IncomeVersion);
        Assert.All(after.Ports.Values, p => Assert.Equal(0, p.Flows.LocalIncome));
        Assert.True(after.Ports.Values.Sum(p => p.Flows.PublicWages) > 0);
        Assert.True(after.Ports.Values.Sum(p => p.Flows.Retail) > 0);
        foreach (var port in after.Ports.Values)
        {
            var actual = port.Facilities.Sum(f => after.Sites[f.Configuration.Instance.Id].Wage);
            Assert.Equal(actual, port.Flows.PublicWages);
            Assert.Equal(port.City!.TotalRetailSpend, port.Flows.Retail);
            Assert.Equal(day.Before.Ports[port.Id].MarketCash + after.Circulation!.MarketFeesReceived(port.Id), port.MarketCash);
        }
        Assert.Equal(day.Before.TotalCash + after.NetIssuance, after.TotalCash);
    }

    [Fact]
    public void RepeatedTransfersAndCrossPortReturnsAtFlatPricesCannotFarmIssuance()
    {
        var world = Create(SettlementModel.C, companyCash: 100 * Unit, stock: new() { ["pottery"] = Unit },
            prices: new() { ["pottery"] = 1 }, otherCash: 1000 * Unit, privateRecipe: "smelt_iron");
        world.SetFacilityEnabled(Owner, "workshop", false);
        var opening = world.Snapshot();
        var sales = 0;
        for (int i = 0; i < 10; i++)
        {
            var from = i % 2 == 0 ? Town : Other;
            var to = i % 2 == 0 ? Other : Town;
            var buy = world.ExecuteTrade(Ship, from, new TradeCommand(TradeDirection.Buy, "pottery", Unit));
            if (buy.Trades.Single().Trade.Outcome != TradeOutcome.Traded) break;
            if (from == Town)
            {
                var old = world.Snapshot();
                for (int j = 0; j < 5; j++)
                {
                    world.TransferGoods(Owner, Ship, "workshop", TransferDirection.ShipToWarehouse, "pottery", Unit);
                    world.TransferGoods(Owner, Ship, "workshop", TransferDirection.WarehouseToShip, "pottery", Unit);
                }
                Assert.Equal(old.NetIssuance, world.Snapshot().NetIssuance);
                Assert.Equal(old.Ports[Town].Flows.MarketPayouts, world.Snapshot().Ports[Town].Flows.MarketPayouts);
                Assert.Equal(Unit, world.Snapshot().Accounting.Stores["ship:" + Ship].TotalCostBasis);
            }
            world.Depart(Ship, to);
            world.AdvanceDay();
            var delivery = world.ExecuteTrade(Ship, to, Sell("pottery"));
            if (delivery.Trades.Single().Trade.Outcome != TradeOutcome.Traded) break;
            sales++;
        }
        var end = world.Snapshot();
        Assert.True(sales >= 1);
        Assert.True(end.Companies[Owner].Cash < opening.Companies[Owner].Cash);
        Assert.Equal(0, end.Accounting.Companies[Owner].RealizedGrossMargin);
        Assert.Equal(opening.TotalCash + end.NetIssuance, end.TotalCash);
    }

    [Fact]
    public void ConstructionIdlePayrollAndMaterialSinksResumeWithTheActualLedger()
    {
        var id = new RunIdentity(null, RunScenario.MerchantCharter, difficulty: RunDifficulty.SlowFoundations,
            generationConfiguration: DailyFixture.Stocked("grain"));
        var world = RunScenario.Create(Full, id);
        var start = world.Snapshot();
        var blueprint = ExpandingEconomyGeneration.MillBlueprint;
        var port = start.IndustryBlueprints[blueprint].EligiblePortIds.First();
        var bill = start.PreviewBill(Owner, port, blueprint);
        var pending = world.ConstructFacility(Owner, port, blueprint, "paid_site").After;
        Assert.True(pending.PrivateFacilities.ContainsKey("paid_site"));
        Assert.Equal(bill.Cash, pending.Ports[port].MarketCash - start.Ports[port].MarketCash);
        Assert.Equal(bill.Payment - bill.Cash, pending.Ports[port].Flows.FirmPurchases);
        Assert.Equal(bill.Payment - bill.Cash, (long)(start.TotalCash - pending.TotalCash));
        var stored = WorldSaveCodec.Save(world);
        var copy = WorldSaveCodec.Load(Full, stored);
        Assert.Equal(stored, WorldSaveCodec.Save(copy));
        for (int i = 0; i < 5; i++)
        {
            world.AdvanceDay();
            copy.AdvanceDay();
        }
        Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(copy));
        Assert.True(copy.Snapshot().Sites["paid_site"].Wage > 0);
        Assert.Equal(0, copy.Snapshot().Sites["paid_site"].BaseTicks);
    }

    [Theory]
    [InlineData(SettlementModel.B)]
    [InlineData(SettlementModel.C)]
    public void BatchFixturesCannotStartWithDailySettlementRules(SettlementModel model)
    {
        var valid = Create(model).Snapshot();
        var error = Assert.Throws<ArgumentException>(() => new RegionalWorldState(Full.ForBatchFixtures(),
            valid.Ports.Values.Select(p => p.Configuration), valid.Routes, valid.Ships.Values.Select(s => s.Configuration),
            runIdentity: valid.RunIdentity, economy: valid.Economy!.Configuration, circulation: valid.Circulation!.Configuration));
        Assert.Equal("content", error.ParamName);
        Assert.Contains("daily production", error.Message);
    }

    [Fact]
    public void EverySilverExchangeRetiresPaidCargoAndOnlyTheMintIssuesItsSplit()
    {
        var world = Create(SettlementModel.C, companyCash: 4000 * Unit, otherStock: new() { ["silver"] = 17 * Unit });
        var opening = world.Snapshot();
        world.CommissionMint(Owner);
        world.Depart(Ship, Other);
        for (int day = 0; day < 4; day++) world.AdvanceDay();
        for (int exchange = 0; exchange <= 16; exchange++)
        {
            var purchased = world.ExecuteTrade(Ship, Other, new TradeCommand(TradeDirection.Buy, "silver", Unit)).After;
            Assert.Equal(Unit, purchased.Ships[Ship].Cargo["silver"]);
            var mint = world.MintSilver(Ship, expectedSnapshot: purchased);
            if (exchange == 16)
            {
                Assert.Equal(DevelopmentOutcome.Exhausted, mint.Development.Single().Outcome);
                Assert.Same(purchased, mint.After);
                break;
            }
            Assert.Equal(DevelopmentOutcome.Completed, mint.Development.Single().Outcome);
            Assert.Equal(0, mint.After.Ships[Ship].Cargo["silver"]);
            Assert.Equal(purchased.Economy!.TreasuryCash + 25 * Unit, mint.After.Economy!.TreasuryCash);
            Assert.Equal(purchased.Companies[Owner].Cash + 95 * Unit, mint.After.Companies[Owner].Cash);
            Assert.Equal(purchased.NetIssuance, mint.After.NetIssuance);
            Assert.Equal(purchased.TotalCash + 120 * Unit, mint.After.TotalCash);
            Assert.Same(mint.After, world.MintSilver(Ship).After);
            for (int day = 0; day < 4; day++) world.AdvanceDay();
        }
        var end = world.Snapshot();
        Assert.Equal(16 * Unit, end.Economy!.SilverReserve);
        Assert.Equal(1920 * Unit, end.Economy.MintedCurrency);
        Assert.Equal(opening.TotalCash + end.NetIssuance + end.Economy.MintedCurrency, end.TotalCash);
        Assert.Equal(0, end.Ports[Other].Flows.MarketPayouts);
        Assert.Equal(0, end.Accounting.Companies[Owner].SalesRevenue);
    }
}
