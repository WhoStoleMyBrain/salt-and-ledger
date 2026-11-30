using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SaltAndLedger.Simulation
{
    public enum NpcCompanyProfile { Merchant, Industrial, Diversified }

    /// <summary>A generated starting profile and the company’s persistent, mutable planning state.</summary>
    [JsonObject(ItemRequired = Required.AllowNull)]
    public sealed class NpcCompanyState
    {
        public string Name { get; }
        public NpcCompanyProfile Profile { get; }
        public string HomePortId { get; }
        public string DestinationPortId { get; }
        public string GoodId { get; }
        public string? BlueprintId { get; }
        public long NextReviewDay { get; }
        public int ShipsOrdered { get; }
        public string LastInvestment { get; }
        public NpcPersonality Personality { get; }
        public IReadOnlyList<NpcBusinessState> Businesses { get; }
        public long NextStrategyDay { get; }
        public string Focus { get; }
        public IReadOnlyList<NpcOpportunityEvaluation> Decisions { get; }
        public string? ReservationId { get; }
        public long ReservationUntilDay { get; }
        public uint RandomState { get; }
        public long LastReviewDay { get; }
        [JsonIgnore] public string EconomicObjective => BlueprintId == null
            ? "Develop the " + GoodId + " trade between " + HomePortId + " and " + DestinationPortId
            : "Supply and distribute " + GoodId + " through owned production and shipping";
        [JsonConstructor]
        public NpcCompanyState(string name, NpcCompanyProfile profile, string homePortId, string destinationPortId,
            string goodId, string? blueprintId, long nextReviewDay = 0, int shipsOrdered = 0, string lastInvestment = "Holding capital",
            NpcPersonality? personality = null, IReadOnlyList<NpcBusinessState>? businesses = null, long nextStrategyDay = 0,
            string focus = "Observe local markets", IReadOnlyList<NpcOpportunityEvaluation>? decisions = null,
            string? reservationId = null, long reservationUntilDay = 0, uint randomState = 0, long lastReviewDay = 0)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 96 || !Enum.IsDefined(typeof(NpcCompanyProfile), profile) ||
                nextReviewDay < 0 || shipsOrdered < 0 || shipsOrdered > 8 || lastInvestment == null || lastInvestment.Length > 160)
                throw new ArgumentException("Invalid bounded NPC company state.");
            RuntimeIdentifier.Validate(homePortId, nameof(homePortId)); RuntimeIdentifier.Validate(destinationPortId, nameof(destinationPortId));
            RuntimeIdentifier.Validate(goodId, nameof(goodId));
            if (blueprintId != null) RuntimeIdentifier.Validate(blueprintId, nameof(blueprintId));
            if (homePortId == destinationPortId) throw new ArgumentException("A company needs two distinct business harbors.");
            Name = name; Profile = profile; HomePortId = homePortId; DestinationPortId = destinationPortId;
            GoodId = goodId; BlueprintId = blueprintId; NextReviewDay = nextReviewDay; ShipsOrdered = shipsOrdered;
            LastInvestment = lastInvestment;
            Personality = personality ?? new NpcPersonality(50, 50, 50, 50);
            Businesses = Array.AsReadOnly((businesses ?? Array.Empty<NpcBusinessState>()).ToArray());
            Decisions = Array.AsReadOnly((decisions ?? Array.Empty<NpcOpportunityEvaluation>()).ToArray());
            NextStrategyDay = nextStrategyDay;
            Focus = focus;
            ReservationId = reservationId;
            ReservationUntilDay = reservationUntilDay;
            RandomState = randomState == 0 ? NpcPersonality.Hash(0, Name) : randomState;
            LastReviewDay = lastReviewDay;
        }
        public long OperatingReserve(NpcGenerationSettings settings) =>
            EconomicUnits.Coins(settings.CashReserve) * (75 + Personality.LiquidityPreference) / 100;

        internal NpcCompanyState With(long? nextReviewDay = null, int? shipsOrdered = null, string? lastInvestment = null,
            IReadOnlyList<NpcBusinessState>? businesses = null, long? nextStrategyDay = null, string? focus = null,
            IReadOnlyList<NpcOpportunityEvaluation>? decisions = null, string? reservationId = null, long? reservationUntilDay = null,
            uint? randomState = null, long? lastReviewDay = null, bool clearReservation = false) =>
            new NpcCompanyState(Name, Profile, HomePortId, DestinationPortId, GoodId, BlueprintId,
                nextReviewDay ?? NextReviewDay, shipsOrdered ?? ShipsOrdered, lastInvestment ?? LastInvestment, Personality,
                businesses ?? Businesses, nextStrategyDay ?? NextStrategyDay, focus ?? Focus, decisions ?? Decisions,
                clearReservation ? null : reservationId ?? ReservationId, clearReservation ? 0 : reservationUntilDay ?? ReservationUntilDay,
                randomState ?? RandomState, lastReviewDay ?? LastReviewDay);
    }
}
