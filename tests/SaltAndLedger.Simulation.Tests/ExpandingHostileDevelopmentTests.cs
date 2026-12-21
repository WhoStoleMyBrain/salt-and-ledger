using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SaltAndLedger.Simulation;
using Xunit;

namespace SaltAndLedger.Simulation.Tests;

public sealed class ExpandingHostileDevelopmentTests
{
    private const string Owner = "player_company", Ship = "ledger";
    private static ContentCatalog Content() => ContentLoader.Load(ContentLoaderTests.CanonicalJson()).ForExpandingEconomy();
    private static ExpandingEconomyGeneration Generation() => ExpandingEconomyGeneration.Generate(42, configuration: DailyFixture.Stocked());

    private static RegionalWorldState World(long cash = 30000000, IReadOnlyDictionary<string, int>? cargo = null,
        bool startAtSilver = false, Func<RegionalPortConfiguration, RegionalPortConfiguration>? changePort = null,
        bool second = false, bool npc = false, long initialDay = 0)
    {
        var generation = Generation();
        var ships = new List<RegionalShipConfiguration>
        {
            new(new ShipConfiguration(Ship, 1000000, startAtSilver ? generation.SilverPortId : generation.MintPortId, cargo),
                Owner, "Test vessel", 0, 100, isPlayer: true)
        };
        if (second) ships.Add(new RegionalShipConfiguration(new ShipConfiguration("second", 100000, generation.MintPortId),
            Owner, "Second", 0, 100, priority: 1, isPlayer: true));
        if (npc) ships.Add(new RegionalShipConfiguration(new ShipConfiguration("npc", 100000, generation.MintPortId,
            new Dictionary<string, int> { ["planks"] = 10000, ["silver"] = 10000 }), "npc_owner", "NPC", 0, 100));
        var companies = new List<CompanyConfiguration> { new(Owner, cash) };
        if (npc) companies.Add(new CompanyConfiguration("npc_owner", 1000000));
        return new RegionalWorldState(Content(), generation.Ports.Select(p => changePort?.Invoke(p) ?? p),
            generation.Geography.Routes, ships, initialDay: initialDay, companies: companies,
            industryBlueprints: generation.Blueprints,
            economy: ExpandingEconomyConfiguration.CreateDefault(generation.MintPortId, generation.SilverPortId));
    }

    private static RegionalPortConfiguration CopyPort(RegionalPortConfiguration p,
        Dictionary<string, int>? stock = null, long? cash = null, long? householdCash = null,
        ScheduledFacilityConfiguration[]? facilities = null, long? plankPrice = null)
    {
        var schedules = facilities ?? p.Facilities.ToArray();
        var c = p.Settlement!;
        return new RegionalPortConfiguration(new PortConfiguration(p.Id, p.Market.Quotes.Values.Select(q => q.GoodId == "planks" && plankPrice.HasValue
                ? new MarketQuote("planks", plankPrice.Value, plankPrice.Value) : q),
            cash ?? p.Market.InitialMarketCash, schedules.Select(f => f.Instance), stock ?? p.Market.InitialQuantities),
            p.Name, p.X, p.Y, schedules, p.Consumption, p.Role,
            new SettlementConfiguration(c.InitialPopulation, householdCash ?? c.InitialHouseholdCash,
                c.InitialProsperity, c.MinimumPopulation, c.MaximumPopulation, c.DemographicIntervalDays,
                c.PricingMode, c.QuantityScale));
    }

