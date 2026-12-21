using System.Linq;
using SaltAndLedger.Simulation;
using Xunit;
using Xunit.Abstractions;
using static SaltAndLedger.Simulation.Tests.OpportunityTestWorld;

namespace SaltAndLedger.Simulation.Tests;

public sealed class Milestone35ReviewTests(ITestOutputHelper log)
{
    private const int Unit = EconomicUnits.QuantityScale;

    private static CargoItineraryPolicy AtDock(RegionalWorldState world, params CargoItineraryCommand[] commands)
    {
        var state = world.Snapshot();
        var dock = state.Ships[Ship].DockedPortId!;
        return new CargoItineraryPolicy("contract_route", new[]
        {
            new CargoItineraryStop(dock, commands),
            new CargoItineraryStop(state.Ports.Keys.First(port => port != dock), new[]
            { new CargoItineraryCommand(CargoItineraryCommandKind.SellToMarket, "silver", Unit) })
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NormalMerchant42CanReloadAfterFirstLineOfABill(bool automate)
    {
        var world = RunScenario.Create(Content(), new RunIdentity(null, RunScenario.MerchantCharter, seed: 42));
        var state = world.Snapshot();
        var offer = state.Opportunities!.Entries.First(o => o.BillId == "order_agricultural_recovery");
        var dock = state.Ships[Ship].DockedPortId!;
        var units = offer.RemainingQuantity;
        Assert.Equal("grain", offer.GoodId);
        Assert.Equal(8 * Unit, units);
        world.AcceptOpportunity(Owner, offer.Id);
        Buy(world, dock, "grain", units);
        Sail(world, offer.PortId);
        log.WriteLine($"{state.Ports[dock].Name} to {state.Ports[offer.PortId].Name} on D{world.Snapshot().Day}");
        var action = new CargoItineraryCommand(CargoItineraryCommandKind.DeliverContract,
            "grain", units, contractId: offer.Id);
        world.ConfigureItinerary(Ship, AtDock(world, action), automate);
        Reload(world); // The same route is valid and round-trips before the first delivery.
        if (automate) world.RunAutomation(Ship);
        else world.DeliverContract(Ship, offer.Id, units);
        var after = world.Snapshot();
        Assert.Equal("tools", after.Opportunities!.Entries.Single(o => o.Id == offer.Id).GoodId);
        Assert.Equal(0, after.Ships[Ship].Cargo["grain"]);
        Reload(world); // The same route must remain loadable after the line changes.
    }

    [Fact]
    public void AGrainOrderCannotDeliverTools()
    {
        // Controlled stock allows both goods on the same ship. Normal trading and accounting apply.
        var config = Configuration(json => DailyFixture.Supply(json, "grain", "tools"));
        var world = Create(seed: 42, configuration: config, model: SettlementModel.C);
        var offer = world.Snapshot().Opportunities!.Entries.First(o => o.BillId == "order_agricultural_recovery");
        var id = offer.Id;
        var units = offer.RemainingQuantity;
        world.AcceptOpportunity(Owner, id);
        Buy(world, offer.PortId, "grain", units);
        world.ConfigureItinerary(Ship, AtDock(world, new CargoItineraryCommand(
            CargoItineraryCommandKind.DeliverContract, "grain", units, shortagePolicy: CargoItineraryShortagePolicy.Wait, contractId: id)), false);
        world.DeliverContract(Ship, id, units);
        Assert.Equal("tools", world.Snapshot().Opportunities!.Entries.Single(o => o.Id == id).GoodId);
        Buy(world, offer.PortId, "grain", Unit);
        Buy(world, offer.PortId, "tools", Unit);
        world.SetAutomationEnabled(Ship, true);
        var before = world.Snapshot();
        var preview = CargoItineraryEvaluator.Evaluate(before, Ship);
        log.WriteLine(preview.Reason);
        var after = world.RunAutomation(Ship, 1).After;
        foreach (var good in new[] { "grain", "tools" })
            log.WriteLine($"{good} in subunits {before.Ships[Ship].Cargo[good]} -> {after.Ships[Ship].Cargo[good]}");
        Assert.Equal(Unit, after.Ships[Ship].Cargo["tools"]);
        Assert.Equal(Unit, after.Ships[Ship].Cargo["grain"]);
        Assert.Equal(before.Companies[Owner].Cash, after.Companies[Owner].Cash);
        Assert.Equal(CargoItineraryDecisionKind.Skip, preview.Kind);
        Reload(world);
    }

    [Fact]
    public void ExplicitlySkippedRetiredContractRoundTripsImmediately()
    {
        // Same retired ID and two operations as ContractItineraryTests.EndedContractWaitOrder...
        var world = Create(configuration: Configuration(json => DailyFixture.Supply(json, "planks", "tools", "bricks")));
        world.ConfigureItinerary(Ship, AtDock(world,
            new CargoItineraryCommand(CargoItineraryCommandKind.BuyFromMarket, "planks", Unit),
            new CargoItineraryCommand(CargoItineraryCommandKind.DeliverContract, "planks", Unit,
                shortagePolicy: CargoItineraryShortagePolicy.Wait, contractId: "retired_contract")), true);
        world.RunAutomation(Ship, 1);
        var ship = world.RunAutomation(Ship, 1).After.Ships[Ship];
        Assert.Equal(CargoItineraryDecisionKind.Skip, ship.ItineraryProgress!.LastDecision);
        Assert.Equal(CargoItineraryBlockReason.ContractUnavailable, ship.ItineraryProgress.LastReason);
        Assert.Equal(2, ship.ItineraryProgress.OperationsUsed);
        Assert.Equal(Unit, ship.Cargo["planks"]);
        Reload(world); // Save while Skip is still the last decision, before editing the route.
    }
}
