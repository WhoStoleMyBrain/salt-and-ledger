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
                    decision.Investment >= 0 && decision.PaybackDays >= 0 &&
                    decision.Score == checked(decision.ProfitScore + decision.ReturnScore + decision.ReliabilityScore + decision.PreferenceScore),
                    "Invalid NPC opportunity evaluation.");
                ValidateEconomyReferences(initial, decision.SourcePortId, decision.DestinationPortId, decision.GoodId);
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
                        business.ReviewDay <= checked(world.Day + Math.Max(settings.CommitmentDays, settings.LongObservationDays) + settings.BusinessIntervalDays),
                        "Invalid NPC business history.");
                    ValidateEconomyReferences(world, business.SourcePortId, business.DestinationPortId, business.GoodId);
                    if (business.Kind == NpcBusinessKind.Industry)
                    {
                        Require(world.PrivateFacilities.TryGetValue(business.AssetId, out var facility) &&
                            facility.OwnerId == company.Id && facility.PortId == business.SourcePortId &&
                            facility.Blueprint.Id == business.BlueprintId && business.ShipmentQuantity == 0 && business.LinkedFacilityId == null &&
                            content.GetRecipe(facility.Blueprint.RecipeId).Outputs.Any(output => output.GoodId == business.GoodId) &&
                            (business.SourcePortId == business.DestinationPortId || plan.Businesses.Any(route =>
                                route.Kind == NpcBusinessKind.Distribution && route.LinkedFacilityId == business.AssetId &&
                                route.SourcePortId == business.SourcePortId && route.DestinationPortId == business.DestinationPortId &&
                                route.GoodId == business.GoodId)) &&
                            (business.Status == NpcBusinessStatus.Active || business.Status == NpcBusinessStatus.Building ||
                                business.Status == NpcBusinessStatus.Suspended), "Invalid NPC facility assignment.");
                        continue;
                    }
                    if (business.Kind == NpcBusinessKind.Distribution)
                    {
                        ValidateDistribution(world, company, settings, business);
                        continue;
                    }

                    Require(business.SourcePortId != business.DestinationPortId && business.BlueprintId == null &&
                        business.ShipmentQuantity >= world.QuantityScale && business.ShipmentQuantity % world.QuantityScale == 0 &&
                        business.MinimumSalePrice > 0 && business.Status != NpcBusinessStatus.Suspended && business.LinkedFacilityId == null,
                        "Invalid commercial assignment.");
                    if (!world.Ships.TryGetValue(business.AssetId, out var ship))
                    {
                        Require(business.Status == NpcBusinessStatus.Building &&
                            world.Economy!.ShipOrders.Any(order => order.ShipId == business.AssetId && order.OwnerId == company.Id) &&
                            business.ShipmentQuantity <= world.Economy.Configuration.ShipCapacity,
                            "NPC business assigned to a missing hull.");
                        continue;
                    }

                    Require(ship.OwnerId == company.Id, "NPC business vessel has a different owner.");
                    Require(business.ShipmentQuantity <= ship.CargoCapacity, "NPC business exceeds its ship's cargo capacity.");
                    Require(ship.Cargo.All(row => row.Value == 0 || row.Key == business.GoodId),
                        "NPC commercial vessel carries a commodity outside its route: " + ship.Id + " carries " +
                        string.Join(", ", ship.Cargo.Where(row => row.Value > 0).Select(row => row.Key)) +
                        " for planned cargo " + business.GoodId + ".");
                    Require(ship.IndustrialPolicy == null && ship.Itinerary == null, "NPC commercial vessel has a conflicting policy.");
                    if (business.Status == NpcBusinessStatus.Active || (business.Status == NpcBusinessStatus.Draining && ship.Policy != null))
                    {
                        var policy = ship.Policy;
                        Require(policy != null && policy.OriginPortId == business.SourcePortId && policy.DestinationPortId == business.DestinationPortId &&
                            policy.Outbound.GoodId == business.GoodId && policy.Outbound.MinShipmentQuantity == world.QuantityScale &&
                            policy.Outbound.MaxPurchaseQuantity == business.ShipmentQuantity && policy.Outbound.MinSellPrice == business.MinimumSalePrice &&
                            policy.Outbound.MaxBuyPrice == long.MaxValue && policy.ReturnLeg == null && policy.AllowEmptyReturn &&
                            policy.CashReserve == plan.OperatingReserve(settings) &&
                            ship.AutomationEnabled == (business.Status == NpcBusinessStatus.Active), "NPC vessel and business policy disagree.");
                    }
                    else Require(ship.Policy == null && !ship.AutomationEnabled, "Inactive business still controls a vessel.");
                }
                Require(world.Ships.Values.Where(ship => ship.OwnerId == company.Id && ship.AutomationEnabled)
                    .All(ship => plan.Businesses.Any(business => business.Kind != NpcBusinessKind.Industry && business.AssetId == ship.Id &&
                        business.Status == NpcBusinessStatus.Active)), "NPC ship is automated outside its portfolio.");
            }
        }

        private static void ValidateDistribution(RegionalWorldSnapshot world, CompanySnapshot company, NpcGenerationSettings settings,
            NpcBusinessState business)
        {
            var siteId = business.LinkedFacilityId;
            Require(siteId != null && company.Npc!.Businesses.Any(factory => factory.Kind == NpcBusinessKind.Industry &&
                factory.AssetId == siteId && factory.SourcePortId == business.SourcePortId && factory.GoodId == business.GoodId &&
                (business.Status == NpcBusinessStatus.Draining || factory.DestinationPortId == business.DestinationPortId)) &&
                business.SourcePortId != business.DestinationPortId && business.Status != NpcBusinessStatus.Suspended &&
                business.Status != NpcBusinessStatus.Building && business.BlueprintId == null && business.MinimumSalePrice > 0 &&
                business.ShipmentQuantity >= world.QuantityScale && business.ShipmentQuantity % world.QuantityScale == 0,
                "Invalid NPC distribution assignment.");
            Require(world.Ships.TryGetValue(business.AssetId, out var ship) && ship.OwnerId == company.Id &&
                ship.CargoCapacity >= business.ShipmentQuantity && ship.Itinerary == null && ship.Policy == null &&
                ship.Cargo.All(row => row.Value == 0 || row.Key == business.GoodId), "Invalid factory distribution vessel.");
            var policy = ship!.IndustrialPolicy;
            if (business.Status == NpcBusinessStatus.Active || (business.Status == NpcBusinessStatus.Draining && policy != null))
            {
                Require(policy != null && policy.OriginPortId == business.SourcePortId && policy.DestinationPortId == business.DestinationPortId &&
                    policy.Outbound.SourceKind == IndustrialEndpointKind.Warehouse && policy.Outbound.SourceFacilityId == siteId &&
                    policy.Outbound.DestinationKind == IndustrialEndpointKind.Market && policy.Outbound.GoodId == business.GoodId &&
                    policy.Outbound.MinimumShipmentQuantity == world.QuantityScale && policy.Outbound.MaximumShipmentQuantity == business.ShipmentQuantity &&
                    policy.Outbound.MinimumSellPrice == business.MinimumSalePrice && policy.ReturnLeg == null && policy.AllowEmptyReturn &&
                    policy.CashReserve == company.Npc!.OperatingReserve(settings) &&
                    ship.AutomationEnabled == (business.Status == NpcBusinessStatus.Active), "NPC industrial route and portfolio disagree.");
            }
            else Require(policy == null && !ship.AutomationEnabled, "Inactive distribution still controls a vessel.");
        }

        private static void ValidateEconomyReferences(RegionalWorldSnapshot world, string source, string destination, string good)
        {
            Require(source != null && destination != null && good != null &&
                world.Ports.TryGetValue(source, out var origin) && world.Ports.TryGetValue(destination, out var target) &&
                origin.Quotes.ContainsKey(good) && target.Quotes.ContainsKey(good), "NPC plan references an invalid market.");
        }
    }
}
