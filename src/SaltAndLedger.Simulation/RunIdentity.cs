using System;
using System.Globalization;
using Newtonsoft.Json;

namespace SaltAndLedger.Simulation
{
    public enum SettlementModel { A, B, C }
    public enum RunWorldMode { ExpandingEconomy = 3 }
    public enum RunDifficulty { Normal = 0, SlowFoundations = 1 }
    public enum CompanyStorageRules { Legacy = 1, Pooled = 2 }

    /// <summary>Immutable setup retained by snapshots, retries and result comparison groups.</summary>
    public sealed class RunIdentity : IEquatable<RunIdentity>
    {
        public string? ChallengeId { get; }
        public string CharterId { get; }
        public RunWorldMode WorldMode { get; }
        public int? Seed { get; }
        public int GeneratorVersion { get; }
        public RunDifficulty Difficulty { get; }
        public LivingPricingMode LivingPricingMode { get; }
        public GrandCommissionPlan? Commission { get; }
        public CompanyStorageRules CompanyStorageRules { get; }
        public int ItineraryVersion { get; }
        public SettlementModel Model { get; }
        public int ReplenishmentDays { get; }
        // New games only. Legacy saves and explicit comparison controls supply their own rate.
        public const int DefaultLocalIncomeRate = 0;
        public int LocalIncomeRate { get; }
        public int IncomeVersion => LocalIncomeRate == 0 ? 0 : 1;
        public bool ShouldSerializeIncomeVersion() => IncomeVersion != 0;
        public bool ShouldSerializeLocalIncomeRate() => IncomeVersion != 0;

        public long DailyLocalIncome(int residents)
        {
            if (residents < 0) throw new ArgumentOutOfRangeException(nameof(residents));
            return checked((long)residents * LocalIncomeRate);
        }
        public int SettlementVersion => Model == SettlementModel.A ? 0 : 1;
        public bool ShouldSerializeModel() => Model != SettlementModel.A;
        public bool ShouldSerializeSettlementVersion() => Model != SettlementModel.A;
        public bool ShouldSerializeReplenishmentDays() => Model == SettlementModel.C;
        public int EconomicRulesVersion { get; }
        [JsonIgnore]
        public WorldGenerationConfiguration GenerationConfiguration { get; }
        public string GenerationConfigurationFingerprint => GenerationConfiguration.Fingerprint;
        public bool ShouldSerializeEconomicRulesVersion() => EconomicRulesVersion != 0;
        public bool ShouldSerializeItineraryVersion() => ItineraryVersion != 0;
        public bool ShouldSerializeCompanyStorageRules() => CompanyStorageRules != CompanyStorageRules.Legacy;
        public bool ShouldSerializeCommission() => Commission != null;
        public bool ShouldSerializeLivingPricingMode() => true;
        public int ContentVersion => 4;
        public int ValuationVersion => 2;
        public bool ShouldSerializeContentVersion() => WorldMode == RunWorldMode.ExpandingEconomy;
        public bool ShouldSerializeValuationVersion() => WorldMode == RunWorldMode.ExpandingEconomy;
        public int Ascension => (int)Difficulty;
        public int ConstructionDelayDays => Difficulty == RunDifficulty.SlowFoundations ? 2 : 0;
        public string ComparisonGroup => (ChallengeId ?? "sandbox") + "/" + CharterId + "/ascension" +
            Ascension.ToString(CultureInfo.InvariantCulture) + "/" +
            "expanding-v" + GeneratorVersion.ToString(CultureInfo.InvariantCulture) + "-seed" +
            Seed!.Value.ToString(CultureInfo.InvariantCulture) + "-" + LivingPricingMode.ToString().ToLowerInvariant() +
            "-content4-value2-daily1-" + (GenerationConfiguration.IsCore ? "core" : "full") + "/config-" + GenerationConfigurationFingerprint +
            (Commission == null ? "" : "/commission-v" + Commission.Version.ToString(CultureInfo.InvariantCulture) + "-" + Commission.Signature) +
            (CompanyStorageRules == CompanyStorageRules.Pooled ? "/storage-v2" : "") +
            (ItineraryVersion == 0 ? "" : "/itinerary-v" + ItineraryVersion.ToString(CultureInfo.InvariantCulture)) +
            (EconomicRulesVersion == 0 ? "" : "/economy-v" + EconomicRulesVersion.ToString(CultureInfo.InvariantCulture)) +
            "/companies-v3" + (Model == SettlementModel.A ? "" : "/model-" + Model + "-v1" +
                (Model == SettlementModel.C ? "-days" + ReplenishmentDays.ToString(CultureInfo.InvariantCulture) : "")) +
            (IncomeVersion == 0 ? "" : "/income-v1-" + LocalIncomeRate.ToString(CultureInfo.InvariantCulture));

