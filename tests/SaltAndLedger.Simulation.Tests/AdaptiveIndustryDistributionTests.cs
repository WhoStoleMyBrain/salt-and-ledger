using System.Linq;
using SaltAndLedger.Simulation;
using Xunit;

namespace SaltAndLedger.Simulation.Tests;

public sealed class AdaptiveIndustryDistributionTests
{
    [Fact]
    public void StructuralDemandFundsProductionAndPhysicalExportAcrossDistinctEligibleTowns()
    {
        var content = ContentLoader.Load(ContentLoaderTests.CanonicalJson());
        var world = AdaptiveCompanyWitness.RemoteProductionWorld(content);
        RegionalWorldState? resumed = null;
        var physicalTransfers = 0;
        var delivered = 0;
        for (var day = 0; day < 34; day++)
        {
            var result = world.AdvanceDay();
            physicalTransfers += result.Transfers.Count(transfer => transfer.Outcome == TransferOutcome.Transferred);
            delivered += result.Trades.Count(trade => trade.OwnerId != WorldIds.PlayerOwnerId && trade.PortId == "market" &&
                trade.Trade.Direction == TradeDirection.Sell && trade.Trade.Outcome == TradeOutcome.Traded);
            if (resumed != null)
            {
                resumed.AdvanceDay();
                Assert.Equal(RunDiagnosticReport.StateFingerprint(result.After),
                    RunDiagnosticReport.StateFingerprint(resumed.Snapshot()));
            }
            else if (result.After.Ships.Values.Any(ship => ship.IndustrialPolicy != null && ship.CargoUnits > 0))
            {
                resumed = AdaptiveCompanyWitness.RemoteProductionWorld(content);
                resumed.RestoreSave(world.CaptureSave());
                Assert.Equal(RunDiagnosticReport.StateFingerprint(result.After),
                    RunDiagnosticReport.StateFingerprint(resumed.Snapshot()));
            }
        }
        var snapshot = world.Snapshot();
        var site = Assert.Single(snapshot.PrivateFacilities.Values);
        var company = snapshot.Companies[site.OwnerId];
        var factory = Assert.Single(company.Npc!.Businesses, business => business.Kind == NpcBusinessKind.Industry);
        var distribution = Assert.Single(company.Npc.Businesses, business => business.Kind == NpcBusinessKind.Distribution);
        Assert.False(site.IsStarterGrant);
        Assert.Equal("origin", site.PortId);
        Assert.Equal("market", distribution.DestinationPortId);
        Assert.Equal(site.Id, distribution.LinkedFacilityId);
        Assert.NotNull(resumed);
        Assert.True(delivered > 0 && physicalTransfers >= delivered && site.BatchesProduced > 0);
        Assert.Equal(snapshot.Accounting.Companies[company.Id].OperatingSurplusAfterExpenses, factory.RealizedProfit);
        Assert.Equal(0L, distribution.RealizedProfit);
    }
}