    [Fact]
    public void PaidSilverRetainsFifoBasisThroughVoyageAndReleasesItSeparatelyFromTradeMargin()
    {
        var generation = Generation();
        var world = World(startAtSilver: true, changePort: p =>
        {
            if (p.Id != generation.SilverPortId) return p;
            var stock = p.Market.InitialQuantities.ToDictionary(v => v.Key, v => v.Value);
            stock["silver"] = 20000;
            return CopyPort(p, stock);
        });
        var purchase = world.ExecuteTrade(Ship, generation.SilverPortId, new TradeCommand(TradeDirection.Buy, "silver", 20000));
        var paid = purchase.Trades.Single().Trade.ExecutedAmount;
        Assert.True(paid > 0);
        world.CommissionMint(Owner);
        world.Depart(Ship, generation.MintPortId);
        while (world.Snapshot().Day < 4 || world.Snapshot().Ships[Ship].DockedPortId == null) world.AdvanceDay();
        var before = world.Snapshot();
        var issued = world.MintSilver(Ship);
        var finance = issued.After.Accounting.Companies[Owner];
        Assert.Equal(paid / 2, finance.MintMaterialCost);
        Assert.Equal(paid - paid / 2, finance.HeldInventoryCost);
        Assert.Equal(0, finance.CostOfGoodsSold);
        Assert.Equal(0, finance.SalesRevenue);
        Assert.Equal(0, finance.RealizedGrossMargin);
        Assert.Equal(950000 - paid / 2, finance.MintNetReceipts);
        Assert.Equal(before.TotalCash + 1200000, issued.After.TotalCash);
        var movement = Assert.Single(Assert.Single(issued.EconomicEvents).Consumed);
        Assert.Equal(10000, movement.Quantity);
        Assert.Equal(paid / 2, movement.CostBasis);
        for (var day = 0; day < 4; day++) world.AdvanceDay();
        var twice = world.MintSilver(Ship).After.Accounting.Companies[Owner];
        Assert.Equal(paid, twice.MintMaterialCost);
        Assert.Equal(0, twice.HeldInventoryCost);
        Assert.Equal(1900000, twice.MintReceipts);
        Assert.Equal(0, twice.SalesRevenue);
    }

    [Fact]
    public void LaterPayrollOverflowRollsBackEarlierPayrollVoyagesAndDuePublicAndShipCompletion()
    {
        var lastPort = Generation().Ports.Last().Id;
        var world = World(changePort: p =>
        {
            if (p.Id != lastPort) return p;
            var stock = p.Market.InitialQuantities.ToDictionary(v => v.Key, v => v.Value);
            // Output now clips to headroom. Overflow the actual payroll recipient on D4.
            foreach (var id in stock.Keys.ToArray()) stock[id] = 0;
            return CopyPort(p, stock, householdCash: long.MaxValue - 1, facilities: new[]
            {
                new ScheduledFacilityConfiguration(new BuildingInstance("late_overflow", "lumber_camp", "harvest_logs"),
                    4, firstDueDay: 4, wagePerBatch: 10000)
            });
        });
        var config = world.Snapshot().Economy!.Configuration;
        world.CommissionMint(Owner);
        world.CommissionShip(Owner, config.MintPortId);
        world.Depart(Ship, config.SilverPortId);
        for (var day = 0; day < 3; day++) world.AdvanceDay();
        var before = world.Snapshot();
        Assert.Throws<OverflowException>(() => world.AdvanceDay());
        Assert.Same(before, world.Snapshot());
        Assert.Equal(MintStatus.UnderConstruction, before.Economy!.MintStatus);
        Assert.Single(before.Economy.ShipOrders);
        Assert.DoesNotContain("player_ship_2", before.Ships.Keys);
        Assert.Equal(3, before.Day);
    }

    [Fact]
    public void MintIssuanceThatWouldOverflowReferenceValueRollsBackMetalMoneyCountersAndRevision()
    {
        // 16 new exchanges add at most 80 net reference coins after surrender.
        // A paid dockside purchase leaves four coins of value headroom before the first exchange.
        var assets = 50000000L + 10000L * 90;
        var world = World(cash: long.MaxValue - assets - 10,
            cargo: new Dictionary<string, int> { ["silver"] = 10000 },
            changePort: p => CopyPort(p, facilities: Array.Empty<ScheduledFacilityConfiguration>(), plankPrice: 2));
        Assert.Equal(long.MaxValue - 10, world.Snapshot().CompanyValue(Owner).Total);
        world.CommissionMint(Owner);
        for (var day = 0; day < 4; day++) world.AdvanceDay();
        var dock = world.Snapshot().Ships[Ship].DockedPortId!;
        Assert.Equal(TradeOutcome.Traded, world.ExecuteTrade(Ship, dock,
            new TradeCommand(TradeDirection.Buy, "planks", 120000)).Trades.Single().Trade.Outcome);
        var before = world.Snapshot();
        Assert.Equal(long.MaxValue - 40010, before.CompanyValue(Owner).Total);
        Assert.Throws<OverflowException>(() => world.MintSilver(Ship));
        Assert.Same(before, world.Snapshot());
        Assert.Equal(0, before.Economy!.MintBatches);
        Assert.Equal(10000, before.Ships[Ship].Cargo["silver"]);
    }

