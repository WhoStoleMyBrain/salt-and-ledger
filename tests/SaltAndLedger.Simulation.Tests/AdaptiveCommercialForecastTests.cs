using System.Linq;
using SaltAndLedger.Simulation;
using Xunit;

namespace SaltAndLedger.Simulation.Tests;

public sealed class AdaptiveCommercialForecastTests
{
    [Fact]
    public void ShipmentUsesWholeCargoAndStopsBeforeUnprofitableMarginalEdges()
    {
        const string good = "grain";
        var buy = new MarketQuote(good, new InventoryPricing(InventoryPricingModel.Linear, 20, 100, 10, 1, 100, 0));
        var sell = new MarketQuote(good, new InventoryPricing(InventoryPricingModel.Linear, 13, 100, 20, 1, 100, 0));
        const int source = 100;
        const int destination = 0;
        const int step = 10;
        const int capacityInLots = 10;

        var lotCount = RegionalWorldState.LargestAvailableShipment(buy, sell, source, destination,
            step, capacityInLots, 10_000, 10_000, CirculationConfiguration.FeeDenominator);
        Assert.Equal(4, lotCount);
        var larger = (lotCount + 1) * step;
        var bulkBuy = buy.Price(new TradeCommand(TradeDirection.Buy, good, larger), source);
        var bulkSale = sell.Price(new TradeCommand(TradeDirection.Sell, good, larger), destination);
        Assert.True(bulkBuy.FirstMarginalPrice < bulkSale.FirstMarginalPrice);
        Assert.True(bulkBuy.LastMarginalPrice > bulkSale.LastMarginalPrice);

        var threeLots = 3 * step;
        var thirdPurchase = buy.Price(new TradeCommand(TradeDirection.Buy, good, threeLots), source).TotalAmount;
        var thirdSale = sell.Price(new TradeCommand(TradeDirection.Sell, good, threeLots), destination).TotalAmount;
        Assert.Equal(3, RegionalWorldState.LargestAvailableShipment(buy, sell, source, destination,
            step, capacityInLots, thirdPurchase, thirdSale, CirculationConfiguration.FeeDenominator));
        Assert.Equal(2, RegionalWorldState.LargestAvailableShipment(buy, sell, source, destination,
            step, capacityInLots, thirdPurchase - 1, thirdSale, CirculationConfiguration.FeeDenominator));
        Assert.Equal(2, RegionalWorldState.LargestAvailableShipment(buy, sell, source, destination,
            step, capacityInLots, thirdPurchase, thirdSale - 1, CirculationConfiguration.FeeDenominator));
    }

    [Fact]
    public void StrongRecentPricesAndStockNeedLongerEvidenceAndFundedFlowsForRecurringShipping()
    {
        var content = ContentLoader.Load(ContentLoaderTests.CanonicalJson());
        var world = RunScenario.Create(content, new RunIdentity(null, RunScenario.MerchantCharter, model: SettlementModel.A)).Snapshot();
        var source = world.Ports.Values.First();
        var destination = world.Ports.Values.Skip(1).First();
        var settings = new NpcGenerationSettings(shortObservationDays: 4, mediumObservationDays: 8,
            longObservationDays: 24);
        const string good = "grain";

        (RegionalCommodityEconomy Source, RegionalCommodityEconomy Destination) Observations(bool temporary)
        {
            var history = RegionalEconomicHistory.Start(world.Ports.Values, 0);
            for (var day = 1; day <= settings.LongObservationDays; day++)
            {
                var favorable = !temporary || day > 20;
                var rows = history.NewRows();
                for (var index = 0; index < rows.Length; index++) rows[index] = new long[EconomicObservation.Count];
                var outbound = rows[history.Index(source.Id, good)];
                outbound[EconomicObservation.Stock] = EconomicUnits.FromWhole(20);
                outbound[EconomicObservation.Ask] = favorable ? 5 : 30;
                var inbound = rows[history.Index(destination.Id, good)];
                inbound[EconomicObservation.Bid] = favorable ? 30 : 20;
                history = history.CloseDay(day, settings.LongObservationDays, rows);
            }
            return (new RegionalCommodityEconomy(source, source.Quotes[good], history, settings),
                new RegionalCommodityEconomy(destination, destination.Quotes[good], history, settings));
        }

        var anomaly = Observations(true);
        Assert.True(anomaly.Source.Medium.AverageAsk < anomaly.Destination.Medium.AverageBid);
        Assert.True(anomaly.Source.Long.AverageAsk > anomaly.Destination.Long.AverageBid);
        Assert.False(RegionalWorldState.IsRecurringCommercialFlow(anomaly.Source, anomaly.Destination, settings, 5, 3));

        var lasting = Observations(false);
        Assert.False(RegionalWorldState.IsRecurringCommercialFlow(lasting.Source, lasting.Destination, settings, 0, 3));
        Assert.False(RegionalWorldState.IsRecurringCommercialFlow(lasting.Source, lasting.Destination, settings, 5, 0));
        Assert.True(RegionalWorldState.IsRecurringCommercialFlow(lasting.Source, lasting.Destination, settings, 5, 3));
    }

    [Fact]
    public void PendingShippingConsumesDistinctSourceAndDestinationCapacity()
    {
        Assert.Equal(6m, RegionalWorldState.RemainingCommercialFlow(10, 8, 3, 2));
        Assert.Equal(0m, RegionalWorldState.RemainingCommercialFlow(10, 8, 0, 8));
        Assert.Equal(0m, RegionalWorldState.RemainingCommercialFlow(10, 8, 11, 0));
        Assert.Equal(1m, RegionalWorldState.RemainingCommercialFlow(10, 8, 9, 6));
    }
}
