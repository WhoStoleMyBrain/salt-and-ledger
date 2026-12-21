using System;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    internal static partial class RegionalSaveRestore
    {
        private static NpcCompanyState? RestoreNpc(RegionalWorldSnapshot initial, RegionalSaveData data, RegionalSaveCompany saved)
        {
            var original = initial.Companies[saved.Id].Npc;
            Require((original == null) == (saved.Npc == null), "Company controller changed.");
            if (original == null) return null;
            var plan = saved.Npc!;
            var settings = initial.RunIdentity!.GenerationConfiguration.Npc;
            Require(plan.Name == original.Name && plan.Profile == original.Profile && plan.HomePortId == original.HomePortId &&
                plan.DestinationPortId == original.DestinationPortId && plan.GoodId == original.GoodId && plan.BlueprintId == original.BlueprintId,
                "Saved company starting profile changed.");
            Require(plan.Personality.RiskTolerance == original.Personality.RiskTolerance &&
                plan.Personality.LiquidityPreference == original.Personality.LiquidityPreference &&
                plan.Personality.Adaptability == original.Personality.Adaptability &&
                plan.Personality.Exploration == original.Personality.Exploration, "Saved company personality changed.");
            var initialShips = initial.Ships.Values.Count(ship => ship.OwnerId == saved.Id);
            Require(plan.ShipsOrdered <= settings.MaximumShips - initialShips &&
                data.Facilities.Count(facility => facility.OwnerId == saved.Id) <= settings.MaximumIndustries,
                "Company investment bounds are invalid.");
            var elapsed = Math.Max(0, data.Day - original.NextReviewDay);
            var completedReviews = elapsed / settings.BusinessIntervalDays + (elapsed % settings.BusinessIntervalDays > 0 ? 1 : 0);
            var expectedReviewDay = checked(original.NextReviewDay + completedReviews * settings.BusinessIntervalDays);
            var lastReviewDay = completedReviews == 0 ? original.LastReviewDay : expectedReviewDay - settings.BusinessIntervalDays;
            var strategyStride = (settings.InvestmentIntervalDays + settings.BusinessIntervalDays - 1) / settings.BusinessIntervalDays;
            var expectedStrategyDay = completedReviews == 0 ? original.NextStrategyDay :
                checked(original.NextStrategyDay + (completedReviews - 1) / strategyStride * strategyStride * settings.BusinessIntervalDays +
                    settings.InvestmentIntervalDays);
            Require(plan.LastReviewDay == lastReviewDay && plan.NextReviewDay == expectedReviewDay &&
                plan.NextReviewDay >= data.Day && plan.NextReviewDay <= checked(data.Day + Math.Max(settings.BusinessIntervalDays, settings.PlanningStaggerDays)) &&
                plan.NextStrategyDay == expectedStrategyDay &&
                plan.Focus != null && plan.Focus.Length > 0 && plan.Focus.Length <= 80, "Invalid company review schedule.");
            Require((plan.ReservationId == null && plan.ReservationUntilDay == 0) ||
                (plan.ReservationId != null && plan.ReservationId.Length > 0 && plan.ReservationId.Length <= 240 &&
                settings.ReservationDays > 0 && plan.ReservationUntilDay >= data.Day &&
                plan.ReservationUntilDay == checked(plan.LastReviewDay + settings.ReservationDays) &&
                plan.Decisions.Any(decision => decision.Selected && decision.Id == plan.ReservationId)),
                "Invalid company opportunity reservation.");
            Require(saved.MintReceipts == 0 && saved.PublicCommissionExpenditure == 0 && saved.RewardReceipts == 0 && saved.ProjectExpenditure == 0,
                "NPC company used player-only privileges.");
            Count(plan.Businesses.ToArray(), 0, settings.MaximumShips + settings.MaximumIndustries);
            Count(plan.Decisions.ToArray(), 0, settings.DiagnosticLimit);
            Unique(plan.Businesses.Select(business => business.AssetId), "NPC business assets");
            Require(plan.Decisions.Count(decision => decision.Selected) <= 1, "Multiple NPC opportunities selected in one review.");
            foreach (var decision in plan.Decisions)
            {
                Defined(decision.Kind);
                Defined(decision.Duration);
                Require(!string.IsNullOrEmpty(decision.Id) && decision.Id.Length <= 240 &&
                    !string.IsNullOrEmpty(decision.Reason) && decision.Reason.Length <= 240 &&
                    decision.Investment >= 0 && decision.PaybackDays >= 0 && decision.CurrentContributionPerDay >= 0 &&
                    decision.SwitchingCost >= 0 && decision.MinimumImprovementPerDay >= 0 &&
                    (!decision.CommittedUntilDay.HasValue || decision.CommittedUntilDay.Value >= 0) &&
                    decision.Score == checked(decision.ProfitScore + decision.ReturnScore + decision.ReliabilityScore + decision.PreferenceScore),
                    "Invalid NPC opportunity evaluation.");
                ValidateEconomyReferences(initial, decision.SourcePortId, decision.DestinationPortId, decision.GoodId);
                if (decision.Route != null)
                    foreach (var leg in decision.Route.Legs)
                        ValidateEconomyReferences(initial, leg.Origin, leg.Destination, leg.GoodId);
            }
            return plan;
        }

        private static void ValidateCompanyBusinesses(RegionalWorldSnapshot world, ContentCatalog content)
        {
            var reserved = world.Companies.Values.Select(company => company.Npc?.ReservationId).Where(id => id != null).ToArray();
            Unique(reserved!, "active company reservations");
            foreach (var company in world.Companies.Values.Where(company => company.Npc != null))
            {
                var plan = company.Npc!;
                Require(plan.Decisions.All(d => d.ShipId == null ||
                    (world.Ships.TryGetValue(d.ShipId, out var owned) && owned.OwnerId == company.Id)),
                    "NPC diagnostics refer to an unowned ship.");
                var settings = world.RunIdentity!.GenerationConfiguration.Npc;
                Require(plan.Businesses.Count(business => business.Kind != NpcBusinessKind.Industry) <= settings.MaximumShips &&
                    plan.Businesses.Count(business => business.Kind == NpcBusinessKind.Industry) <= settings.MaximumIndustries,
                    "NPC business limits exceeded.");
                Unique(plan.Businesses.Where(business => business.Kind == NpcBusinessKind.Distribution)
                    .Select(business => business.LinkedFacilityId!), "NPC shipping commitments by production site");
                foreach (var business in plan.Businesses)
                {
                    Defined(business.Kind);
                    Defined(business.Duration);
                    Defined(business.Status);
                    Require(!string.IsNullOrEmpty(business.Id) && business.Id.Length <= 240 &&
                        business.StartedDay >= 0 && business.StartedDay <= world.Day && business.ReviewDay >= business.StartedDay &&
                        business.LastMeasurementDay >= business.StartedDay && business.LastMeasurementDay <= world.Day &&
                        business.ReviewDay <= checked(world.Day + Math.Max(Math.Max(settings.CommitmentDays, settings.LongObservationDays),
                            business.Route?.CycleDays ?? 0) + settings.BusinessIntervalDays) &&
                        (!business.CargoBlockedSinceDay.HasValue || (business.CargoBlockedSinceDay.Value >= business.StartedDay &&
                            business.CargoBlockedSinceDay.Value <= world.Day)),
                        "Invalid NPC business history.");
                    ValidateEconomyReferences(world, business.SourcePortId, business.DestinationPortId, business.GoodId);
                    if (business.Kind == NpcBusinessKind.Industry)
                    {
                        Require(world.PrivateFacilities.TryGetValue(business.AssetId, out var facility) &&
                            facility.OwnerId == company.Id && facility.PortId == business.SourcePortId &&
                            facility.Blueprint.Id == business.BlueprintId && business.LinkedFacilityId == null &&
                            business.Route == null && business.ReplacementRoute == null && business.CargoBlockedSinceDay == null &&
                            content.GetRecipe(world.Sites.TryGetValue(facility.Id, out var mode) ? mode.NextMode ?? mode.Mode : facility.Blueprint.RecipeId).Outputs.Any(output => output.GoodId == business.GoodId) &&
                            (business.SourcePortId == business.DestinationPortId || plan.Businesses.Any(route =>
                                route.Kind == NpcBusinessKind.Distribution && route.LinkedFacilityId == business.AssetId &&
                                route.SourcePortId == business.SourcePortId && route.DestinationPortId == business.DestinationPortId &&
                                route.GoodId == business.GoodId)) &&
                            (business.Status == NpcBusinessStatus.Active || business.Status == NpcBusinessStatus.Building ||
                                business.Status == NpcBusinessStatus.Suspended), "Invalid NPC facility assignment.");
                        continue;
                    }
                    ValidateShippingBusiness(world, content, company, settings, business);
                }
                Require(world.Ships.Values.Where(ship => ship.OwnerId == company.Id && ship.AutomationEnabled)
                    .All(ship => plan.Businesses.Any(business => business.Kind != NpcBusinessKind.Industry && business.AssetId == ship.Id &&
                        (business.Status == NpcBusinessStatus.Active || business.Status == NpcBusinessStatus.Draining))),
                    "NPC ship is automated outside its portfolio.");
                Require(world.Ships.Values.Where(ship => ship.OwnerId == company.Id && ship.Itinerary != null)
                    .All(ship => plan.Businesses.Any(b => b.AssetId == ship.Id && b.Route != null)),
                    "NPC itinerary is outside its current assignment.");
            }
        }

        private static void ValidateShippingBusiness(RegionalWorldSnapshot world, ContentCatalog content, CompanySnapshot company,
            NpcGenerationSettings settings, NpcBusinessState business)
        {
            var route = business.Route;
            Require(route != null && business.BlueprintId == null && business.Status != NpcBusinessStatus.Suspended &&
                business.SourcePortId == route.Legs[0].Origin && business.DestinationPortId == route.Legs[0].Destination &&
                business.GoodId == route.Legs[0].GoodId &&
                (business.ReplacementRoute == null || business.Status == NpcBusinessStatus.Active || business.Status == NpcBusinessStatus.Draining),
                "Invalid NPC shipping assignment.");
            var linked = business.LinkedFacilityId;
            if (business.Kind == NpcBusinessKind.Distribution)
                Require(linked != null && route!.Legs.Count == 1 && route.Legs[0].SourceFacilityId == linked &&
                    route.Legs[0].Target == NpcFreightEndpoint.Market &&
                    company.Npc!.Businesses.Any(b => b.Kind == NpcBusinessKind.Industry && b.AssetId == linked) &&
                    world.PrivateFacilities[linked].PortId == business.SourcePortId, "Invalid industrial distribution assignment.");
            else
                Require(linked == null && (business.Kind == NpcBusinessKind.Freight) ==
                    route!.Legs.Any(l => l.Target == NpcFreightEndpoint.Warehouse), "Invalid commercial or internal freight assignment.");

            if (!world.Ships.TryGetValue(business.AssetId, out var ship))
            {
                Require(business.Status == NpcBusinessStatus.Building && business.ReplacementRoute == null &&
                    world.Economy!.ShipOrders.Any(order => order.ShipId == business.AssetId && order.OwnerId == company.Id),
                    "NPC business assigned to a missing hull.");
                ValidateRoute(route!, world, content, company.Id, settings, world.Economy!.Configuration.ShipCapacity,
                    world.Economy.Configuration.ShipSpeed, business.Kind == NpcBusinessKind.Distribution);
                return;
            }

            Require(ship.OwnerId == company.Id && ship.Policy == null && ship.IndustrialPolicy == null &&
                ship.Cargo.All(row => row.Value == 0 || route!.IncludesCargo(row.Key)), "Invalid NPC itinerary vessel ownership, cargo or policy.");
            ValidateRoute(route!, world, content, company.Id, settings, ship.CargoCapacity, ship.Configuration.Speed,
                business.Kind == NpcBusinessKind.Distribution);
            if (business.ReplacementRoute != null)
                ValidateRoute(business.ReplacementRoute, world, content, company.Id, settings, ship.CargoCapacity, ship.Configuration.Speed,
                    business.Kind == NpcBusinessKind.Distribution && route!.Identity == business.ReplacementRoute.Identity);
            if (business.Status == NpcBusinessStatus.Active || ship.Itinerary != null)
                Require(ship.Itinerary != null && ship.AutomationEnabled &&
                    (business.Status == NpcBusinessStatus.Active || business.Status == NpcBusinessStatus.Draining) &&
                    route!.Policy(ship.Id, company.Npc!.OperatingReserve(settings)).EquivalentTo(ship.Itinerary),
                    "NPC itinerary and assigned business disagree.");
            else
                Require(!ship.AutomationEnabled &&
                    (business.Status == NpcBusinessStatus.Draining || ship.CargoUnits == 0), "Inactive shipping business has a policy or unallocated cargo.");
        }

        private static void ValidateRoute(NpcRoutePlan route, RegionalWorldSnapshot world, ContentCatalog content, string owner,
            NpcGenerationSettings settings, int capacity, int speed, bool distribution)
        {
            Require(route.PeakCargo <= capacity && route.Stops.Count <= settings.MaximumItineraryStops,
                "NPC itinerary exceeds vessel or planning bounds.");
            long days = 0;
            for (var i = 0; i < route.Stops.Count; i++)
                days += world.GetPath(route.Stops[i], route.Stops[(i + 1) % route.Stops.Count], speed).DurationDays;
            Require(route.CycleDays == days + (distribution ? 1 : 0), "NPC itinerary duration differs from physical sailings.");
            foreach (var leg in route.Legs)
            {
                ValidateEconomyReferences(world, leg.Origin, leg.Destination, leg.GoodId);
                if (leg.Source == NpcFreightEndpoint.Warehouse)
                    Require(world.CompanyStockpiles.ContainsKey(CompanyStockpileSnapshot.StoreId(owner, leg.Origin)) &&
                        (leg.SourceFacilityId == null || (world.PrivateFacilities.TryGetValue(leg.SourceFacilityId, out var source) &&
                        source.OwnerId == owner && source.PortId == leg.Origin &&
                        content.GetRecipe(world.Sites.TryGetValue(source.Id, out var producing) ? producing.NextMode ?? producing.Mode : source.Blueprint.RecipeId).Outputs.Any(o => o.GoodId == leg.GoodId))),
                        "NPC freight cannot load from an unowned or incompatible warehouse.");
                if (leg.Target == NpcFreightEndpoint.Warehouse)
                    Require(world.PrivateFacilities.TryGetValue(leg.DestinationFacilityId!, out var target) &&
                        target.OwnerId == owner && target.PortId == leg.Destination &&
                        content.GetRecipe(world.Sites.TryGetValue(target.Id, out var usingInput) ? usingInput.NextMode ?? usingInput.Mode : target.Blueprint.RecipeId).Inputs.Any(i => i.GoodId == leg.GoodId),
                        "NPC freight cannot deliver to an unowned or incompatible warehouse.");
            }
        }

        private static void ValidateEconomyReferences(RegionalWorldSnapshot world, string source, string destination, string good)
        {
            Require(source != null && destination != null && good != null &&
                world.Ports.TryGetValue(source, out var origin) && world.Ports.TryGetValue(destination, out var target) &&
                origin.Quotes.ContainsKey(good) && target.Quotes.ContainsKey(good), "NPC plan references an invalid market.");
        }
    }
}
