using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;
using static SaltAndLedger.Simulation.Tests.OpportunityTestWorld;

namespace SaltAndLedger.Simulation.Tests;

public sealed class Economy35IntegrationTests
{
    private const int Unit = EconomicUnits.QuantityScale;

    [Fact]
    public void WholeShipmentCombinesTwoRealLotsOnceAcrossReloadAndDeparture()
    {
        var world = RunScenario.Create(Content(), new RunIdentity(null, RunScenario.IndustrialCharter, seed: 42,
            generationConfiguration: DailyFixture.Stocked("grain"), model: SettlementModel.A));
        var dock = world.Snapshot().Ships[Ship].DockedPortId!;
        var target = world.Snapshot().Ports.Keys.First(p => p != dock);
        var paid = world.ExecuteWarehouseTrade(Owner, RunScenario.StarterBakery,
            new TradeCommand(TradeDirection.Buy, "grain", 8000)).WarehouseTrades.Single().Trade;
        Assert.Equal(TradeOutcome.Traded, paid.Outcome);
        var policy = new CargoItineraryPolicy("paid_top_up", new[]
        {
            new CargoItineraryStop(dock, new[] { new CargoItineraryCommand(CargoItineraryCommandKind.LoadWithMarketTopUp,
                "grain", 2 * Unit, 2 * Unit, marginalPriceLimit: 30, cashReserve: 10 * Unit) }),
            new CargoItineraryStop(target, new[] { new CargoItineraryCommand(CargoItineraryCommandKind.SellToMarket, "grain", 2 * Unit) })
        });
        world.ConfigureItinerary(Ship, policy, true);
        var before = world.Snapshot();
        var quote = CargoItineraryEvaluator.Evaluate(before, Ship).Load!;
        Assert.Equal((8000, 12000), (quote.PrivateQuantity, quote.MarketQuantity));
        Assert.Same(before, world.Snapshot());
        var copy = Reload(world);
        foreach (var run in new[] { world, copy })
        {
            run.RunAutomation(Ship, 1);
            var after = run.Snapshot();
            Assert.Equal(2 * Unit, after.Ships[Ship].Cargo["grain"]);
            Assert.Equal(1, after.Ships[Ship].ItineraryProgress!.OperationsUsed);
            Assert.Equal(before.Ports[dock].Inventory["grain"] - 12000, after.Ports[dock].Inventory["grain"]);
            Assert.Equal(before.Companies[Owner].Cash - quote.Cost, after.Companies[Owner].Cash);
            var manifest = after.Accounting.Stores["ship:" + Ship];
            Assert.Equal(2, manifest.Goods["grain"].Lots.Count);
            Assert.Equal(paid.ExecutedAmount + quote.Cost, manifest.TotalCostBasis);
            Audit(after, before.TotalCash);
        }
        Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(copy));
        copy = Reload(copy);
        copy.RunAutomation(Ship, 1);
        Assert.Null(copy.Snapshot().Ships[Ship].DockedPortId);
        Assert.Equal(2, copy.Snapshot().Ships[Ship].ItineraryProgress!.OperationsUsed);
        Assert.Equal(world.Snapshot().Companies[Owner].Cash, copy.Snapshot().Companies[Owner].Cash);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FundedMultiLineOrderReleasesOnlyTheUnpaidEscrowOnExpiry(bool finish)
    {
        var world = Create(configuration: Configuration(json =>
        {
            DailyFixture.Supply(json, "grain", "logs", "tools");
            json["startingInventories"]!["grain"] = new JObject { ["min"] = 60, ["max"] = 60 };
        }));
        var initial = world.Snapshot();
        OpportunitySnapshot Lot() => world.Snapshot().Opportunities!.Entries.Single(e =>
            e.BillId == "order_agricultural_recovery" && e.CreatedDay == 0);
        var offer = Lot();
        Assert.Equal(508 * Unit, offer.FundingRequired);
        world.AcceptOpportunity(Owner, offer.Id, initial);
        Assert.Equal(692 * Unit, world.Snapshot().Economy!.ExternalCash);
        Sail(world, offer.PortId);
        foreach (var line in offer.Bill!.Materials)
        {
            var n = finish ? line.Quantity : Unit;
            Assert.Equal(line.GoodId, Lot().GoodId);
            Buy(world, offer.PortId, line.GoodId, n);
            var loaded = world.Snapshot();
            world.DeliverContract(Ship, offer.Id, n, loaded);
            Assert.Equal(loaded.Ports[offer.PortId].Inventory[line.GoodId] + n,
                world.Snapshot().Ports[offer.PortId].Inventory[line.GoodId]);
            Assert.Equal(0, world.Snapshot().Ships[Ship].Cargo[line.GoodId]);
            Assert.Equal(offer.FundingRequired, Lot().PaidCash + Lot().ReservedCash);
            Audit(world.Snapshot(), initial.TotalCash);
            world = Reload(world);
            if (!finish) break;
        }
        if (!finish) while (world.Snapshot().Day <= offer.DeadlineDay) world.AdvanceDay();
        var settled = Lot();
        Assert.Equal(finish ? OpportunityStatus.Succeeded : OpportunityStatus.Failed, settled.Status);
        Assert.Equal((finish ? 508 : 12) * Unit, settled.PaidCash);
        Assert.Equal((finish ? 67 : 0) * Unit, world.Snapshot().Opportunities!.CumulativeRewards);
        Assert.Equal(0, settled.ReservedCash);
        Assert.Equal(1200 * Unit - settled.PaidCash, world.Snapshot().Economy!.ExternalCash);
        Audit(world.Snapshot(), initial.TotalCash);
        Reload(world);
    }
}
