using System;
using System.Diagnostics;
using System.Linq;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;

namespace SaltAndLedger.Simulation.Tests;

public sealed class WorldGenerationConfigurationTests
{
    private static JObject Default() => JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
    private static WorldGenerationConfiguration Change(Action<JObject> edit)
    { var json = Default(); edit(json); return WorldGenerationConfiguration.Parse(json.ToString()); }

    [Fact]
    public void DefaultsRoundTripCanonicallyAndCollectionsAreImmutable()
    {
        var config = WorldGenerationConfiguration.Default;
        Assert.Equal(8, config.TownCount.Min); Assert.Equal(12, config.TownCount.Max);
        Assert.Equal(720, config.DeadlineDays); Assert.Equal(3, config.FleetLimit);
        Assert.True(config.EnforceProductionSeparation); Assert.True(config.RequireSupplyChains);
        Assert.Equal(config.ToJson(), WorldGenerationConfiguration.Parse(config.ToJson()).ToJson());
        Assert.Equal(config.Fingerprint, WorldGenerationConfiguration.Parse(config.ToJson()).Fingerprint);
        Assert.Throws<NotSupportedException>(() => ((System.Collections.Generic.IList<string>)config.EnabledGoods).Clear());
        Assert.Throws<NotSupportedException>(() => ((System.Collections.Generic.IDictionary<string, GenerationRange>)config.StartingInventories).Clear());
    }

    [Theory]
    [InlineData("enforceProductionSeparation")]
    [InlineData("requireSupplyChains")]
    [InlineData("enabledGoods")]
    [InlineData("townCount")]
    [InlineData("industries")]
    [InlineData("startingInventories")]
    [InlineData("population")]
    public void MissingRequiredFieldsDoNotSilentlyRelaxConstraints(string property)
    {
        var root = Default(); root.Remove(property);
        Assert.Throws<WorldGenerationException>(() => WorldGenerationConfiguration.Parse(root.ToString()));
    }

