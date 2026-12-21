using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;
using Xunit.Abstractions;
using static SaltAndLedger.Simulation.Tests.OpportunityTestWorld;

namespace SaltAndLedger.Simulation.Tests;

public sealed class OpportunityWitnessTests
{
    private readonly ITestOutputHelper output;
    public OpportunityWitnessTests(ITestOutputHelper output) { this.output = output; }

    [Fact]
    public void CompetingCargoTenderFundsPermanentPublicIndustryWithExactContinuationAtEveryStep()
    {
        var world = Create(configuration: Configuration(json =>
        {
            DailyFixture.Supply(json);
            DailyFixture.Supply(json, "hemp", "grain", "logs", "iron_ore", "clay");
            json["startingInventories"]!["bread"] = new JObject { ["min"] = 30, ["max"] = 30 };
            json["startingInventories"]!["planks"] = new JObject { ["min"] = 20, ["max"] = 20 };
        }));
        var initialCash = world.Snapshot().TotalCash;
        var restored = Reload(world);
        var alternatives = world.Snapshot().Opportunities!.Entries.Where(entry => entry.ExclusiveGroupId != null)
            .GroupBy(entry => entry.ExclusiveGroupId).First(group => group.Count() >= 2).ToArray();
        var chosen = alternatives.OrderBy(entry => entry.RewardKind == OpportunityRewardKind.CommercialPrivilege ? 0 : 1)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal).First();
        Assert.Single(alternatives.Select(entry => entry.GoodId).Distinct());
        Assert.True(alternatives.Sum(entry => (long)entry.RequiredQuantity) > world.Snapshot().Ships[Ship].CargoCapacity,
            "The two overlapping commitments must exceed the existing ship's single hold.");
        Apply(current => current.AcceptOpportunity(Owner, chosen.Id));
        Assert.All(alternatives.Where(entry => entry.Id != chosen.Id), entry =>
            Assert.Equal(OpportunityStatus.Withdrawn, Entry(entry.Id).Status));

        var origin = world.Snapshot().Ships[Ship].DockedPortId!;
        var source = world.Snapshot().Ports.Values.Where(port => port.Id != chosen.PortId && port.Inventory[chosen.GoodId] >= chosen.RequiredQuantity)
            .OrderBy(port => Distance(origin, port.Id) + Distance(port.Id, chosen.PortId)).ThenBy(port => port.Id, StringComparer.Ordinal).First();
        SailTogether(source.Id);
        Apply(current => Assert.Equal(TradeOutcome.Traded, Assert.Single(current.ExecuteTrade(Ship, source.Id,
            new TradeCommand(TradeDirection.Buy, chosen.GoodId, chosen.RequiredQuantity)).Trades).Trade.Outcome));
        Assert.Equal(chosen.RequiredQuantity, world.Snapshot().Ships[Ship].Cargo[chosen.GoodId]);
        SailTogether(chosen.PortId);
        for (var cycle = 0; cycle < chosen.WindowCount; cycle++)
        {
            Assert.Equal(cycle, Entry(chosen.Id).WindowIndex);
            Apply(current => current.DeliverContract(Ship, chosen.Id, chosen.RequiredQuantity / chosen.WindowCount));
            Assert.Equal((cycle + 1) * chosen.RequiredQuantity / chosen.WindowCount, Entry(chosen.Id).DeliveredQuantity);
            if (cycle + 1 == chosen.WindowCount) break;
            var boundary = Entry(chosen.Id).CurrentWindowDeadlineDay;
            while (world.Snapshot().Day <= boundary) Apply(current => current.AdvanceDay());
        }
        Assert.Equal(OpportunityStatus.Succeeded, Entry(chosen.Id).Status);
        Assert.Equal(chosen.FundingRequired, Entry(chosen.Id).PaidCash);
        Assert.Equal(0, world.Snapshot().Ships[Ship].CargoUnits);

