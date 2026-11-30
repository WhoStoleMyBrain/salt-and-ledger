using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SaltAndLedger.Simulation
{
    public enum NpcFreightEndpoint { Market, Warehouse }

    [JsonObject(ItemRequired = Required.AllowNull)]
    public sealed class NpcFreightLeg
    {
        public string Origin { get; }
        public string Destination { get; }
        public string GoodId { get; }
        public int Quantity { get; }
        public NpcFreightEndpoint Source { get; }
        public NpcFreightEndpoint Target { get; }
        public string? SourceFacilityId { get; }
        public string? DestinationFacilityId { get; }
        public int WarehouseReserve { get; }
        public long BuyCeiling { get; }
        public long PurchaseCost { get; }
        public long NetSale { get; }
        public long IndustrialContribution { get; }
        public int Reliability { get; }
        public int RepeatableUnitsPerDay { get; }

        [JsonConstructor]
        public NpcFreightLeg(string origin, string destination, string goodId, int quantity,
            NpcFreightEndpoint source, NpcFreightEndpoint target, string? sourceFacilityId, string? destinationFacilityId,
            int warehouseReserve, long buyCeiling, long purchaseCost, long netSale, long industrialContribution,
            int reliability, int repeatableUnitsPerDay)
        {
            RuntimeIdentifier.Validate(origin, nameof(origin));
            RuntimeIdentifier.Validate(destination, nameof(destination));
            RuntimeIdentifier.Validate(goodId, nameof(goodId));
            if (sourceFacilityId != null) RuntimeIdentifier.Validate(sourceFacilityId, nameof(sourceFacilityId));
            if (destinationFacilityId != null) RuntimeIdentifier.Validate(destinationFacilityId, nameof(destinationFacilityId));
            if (origin == destination || quantity < EconomicUnits.QuantityScale || quantity % EconomicUnits.QuantityScale != 0 ||
                !Enum.IsDefined(typeof(NpcFreightEndpoint), source) || !Enum.IsDefined(typeof(NpcFreightEndpoint), target) ||
                warehouseReserve < 0 || buyCeiling < 0 || purchaseCost < 0 || netSale < 0 || industrialContribution < 0 ||
                reliability < 0 || reliability > 100 || repeatableUnitsPerDay < 0 ||
                (source == NpcFreightEndpoint.Market && (warehouseReserve != 0 || sourceFacilityId != null)) ||
                (source == NpcFreightEndpoint.Warehouse && (purchaseCost != 0 || buyCeiling != 0)) ||
                (target == NpcFreightEndpoint.Warehouse && (destinationFacilityId == null || netSale != 0)) ||
                (target == NpcFreightEndpoint.Market && destinationFacilityId != null) ||
                (source == NpcFreightEndpoint.Market && target == NpcFreightEndpoint.Market && industrialContribution != 0))
                throw new ArgumentException("Invalid economic or physical freight leg.");
            Origin = origin; Destination = destination; GoodId = goodId; Quantity = quantity;
            Source = source; Target = target; SourceFacilityId = sourceFacilityId; DestinationFacilityId = destinationFacilityId;
            WarehouseReserve = warehouseReserve; BuyCeiling = buyCeiling; PurchaseCost = purchaseCost;
            NetSale = netSale; IndustrialContribution = industrialContribution; Reliability = reliability;
            RepeatableUnitsPerDay = repeatableUnitsPerDay;
        }

        internal bool Commercial => Source == NpcFreightEndpoint.Market && Target == NpcFreightEndpoint.Market;

        internal NpcFreightLeg Priced(int quantity, long purchaseCost, long netSale, long industrialContribution) =>
            new NpcFreightLeg(Origin, Destination, GoodId, quantity, Source, Target, SourceFacilityId,
                DestinationFacilityId, WarehouseReserve, BuyCeiling, purchaseCost, netSale, industrialContribution,
                Reliability, RepeatableUnitsPerDay);
    }

    [JsonObject(ItemRequired = Required.AllowNull)]
    public sealed class NpcRoutePlan
    {
        public IReadOnlyList<NpcFreightLeg> Legs { get; }
        [JsonIgnore] public IReadOnlyList<string> Stops { get; }
        public int CycleDays { get; }
        public int PositioningDays { get; }
        public int PeakCargo { get; }
        public long WorkingCapital { get; }
        /// <summary>Estimated direct trade margin per cycle, after purchases and sale fees.</summary>
        public long TradingMargin { get; }
        /// <summary>Estimated incremental operating benefit per cycle credited to an industrial dependency.</summary>
        public long IndustrialContribution { get; }
        public long ProfitPerDay { get; }
        public long SimplerAlternativePerDay { get; }
        [JsonIgnore] public string Identity { get; }

        [JsonConstructor]
        public NpcRoutePlan(IReadOnlyList<NpcFreightLeg> legs, int cycleDays, int positioningDays, int peakCargo,
            long workingCapital, long tradingMargin, long industrialContribution, long profitPerDay, long simplerAlternativePerDay)
        {
            if (legs == null || legs.Count < 1 || legs.Count > CargoItineraryPolicy.MaximumStops || legs.Any(l => l == null))
                throw new ArgumentException("Invalid freight leg count.", nameof(legs));
            var stops = new List<string> { legs[0].Origin };
            for (var index = 0; index < legs.Count; index++)
            {
                var leg = legs[index];
                if (leg.Origin != stops[stops.Count - 1] ||
                    (stops.Contains(leg.Destination) && (index != legs.Count - 1 || leg.Destination != stops[0])))
                    throw new ArgumentException("A freight cycle may only revisit its first port at the end.", nameof(legs));
                if (leg.Destination != stops[0]) stops.Add(leg.Destination);
            }
            if (stops.Count > CargoItineraryPolicy.MaximumStops || legs.Select(l => l.GoodId).Distinct(StringComparer.Ordinal).Count() != legs.Count || cycleDays < stops.Count || positioningDays < 0 ||
                peakCargo != legs.Max(l => l.Quantity) || workingCapital < 0 || industrialContribution < 0 ||
                simplerAlternativePerDay < 0 ||
                tradingMargin != legs.Where(l => l.Commercial).Sum(l => l.NetSale - l.PurchaseCost) ||
                industrialContribution != legs.Sum(l => l.IndustrialContribution))
                throw new ArgumentException("Invalid freight cycle forecast.", nameof(legs));
            Legs = Array.AsReadOnly(legs.ToArray()); Stops = stops.AsReadOnly();
            CycleDays = cycleDays; PositioningDays = positioningDays; PeakCargo = peakCargo; WorkingCapital = workingCapital;
            TradingMargin = tradingMargin; IndustrialContribution = industrialContribution; ProfitPerDay = profitPerDay;
            SimplerAlternativePerDay = simplerAlternativePerDay;
            // A rotated cycle is the same investment. Facility-specific logistics remain independent.
            var identity = Legs.Select(l => l.Origin + ":" + l.Destination + ":" + l.GoodId + ":" +
                l.Source + ":" + l.Target + ":" + l.SourceFacilityId + ":" + l.DestinationFacilityId).OrderBy(id => id, StringComparer.Ordinal);
            Identity = "voyage:" + string.Join("|", identity);
            if (Identity.Length > 220) Identity = "voyage:" + WorldSaveCodec.Fingerprint(Identity);
        }

        internal CargoItineraryPolicy Policy(string shipId, long reserve)
        {
            return new CargoItineraryPolicy("logistics_" + shipId, Stops.Select(port =>
            {
                var commands = new List<CargoItineraryCommand>(2);
                var unload = Legs.FirstOrDefault(l => l.Destination == port);
                if (unload != null)
                    commands.Add(new CargoItineraryCommand(unload.Target == NpcFreightEndpoint.Market
                        ? CargoItineraryCommandKind.SellToMarket : CargoItineraryCommandKind.UnloadToCompanyTownStock,
                        unload.GoodId, unload.Quantity, protectCostBasis: unload.Target == NpcFreightEndpoint.Market));
                var load = Legs.FirstOrDefault(l => l.Origin == port);
                if (load != null)
                    commands.Add(new CargoItineraryCommand(load.Source == NpcFreightEndpoint.Market
                        ? CargoItineraryCommandKind.BuyFromMarket : CargoItineraryCommandKind.LoadFromCompanyTownStock,
                        load.GoodId, load.Quantity, marginalPriceLimit: load.BuyCeiling,
                        cashReserve: load.Source == NpcFreightEndpoint.Market ? reserve : 0,
                        warehouseReserve: load.WarehouseReserve, resalePortId: load.Commercial ? load.Destination : null));
                return new CargoItineraryStop(port, commands);
            }));
        }

        internal bool IncludesCargo(string good) => Legs.Any(l => l.GoodId == good);
    }
}