    [Theory]
    [InlineData("stock")]
    [InlineData("market_overflow")]
    [InlineData("household_overflow")]
    public void ShipCommissionShortStockAndReceiverOverflowDoNotSpendOrCreateOrders(string cause)
    {
        var generation = Generation();
        var world = World(changePort: p =>
        {
            if (p.Id != generation.MintPortId) return p;
            var stock = p.Market.InitialQuantities.ToDictionary(v => v.Key, v => v.Value);
            if (cause == "stock") stock["planks"] = 39999;
            return CopyPort(p, stock, cause == "market_overflow" ? long.MaxValue - 1 : null,
                cause == "household_overflow" ? long.MaxValue - 1 : null);
        });
        var before = world.Snapshot();
        if (cause == "stock") Assert.Equal(DevelopmentOutcome.InsufficientStock,
            world.CommissionShip(Owner, generation.MintPortId).Development.Single().Outcome);
        else Assert.Throws<OverflowException>(() => world.CommissionShip(Owner, generation.MintPortId));
        Assert.Same(before, world.Snapshot());
        Assert.Empty(before.Economy!.ShipOrders);
        Assert.Equal(2, before.Economy.NextShipNumber);
    }

    [Fact]
    public void RoyalServicesRejectNpcRemoteAndAutomatedShipCommandsWithoutMutation()
    {
        var world = World(npc: true, cargo: new Dictionary<string, int> { ["silver"] = 10000, ["planks"] = 10000 });
        var config = world.Snapshot().Economy!.Configuration;
        var before = world.Snapshot();
        Assert.Throws<InvalidOperationException>(() => world.CommissionMint("npc_owner"));
        Assert.Equal(DevelopmentOutcome.InsufficientFunds, world.CommissionShip("npc_owner", config.ShipwrightPortId).Development.Single().Outcome);
        Assert.Throws<InvalidOperationException>(() => world.MintSilver("npc"));
        Assert.Throws<InvalidOperationException>(() => world.FulfillExternalContract("npc", "royal_planks", 10000));
        Assert.Throws<InvalidOperationException>(() => world.SupplyPublicWorks("npc", 10000));
        Assert.Same(before, world.Snapshot());
        world.ConfigureAutomation(Ship, new TradeRoutePolicy(config.MintPortId, config.SilverPortId,
            new RouteLeg("planks", 10000, 10000, 100, 1), allowEmptyReturn: true), true);
        before = world.Snapshot();
        Assert.Throws<InvalidOperationException>(() => world.MintSilver(Ship));
        Assert.Throws<InvalidOperationException>(() => world.FulfillExternalContract(Ship, "royal_planks", 10000));
        Assert.Throws<InvalidOperationException>(() => world.SupplyPublicWorks(Ship, 10000));
        Assert.Same(before, world.Snapshot());
        world.SetAutomationEnabled(Ship, false);
        world.Depart(Ship, config.SilverPortId);
        before = world.Snapshot();
        Assert.Throws<InvalidOperationException>(() => world.MintSilver(Ship));
        Assert.Throws<InvalidOperationException>(() => world.FulfillExternalContract(Ship, "royal_planks", 10000));
        Assert.Throws<InvalidOperationException>(() => world.SupplyPublicWorks(Ship, 10000));
        Assert.Same(before, world.Snapshot());
    }

