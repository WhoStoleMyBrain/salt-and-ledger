using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            private IEnumerable<NpcCandidate> TradeCandidates(WorkingCompany company, NpcCompanyState plan,
                IReadOnlyList<NpcBusinessState> businesses, RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis,
                NpcGenerationSettings settings, long reserve)
            {
                if (!world.UsesPooledCompanyStorage || world.RunIdentity!.ItineraryVersion == 0) yield break;
                commercialProspects ??= DiscoverCommercialProspects(world, analysis, settings);
                var assigned = businesses.Where(b => b.Route != null).ToDictionary(b => b.AssetId, StringComparer.Ordinal);
                var fleet = world.Ships.Values.Where(s => s.OwnerId == company.Id &&
                    (assigned.TryGetValue(s.Id, out var business)
                        ? business.Status == NpcBusinessStatus.Active && business.ReplacementRoute == null
                        : s.DockedPortId != null && s.CargoUnits == 0 && !s.AutomationEnabled &&
                          s.Policy == null && s.IndustrialPolicy == null && s.Itinerary == null)).ToArray();
                var idle = fleet.Where(s => !assigned.ContainsKey(s.Id)).ToArray();
                var compareHull = idle.Length == 0 || idle.All(ship => ship.CargoCapacity < Economy!.Configuration.ShipCapacity);
                var hull = compareHull ? world.PreviewShipCommission(company.Id, Economy!.Configuration.ShipwrightPortId) : null;
                var hulls = compareHull ? fleet.Cast<RegionalShipSnapshot?>().Append(null) : fleet.Cast<RegionalShipSnapshot?>();
                var result = new List<NpcCandidate>();
                var remainingSearch = settings.RouteSearchBudget;
                foreach (var ship in hulls)
                {
                    var order = ship == null ? hull : null;
                    var current = ship != null && assigned.TryGetValue(ship.Id, out var job) ? job : null;
                    var speed = ship?.Configuration.Speed ?? Economy!.Configuration.ShipSpeed;
                    var location = ship?.DockedPortId ?? ship?.DestinationPortId ?? Economy!.Configuration.ShipwrightPortId;
                    var times = TravelTimes(world, speed);
                    var budgetReserve = TradeWorkingReserve(company, businesses, world, reserve, ship?.Id);
                    var commitments = ReadCommercialCommitments(world, ship?.Id);
                    var ranked = commercialProspects.Where(p => world.DailyContent == null ||
                            (!Companies.Values.Any(other => other.Id != company.Id && other.Npc?.ReservationId == p.Id &&
                              other.Npc.ReservationUntilDay > Day) && company.Cash > budgetReserve &&
                             ((decimal?)analysis[p.Source, p.Good].Ask ?? 0m) * world.QuantityScale <= company.Cash - budgetReserve))
                        .OrderByDescending(p => p.Priority / (1m + times.Days(location, p.Source)))
                        .ThenBy(p => p.Source == plan.HomePortId ? 0 : 1).ThenBy(p => p.Id, StringComparer.Ordinal)
                        .Take(settings.CandidateLimit);
                    var seeds = ranked.Select(p => ForecastCommercialVoyage(company, world, analysis, settings, budgetReserve,
                        p.Source, p.Destination, p.Good, ship, false, order, commitments)).ToList();
                    if (ship != null || hull?.Outcome == DevelopmentOutcome.Started)
                        seeds.AddRange(FreightCandidates(company, businesses, world, analysis, settings, budgetReserve, ship, order));
                    if (ship != null)
                        seeds.AddRange(DistributionCandidates(company, businesses, world, analysis, settings, budgetReserve, ship));
                    var byPort = seeds.Where(c => c.Blocker == null && c.Duration != NpcOpportunityDuration.Temporary &&
                        c.Kind != NpcOpportunityKind.IndustrialDistribution)
                        .GroupBy(c => c.SourcePortId).ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.ProfitPerDay)
                            .ThenBy(c => c.Id, StringComparer.Ordinal).Take(settings.RouteAlternativesPerStop).ToArray(), StringComparer.Ordinal);
                    var enhanced = new Dictionary<string, NpcCandidate>(StringComparer.Ordinal);
                    if (remainingSearch > 0)
                    {
                        var firstLegs = byPort.Values.SelectMany(rows => rows).OrderByDescending(c => c.ProfitPerDay)
                            .ThenBy(c => c.Id, StringComparer.Ordinal).Take(settings.RouteAlternativesPerStop).ToArray();
                        foreach (var seed in firstLegs)
                        {
                            var candidate = ExtendRoute(seed, byPort, company, ship, order, world, analysis, settings,
                                budgetReserve, commitments, ref remainingSearch);
                            if (candidate.Id != seed.Id) enhanced[candidate.Id] = candidate;
                        }
                    }

                    foreach (var alternative in seeds.Concat(enhanced.Values))
                    {
                        if (current != null && (alternative.Route == null || alternative.Route.Identity == current.Route!.Identity ||
                            alternative.Duration == NpcOpportunityDuration.Temporary)) continue;
                        result.Add(current == null ? ClassifyRouteExpansion(businesses, alternative) :
                            EvaluateReassignment(company, current, alternative, settings, ship!));
                    }
                }

                // Keep the best hull for an opportunity. Retain the strongest rejected fleet changes
                // alongside feasibility diagnostics so developers can see why ships were retained.
                foreach (var candidate in result.GroupBy(c => (c.Id, Ship: c.Kind == NpcOpportunityKind.ReassignShip ? c.AssetId : null))
                    .Select(group => group
                    .OrderBy(c => c.Blocker != null).ThenByDescending(c => c.ProfitPerDay)
                    .ThenBy(c => c.AssetId, StringComparer.Ordinal).First())
                    .OrderBy(c => c.Blocker != null).ThenByDescending(c => c.ProfitPerDay).ThenBy(c => c.Id, StringComparer.Ordinal)
                    .Take(settings.CandidateLimit))
                    yield return candidate;
            }

            private NpcCandidate ExtendRoute(NpcCandidate seed, IReadOnlyDictionary<string, NpcCandidate[]> byPort,
                WorkingCompany company, RegionalShipSnapshot? ship, DevelopmentAttempt? hull, RegionalWorldSnapshot world,
                RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve, CommercialCommitments commitments,
                ref int evaluations)
            {
                var best = seed;
                var prefix = seed.Route!;
                var baseline = Math.Max(0, seed.ProfitPerDay);
                for (var depth = 1; depth < settings.MaximumItineraryStops && evaluations > 0; depth++)
                {
                    var tail = prefix.Stops[prefix.Stops.Count - 1];
                    if (!byPort.TryGetValue(tail, out var extensions)) break;
                    NpcRoutePlan? next = null;
                    foreach (var extension in extensions)
                    {
                        var leg = extension.Route!.Legs[0];
                        if (prefix.Stops.Contains(leg.Destination) && leg.Destination != prefix.Stops[0]) continue;
                        if (prefix.Stops.Count == settings.MaximumItineraryStops && leg.Destination != prefix.Stops[0]) continue;
                        if (prefix.IncludesCargo(leg.GoodId)) continue;
                        if (leg.DestinationFacilityId != null && prefix.Legs.Any(old => old.DestinationFacilityId == leg.DestinationFacilityId))
                            continue;
                        if (evaluations == 0) break;
                        evaluations--;
                        var route = EvaluateRouteCycle(prefix.Legs.Append(leg).ToArray(),
                            Math.Max(Math.Max(prefix.SimplerAlternativePerDay, baseline), extension.ProfitPerDay), company, ship, hull,
                            world, analysis, settings, reserve, commitments);
                        if (route == null || (next != null && route.ProfitPerDay <= next.ProfitPerDay)) continue;
                        next = route;
                    }
                    if (next == null || next.ProfitPerDay <= prefix.ProfitPerDay) break;
                    prefix = next;
                    if (next.ProfitPerDay > next.SimplerAlternativePerDay * (100m + settings.RouteImprovementPercent) / 100m)
                        best = RouteCandidate(next, seed.Kind, seed.Duration, ship?.Id, ship == null ? hull?.Payment ?? 0 : 0);
                    if (next.Legs[next.Legs.Count - 1].Destination == next.Stops[0]) break;
                }
                return best;
            }

            private NpcRoutePlan? EvaluateRouteCycle(IReadOnlyList<NpcFreightLeg> legs, long simplerAlternative,
                WorkingCompany company, RegionalShipSnapshot? ship, DevelopmentAttempt? hull, RegionalWorldSnapshot world,
                RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve, CommercialCommitments? commitments,
                bool existing = false)
            {
                var config = Economy!.Configuration;
                var times = TravelTimes(world, ship?.Configuration.Speed ?? config.ShipSpeed);
                var opening = legs[0].Origin;
                var location = ship?.DockedPortId ?? ship?.DestinationPortId ?? config.ShipwrightPortId;
                var positioning = existing ? 0L : (long)times.Days(location, opening) +
                    (ship?.RemainingTravelDays ?? config.ShipConstructionDays);
                var returnDays = times.Days(legs[legs.Count - 1].Destination, opening);
                var cycle = legs.Sum(leg => (long)times.Days(leg.Origin, leg.Destination)) + returnDays;
                if (positioning >= int.MaxValue || cycle >= int.MaxValue) return null;
                var invested = ship == null ? hull?.Payment ?? 0 : 0;
                var budget = Math.Max(0, company.Cash - reserve);
                if (invested > budget) return null;
                budget -= invested;
                var funds = (decimal)budget;
                var minimumFunds = funds;
                var fee = world.Circulation?.Configuration.FeesEnabled == true ? CirculationConfiguration.FeeDenominator : 0;
                var priced = new List<NpcFreightLeg>(legs.Count);
                var trading = 0L;
                var integrated = 0L;
                var contribution = 0m;
                foreach (var proposal in legs)
                {
                    var leg = proposal;
                    if (leg.Commercial)
                    {
                        var forecast = ForecastCommercialVoyage(company, world, analysis, settings, reserve, leg.Origin,
                            leg.Destination, leg.GoodId, ship, existing, hull, commitments, (int)cycle);
                        if (forecast.Route == null || forecast.Duration == NpcOpportunityDuration.Temporary) return null;
                        leg = forecast.Route.Legs[0];
                    }

                    var source = world.Ports[leg.Origin];
                    var target = world.Ports[leg.Destination];
                    // A cycle unloads each arriving shipment before loading the next. The prediction
                    // debits each purchase before using any proceeds at later stops.
                    var sourceStock = source.Inventory[leg.GoodId];
                    var targetStock = target.Inventory[leg.GoodId];
                    var quantity = leg.Target == NpcFreightEndpoint.Market ?
                        Math.Min(leg.Quantity, world.SaleLimit(target.Id, leg.GoodId, TradeDirection.Sell, true)) : leg.Quantity;
                    if (quantity == 0) return null;
                    var purchase = 0L;
                    var sale = 0L;
                    if (leg.Source == NpcFreightEndpoint.Market)
                    {
                        var availableFunds = (long)Math.Min(long.MaxValue, funds);
                        var limit = TradeQuantityCalculator.Maximum(source.Quotes[leg.GoodId], TradeDirection.Buy, sourceStock,
                            0, source.MarketCash, availableFunds, quantity, quantity, leg.BuyCeiling, model: world.Model);
                        quantity = WholeCargo(limit);
                        if (quantity == 0) return null;
                        purchase = BulkPrice(source, leg.GoodId, TradeDirection.Buy, quantity);
                        funds -= purchase;
                        minimumFunds = Math.Min(minimumFunds, funds);
                    }
                    if (leg.Target == NpcFreightEndpoint.Market)
                    {
                        if (quantity > int.MaxValue - targetStock || world.Model == SettlementModel.A && !target.Quotes[leg.GoodId].FitsBudget(TradeDirection.Sell,
                            targetStock, quantity, target.MarketCash)) return null;
                        sale = BulkPrice(target, leg.GoodId, TradeDirection.Sell, quantity);
                        sale -= fee == 0 ? 0 : sale / fee;
                        funds += sale;
                    }
                    if (leg.Commercial)
                    {
                        var difference = sale - purchase;
                        if (difference <= 0) return null;
                        trading = checked(trading + difference);
                        var current = Spread(analysis[leg.Origin, leg.GoodId].Ask, analysis[leg.Destination, leg.GoodId].Bid);
                        var history = Spread(analysis[leg.Origin, leg.GoodId].Medium.AverageAsk, analysis[leg.Destination, leg.GoodId].Medium.AverageBid);
                        var reduction = Math.Min(difference / 2m, Math.Max(0, current - history) * quantity / 4m);
                        contribution += (difference - reduction) * Math.Min(1m, leg.RepeatableUnitsPerDay * cycle / quantity);
                    }
                    var benefit = (long)decimal.Truncate(leg.IndustrialContribution * (decimal)quantity / leg.Quantity);
                    if (leg.Target == NpcFreightEndpoint.Warehouse)
                    {
                        // Only the forecast benefit of delivered material is credited. The market
                        // purchase already forms part of that estimate, and has no sales receipt.
                        benefit = Math.Max(0L, benefit - Math.Max(0L, purchase - leg.PurchaseCost));
                        if (benefit == 0) return null;
                    }
                    integrated = checked(integrated + benefit);
                    contribution += benefit;
                    priced.Add(leg.Priced(quantity, purchase, sale, benefit));
                }
                var days = cycle + positioning / (decimal)Math.Max(1, settings.MediumObservationDays / cycle);
                return new NpcRoutePlan(priced, (int)cycle, (int)positioning, priced.Max(l => l.Quantity),
                    (long)(budget - minimumFunds), trading, integrated, (long)(contribution / days), simplerAlternative);
            }

            private static NpcCandidate RouteCandidate(NpcRoutePlan route, NpcOpportunityKind kind, NpcOpportunityDuration duration,
                string? shipId, long construction = 0)
            {
                var first = route.Legs[0];
                var id = route.Legs.Count == 1 && first.Commercial
                    ? CommercialOpportunityId(first.Origin, first.Destination, first.GoodId) : route.Identity;
                return new NpcCandidate(id, kind, first.Origin, first.Destination, first.GoodId, duration,
                    route.ProfitPerDay, IndustryInvestment(construction, route.WorkingCapital), route.Legs.Min(l => l.Reliability),
                    shipId, quantity: first.Quantity, route: route);
            }

            private static NpcCandidate ClassifyRouteExpansion(IReadOnlyList<NpcBusinessState> businesses, NpcCandidate candidate)
            {
                if (candidate.Route == null || candidate.Kind == NpcOpportunityKind.InternalFreight ||
                    candidate.Duration == NpcOpportunityDuration.Temporary ||
                    !businesses.Any(b => b.Status != NpcBusinessStatus.Draining && b.Route?.Identity == candidate.Route.Identity))
                    return candidate;
                return RouteCandidate(candidate.Route, NpcOpportunityKind.ExpandRoute, candidate.Duration, candidate.AssetId,
                    candidate.Investment - candidate.Route.WorkingCapital);
            }

            private NpcCandidate EvaluateReassignment(WorkingCompany company, NpcBusinessState current, NpcCandidate alternative,
                NpcGenerationSettings settings, RegionalShipSnapshot ship)
            {
                var personality = company.Npc!.Personality;
                var route = alternative.Route!;
                // Positive observed returns are evidence worth protecting; internal routes are measured
                // against their estimated downstream contribution even when the hull records no sales.
                var prior = Math.Max(0, Math.Max(current.ExpectedProfitPerDay, current.ObservedProfitPerDay));
                var committed = checked(current.StartedDay + settings.FleetCommitmentDays);
                var delay = (long)route.PositioningDays + (ship.CargoUnits > 0 ? current.Route!.CycleDays : 0);
                var switching = (long)Math.Min(long.MaxValue, EconomicUnits.Coins(settings.FleetSwitchingCost) + prior * (decimal)delay);
                var minimum = Math.Max(EconomicUnits.Coins(settings.MinimumProfitPerDay),
                    (long)Math.Min(long.MaxValue, prior * (decimal)(settings.SwitchingImprovementPercent + (100 - personality.Adaptability) / 2) / 100));
                var uncertainty = Math.Max(0, 100 - alternative.Reliability) * (100 - personality.RiskTolerance);
                var incremental = (long)Math.Max(long.MinValue, route.ProfitPerDay * (1 - uncertainty / 20000m) - prior -
                    (decimal)switching / settings.MediumObservationDays);
                var reason = Day < committed ? "Current ship assignment is within its minimum commitment period" :
                    incremental <= minimum ? "Retained ship: improvement does not cover transition costs, uncertainty or current contribution" : null;
                return new NpcCandidate(alternative.Id, NpcOpportunityKind.ReassignShip, alternative.SourcePortId, alternative.DestinationPortId,
                    alternative.GoodId, alternative.Duration, incremental, alternative.Investment, alternative.Reliability, ship.Id,
                    blocker: reason, quantity: alternative.Quantity, route: route, currentContribution: prior,
                    switchingCost: switching, minimumImprovement: minimum, committedUntil: committed);
            }

            private static int WholeCargo(int quantity) => quantity - quantity % EconomicUnits.QuantityScale;

            private static long BulkPrice(RegionalPortSnapshot port, string good, TradeDirection direction, int quantity) =>
                port.Quotes[good].Price(new TradeCommand(direction, good, quantity), port.Inventory[good]).TotalAmount;
        }
    }
}