        var project = world.Snapshot().Opportunities!.Entries.Where(entry => entry.Kind == OpportunityKind.PublicIndustryCommission && entry.Status == OpportunityStatus.Available)
            .OrderBy(entry => Content().ForExpandingEconomy().GetRecipe(world.Snapshot().IndustryBlueprints[entry.BlueprintId!].RecipeId).Inputs.Count)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal).First();
        var blueprint = world.Snapshot().IndustryBlueprints[project.BlueprintId!];
        var recipe = Content().ForExpandingEconomy().GetRecipe(blueprint.RecipeId);
        Assert.NotEmpty(recipe.Outputs);
        var countBefore = world.Snapshot().Ports[project.PortId].Facilities.Count;
        Apply(current => current.AcceptOpportunity(Owner, project.Id));
        SailTogether(project.PortId);
        var firstQuantity = EconomicUnits.FromWhole(1);
        Apply(current => Assert.Equal(TradeOutcome.Traded, Assert.Single(current.ExecuteTrade(Ship, project.PortId,
            new TradeCommand(TradeDirection.Buy, project.GoodId, firstQuantity)).Trades).Trade.Outcome));
        var firstCash = project.RequiredCash / 2;
        Apply(current => current.ContributeProject(Owner, project.Id, Ship, firstQuantity, firstCash));
        Assert.Equal(OpportunityStatus.Active, Entry(project.Id).Status);
        Assert.Equal(countBefore, world.Snapshot().Ports[project.PortId].Facilities.Count);
        restored = Reload(world);
        foreach (var line in project.Bill!.Materials)
        {
            var n = line.Quantity - Entry(project.Id).Delivered(line.GoodId);
            if (n == 0) continue;
            var cash = project.RequiredCash - Entry(project.Id).ContributedCash;
            Apply(current => Assert.Equal(TradeOutcome.Traded, current.ExecuteTrade(Ship, project.PortId,
                new TradeCommand(TradeDirection.Buy, line.GoodId, n)).Trades.Single().Trade.Outcome));
            Apply(current => current.ContributeProject(Owner, project.Id, Ship, n, cash));
            Assert.Equal(line.Quantity, Entry(project.Id).Delivered(line.GoodId));
        }
        var completed = world.Snapshot();
        Assert.Equal(OpportunityStatus.Succeeded, Entry(project.Id).Status);
        Assert.Equal(countBefore + 1, completed.Ports[project.PortId].Facilities.Count);
        Assert.Equal(0, completed.Ships[Ship].CargoUnits);
        Assert.Empty(completed.PrivateFacilities);
        Assert.Single(completed.Ports[project.PortId].Facilities, facility => facility.Configuration.Instance.Id == project.FacilityId);
        var good = recipe.Outputs.Single().GoodId;
        var beforeOutput = completed.Ports[project.PortId].Inventory[good];
        var beforeWages = completed.Ports[project.PortId].City!.TotalWagesReceived;
        RegionalResult? production = null;
        for (var day = 0; day < blueprint.IntervalDays; day++)
            Apply(current =>
            {
                var result = current.AdvanceDay();
                if (ReferenceEquals(current, world)) production = result;
            });
        Assert.NotNull(production);
        Assert.Contains(production!.Production, batch => batch.FacilityId == project.FacilityId && batch.Outcome == ScheduledProductionOutcome.Produced);
        var changes = production.Production.Where(p => p.PortId == project.PortId).SelectMany(p => p.Changes);
        var used = production.Consumption.Where(c => c.PortId == project.PortId && c.GoodId == good).Sum(c => c.ConsumedQuantity);
        Assert.Equal(beforeOutput + changes.Where(c => c.GoodId == good).Sum(c => c.Delta) - used,
            world.Snapshot().Ports[project.PortId].Inventory[good]);
        var wage = world.Snapshot().Sites[project.FacilityId!].Wage;
        Assert.True(wage > 0);
        Assert.True(world.Snapshot().Ports[project.PortId].City!.TotalWagesReceived >= beforeWages + wage);
        output.WriteLine(JsonConvert.SerializeObject(new
        {
            alternatives = alternatives.Select(entry => new { entry.Id, entry.PortId, entry.GoodId, entry.RequiredQuantity, entry.FundingRequired, entry.RewardKind }),
            chosen = Entry(chosen.Id), source = source.Id,
            publicProject = Entry(project.Id), blueprint.RecipeId,
            publicOutputBefore = beforeOutput, publicOutputAfter = world.Snapshot().Ports[project.PortId].Inventory[good],
            world.Snapshot().Day, moneyConserved = world.Snapshot().TotalCash == initialCash,
            exactContinuation = WorldSaveCodec.Save(world) == WorldSaveCodec.Save(restored)
        }, Formatting.Indented));

        OpportunitySnapshot Entry(string id) => world.Snapshot().Opportunities!.Entries.Single(entry => entry.Id == id);
        int Distance(string from, string to) => from == to ? 0 : SeaNavigation.FindPath(world.Snapshot().Routes, from, to, world.Snapshot().Ships[Ship].Configuration.Speed).DurationDays;
        void Apply(Action<RegionalWorldState> command)
        {
            command(world); command(restored);
            Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(restored));
            Audit(world.Snapshot(), initialCash);
        }
        void SailTogether(string port)
        {
            if (world.Snapshot().Ships[Ship].DockedPortId == port) return;
            Apply(current => current.Depart(Ship, port));
            restored = Reload(world);
            while (world.Snapshot().Ships[Ship].DockedPortId == null) Apply(current => current.AdvanceDay());
        }
    }
}