        public RunIdentity(string? challengeId, string charterId, RunWorldMode worldMode = RunWorldMode.ExpandingEconomy,
            int? seed = 42, RunDifficulty difficulty = RunDifficulty.Normal, int? generatorVersion = null,
            LivingPricingMode livingPricingMode = LivingPricingMode.StockOnly,
            int? contentVersion = null, int? valuationVersion = null, GrandCommissionPlan? commission = null,
            CompanyStorageRules companyStorageRules = CompanyStorageRules.Pooled, int itineraryVersion = 1,
            int economicRulesVersion = 1, WorldGenerationConfiguration? generationConfiguration = null,
            SettlementModel? model = null, int replenishmentDays = 10, int? localIncomeRate = null)
        {
            GenerationConfiguration = WorldGenerationConfiguration.Parse((generationConfiguration ?? commission?.GenerationConfiguration ?? WorldGenerationConfiguration.Default).ToJson());
            if (challengeId != null) RunScenario.GetChallenge(challengeId);
            RunScenario.GetCharter(charterId);
            if (!Enum.IsDefined(typeof(RunWorldMode), worldMode))
                throw new ArgumentOutOfRangeException(nameof(worldMode));
            if (!Enum.IsDefined(typeof(CompanyStorageRules), companyStorageRules) ||
                (companyStorageRules == CompanyStorageRules.Pooled && worldMode != RunWorldMode.ExpandingEconomy))
                throw new ArgumentOutOfRangeException(nameof(companyStorageRules));
            if (difficulty != RunDifficulty.Normal && difficulty != RunDifficulty.SlowFoundations)
                throw new ArgumentOutOfRangeException(nameof(difficulty));
            if (itineraryVersion != 0 && (itineraryVersion != CargoItineraryPolicy.CurrentVersion ||
                worldMode != RunWorldMode.ExpandingEconomy || companyStorageRules != CompanyStorageRules.Pooled))
                throw new ArgumentOutOfRangeException(nameof(itineraryVersion));
            if (economicRulesVersion != 0 && (economicRulesVersion != 1 ||
                worldMode != RunWorldMode.ExpandingEconomy || companyStorageRules != CompanyStorageRules.Pooled ||
                itineraryVersion != CargoItineraryPolicy.CurrentVersion))
                throw new ArgumentOutOfRangeException(nameof(economicRulesVersion));
            if (!seed.HasValue) throw new ArgumentException("A run requires a seed.", nameof(seed));
            if (!Enum.IsDefined(typeof(LivingPricingMode), livingPricingMode))
                throw new ArgumentOutOfRangeException(nameof(livingPricingMode));
            if ((challengeId == GrandCommission.ChallengeId) != (commission != null))
                throw new ArgumentException("Grand Commission requires exactly one complete mission plan; other runs cannot carry one.", nameof(commission));
            if (commission != null && (worldMode != RunWorldMode.ExpandingEconomy || commission.Seed != seed ||
                commission.GenerationConfiguration.Fingerprint != GenerationConfiguration.Fingerprint))
                throw new ArgumentException("The commission must belong to this exact seed and generation configuration.", nameof(commission));
            var supportedVersion = ExpandingEconomyGeneration.CurrentVersion;
            if (generatorVersion.HasValue && generatorVersion.Value != supportedVersion)
                throw new ArgumentOutOfRangeException(nameof(generatorVersion), "Unsupported map generator version.");
            if (contentVersion.HasValue && contentVersion.Value != (worldMode == RunWorldMode.ExpandingEconomy ? 4 : 1))
                throw new ArgumentOutOfRangeException(nameof(contentVersion), "Unsupported content version.");
            if (valuationVersion.HasValue && valuationVersion.Value != (worldMode == RunWorldMode.ExpandingEconomy ? 2 : 0))
                throw new ArgumentOutOfRangeException(nameof(valuationVersion), "Unsupported valuation version.");
            Model = model ?? (economicRulesVersion == 0 ? SettlementModel.A : SettlementModel.C);
            if (!Enum.IsDefined(typeof(SettlementModel), Model) || (economicRulesVersion == 0 && Model != SettlementModel.A))
                throw new ArgumentOutOfRangeException(nameof(model));
            if (replenishmentDays < 1 || replenishmentDays > 30 || (Model != SettlementModel.C && replenishmentDays != 10))
                throw new ArgumentOutOfRangeException(nameof(replenishmentDays));
            ReplenishmentDays = replenishmentDays;
            LocalIncomeRate = localIncomeRate ?? (Model == SettlementModel.C ? DefaultLocalIncomeRate : 0);
            if (LocalIncomeRate != 0 && (Model != SettlementModel.C ||
                (LocalIncomeRate != 800 && LocalIncomeRate != 1200 && LocalIncomeRate != 1600 && LocalIncomeRate != 2000)))
                throw new ArgumentOutOfRangeException(nameof(localIncomeRate), "Expected zero or an approved Model C local income rate.");
            ChallengeId = challengeId;
            CharterId = charterId;
            WorldMode = worldMode;
            Seed = seed;
            GeneratorVersion = supportedVersion;
            Difficulty = difficulty;
            LivingPricingMode = livingPricingMode;
            Commission = commission;
            CompanyStorageRules = companyStorageRules;
            ItineraryVersion = itineraryVersion;
            EconomicRulesVersion = economicRulesVersion;
        }

        public bool Equals(RunIdentity? other) => other != null &&
            ChallengeId == other.ChallengeId && CharterId == other.CharterId && WorldMode == other.WorldMode &&
            Seed == other.Seed && GeneratorVersion == other.GeneratorVersion && Difficulty == other.Difficulty &&
            LivingPricingMode == other.LivingPricingMode && Commission?.Signature == other.Commission?.Signature &&
            CompanyStorageRules == other.CompanyStorageRules && ItineraryVersion == other.ItineraryVersion &&
            EconomicRulesVersion == other.EconomicRulesVersion && Model == other.Model && ReplenishmentDays == other.ReplenishmentDays &&
            LocalIncomeRate == other.LocalIncomeRate &&
            GenerationConfigurationFingerprint == other.GenerationConfigurationFingerprint;

        public override bool Equals(object? obj) => obj is RunIdentity other && Equals(other);

        public override int GetHashCode()
        {
            // Stable hashing is convenient for hosts, but the full comparison group remains the identity.
            unchecked
            {
                uint hash = 2166136261;
                foreach (var character in ComparisonGroup) hash = (hash ^ character) * 16777619;
                return (int)hash;
            }
        }

        public override string ToString() => ComparisonGroup;
    }
}
