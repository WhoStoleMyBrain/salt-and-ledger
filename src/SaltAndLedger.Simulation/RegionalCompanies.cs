using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            internal void PlanCompanies()
            {
                if (Economy == null || before.RunIdentity == null) return;
                var settings = before.RunIdentity.GenerationConfiguration.Npc;
                var controllers = Companies.Values.Where(company => company.Npc != null).ToArray();
                if (controllers.Length == 0) return;

                var reviews = controllers.Where(company => Day >= company.Npc!.NextReviewDay).ToArray();
                var analysis = reviews.Length == 0 ? null : RegionalEconomicAnalysis.Build(before, content);
                foreach (var company in controllers)
                {
                    var plan = company.Npc!;
                    if (plan.ReservationId != null && Day >= plan.ReservationUntilDay)
                        company.Npc = plan = plan.With(clearReservation: true);

                    var businesses = plan.Businesses.ToList();
                    ServiceCompanyFleet(company, businesses);
                    if (Day < plan.NextReviewDay)
                    {
                        if (!plan.Businesses.SequenceEqual(businesses)) company.Npc = plan.With(businesses: businesses);
                        continue;
                    }

                    var reserve = plan.OperatingReserve(settings);
                    var strategyReview = Day >= plan.NextStrategyDay;
                    // The shared observations use the last completed day. Execution feasibility and capacity
                    // added by earlier companies are checked against the working transaction.
                    var world = View();
                    ReviewCompanyIndustries(company, businesses, world, analysis!, settings, reserve, strategyReview);
                    var withdrawal = ReviewCommercialBusinesses(company, businesses, world, analysis!, settings, reserve);
                    var focus = strategyReview ? StrategicFocus(businesses, company.Cash, reserve) : plan.Focus;

                    var candidates = TradeCandidates(company, plan, businesses, world, analysis!, settings, reserve)
                        .Take(settings.CandidateLimit)
                        .Concat(IndustryCandidates(company, businesses, world, analysis!, settings, reserve).Take(settings.CandidateLimit))
                        .Select(candidate => (Candidate: candidate, Evaluation: ScoreOpportunity(company, plan, candidate,
                            settings, reserve, strategyReview, focus)))
                        .OrderByDescending(option => option.Evaluation.Reason == Feasible)
                        .ThenByDescending(option => option.Evaluation.Score)
                        .ThenBy(option => option.Candidate.Id, StringComparer.Ordinal)
                        .Take(settings.CandidateLimit).ToArray();

                    var randomState = plan.RandomState;
                    var selected = SelectOpportunity(candidates.Select(option => option.Evaluation).ToArray(), plan, settings, ref randomState);
                    string? reservation = null;
                    var purpose = withdrawal ?? "Holding capital and continuing existing businesses";
                    var evaluations = candidates.Select(option => option.Evaluation).ToList();
                    if (selected >= 0)
                    {
                        var choice = candidates[selected].Candidate;
                        var committed = choice.Industry
                            ? CommitIndustry(company, businesses, choice, reserve)
                            : CommitCommercialBusiness(company, businesses, choice, settings, reserve);
                        if (committed)
                        {
                            purpose = choice.Kind + " " + choice.GoodId + " at " + choice.DestinationPortId;
                            reservation = choice.Id;
                        }
                        evaluations[selected] = evaluations[selected].WithResult(committed ? "Committed" : "Execution feasibility changed", committed);
                    }

                    var retained = evaluations
                        .OrderByDescending(evaluation => evaluation.Selected)
                        .ThenByDescending(evaluation => evaluation.Reason != Feasible)
                        .Take(settings.DiagnosticLimit).ToArray();
                    company.Npc = company.Npc!.With(nextReviewDay: checked(Day + settings.BusinessIntervalDays),
                        nextStrategyDay: strategyReview ? checked(Day + settings.InvestmentIntervalDays) : plan.NextStrategyDay,
                        focus: focus, businesses: businesses, decisions: retained, lastInvestment: purpose, randomState: randomState,
                        lastReviewDay: Day, reservationId: reservation,
                        reservationUntilDay: reservation == null ? (long?)null : checked(Day + settings.ReservationDays),
                        clearReservation: reservation == null || settings.ReservationDays == 0);
                    ServiceCompanyFleet(company, businesses);
                    company.Npc = company.Npc.With(businesses: businesses);
                    Changed = true;
                }
            }

            private const string Feasible = "Feasible";

            private static string StrategicFocus(IReadOnlyList<NpcBusinessState> businesses, long cash, long reserve)
            {
                if (cash <= reserve) return "Preserve liquidity";
                var profitable = businesses.Where(business => business.Status == NpcBusinessStatus.Active &&
                    business.ObservedProfitPerDay > 0).ToArray();
                if (profitable.Any(business => business.Kind == NpcBusinessKind.Industry) &&
                    profitable.Any(business => business.Kind == NpcBusinessKind.Trade))
                    return "Develop the portfolio";
                if (profitable.Any(business => business.Kind == NpcBusinessKind.Industry)) return "Strengthen production";
                if (profitable.Any(business => business.Kind == NpcBusinessKind.Trade)) return "Expand commerce";
                return "Explore new business";
            }

            private NpcOpportunityEvaluation ScoreOpportunity(WorkingCompany company, NpcCompanyState plan, NpcCandidate candidate,
                NpcGenerationSettings settings, long reserve, bool strategyReview, string focus)
            {
                var profit = candidate.ProfitPerDay;
                var coin = EconomicUnits.MoneyScale;
                var payback = profit > 0 ? (long)Math.Ceiling((decimal)candidate.Investment / profit) : long.MaxValue;
                var minimumProfit = EconomicUnits.Coins(settings.MinimumProfitPerDay);
                var requiredReliability = 10 + (100 - plan.Personality.RiskTolerance) / 3;
                var reason = candidate.Blocker;
                if (Companies.Values.Any(other => other.Id != company.Id && other.Npc?.ReservationId == candidate.Id &&
                    other.Npc.ReservationUntilDay > Day))
                    reason = "Reserved by a recent NPC commitment";
                else if (candidate.Investment > Math.Max(0, company.Cash - reserve))
                    reason = "Insufficient cash above the operating reserve";
                else if (candidate.Industry && !strategyReview && candidate.Investment > 0)
                    reason ??= "Capital project waits for strategic review";
                else if (profit <= 0 || profit < minimumProfit)
                    reason ??= "Expected incremental profit is below the threshold";
                else if (payback > settings.MaximumPaybackDays)
                    reason ??= "Expected payback exceeds the investment horizon";
                else if (candidate.Reliability < requiredReliability)
                    reason ??= "Insufficient recurring evidence for company risk tolerance";

                var profitScore = (long)decimal.Truncate(profit * (decimal)settings.ProfitWeight / coin);
                var returnScore = payback == long.MaxValue ? 0 :
                    settings.ReturnWeight * Math.Max(0L, settings.MaximumPaybackDays - payback) / settings.MaximumPaybackDays;
                var reliabilityScore = (long)settings.ReliabilityWeight * (candidate.Reliability - requiredReliability) / 100;
                var preferred = candidate.Industry
                    ? focus == "Strengthen production" || plan.Profile == NpcCompanyProfile.Industrial
                    : focus == "Expand commerce" || plan.Profile == NpcCompanyProfile.Merchant;
                var preferenceScore = preferred ? settings.ProfitWeight / 5 : 0;
                var score = checked(profitScore + returnScore + reliabilityScore + preferenceScore);
                if (score <= 0) reason ??= "No investment clears the minimum score";
                return new NpcOpportunityEvaluation(candidate.Id, candidate.Kind, candidate.SourcePortId, candidate.DestinationPortId,
                    candidate.GoodId, candidate.Duration, profit, candidate.Investment, payback, profitScore, returnScore,
                    reliabilityScore, preferenceScore, score, reason ?? Feasible, false);
            }

            private static int SelectOpportunity(IReadOnlyList<NpcOpportunityEvaluation> ranked, NpcCompanyState plan,
                NpcGenerationSettings settings, ref uint state)
            {
                if (ranked.Count == 0 || ranked[0].Reason != Feasible) return -1;
                var band = settings.SelectionBandPercent * plan.Personality.Exploration / 100;
                var threshold = Math.Max(1, (long)(ranked[0].Score * (100m - band) / 100));
                var count = 0;
                decimal total = 0;
                while (count < ranked.Count && ranked[count].Reason == Feasible && ranked[count].Score >= threshold)
                    total += ranked[count++].Score;
                if (count == 1 || band == 0) return 0;
                state = NpcPersonality.Next(state);
                var selection = total * state / (uint.MaxValue + 1m);
                for (var index = 0; index < count; index++)
                {
                    selection -= ranked[index].Score;
                    if (selection < 0) return index;
                }
                return count - 1;
            }

            private string? ReviewCommercialBusinesses(WorkingCompany company, List<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve)
            {
                string? action = null;
                for (var index = 0; index < businesses.Count; index++)
                {
                    var business = businesses[index];
                    if (business.Kind != NpcBusinessKind.Trade || business.Status != NpcBusinessStatus.Active ||
                        Day < business.ReviewDay || !world.Ships.TryGetValue(business.AssetId, out var ship)) continue;
                    var forecast = ForecastTrade(company, world, analysis, settings, reserve, business.SourcePortId,
                        business.DestinationPortId, business.GoodId, ship, existingRoute: true);
                    var elapsed = Math.Max(1, Day - business.LastMeasurementDay);
                    var realized = (business.RealizedProfit - business.LastReviewedProfit) / elapsed;
                    var observed = (realized + business.ObservedProfitPerDay) / 2;
                    var hurdle = EconomicUnits.Coins(settings.MinimumProfitPerDay) *
                        (settings.SwitchingImprovementPercent + company.Npc!.Personality.Adaptability) / 100;
                    var temporaryFinished = business.Duration == NpcOpportunityDuration.Temporary;
                    var declining = forecast.ProfitPerDay < hurdle && realized <= 0 &&
                        (observed <= 0 || business.ExpectedProfitPerDay < hurdle);
                    if (temporaryFinished || declining)
                    {
                        businesses[index] = business.With(expectedProfitPerDay: forecast.ProfitPerDay, observedProfitPerDay: observed,
                            status: NpcBusinessStatus.Draining, reviewDay: Day, lastReviewedProfit: business.RealizedProfit, lastMeasurementDay: Day);
                        action = temporaryFinished ? "Completing temporary " + business.GoodId + " trade" :
                            "Withdrawing " + business.GoodId + " shipping after weak results";
                    }
                    else
                        businesses[index] = business.With(expectedProfitPerDay: forecast.ProfitPerDay, observedProfitPerDay: observed,
                            reviewDay: checked(Day + settings.BusinessIntervalDays), lastReviewedProfit: business.RealizedProfit, lastMeasurementDay: Day);
                }
                return action;
            }

            private bool CommitCommercialBusiness(WorkingCompany company, List<NpcBusinessState> businesses,
                NpcCandidate candidate, NpcGenerationSettings settings, long reserve)
            {
                if (candidate.Quantity < before.QuantityScale || candidate.Investment > Math.Max(0, company.Cash - reserve))
                    return false;
                var shipId = candidate.AssetId;
                if (shipId == null)
                {
                    var attempt = View().PreviewShipCommission(company.Id, Economy!.Configuration.ShipwrightPortId);
                    if (attempt.Outcome != DevelopmentOutcome.Started) return false;
                    CommissionShip(company.Id, attempt.PortId);
                    shipId = attempt.AssetId!;
                }
                else if (!Ships.TryGetValue(shipId, out var ship) || ship.Configuration.OwnerId != company.Id ||
                    ship.CargoUnits != 0 || businesses.Any(business => business.AssetId == shipId))
                    return false;

                businesses.Add(new NpcBusinessState(candidate.Id, NpcBusinessKind.Trade, shipId, candidate.SourcePortId,
                    candidate.DestinationPortId, candidate.GoodId, null, Day, candidate.ProfitPerDay, 0,
                    Ships.ContainsKey(shipId) ? NpcBusinessStatus.Positioning : NpcBusinessStatus.Building,
                    checked(Day + settings.CommitmentDays), shipmentQuantity: candidate.Quantity,
                    minimumSalePrice: candidate.MinimumSalePrice, duration: candidate.Duration));
                return true;
            }

            private void ServiceCompanyFleet(WorkingCompany company, List<NpcBusinessState> businesses)
            {
                ServiceIndustrialDistribution(company, businesses);
                for (var index = businesses.Count - 1; index >= 0; index--)
                {
                    var business = businesses[index];
                    if (business.Kind != NpcBusinessKind.Trade || !Ships.TryGetValue(business.AssetId, out var ship)) continue;

                    if (business.Status == NpcBusinessStatus.Draining)
                    {
                        ship.AutomationEnabled = false;
                        if (ship.Dock == null) continue;
                        ship.Policy = null;
                        if (ship.CargoUnits > 0)
                        {
                            var start = Accounting.EventCount;
                            DrainCompanyCargo(ship, business);
                            var margin = Accounting.RealizedTradingMargin(business.AssetId, start);
                            if (margin != 0)
                                businesses[index] = business.With(realizedProfit: checked(business.RealizedProfit + margin));
                            continue;
                        }
                        businesses.RemoveAt(index);
                    }
                    else if (ship.Dock != null && (business.Status == NpcBusinessStatus.Positioning ||
                        business.Status == NpcBusinessStatus.Building))
                    {
                        if (ship.Dock != business.SourcePortId)
                        {
                            Depart(business.AssetId, business.SourcePortId);
                            businesses[index] = business.With(status: NpcBusinessStatus.Positioning);
                            continue;
                        }
                        ship.Policy = new TradeRoutePolicy(business.SourcePortId, business.DestinationPortId,
                            new RouteLeg(business.GoodId, business.ShipmentQuantity, before.QuantityScale,
                                long.MaxValue, business.MinimumSalePrice),
                            cashReserve: company.Npc!.OperatingReserve(before.RunIdentity!.GenerationConfiguration.Npc), allowEmptyReturn: true);
                        ship.AutomationEnabled = true;
                        var settings = before.RunIdentity!.GenerationConfiguration.Npc;
                        businesses[index] = business.With(status: NpcBusinessStatus.Active,
                            reviewDay: Math.Max(business.ReviewDay, checked(Day + settings.CommitmentDays)),
                            lastMeasurementDay: Day);
                    }
                }
            }

            private void DrainCompanyCargo(WorkingShip ship, NpcBusinessState business)
            {
                var port = Ports[ship.Dock!];
                var good = business.GoodId;
                var stock = port.Inventory.GetQuantity(good);
                var cargo = ship.Cargo.GetQuantity(good);
                var scale = before.QuantityScale;
                var quantity = Math.Min(cargo, int.MaxValue - stock) / scale;
                while (quantity > 0 && !port.Quotes[good].FitsBudget(TradeDirection.Sell, stock, quantity * scale, port.Cash))
                    quantity--;
                if (quantity == 0)
                {
                    var alternate = Ports.Values.Where(market => market.Configuration.Id != port.Configuration.Id &&
                        market.Inventory.GetQuantity(good) <= int.MaxValue - scale &&
                        market.Quotes[good].FitsBudget(TradeDirection.Sell, market.Inventory.GetQuantity(good), scale, market.Cash))
                        .OrderByDescending(market => market.Quotes[good].AtStock(market.Inventory.GetQuantity(good)).Bid)
                        .ThenBy(market => market.Configuration.Id, StringComparer.Ordinal).FirstOrDefault();
                    if (alternate != null) Depart(business.AssetId, alternate.Configuration.Id);
                    return;
                }
                Trade(business.AssetId, port.Configuration.Id, new TradeCommand(TradeDirection.Sell, good, quantity * scale));
            }

            internal void RunDailyShip(string shipId)
            {
                var ship = Ships[shipId];
                if (!ship.AutomationEnabled) return;
                var start = Accounting.EventCount;
                var firstTrade = Trades.Count;
                RunAutomation(shipId, ship.Itinerary == null ? MaximumDocksideActions : CargoItineraryPolicy.MaximumDailyOperations);
                RecordTradePerformance(shipId, start, firstTrade);
            }

            private void RecordTradePerformance(string shipId, int start, int firstTrade)
            {
                var company = Companies[Ships[shipId].Configuration.OwnerId];
                if (company.Npc == null) return;
                var margin = Accounting.RealizedTradingMargin(shipId, start);
                var soldOut = Ships[shipId].CargoUnits == 0 && Trades.Skip(firstTrade).Any(trade =>
                    trade.Trade.Direction == TradeDirection.Sell && trade.Trade.Outcome == TradeOutcome.Traded);
                if (margin == 0 && !soldOut) return;
                var businesses = company.Npc.Businesses.ToList();
                var index = businesses.FindIndex(business => business.Kind == NpcBusinessKind.Trade && business.AssetId == shipId);
                if (index < 0) return;
                var business = businesses[index];
                var completed = soldOut && business.Duration == NpcOpportunityDuration.Temporary;
                businesses[index] = business.With(realizedProfit: checked(business.RealizedProfit + margin),
                    status: completed ? NpcBusinessStatus.Draining : business.Status);
                if (completed) Ships[shipId].AutomationEnabled = false;
                company.Npc = company.Npc.With(businesses: businesses,
                    lastInvestment: completed ? "Completed temporary " + business.GoodId + " shipment" : null);
            }

            internal IEnumerable<string> DailyShipOrder()
            {
                var stable = Ships.Values.OrderBy(ship => ship.Configuration.Priority)
                    .ThenBy(ship => ship.Configuration.Ship.Id, StringComparer.Ordinal).ToArray();
                if (before.RunIdentity == null || Companies.Values.All(company => company.Npc == null))
                    return stable.Select(ship => ship.Configuration.Ship.Id);
                // Each docked automated company gets one action slot before another hull of
                // the same company. Both owner and intra-fleet priority rotate with the day.
                var companies = stable.Where(ship => ship.AutomationEnabled && ship.Dock != null)
                    .GroupBy(ship => ship.Configuration.OwnerId)
                    .OrderBy(group => group.Key, StringComparer.Ordinal)
                    .Select(group => group.ToArray()).ToArray();
                var ordered = new List<string>();
                var maximumFleetSize = companies.Length == 0 ? 0 : companies.Max(group => group.Length);
                for (var rank = 0; rank < maximumFleetSize; rank++)
                {
                    for (var slot = 0; slot < companies.Length; slot++)
                    {
                        var group = companies[((int)(Day % companies.Length) + slot) % companies.Length];
                        if (rank < group.Length)
                            ordered.Add(group[((int)(Day % group.Length) + rank) % group.Length].Configuration.Ship.Id);
                    }
                }
                // In-transit itineraries still record their sailing decision and keep their cursor.
                // They do not participate in the competition for dockside stock or settlement cash.
                ordered.AddRange(stable.Where(ship => ship.AutomationEnabled && ship.Dock == null && ship.Itinerary != null)
                    .Select(ship => ship.Configuration.Ship.Id));
                return ordered;
            }

            private RegionalDecision FitCommercialPurchase(RegionalDecision decision)
            {
                var ship = Ships[decision.ShipId];
                var detail = decision.Detail;
                if (Companies[ship.Configuration.OwnerId].Npc == null || ship.Policy == null ||
                    decision.Action != AutomationAction.BuyAndDepart || detail?.Preview == null || detail.Trade == null)
                    return decision;

                var leg = ship.Policy.Outbound;
                var origin = Ports[detail.Trade.PortId];
                var destination = Ports[ship.Policy.DestinationPortId];
                var purchase = detail.Preview;
                var good = leg.GoodId;
                var sourceStock = origin.Inventory.GetQuantity(good);
                var destinationStock = destination.Inventory.GetQuantity(good);
                var maximum = TradeQuantityCalculator.Maximum(destination.Quotes[good], TradeDirection.Sell, destinationStock,
                    purchase.ExecutedQuantity, destination.Cash, 0, 0, purchase.ExecutedQuantity, leg.MinSellPrice);
                var quantity = before.QuantityScale * LargestAvailableShipment(origin.Quotes[good], destination.Quotes[good],
                    sourceStock, destinationStock, before.QuantityScale, maximum / before.QuantityScale,
                    purchase.TraderCashChange.Before - ship.Policy.CashReserve, destination.Cash,
                    before.Circulation?.Configuration.FeesEnabled == true ? CirculationConfiguration.FeeDenominator : 0);

                if (quantity < leg.MinShipmentQuantity)
                    return new RegionalDecision(decision.Before, decision.ShipId, decision.Stage, AutomationAction.Wait,
                        "Current destination quote or cash cannot support this shipment.");
                if (quantity == purchase.ExecutedQuantity) return decision;

                var order = new PortTradeCommand(origin.Configuration.Id, TradeDirection.Buy, good, quantity);
                var preview = decision.Before.PreviewTrade(decision.ShipId, order.PortId, order.Trade);
                var fitted = new AutomationDecision(detail.Before, decision.Stage, decision.Action, detail.Reason,
                    order, detail.Departure, preview);
                return new RegionalDecision(decision.Before, decision.ShipId, decision.Stage, decision.Action,
                    "Reduce the shipment to the largest profitable quantity at current quotes.", fitted);
            }
        }
    }
}