    [Fact]
    public void TwoIndustrialShipsKeepIndependentStagesAndCompeteForActualSharedStock()
    {
        var generation = Generation();
        var world = World(second: true, changePort: port =>
        {
            if (port.Id != generation.MintPortId) return port;
            var stock = port.Market.InitialQuantities.ToDictionary(pair => pair.Key, pair => pair.Value);
            stock["planks"] = 200000;
            return CopyPort(port, stock);
        });
        var config = world.Snapshot().Economy!.Configuration;
        var eligibleBlueprint = world.Snapshot().IndustryBlueprints.Values
            .First(blueprint => blueprint.EligiblePortIds.Contains(config.MintPortId));
        world.ConstructFacility(Owner, config.MintPortId, eligibleBlueprint.Id, "shipping_store");
        world.SetFacilityEnabled(Owner, "shipping_store", false);
        world.ExecuteWarehouseTrade(Owner, "shipping_store", new TradeCommand(TradeDirection.Buy, "planks", 40000));
        IndustrialRoutePolicy Policy(int maximum, int minimum) => new(config.MintPortId, config.SilverPortId,
            new IndustrialRouteLeg("planks", maximum, minimum, IndustrialEndpointKind.Warehouse,
                sourceFacilityId: "shipping_store", minimumSellPrice: 1), allowEmptyReturn: true);
        world.ConfigureIndustrialAutomation(Ship, Policy(20000, 10000), true);
        world.ConfigureIndustrialAutomation("second", Policy(40000, 30000), true);
        world.RunAutomation(Ship);
        var first = world.Snapshot();
        Assert.Equal(IndustrialRouteStage.DeliverOutbound, first.Ships[Ship].IndustrialStage);
        Assert.Equal(IndustrialRouteStage.AcquireOutbound, first.Ships["second"].IndustrialStage);
        Assert.Equal(20000, first.Ships[Ship].Cargo["planks"]);
        Assert.Equal(20000, first.PrivateFacilities["shipping_store"].Inventory["planks"]);
        world.RunAutomation("second");
        Assert.Equal(IndustrialRouteStage.AcquireOutbound, world.Snapshot().Ships["second"].IndustrialStage);
        Assert.Equal(0, world.Snapshot().Ships["second"].CargoUnits);
        world.AdvanceDay();
        Assert.Equal(TradeOutcome.Traded, world.ExecuteWarehouseTrade(Owner, "shipping_store",
            new TradeCommand(TradeDirection.Buy, "planks", 20000)).WarehouseTrades.Single().Trade.Outcome);
        world.RunAutomation("second");
        var after = world.Snapshot();
        Assert.Equal(IndustrialRouteStage.DeliverOutbound, after.Ships["second"].IndustrialStage);
        Assert.Equal(40000, after.Ships["second"].Cargo["planks"]);
        Assert.Equal(20000, after.Ships[Ship].Cargo["planks"]);
        Assert.Equal(0, after.PrivateFacilities["shipping_store"].Inventory["planks"]);
        Assert.Equal(after.Ships[Ship].RemainingTravelDays + 1, after.Ships["second"].RemainingTravelDays);
        Assert.Equal(60000, after.Accounting.Companies[Owner].HeldInventoryQuantities["planks"]);
        Assert.Equal(after.Companies[Owner].Cash, after.Ships[Ship].Cash);
        Assert.Equal(after.Companies[Owner].Cash, after.Ships["second"].Cash);
    }

