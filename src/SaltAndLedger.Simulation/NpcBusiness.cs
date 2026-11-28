using System;
using Newtonsoft.Json;

namespace SaltAndLedger.Simulation
{
    public enum NpcBusinessKind { Trade, Industry, Distribution }
    public enum NpcBusinessStatus { Active, Draining, Suspended, Positioning, Building }
    public enum NpcOpportunityKind { NewRoute, ExpandRoute, RedistributeSurplus, SupplyInput, NewProduction, ExpandProduction, SupportProduction }
    public enum NpcOpportunityDuration { Temporary, Recurring, Structural }

    [JsonObject(ItemRequired = Required.AllowNull)]
    public sealed class NpcPersonality
    {
        public int RiskTolerance { get; }
        public int LiquidityPreference { get; }
        public int Adaptability { get; }
        public int Exploration { get; }

        [JsonConstructor]
        public NpcPersonality(int riskTolerance, int liquidityPreference, int adaptability, int exploration)
        {
            Validate(riskTolerance); Validate(liquidityPreference); Validate(adaptability); Validate(exploration);
            RiskTolerance = riskTolerance;
            LiquidityPreference = liquidityPreference;
            Adaptability = adaptability;
            Exploration = exploration;
        }

        internal static NpcPersonality Generate(int seed, string ownerId, NpcGenerationSettings settings)
        {
            var random = Hash(unchecked((uint)seed), ownerId);
            int Draw(GenerationRange range)
            {
                random = Next(random);
                return range.Min + (int)(random % (uint)(range.Max - range.Min + 1));
            }
            return new NpcPersonality(Draw(settings.RiskTolerance), Draw(settings.LiquidityPreference),
                Draw(settings.Adaptability), Draw(settings.Exploration));
        }

        internal static uint Hash(uint seed, string key)
        {
            var value = seed ^ 2166136261u;
            foreach (var character in key) value = unchecked((value ^ character) * 16777619u);
            return value == 0 ? 1u : value;
        }

        internal static uint Next(uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            return state ^ (state << 5);
        }

        private static void Validate(int value)
        {
            if (value < 0 || value > 100) throw new ArgumentOutOfRangeException(nameof(value));
        }
    }

    [JsonObject(ItemRequired = Required.AllowNull)]
    public sealed class NpcBusinessState
    {
        public string Id { get; }
        public NpcBusinessKind Kind { get; }
        public string AssetId { get; }
        public string SourcePortId { get; }
        public string DestinationPortId { get; }
        public string GoodId { get; }
        public string? BlueprintId { get; }
        public long StartedDay { get; }
        public long ExpectedProfitPerDay { get; }
        public long ObservedProfitPerDay { get; }
        public NpcBusinessStatus Status { get; }
        public long ReviewDay { get; }
        public long RealizedProfit { get; }
        public long LastReviewedProfit { get; }
        public long LastMeasurementDay { get; }
        public int ShipmentQuantity { get; }
        public long MinimumSalePrice { get; }
        public NpcOpportunityDuration Duration { get; }
        public string? LinkedFacilityId { get; }

        [JsonConstructor]
        public NpcBusinessState(string id, NpcBusinessKind kind, string assetId, string sourcePortId,
            string destinationPortId, string goodId, string? blueprintId, long startedDay, long expectedProfitPerDay,
            long observedProfitPerDay, NpcBusinessStatus status, long reviewDay, long realizedProfit = 0,
            long lastReviewedProfit = 0, int shipmentQuantity = 0, long minimumSalePrice = 1,
            NpcOpportunityDuration duration = NpcOpportunityDuration.Structural, string? linkedFacilityId = null, long? lastMeasurementDay = null)
        {
            Id = id;
            Kind = kind;
            AssetId = assetId;
            SourcePortId = sourcePortId;
            DestinationPortId = destinationPortId;
            GoodId = goodId;
            BlueprintId = blueprintId;
            StartedDay = startedDay;
            ExpectedProfitPerDay = expectedProfitPerDay;
            ObservedProfitPerDay = observedProfitPerDay;
            Status = status;
            ReviewDay = reviewDay;
            RealizedProfit = realizedProfit;
            LastReviewedProfit = lastReviewedProfit;
            LastMeasurementDay = lastMeasurementDay ?? startedDay;
            ShipmentQuantity = shipmentQuantity;
            MinimumSalePrice = minimumSalePrice;
            Duration = duration;
            LinkedFacilityId = linkedFacilityId;
        }