    [Fact]
    public void OpportunityLimitsAreCanonicalBoundedAndStrictlyTyped()
    {
        Assert.Equal(3, WorldGenerationConfiguration.Default.Opportunities.ActiveContractLimit);
        Assert.Equal(8, WorldGenerationConfiguration.Default.Opportunities.MaximumAvailableContracts);
        var omitted = Change(root => root.Remove("opportunities"));
        Assert.Equal(WorldGenerationConfiguration.Default.ToJson(), omitted.ToJson());
        var empty = Change(root => root["opportunities"] = new JObject());
        Assert.Equal(omitted.ToJson(), empty.ToJson());
        var partial = Change(root => root["opportunities"] = new JObject { ["activeContractLimit"] = 1 });
        var customized = Change(root => root["opportunities"]!["activeContractLimit"] = 1);
        Assert.Equal(customized.ToJson(), partial.ToJson());
        Assert.Equal(customized.Fingerprint, partial.Fingerprint);
        Assert.NotEqual(omitted.Fingerprint, customized.Fingerprint);
        Assert.Equal(1, WorldGenerationConfiguration.Parse(customized.ToJson()).Opportunities.ActiveContractLimit);
        foreach (var pair in new[] { ("activeContractLimit", 0), ("activeContractLimit", 9),
            ("maximumAvailableContracts", 17), ("generationIntervalDays", 0),
            ("offerLifetimeDays", 366), ("historyLimit", 129), ("unknown", 1) })
            Assert.Throws<WorldGenerationException>(() => Change(root => root["opportunities"]![pair.Item1] = pair.Item2));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["opportunities"]!["activeContractLimit"] = 3.0));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["opportunities"] = JValue.CreateNull()));
    }

    [Fact]
    public void AdaptiveCompanySettingsUseCanonicalDefaultsAndRejectInvalidRanges()
    {
        var defaults = WorldGenerationConfiguration.Default;
        var omitted = Change(root => root["npc"] = new JObject());
        Assert.Equal(defaults.ToJson(), omitted.ToJson());
        Assert.Equal(new[] { 8, 24, 60 }, new[] { defaults.Npc.ShortObservationDays, defaults.Npc.MediumObservationDays,
            defaults.Npc.LongObservationDays });
        foreach (var pair in new[] { ("shortObservationDays", 25), ("mediumObservationDays", 60), ("reservationDays", 0),
            ("candidateLimit", 129), ("planningStaggerDays", 61), ("establishedCompanyPercent", 100), ("initialSiteStockBatches", 13) })
            Assert.Throws<WorldGenerationException>(() => Change(root => root["npc"]![pair.Item1] = pair.Item2));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["npc"]!["riskTolerance"]!["min"] = 90));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["npc"]!["profitWeight"] = 100.0));
        Assert.Throws<WorldGenerationException>(() => Change(root =>
        {
            var npc = root["npc"]!;
            npc["maximumCount"] = 128; npc["maximumShips"] = 1; npc["maximumIndustries"] = 8;
        }));
        var customized = Change(root => root["npc"]!["riskTolerance"] = new JObject { ["min"] = 10, ["max"] = 10 });
        Assert.NotEqual(defaults.Fingerprint, customized.Fingerprint);
    }

    [Fact]
    public void EstablishedEndowmentsUseEligibleSitesPhysicalStockAndOneFiniteCashAccount()
    {
        var config = Change(root =>
        {
            var npc = root["npc"]!;
            npc["minimumCount"] = 3; npc["maximumCount"] = 3;
            npc["establishedCompanyPercent"] = 100; npc["investorCompanyPercent"] = 0;
            npc["merchantWeight"] = 40; npc["industrialWeight"] = 40; npc["diversifiedWeight"] = 40;
            npc["establishedSiteLimit"] = 2;
            npc["startingCash"] = new JObject { ["min"] = 1000, ["max"] = 1000 };
            npc["riskTolerance"] = new JObject { ["min"] = 12, ["max"] = 12 };
        });
        var content = ContentLoader.Load(ContentLoaderTests.CanonicalJson());
        var identity = new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, generationConfiguration: config);
        var world = ExpandingEconomyScenario.Create(content, identity);
        var snapshot = world.Snapshot();
        var replay = ExpandingEconomyScenario.Create(content, identity, reverseConfiguration: true);
        Assert.Equal(WorldSaveCodec.Fingerprint(snapshot), WorldSaveCodec.Fingerprint(replay.Snapshot()));
        var companies = snapshot.Companies.Values.Where(company => company.Npc != null).ToArray();
        Assert.Equal(3, companies.Length);
        Assert.Equal(3, companies.Select(company => company.Npc!.Profile).Distinct().Count());
        Assert.All(companies, company =>
        {
            Assert.Equal(12, company.Npc!.Personality.RiskTolerance);
            Assert.Equal(EconomicUnits.Coins(550), company.Cash);
            Assert.Equal(company.Cash, snapshot.Accounting.Companies[company.Id].InitialCash);
            Assert.Equal(0, snapshot.Accounting.Companies[company.Id].ConstructionExpenditure);
            Assert.Equal(0, snapshot.Accounting.Companies[company.Id].HeldInventoryCost);
            Assert.Equal(company.Npc.Profile == NpcCompanyProfile.Industrial ? 1 : 2,
                snapshot.Ships.Values.Count(ship => ship.OwnerId == company.Id));
            Assert.Equal(company.Npc.Profile == NpcCompanyProfile.Merchant ? 0 : 2,
                snapshot.PrivateFacilities.Values.Count(site => site.OwnerId == company.Id));
        });
        Assert.All(snapshot.PrivateFacilities.Values, site =>
        {
            Assert.True(site.IsStarterGrant);
            Assert.True(site.IsOperational);
            Assert.Contains(site.PortId, site.Blueprint.EligiblePortIds);
        });
        Assert.Contains(snapshot.CompanyStockpiles.Values, stock => stock.Inventory.Values.Any(quantity => quantity > 0));
        foreach (var stock in snapshot.CompanyStockpiles.Values)
            Assert.InRange(stock.Inventory.Values.Sum(), 0, stock.Capacity);
        var save = WorldSaveCodec.Save(world);
        Assert.Equal(save, WorldSaveCodec.Save(WorldSaveCodec.Load(content, save)));
    }

    [Fact]
    public void InvestorsKeepTheirEndowmentLiquidAndDoNotReceiveStarterSites()
    {
        var config = Change(root =>
        {
            var npc = root["npc"]!;
            npc["establishedCompanyPercent"] = 0; npc["investorCompanyPercent"] = 100;
            npc["startingCash"] = new JObject { ["min"] = 1000, ["max"] = 1000 };
        });
        var content = ContentLoader.Load(ContentLoaderTests.CanonicalJson());
        var world = ExpandingEconomyScenario.Create(content,
            new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, generationConfiguration: config)).Snapshot();
        Assert.Empty(world.PrivateFacilities);
        Assert.All(world.Companies.Values.Where(company => company.Npc != null), company =>
        {
            Assert.Equal(EconomicUnits.Coins(1500), company.Cash);
            Assert.Single(world.Ships.Values, ship => ship.OwnerId == company.Id);
        });
    }

    [Fact]
    public void SparseWorldWithNoStartingCommercialConnectionCanStillHostCompanies()
    {
        var config = Change(root =>
        {
            root["townCount"] = new JObject { ["min"] = 2, ["max"] = 2 };
            root["geography"]!["extraLaneCount"] = 0;
            root["requireSupplyChains"] = false;
            var silver = root["industries"]!.Single(industry => (string)industry["industryId"]! == "silver_mine").DeepClone();
            silver["publicTowns"] = new JObject { ["min"] = 1, ["max"] = 1 };
            silver["privateTowns"] = new JObject { ["min"] = 1, ["max"] = 1 };
            root["industries"] = new JArray(silver);
            var npc = root["npc"]!;
            npc["minimumCount"] = 1; npc["maximumCount"] = 1;
            npc["establishedCompanyPercent"] = 0; npc["investorCompanyPercent"] = 0;
        });
        var content = ContentLoader.Load(ContentLoaderTests.CanonicalJson());
        var world = RunScenario.Create(content,
            new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, generationConfiguration: config));
        var snapshot = world.Snapshot();
        var npc = Assert.Single(snapshot.Companies.Values, company => company.Npc != null);
        Assert.NotEqual(npc.Npc!.HomePortId, npc.Npc.DestinationPortId);
        Assert.Equal(2, snapshot.Ports.Count);
        var after = world.AdvanceDay().After;
        Assert.Equal(snapshot.TotalCash + after.NetIssuance, after.TotalCash);
    }

    [Fact]
    public void UnknownDuplicateNullAndCoercedFieldsAreRejected()
    {
        Assert.Throws<WorldGenerationException>(() => Change(root => root["surprise"] = true));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["DeadlineDays"] = 1));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["townCount"]!["Min"] = 1));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["townCount"]!["min"] = "8"));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["npc"]!["speed"] = 1.5));
        Assert.Throws<WorldGenerationException>(() => Change(root => ((JArray)root["industries"]!).Add(JValue.CreateNull())));
        Assert.Throws<WorldGenerationException>(() => Change(root => ((JArray)root["enabledGoods"]!).Add("bread")));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["industries"]![0]!["industryId"] = "unknown_mine"));
        Assert.Throws<WorldGenerationException>(() => Change(root => root["startingInventories"]!["alien"] = new JObject { ["min"] = 0, ["max"] = 1 }));
        Assert.Throws<WorldGenerationException>(() => WorldGenerationConfiguration.Parse("{\"schemaVersion\":1,\"schemaVersion\":1}"));
        Assert.Throws<WorldGenerationException>(() => WorldGenerationConfiguration.Parse("/* comment */" + Default().ToString()));
        Assert.Throws<WorldGenerationException>(() => WorldGenerationConfiguration.Parse(Default().ToString().Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1.0,")));
        Assert.Throws<WorldGenerationException>(() => WorldGenerationConfiguration.Parse(Default().ToString().TrimEnd().TrimEnd('}') + ",}"));
    }

    [Fact]
    public void InvertedRangesImpossibleAvailabilityAndDistanceConstraintsFailClearly()
    {
        Assert.Contains("geography", Assert.Throws<WorldGenerationException>(() => Change(root => root["geography"]!["margin"] = int.MaxValue)).Message);
        Assert.Contains("townCount", Assert.Throws<WorldGenerationException>(() => Change(root => root["townCount"]!["min"] = 20)).Message);
        Assert.Contains("maximumLaneDistance", Assert.Throws<WorldGenerationException>(() => Change(root => root["geography"]!["maximumLaneDistance"] = 50)).Message);
        Assert.Contains("separate towns", Assert.Throws<WorldGenerationException>(() => Change(root =>
        {
            foreach (JObject industry in (JArray)root["industries"]!)
                if ((string)industry["industryId"]! == "farm" || (string)industry["industryId"]! == "mill")
                    industry["privateTowns"] = new JObject { ["min"] = 8, ["max"] = 8 };
        })).Message);
        Assert.Contains("shipyard", Assert.Throws<WorldGenerationException>(() => Change(root =>
        {
            var sawmill = ((JArray)root["industries"]!).Cast<JObject>().Single(i => (string)i["industryId"]! == "sawmill");
            sawmill["privateTowns"] = new JObject { ["min"] = 8, ["max"] = 8 };
        })).Message);
        Assert.Contains("Mint", Assert.Throws<WorldGenerationException>(() => Change(root =>
        { root["institutions"]!["mintPortIndex"] = 1; root["institutions"]!["silverPortIndex"] = 1; })).Message);
    }

    [Fact]
    public void SupplyChainChecksRejectMissingUpstreamWhileExplicitFiniteChallengesAreAllowed()
    {
        void RemoveMill(JObject root)
        { root["industries"] = new JArray(((JArray)root["industries"]!).Where(i => (string)i["industryId"]! != "mill")); }
        Assert.Contains("flour", Assert.Throws<WorldGenerationException>(() => Change(RemoveMill)).Message);
        var difficult = Change(root => { RemoveMill(root); root["requireSupplyChains"] = false; });
        var generation = ExpandingEconomyGeneration.Generate(42, configuration: difficult);
        Assert.False(generation.Quality.AllEnabledInputsObtainable);
        Assert.Empty(generation.EligiblePorts("mill_flour"));
        Assert.True(generation.Quality.Connected);
    }

    [Fact]
    public void OptionalSpecializationCanBeDisabledWithoutChangingDirectRecipeDefinitions()
    {
        var config = Change(root =>
        {
            root["enforceProductionSeparation"] = false;
            foreach (JObject industry in (JArray)root["industries"]!)
                if ((string)industry["industryId"]! == "farm" || (string)industry["industryId"]! == "mill")
                    industry["privateTowns"] = new JObject { ["min"] = 8, ["max"] = 8 };
        });
        var generation = ExpandingEconomyGeneration.Generate(42, configuration: config);
        Assert.True(generation.Quality.LocalDependencyViolations > 0);
        Assert.True(generation.Quality.Connected);
    }

    [Theory]
    [InlineData("sparse-eight.json")]
    [InlineData("twelve-town-commerce.json")]
    [InlineData("narrow-specialization.json")]
    public void DocumentedExamplesMeetTheirOwnBoundsAcrossTwentySeeds(string filename)
    {
        var path = System.IO.Path.Combine(AppContext.BaseDirectory, "WorldGenerationExamples", filename);
        var config = WorldGenerationConfiguration.Parse(System.IO.File.ReadAllText(path));
        var seeds = Enumerable.Range(0, 16).Select(i => unchecked(i * 104729)).Concat(new[] { -42, 42, int.MinValue, int.MaxValue });
        foreach (var seed in seeds)
        {
            var generation = ExpandingEconomyGeneration.Generate(seed, configuration: config);
            Assert.InRange(generation.Ports.Count, config.TownCount.Min, config.TownCount.Max);
            Assert.Equal(generation.Ports.Count - 1 + config.Geography.ExtraLaneCount, generation.Geography.Routes.Count);
            Assert.All(generation.Geography.Routes, lane => Assert.InRange(lane.Distance, config.Geography.MinimumLaneDistance, config.Geography.MaximumLaneDistance));
            Assert.True(generation.Quality.Connected);
            Assert.True(generation.Quality.AllEnabledInputsObtainable);
            Assert.Equal(0, generation.Quality.LocalDependencyViolations);
            foreach (var industry in generation.Quality.Industries)
            {
                var rule = config.Industries.Single(i => i.IndustryId == industry.IndustryId);
                Assert.InRange(industry.PublicTowns, rule.PublicTowns.Min, rule.PublicTowns.Max);
                Assert.InRange(industry.PrivateTowns, rule.PrivateTowns.Min, rule.PrivateTowns.Max);
            }
        }
    }

    [Fact]
    public void TwoTownMinimumSupportsACompleteNarrowComplementaryEconomy()
    {
        var config = Change(root =>
        {
            root["townCount"] = new JObject { ["min"] = 2, ["max"] = 2 };
            root["geography"]!["extraLaneCount"] = 0;
            foreach (JObject industry in (JArray)root["industries"]!)
            {
                industry["publicTowns"] = new JObject { ["min"] = 1, ["max"] = 1 };
                industry["privateTowns"] = new JObject { ["min"] = 1, ["max"] = 1 };
            }
        });
        foreach (var seed in new[] { 0, 42, -42, int.MaxValue })
        {
            var generation = ExpandingEconomyGeneration.Generate(seed, configuration: config);
            Assert.Equal(2, generation.Ports.Count); Assert.Single(generation.Geography.Routes);
            Assert.True(generation.Quality.AllEnabledInputsObtainable); Assert.Equal(0, generation.Quality.LocalDependencyViolations);
        }
    }

    [Fact]
    public void SupportedLargeBoundaryProducesBoundedQualityReport()
    {
        var config = Change(root =>
        {
            root["townCount"] = new JObject { ["min"] = 64, ["max"] = 64 };
            root["geography"]!["width"] = 2000; root["geography"]!["height"] = 1400;
            root["geography"]!["minimumTownSpacing"] = 90; root["geography"]!["maximumLaneDistance"] = 500;
            root["geography"]!["extraLaneCount"] = 20; root["fleetLimit"] = 32; root["deadlineDays"] = 36500;
        });
        var timer = Stopwatch.StartNew();
        var generation = ExpandingEconomyGeneration.Generate(42, configuration: config);
        Assert.Equal(64, generation.Ports.Count); Assert.Equal(83, generation.Geography.Routes.Count);
        Assert.True(generation.Quality.Connected); Assert.Equal(0, generation.Quality.LocalDependencyViolations);
        Assert.InRange(generation.Quality.RejectedConstraints.Count, 0, 96);
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(15), "64-town generation exceeded the bounded performance budget.");
    }
}
