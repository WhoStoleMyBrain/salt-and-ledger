using SaltAndLedger.Simulation;
using Xunit;

namespace SaltAndLedger.Simulation.Tests;

public sealed class AdaptiveCompanyWitnessTests
{
    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    [InlineData('C')]
    [InlineData('D')]
    [InlineData('E')]
    [InlineData('F')]
    [InlineData('G')]
    [InlineData('H')]
    public void AutonomousBehaviorAndAccountingInControlledEconomies(char witness)
    {
        AdaptiveCompanyWitness.Observe(ContentLoader.Load(ContentLoaderTests.CanonicalJson()), witness);
    }

    [Fact]
    public void ComparablePlayerAndNpcAutomationAlternateDeterministically() =>
        AdaptiveCompanyWitness.FairCommercialOrder(ContentLoader.Load(ContentLoaderTests.CanonicalJson()));

    [Fact]
    public void RiskAndWeightedChoiceAffectActualCommitments() =>
        AdaptiveCompanyWitness.PersonalityAndSelection(ContentLoader.Load(ContentLoaderTests.CanonicalJson()));

    [Fact]
    public void FactorySuspendsAndRecoversAfterHouseholdsAbsorbRealStockSurplus() =>
        AdaptiveCompanyWitness.ProductionSuspensionAndRecovery(ContentLoader.Load(ContentLoaderTests.CanonicalJson()));
}
