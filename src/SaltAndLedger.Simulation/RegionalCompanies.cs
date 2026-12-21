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
                        if (!plan.Businesses.SequenceEqual(businesses))
                        {
                            company.Npc = plan.With(businesses: businesses);
                            foreach (var port in PrivateFacilities.Values.Where(f => f.OwnerId == company.Id).Select(f => f.PortId).Distinct(StringComparer.Ordinal))
                                ConfigureCompanyWarehouse(company.Id, port, plan.OperatingReserve(settings), businesses);
                        }
                        continue;
                    }

                    company.Npc = plan = plan.With(businesses: businesses);
                    var reserve = plan.OperatingReserve(settings);
                    var strategyReview = Day >= plan.NextStrategyDay;
                    // The shared observations use the last completed day. Execution feasibility and capacity
                    // added by earlier companies are checked against the working transaction.
                    var world = View();
                    ReviewCompanyIndustries(company, businesses, world, analysis!, settings, reserve, strategyReview);
                    var withdrawal = ReviewCommercialBusinesses(company, businesses, world, analysis!, settings, reserve);
                    var focus = strategyReview ? StrategicFocus(businesses, company.Cash, reserve) : plan.Focus;

                    var trading = TradeCandidates(company, plan, businesses, world, analysis!, settings, reserve)
                        .Take(settings.CandidateLimit).ToArray();
                    var projects = IndustryCandidates(company, businesses, world, analysis!, settings, reserve)
                        .Take(settings.CandidateLimit).ToArray();
                    var sourcing = SupplyProjects(company, businesses, world, analysis!, settings, reserve, projects).FirstOrDefault();
                    var candidates = (sourcing == null ? trading.AsEnumerable() : trading
                        .Where(c => c.Id != sourcing.Id).Append(sourcing))
                        .Concat(projects)
                        .Concat(IntegratedIndustryCandidates(company, businesses, world, analysis!, settings, reserve).Take(settings.CandidateLimit))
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
                            purpose = choice.Kind + " " + choice.GoodId + " at " + choice.DestinationPortId +
                                (choice == sourcing ? " for " + choice.BlueprintId : "");
                            reservation = choice.Id;
                        }
                        evaluations[selected] = evaluations[selected].WithResult(committed ? "Committed" : "Execution feasibility changed", committed);
                    }

                    var retained = evaluations
                        .OrderByDescending(evaluation => evaluation.Selected)
                        .ThenByDescending(evaluation => evaluation.CurrentContributionPerDay > 0 && evaluation.Route?.ProfitPerDay > 0)
                        .ThenByDescending(evaluation => evaluation.Reason != Feasible)
                        .Take(settings.DiagnosticLimit).ToArray();
                    company.Npc = company.Npc!.With(nextReviewDay: checked(Day + settings.BusinessIntervalDays),
                        nextStrategyDay: strategyReview ? checked(Day + settings.InvestmentIntervalDays) : plan.NextStrategyDay,
                        focus: focus, businesses: businesses, decisions: retained, lastInvestment: purpose, randomState: randomState,
                        lastReviewDay: Day, reservationId: reservation,
                        reservationUntilDay: reservation == null ? (long?)null : checked(Day + settings.ReservationDays),
                        clearReservation: reservation == null || settings.ReservationDays == 0);
                    ServiceCompanyFleet(company, businesses);
                    if (strategyReview) ReviewModes(company, businesses, world, reserve);
                    foreach (var port in PrivateFacilities.Values.Where(f => f.OwnerId == company.Id).Select(f => f.PortId).Distinct(StringComparer.Ordinal))
                        ConfigureCompanyWarehouse(company.Id, port, reserve, businesses);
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
                    reliabilityScore, preferenceScore, score, reason ?? Feasible, false, candidate.Route, candidate.AssetId,
                    candidate.CurrentContribution, candidate.SwitchingCost, candidate.MinimumImprovement, candidate.CommittedUntil);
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

            internal IEnumerable<string> DailyShipOrder()
            {
                var stable = Ships.Values.OrderBy(ship => ship.Configuration.Priority)
                    .ThenBy(ship => ship.Configuration.Ship.Id, StringComparer.Ordinal).ToArray();
                if (before.RunIdentity == null || Companies.Values.All(company => company.Npc == null))
                    return stable.Select(ship => ship.Configuration.Ship.Id);
                // Each docked automated company gets one action slot before another hull of
                // the same company. Both owner and intra-fleet priority rotate with the day.
                var companies = stable.Where(ship => ship.Dock != null && (ship.AutomationEnabled || HasFreightToDrain(ship)))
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
                ordered.AddRange(stable.Where(ship => ship.Configuration.IsPlayer && ship.AutomationEnabled && ship.Dock == null && ship.Itinerary != null)
                    .Select(ship => ship.Configuration.Ship.Id));
                return ordered;
            }

        }
    }
}
