using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;

namespace SaltAndLedger.Simulation.Tests;

public sealed class AdaptiveLogisticsTests
{
    private static ContentCatalog Content() => ContentLoader.Load(ContentLoaderTests.CanonicalJson());

    [Fact]
    public void ExactlySuppliedProfitableMillContinuesWhileAdditionalCapacityIsDiscouraged() =>
        AdaptiveLogisticsWitness.ExactMillSupply(Content());

    [Fact]
    public void ReplacementMarketPricesDoNotWriteDownCargoOrPermanentlyBlockViableTrade()
    {
        var restored = new List<string>();
        AdaptiveLogisticsWitness.Prices(Content(), VerifyContinuation(restored));
        Assert.Contains("older FIFO cargo in voyage", restored);
    }

    [Fact]
    public void AutonomousMultiStopCycleBeatsTheBestConnectionExecutesAndTrimsADecliningStop()
    {
        var restored = new List<string>();
        AdaptiveLogisticsWitness.MultiTown(Content(), VerifyContinuation(restored));
        Assert.Contains("multi-stop itinerary carrying physical cargo", restored);
    }

    [Fact]
    public void MixedCargoSurvivesANpcSaveDuringTheNextPhysicalVoyage()
    {
        var restored = new List<string>();
        AdaptiveLogisticsWitness.MixedCargo(Content(), VerifyContinuation(restored));
        Assert.Contains("mixed NPC cargo at sea", restored);
    }

    [Fact]
    public void IntegratedProductionUsesPaidCapitalPhysicalFreightAndADifferentSourceAfterDisruption()
    {
        var restored = new List<string>();
        AdaptiveLogisticsWitness.Integrated(Content(), VerifyContinuation(restored));
        Assert.Contains("paid integrated plant and dependent freight assignment", restored);
        Assert.Contains("integrated warehouse freight at sea", restored);
    }

    [Fact]
    public void ComplementaryProductionCanUseARecipeWithMultipleOutputs()
    {
        var data = JObject.Parse(ContentLoaderTests.CanonicalJson());
        var recipe = data["recipes"]!.Single(row => (string?)row["id"] == "harvest_grain");
        ((JArray)recipe["outputs"]!).Add(new JObject { ["goodId"] = "planks", ["quantity"] = 1 });
        AdaptiveLogisticsWitness.IntegratedProductionWithSecondaryOutput(ContentLoader.Load(data.ToString()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InUseVesselReallocationPricesIncumbentProfitAndSwitchingCosts(bool significant)
    {
        var restored = new List<string>();
        AdaptiveLogisticsWitness.Reassignment(Content(), significant, VerifyContinuation(restored));
        if (significant) Assert.Contains("pending reassignment while incumbent route retains its ship", restored);
        else Assert.Empty(restored);
    }

    private static Func<RegionalWorldState, Func<RegionalWorldState>, string, RegionalWorldState> VerifyContinuation(List<string> checkedStates) =>
        (active, fixture, description) =>
        {
            var restored = fixture();
            var state = active.CaptureSave();
            if (description == "multi-stop itinerary carrying physical cargo")
            {
                var invalid = active.CaptureSave();
                var policy = invalid.Ships.Single(s => s.Id == AdaptiveLogisticsWitness.Trader).Itinerary!;
                var sale = policy.Stops.SelectMany(stop => stop.Commands).First(c => c.Kind == (int)CargoItineraryCommandKind.SellToMarket);
                sale.ProtectCostBasis = false;
                var original = restored.Snapshot();
                Assert.Throws<WorldSaveException>(() => restored.RestoreSave(invalid));
                Assert.Same(original, restored.Snapshot());
            }
            restored.RestoreSave(state);
            Assert.Equal(RunDiagnosticReport.StateFingerprint(active.Snapshot()), RunDiagnosticReport.StateFingerprint(restored.Snapshot()));
            for (var day = 0; day < 5; day++)
            {
                var expected = active.AdvanceDay();
                var resumed = restored.AdvanceDay();
                Assert.Equal(RunDiagnosticReport.StateFingerprint(expected.After), RunDiagnosticReport.StateFingerprint(resumed.After));
                Assert.Equal(JsonConvert.SerializeObject(expected.EconomicEvents), JsonConvert.SerializeObject(resumed.EconomicEvents));
            }
            var checkpoint = fixture();
            checkpoint.RestoreSave(state);
            checkedStates.Add(description);
            return checkpoint;
        };
}