    [Fact]
    public void WealthyHouseholdsCannotPayPublicPayrollUntilARealMarketPurchaseFundsEmployer()
    {
        var portId = Generation().MintPortId;
        var world = World(changePort: p => p.Id != portId ? p : CopyPort(p,
            stock: p.Market.InitialQuantities.ToDictionary(k => k.Key, k => k.Key == "planks" ? k.Value : 0), cash: 0,
            householdCash: 10000000, facilities: new[]
            {
                new ScheduledFacilityConfiguration(new BuildingInstance("paid_logger", "lumber_camp", "harvest_logs"),
                    1, firstDueDay: 1, wagePerBatch: 10000)
            }));
        world.AdvanceDay();
        var blocked = world.Snapshot().Ports[portId];
        Assert.Equal(ScheduledProductionOutcome.PayrollShortage, blocked.Facilities.Single().LastOutcome);
        Assert.Equal(10000000, blocked.City!.HouseholdCash);
        Assert.Equal(0, blocked.MarketCash);
        var purchased = world.ExecuteTrade(Ship, portId, new TradeCommand(TradeDirection.Buy, "planks", 10000));
        Assert.True(purchased.Trades.Single().Trade.ExecutedAmount >= 10000);
        var funded = world.Snapshot().Ports[portId];
        world.AdvanceDay();
        var produced = world.Snapshot().Ports[portId];
        Assert.Equal(ScheduledProductionOutcome.Produced, produced.Facilities.Single().LastOutcome);
        Assert.Equal(42750, world.Snapshot().Sites["paid_logger"].Wage);
        Assert.Equal(funded.MarketCash - 42750, produced.MarketCash);
        Assert.Equal(funded.City!.HouseholdCash + 42750, produced.City!.HouseholdCash);
        Assert.Equal(funded.Inventory["logs"] + 12300, produced.Inventory["logs"]);
        Assert.Equal(0, world.Snapshot().Economy!.MintedCurrency);
    }

    [Fact]
    public void FoodRichMarketCannotFeedUnfundedHouseholdsUntilRealShipwrightWagesArrive()
    {
        var portId = Generation().MintPortId;
        var world = World(changePort: p =>
        {
            if (p.Id != portId) return p;
            var stock = p.Market.InitialQuantities.ToDictionary(v => v.Key, v => v.Value);
            stock["bread"] = 100000;
            stock["grain"] = 0;
            return CopyPort(p, stock, cash: 10000000, householdCash: 0, facilities: Array.Empty<ScheduledFacilityConfiguration>());
        });
        for (var day = 0; day < 4; day++) world.AdvanceDay();
        var blocked = world.Snapshot().Ports[portId];
        var basket = world.Snapshot().Towns[portId].Baskets[0];
        Assert.True(basket.Floor > 0);
        Assert.Equal(0, basket.Basic);
        Assert.Equal(basket.Floor, basket.CashGap);
        Assert.Equal(0, basket.StockGap);
        Assert.Equal(100000, blocked.Inventory["bread"]);
        var total = world.Snapshot().TotalCash;
        world.CommissionShip(Owner, portId);
        Assert.Equal(400000, world.Snapshot().Ports[portId].City!.HouseholdCash);
        for (var day = 0; day < 4; day++) world.AdvanceDay();
        var need = world.Snapshot().Ports[portId].Consumption.Single(c => c.Configuration.GoodId == "bread");
        Assert.True(need.LastConsumedQuantity > 0);
        Assert.True(need.LastPayment > 0);
        Assert.Equal(total, world.Snapshot().TotalCash);
        Assert.Equal(0, world.Snapshot().Economy!.MintedCurrency);
    }

    [Fact]
    public void IssuingCurrencyCannotProduceFoodWhenEveryPhysicalSourceAndInputIsAbsent()
    {
        var world = World(cargo: new Dictionary<string, int> { ["silver"] = 10000 }, changePort: p =>
        {
            var stock = p.Market.InitialQuantities.ToDictionary(v => v.Key, v => v.Value);
            foreach (var good in new[] { "grain", "logs", "flour", "bread" }) stock[good] = 0;
            return CopyPort(p, stock, cash: 10000000, householdCash: 10000000,
                facilities: Array.Empty<ScheduledFacilityConfiguration>());
        });
        world.CommissionMint(Owner);
        for (var day = 0; day < 4; day++) world.AdvanceDay();
        var before = world.Snapshot().TotalCash;
        world.MintSilver(Ship);
        for (var day = 0; day < 4; day++) world.AdvanceDay();
        var after = world.Snapshot();
        Assert.Equal(before + 1200000, after.TotalCash);
        Assert.Equal(1200000, after.Economy!.MintedCurrency);
        foreach (var port in after.Ports.Values)
        {
            var food = after.Towns[port.Id].Baskets[0];
            Assert.Equal(0, food.Met);
            Assert.Equal(0, food.Paid);
            Assert.Equal(food.Floor, food.StockGap);
            Assert.Equal(0, food.CashGap);
            Assert.Equal(0, port.Inventory["bread"]);
        }
    }
}