        internal NpcBusinessState With(long? expectedProfitPerDay = null, long? observedProfitPerDay = null,
            NpcBusinessStatus? status = null, long? reviewDay = null, long? realizedProfit = null,
            long? lastReviewedProfit = null, string? destinationPortId = null, long? lastMeasurementDay = null) =>
            new NpcBusinessState(Id, Kind, AssetId, SourcePortId, destinationPortId ?? DestinationPortId, GoodId, BlueprintId,
                StartedDay, expectedProfitPerDay ?? ExpectedProfitPerDay, observedProfitPerDay ?? ObservedProfitPerDay,
                status ?? Status, reviewDay ?? ReviewDay, realizedProfit ?? RealizedProfit, lastReviewedProfit ?? LastReviewedProfit,
                ShipmentQuantity, MinimumSalePrice, Duration, LinkedFacilityId, lastMeasurementDay ?? LastMeasurementDay);
    }

    [JsonObject(ItemRequired = Required.AllowNull)]
    public sealed class NpcOpportunityEvaluation
    {
        public string Id { get; }
        public NpcOpportunityKind Kind { get; }
        public string SourcePortId { get; }
        public string DestinationPortId { get; }
        public string GoodId { get; }
        public NpcOpportunityDuration Duration { get; }
        public long ProfitPerDay { get; }
        public long Investment { get; }
        public long PaybackDays { get; }
        public long ProfitScore { get; }
        public long ReturnScore { get; }
        public long ReliabilityScore { get; }
        public long PreferenceScore { get; }
        public long Score { get; }
        public string Reason { get; }
        public bool Selected { get; }

        [JsonConstructor]
        public NpcOpportunityEvaluation(string id, NpcOpportunityKind kind, string sourcePortId, string destinationPortId,
            string goodId, NpcOpportunityDuration duration, long profitPerDay, long investment, long paybackDays,
            long profitScore, long returnScore, long reliabilityScore, long preferenceScore, long score, string reason, bool selected)
        {
            Id = id; Kind = kind; SourcePortId = sourcePortId; DestinationPortId = destinationPortId; GoodId = goodId;
            Duration = duration; ProfitPerDay = profitPerDay; Investment = investment; PaybackDays = paybackDays;
            ProfitScore = profitScore; ReturnScore = returnScore; ReliabilityScore = reliabilityScore;
            PreferenceScore = preferenceScore; Score = score; Reason = reason; Selected = selected;
        }

        internal NpcOpportunityEvaluation WithResult(string reason, bool selected) =>
            new NpcOpportunityEvaluation(Id, Kind, SourcePortId, DestinationPortId, GoodId, Duration, ProfitPerDay,
                Investment, PaybackDays, ProfitScore, ReturnScore, ReliabilityScore, PreferenceScore, Score, reason, selected);
    }

    internal sealed class NpcCandidate
    {
        internal string Id { get; }
        internal NpcOpportunityKind Kind { get; }
        internal string SourcePortId { get; }
        internal string DestinationPortId { get; }
        internal string GoodId { get; }
        internal NpcOpportunityDuration Duration { get; }
        internal long ProfitPerDay { get; }
        internal long Investment { get; }
        internal int Reliability { get; }
        internal string? AssetId { get; }
        internal string? BlueprintId { get; }
        internal string? Blocker { get; }
        internal int Quantity { get; }
        internal long MinimumSalePrice { get; }
        internal int DistributionQuantity { get; }
        internal string? LinkedFacilityId { get; }
        internal bool Industry => Kind == NpcOpportunityKind.NewProduction || Kind == NpcOpportunityKind.ExpandProduction ||
            Kind == NpcOpportunityKind.SupportProduction;

        internal NpcCandidate(string id, NpcOpportunityKind kind, string sourcePortId, string destinationPortId,
            string goodId, NpcOpportunityDuration duration, long profitPerDay, long investment, int reliability,
            string? assetId = null, string? blueprintId = null, string? blocker = null, int quantity = 0,
            long minimumSalePrice = 1, int distributionQuantity = 0, string? linkedFacilityId = null)
        {
            Id = id; Kind = kind; SourcePortId = sourcePortId; DestinationPortId = destinationPortId; GoodId = goodId;
            Duration = duration; ProfitPerDay = profitPerDay; Investment = investment; Reliability = reliability;
            AssetId = assetId; BlueprintId = blueprintId; Blocker = blocker; Quantity = quantity;
            DistributionQuantity = distributionQuantity; LinkedFacilityId = linkedFacilityId;
            MinimumSalePrice = minimumSalePrice;
        }
    }
}
