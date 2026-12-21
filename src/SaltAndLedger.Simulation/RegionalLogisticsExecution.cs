using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            private string? ReviewCommercialBusinesses(WorkingCompany company, List<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve)
            {
                string? decision = null;
                for (var index = 0; index < businesses.Count; index++)
                {
                    var business = businesses[index];
                    var old = business.Route;
                    if (old == null || business.Status != NpcBusinessStatus.Active || business.ReplacementRoute != null ||
                        Day < business.ReviewDay || !world.Ships.TryGetValue(business.AssetId, out var ship)) continue;
                    var elapsed = Math.Max(1, Day - business.LastMeasurementDay);
                    var realized = (business.RealizedProfit - business.LastReviewedProfit) / elapsed;
                    var observed = (realized + business.ObservedProfitPerDay) / 2;
                    var refreshed = RefreshRoute(company, businesses, world, analysis, settings, reserve, business, ship);
                    var expected = refreshed?.ProfitPerDay ?? 0;
                    var period = Math.Max(settings.BusinessIntervalDays, old.CycleDays);
                    var hurdle = EconomicUnits.Coins(settings.MinimumProfitPerDay) *
                        (settings.SwitchingImprovementPercent + company.Npc!.Personality.Adaptability) / 100;
                    var failed = expected < hurdle && realized <= 0 &&
                        (observed <= 0 || business.ExpectedProfitPerDay < hurdle);
                    var withdraw = business.Duration == NpcOpportunityDuration.Temporary ||
                        (failed && Day >= business.StartedDay + settings.CommitmentDays);
                    var expiredCargo = business.CargoBlockedSinceDay.HasValue &&
                        Day - business.CargoBlockedSinceDay.Value >= settings.CargoRecoveryDays && ship.CargoUnits > 0;

                    if (withdraw || (expiredCargo && CanRecoverCargoLoss(world, ship, expected, settings)))
                    {
                        // Loaded internal obligations are fulfilled through the original itinerary or
                        // its owned destination. Commercial stock can be liquidated explicitly.
                        var replacement = withdraw ? null : refreshed ?? old;
                        businesses[index] = business.With(expectedProfitPerDay: expected, observedProfitPerDay: observed,
                            status: NpcBusinessStatus.Draining, reviewDay: Day, lastReviewedProfit: business.RealizedProfit,
                            lastMeasurementDay: Day, replacementRoute: replacement);
                        decision = withdraw ? "Withdrawing " + business.GoodId + " shipping after weak results"
                            : "Recovering working capital from aged cargo after pricing its FIFO loss";
                        continue;
                    }
                    var changed = refreshed != null && (!old.Policy(ship.Id, reserve).EquivalentTo(refreshed.Policy(ship.Id, reserve)) ||
                        !SameRouteOrder(old, refreshed));
                    var next = business.With(expectedProfitPerDay: expected, observedProfitPerDay: observed,
                        reviewDay: checked(Day + period), lastReviewedProfit: business.RealizedProfit,
                        lastMeasurementDay: Day, replacementRoute: changed ? refreshed : null);
                    businesses[index] = next;
                    if (changed && !SameRouteOrder(old, refreshed!)) decision = "Revising itinerary after a change in profitable legs";
                }
                return decision;
            }

            private NpcRoutePlan? RefreshRoute(WorkingCompany company, IReadOnlyList<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve,
                NpcBusinessState business, RegionalShipSnapshot ship)
            {
                var old = business.Route!;
                if (business.Kind == NpcBusinessKind.Distribution)
                {
                    var facility = PrivateFacilities[business.LinkedFacilityId!];
                    if (!facility.Enabled) return null;
                    var estimate = EstimateIndustry(company, world, analysis, settings, facility.PortId, facility.Blueprint,
                        facility, reserve, business.DestinationPortId, ship);
                    if (estimate.ProfitPerDay <= 0 || estimate.ShipmentQuantity < world.QuantityScale)
                        return facility.ConstructionStatus == FacilityConstructionStatus.UnderConstruction ? old : null;
                    var local = EstimateIndustry(company, world, analysis, settings, facility.PortId, facility.Blueprint,
                        facility, reserve);
                    return DistributionPlan(world, ship.Id, facility, business.DestinationPortId, business.GoodId,
                        estimate.ShipmentQuantity, Math.Max(0, estimate.ProfitPerDay - Math.Max(0, local.ProfitPerDay)));
                }
                reserve = TradeWorkingReserve(company, businesses, world, reserve, ship.Id);
                var updated = new List<NpcFreightLeg?>(old.Legs.Count);
                foreach (var leg in old.Legs)
                {
                    if (leg.Commercial)
                    {
                        var forecast = ForecastTrade(company, world, analysis, settings, reserve, leg.Origin, leg.Destination,
                            leg.GoodId, ship, existingRoute: true);
                        if (old.Legs.Count == 1) return forecast.Route;
                        updated.Add(forecast.Route?.Legs[0]);
                    }
                    else if (leg.Target == NpcFreightEndpoint.Warehouse)
                    {
                        var consumer = PrivateFacilities[leg.DestinationFacilityId!];
                        var producer = leg.SourceFacilityId == null ? null : PrivateFacilities[leg.SourceFacilityId];
                        var freight = ForecastFreight(company, businesses, world, analysis, settings, reserve, ship, null,
                            leg.Origin, consumer, leg.GoodId, producer, ownedStock: leg.Source == NpcFreightEndpoint.Warehouse);
                        if (old.Legs.Count == 1)
                        {
                            if (freight != null) return freight;
                            // Infrequent harvest or shipment does not invalidate a working supply
                            // chain while its destination is still using the goods it received.
                            var healthy = producer?.Enabled != false && analysis[consumer.PortId, leg.GoodId].Medium.IndustrialConsumptionPerDay > 0 &&
                                analysis.InternalDeliveries(company.Id, consumer.PortId, leg.GoodId) > 0;
                            return healthy ? old : null;
                        }
                        updated.Add(freight?.Legs[0]);
                    }
                    else updated.Add(leg);
                }

                NpcRoutePlan? incumbent = null;
                if (updated.All(l => l != null))
                    incumbent = EvaluateRouteCycle(updated.Select(l => l!).ToArray(), old.SimplerAlternativePerDay, company, ship,
                        null, world, analysis, settings, reserve, null, existing: true);
                NpcRoutePlan? best = incumbent;
                // Four stops bounds the number of contiguous subsequences. The revised shipping
                // cycle must earn materially more, including its new ballast return.
                for (var start = 0; start < updated.Count; start++)
                for (var length = 1; length < updated.Count && start + length <= updated.Count; length++)
                {
                    var sequence = updated.Skip(start).Take(length).ToArray();
                    if (sequence.Any(l => l == null)) break;
                    var forecast = EvaluateRouteCycle(sequence.Select(l => l!).ToArray(), 0, company, ship,
                        null, world, analysis, settings, reserve, null, existing: true);
                    if (forecast != null && (best == null || forecast.ProfitPerDay >
                        best.ProfitPerDay * (100m + settings.RouteImprovementPercent) / 100))
                        best = forecast;
                }
                return best;
            }

            private bool CanRecoverCargoLoss(RegionalWorldSnapshot world, RegionalShipSnapshot ship, long expected, NpcGenerationSettings settings)
            {
                if (expected <= 0) return false;
                var costs = world.Accounting.Stores["ship:" + ship.Id];
                var loss = 0m;
                foreach (var good in costs.Goods.Values)
                {
                    if (WholeCargo(good.Quantity) == 0) continue;
                    var proceeds = world.Ports.Values.Select(port =>
                        world.PreviewTrade(ship.Id, port.Id, new TradeCommand(TradeDirection.Sell, good.GoodId, WholeCargo(good.Quantity))))
                        .Where(t => t.Outcome == TradeOutcome.Traded).Select(t => t.NetProceeds).DefaultIfEmpty(0).Max();
                    if (proceeds == 0) return false;
                    loss += Math.Max(0, good.CostBasis - proceeds);
                }
                return expected * (decimal)settings.CargoRecoveryDays > loss;
            }

            private Dictionary<(string Store, string Good), long> IncomingWarehouseCargo()
            {
                var arrivals = new Dictionary<(string Store, string Good), long>();
                foreach (var ship in Ships.Values.Where(s => !s.Configuration.IsPlayer && s.Itinerary != null &&
                    s.AutomationEnabled && s.Destination != null && s.Remaining <= 1 && s.CargoUnits > 0))
                {
                    var stop = ship.Itinerary!.Stops[ship.ItineraryProgress!.StopIndex];
                    foreach (var unload in stop.Commands.Where(c => c.Kind == CargoItineraryCommandKind.UnloadToCompanyTownStock))
                    {
                        var key = (CompanyStockpileSnapshot.StoreId(ship.Configuration.OwnerId, stop.PortId), unload.GoodId);
                        arrivals.TryGetValue(key, out var old);
                        arrivals[key] = old + Math.Min(unload.MaximumQuantity, ship.Cargo.GetQuantity(unload.GoodId));
                    }
                }
                return arrivals;
            }

            private long RequiredForDueProduction(string owner, string port, string good) => PrivateFacilities.Values.Where(s =>
                s.OwnerId == owner && s.PortId == port && s.Enabled && s.ConstructionStatus == FacilityConstructionStatus.Operational &&
                s.NextProductionDay <= Day + 1 && (before.DailyContent != null ? s.OperatingRate > 0 :
                    s.OperatingRate + s.ProductionCredit >= 100))
                .Sum(s => ActiveRecipe(s).Inputs.Where(i => i.GoodId == good)
                    .Sum(i => before.DailyContent == null ? (long)i.Units(before.QuantityScale) :
                        ((long)i.Quantity * s.OperatingRate + 99) / 100));

            private bool CommitCommercialBusiness(WorkingCompany company, List<NpcBusinessState> businesses,
                NpcCandidate candidate, NpcGenerationSettings settings, long reserve)
            {
                var route = candidate.Route;
                if (route == null || candidate.Investment > Math.Max(0, company.Cash - reserve)) return false;
                var shipId = candidate.AssetId;
                if (shipId == null)
                {
                    var attempt = View().PreviewShipCommission(company.Id, Economy!.Configuration.ShipwrightPortId);
                    if (attempt.Outcome != DevelopmentOutcome.Started || route.PeakCargo > Economy.Configuration.ShipCapacity) return false;
                    CommissionShip(company.Id, attempt.PortId);
                    shipId = attempt.AssetId!;
                }
                else
                {
                    if (!Ships.TryGetValue(shipId, out var ship) || ship.Configuration.OwnerId != company.Id ||
                        route.PeakCargo > ship.Configuration.Ship.CargoCapacity) return false;
                    var assignment = businesses.FindIndex(b => b.AssetId == shipId);
                    if (assignment >= 0)
                    {
                        var incumbent = businesses[assignment];
                        if (candidate.Kind != NpcOpportunityKind.ReassignShip || incumbent.Route == null ||
                            incumbent.Status != NpcBusinessStatus.Active || incumbent.ReplacementRoute != null) return false;
                        businesses[assignment] = incumbent.With(replacementRoute: route);
                        return true;
                    }
                    if (ship.CargoUnits != 0 || ship.AutomationEnabled) return false;
                }

                businesses.Add(NewShippingBusiness(shipId, route, candidate.Duration, settings));
                industryDemand.Clear();
                return true;
            }

            private NpcBusinessState NewShippingBusiness(string ship, NpcRoutePlan route, NpcOpportunityDuration duration,
                NpcGenerationSettings settings, string? distribution = null, long? started = null)
            {
                if (distribution == null && route.Legs.Count == 1 && route.Legs[0].Target == NpcFreightEndpoint.Market)
                    distribution = route.Legs[0].SourceFacilityId;
                return new NpcBusinessState(distribution != null ? "distribution:" + distribution :
                    route.Legs.Count == 1 && route.Legs[0].Commercial ? CommercialOpportunityId(route.Legs[0].Origin, route.Legs[0].Destination,
                        route.Legs[0].GoodId) : route.Identity,
                    distribution != null ? NpcBusinessKind.Distribution :
                    route.Legs.Any(leg => leg.Target == NpcFreightEndpoint.Warehouse) ? NpcBusinessKind.Freight : NpcBusinessKind.Trade,
                    ship, route.Legs[0].Origin, route.Legs[0].Destination, route.Legs[0].GoodId, null, started ?? Day,
                    route.ProfitPerDay, 0, Ships.ContainsKey(ship) ? NpcBusinessStatus.Positioning : NpcBusinessStatus.Building,
                    checked(Day + Math.Max(settings.CommitmentDays, route.CycleDays)),
                    duration: duration, linkedFacilityId: distribution, lastMeasurementDay: Day, route: route);
            }

            private void ServiceCompanyFleet(WorkingCompany company, List<NpcBusinessState> businesses)
            {
                var settings = before.RunIdentity!.GenerationConfiguration.Npc;
                for (var index = businesses.Count - 1; index >= 0; index--)
                {
                    var business = businesses[index];
                    var route = business.Route;
                    if (route == null || !Ships.TryGetValue(business.AssetId, out var ship) || ship.Dock == null) continue;
                    if (business.Kind == NpcBusinessKind.Distribution && !PrivateFacilities[business.LinkedFacilityId!].Enabled &&
                        business.Status != NpcBusinessStatus.Draining)
                        businesses[index] = business = business.With(status: NpcBusinessStatus.Draining, clearReplacement: true);
                    var replacement = business.ReplacementRoute;
                    if (business.Status == NpcBusinessStatus.Draining || replacement != null)
                    {
                        var refresh = business.Status == NpcBusinessStatus.Active && replacement != null && SameRouteOrder(route, replacement);
                        if (ship.ItineraryProgress != null && (ship.ItineraryProgress.ActionIndex != 0 ||
                            ship.ItineraryProgress.OperationsDay == Day)) continue;
                        if (!refresh && ship.CargoUnits != 0)
                        {
                            if (business.Status != NpcBusinessStatus.Draining && replacement != null && RouteDependenciesReady(replacement))
                            {
                                var onlyInternalCargo = ship.Cargo.Snapshot().All(item => item.Value == 0 || route.Legs.Any(l =>
                                    l.GoodId == item.Key && l.Target == NpcFreightEndpoint.Warehouse));
                                var expiredCommercialCargo = business.CargoBlockedSinceDay.HasValue &&
                                    Day - business.CargoBlockedSinceDay.Value >= settings.CargoRecoveryDays &&
                                    before.Ships.TryGetValue(business.AssetId, out var loaded) &&
                                    CanRecoverCargoLoss(before, loaded, replacement.ProfitPerDay, settings);
                                if (onlyInternalCargo || expiredCommercialCargo)
                                    businesses[index] = business = business.With(status: NpcBusinessStatus.Draining, reviewDay: Day);
                            }
                            if (business.Status == NpcBusinessStatus.Draining) ClearItinerary(ship);
                            continue;
                        }
                        if (replacement != null && !RouteDependenciesReady(replacement)) continue;
                        if (business.Kind == NpcBusinessKind.Distribution && (!refresh || replacement == null))
                        {
                            var linked = businesses.FindIndex(b => b.AssetId == business.LinkedFacilityId);
                            if (linked >= 0)
                                businesses[linked] = businesses[linked].With(destinationPortId: businesses[linked].SourcePortId);
                        }
                        if (replacement == null)
                        {
                            ClearItinerary(ship);
                            businesses.RemoveAt(index);
                            continue;
                        }
                        var keepHistory = refresh || SameRouteOrder(route, replacement);
                        var newBusiness = NewShippingBusiness(ship.Configuration.Ship.Id, replacement, business.Duration, settings,
                            keepHistory ? business.LinkedFacilityId : null, keepHistory ? business.StartedDay : (long?)null);
                        if (keepHistory)
                            newBusiness = newBusiness.With(realizedProfit: business.RealizedProfit, observedProfitPerDay: business.ObservedProfitPerDay,
                                reviewDay: Math.Max(business.ReviewDay, checked(Day + settings.BusinessIntervalDays)),
                                lastReviewedProfit: business.LastReviewedProfit, lastMeasurementDay: business.LastMeasurementDay,
                                cargoBlockedSinceDay: refresh ? business.CargoBlockedSinceDay : null);
                        if (refresh)
                        {
                            var progress = ship.ItineraryProgress!;
                            ship.Itinerary = replacement.Policy(business.AssetId, company.Npc!.OperatingReserve(settings));
                            ship.ItineraryProgress = progress;
                            businesses[index] = newBusiness.With(status: NpcBusinessStatus.Active);
                            continue;
                        }
                        ClearItinerary(ship);
                        businesses[index] = business = newBusiness;
                        route = replacement;
                    }
                    if (business.Status != NpcBusinessStatus.Positioning && business.Status != NpcBusinessStatus.Building) continue;
                    if (!RouteDependenciesReady(route)) continue;
                    var start = ship.Dock;
                    var stop = route.Stops.ToList().IndexOf(start);
                    if (stop < 0)
                    {
                        Depart(business.AssetId, route.Stops[0]);
                        businesses[index] = business.With(status: NpcBusinessStatus.Positioning);
                        continue;
                    }
                    ship.Itinerary = route.Policy(business.AssetId, company.Npc!.OperatingReserve(settings));
                    ship.ItineraryProgress = new CargoItineraryProgress(stop);
                    ship.AutomationEnabled = true;
                    if (business.Kind == NpcBusinessKind.Distribution)
                    {
                        var site = businesses.FindIndex(b => b.Kind == NpcBusinessKind.Industry && b.AssetId == business.LinkedFacilityId);
                        if (site >= 0) businesses[site] = businesses[site].With(destinationPortId: business.DestinationPortId);
                    }
                    businesses[index] = business.With(status: NpcBusinessStatus.Active,
                        reviewDay: Math.Max(business.ReviewDay, checked(Day + Math.Max(settings.CommitmentDays, route.CycleDays))),
                        lastMeasurementDay: Day);
                }
            }

            private bool RouteDependenciesReady(NpcRoutePlan route) => route.Legs.All(leg =>
                (leg.SourceFacilityId == null || PrivateFacilities[leg.SourceFacilityId].ConstructionStatus == FacilityConstructionStatus.Operational) &&
                (leg.DestinationFacilityId == null || PrivateFacilities[leg.DestinationFacilityId].ConstructionStatus == FacilityConstructionStatus.Operational));

            private static bool SameRouteOrder(NpcRoutePlan first, NpcRoutePlan second) =>
                first.Identity == second.Identity && first.Stops.SequenceEqual(second.Stops);

            private void ClearItinerary(WorkingShip ship)
            {
                ship.AutomationEnabled = false;
                ship.Itinerary = null;
                ship.ItineraryProgress = null;
                Changed = true;
            }

            private bool HasFreightToDrain(WorkingShip ship) => ship.CargoUnits > 0 &&
                Companies[ship.Configuration.OwnerId].Npc?.Businesses.Any(b => b.AssetId == ship.Configuration.Ship.Id &&
                    b.Status == NpcBusinessStatus.Draining) == true;

            private void DrainCompanyCargo(WorkingShip ship, NpcBusinessState business)
            {
                var port = Ports[ship.Dock!];
                var good = ship.Cargo.Snapshot().First(item => item.Value > 0).Key;
                var cargo = ship.Cargo.GetQuantity(good);
                var obligation = business.Route!.Legs.FirstOrDefault(l => l.Target == NpcFreightEndpoint.Warehouse && l.GoodId == good);
                if (obligation != null)
                {
                    var facility = PrivateFacilities[obligation.DestinationFacilityId!];
                    var store = CompanyStockpiles[CompanyStockpileSnapshot.StoreId(facility.OwnerId, facility.PortId)];
                    if (facility.PortId != ship.Dock) { Depart(business.AssetId, facility.PortId); return; }
                    var amount = WholeCargo(Math.Min(cargo, store.Capacity - store.StoredUnits));
                    if (amount > 0)
                    {
                        Transfer(facility.OwnerId, business.AssetId, store.Id, TransferDirection.ShipToWarehouse, good, amount);
                        return;
                    }
                    var maximumWaiting = before.RunIdentity!.GenerationConfiguration.Npc.CargoRecoveryDays;
                    if (facility.Enabled && Day <= business.ReviewDay + maximumWaiting) return;
                }
                var amountAtDock = LiquidationQuantity(port, good, cargo, ship);
                if (amountAtDock > 0)
                {
                    Trade(business.AssetId, port.Configuration.Id, new TradeCommand(TradeDirection.Sell, good, amountAtDock));
                    return;
                }
                var alternate = Ports.Values.Where(market => market != port && LiquidationQuantity(market, good, cargo, ship) > 0)
                    .OrderByDescending(market => market.Quotes[good].AtStock(market.Inventory.GetQuantity(good)).Bid)
                    .ThenBy(market => market.Configuration.Id, StringComparer.Ordinal).FirstOrDefault();
                if (alternate != null) Depart(business.AssetId, alternate.Configuration.Id);
            }

            private int LiquidationQuantity(WorkingPort port, string good, int cargo, WorkingShip ship) =>
                WholeCargo(TradeQuantityCalculator.Maximum(port.Quotes[good], TradeDirection.Sell, port.Inventory.GetQuantity(good), cargo,
                    port.Cash, Companies[ship.Configuration.OwnerId].Cash, 0, cargo, model: before.Model,
                    saleLimit: before.Model == SettlementModel.C ? PurchaseDemandAt(port.Configuration.Id, good).WholeLimit : int.MaxValue));

            internal void RunDailyShip(string shipId)
            {
                var ship = Ships[shipId];
                var company = Companies[ship.Configuration.OwnerId];
                var business = company.Npc?.Businesses.FirstOrDefault(b => b.AssetId == shipId && b.Route != null);
                var eventStart = Accounting.EventCount;
                var tradeStart = Trades.Count;
                var decisionStart = Decisions.Count;
                var oldCargo = business?.CargoBlockedSinceDay != null ? ship.Cargo.Snapshot() : null;
                if (business?.Status == NpcBusinessStatus.Draining && ship.Dock != null && ship.CargoUnits > 0 && ship.Itinerary == null)
                    DrainCompanyCargo(ship, business);
                else if (ship.AutomationEnabled)
                    RunAutomation(shipId, ship.Itinerary == null ? MaximumDocksideActions : CargoItineraryPolicy.MaximumDailyOperations);
                else return;
                if (business == null) return;
                var margin = Accounting.RealizedTradingMargin(shipId, eventStart);
                var madeSale = Trades.Skip(tradeStart).Any(trade => trade.Trade.Direction == TradeDirection.Sell &&
                    trade.Trade.Outcome == TradeOutcome.Traded);
                var completed = madeSale && ship.CargoUnits == 0 && business.Duration == NpcOpportunityDuration.Temporary;
                var blocked = ship.CargoUnits != 0 && Decisions.Skip(decisionStart).Any(d =>
                    d.ItineraryDetail?.Kind == CargoItineraryDecisionKind.Skip &&
                    (d.ItineraryDetail.Command?.Kind == CargoItineraryCommandKind.SellToMarket ||
                     d.ItineraryDetail.Command?.Kind == CargoItineraryCommandKind.UnloadToCompanyTownStock));
                if (completed && ship.Dock != null) ClearItinerary(ship);
                var clearBlock = ship.CargoUnits == 0 || (oldCargo != null &&
                    oldCargo.All(row => row.Value == 0 || ship.Cargo.GetQuantity(row.Key) == 0));
                if (margin == 0 && !completed && !blocked && (!clearBlock || business.CargoBlockedSinceDay == null)) return;
                var update = business.With(realizedProfit: checked(business.RealizedProfit + margin),
                    status: completed ? NpcBusinessStatus.Draining : business.Status, clearCargoBlock: clearBlock,
                    cargoBlockedSinceDay: blocked ? business.CargoBlockedSinceDay ?? Day : (long?)null);
                company.Npc = company.Npc!.With(businesses: company.Npc.Businesses.Select(b => b == business ? update : b).ToArray(),
                    lastInvestment: completed ? "Completed temporary " + business.GoodId + " shipment" : null);
                Changed = true;
            }
        }
    }
}
