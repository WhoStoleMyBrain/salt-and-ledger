using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            private readonly Dictionary<int, CommercialTravelTimes> commercialTravelTimes = new Dictionary<int, CommercialTravelTimes>();
            private IReadOnlyList<CommercialProspect>? commercialProspects;

            private static string CommercialOpportunityId(string source, string destination, string good) =>
                "route:" + source + ":" + destination + ":" + good;

            private IEnumerable<NpcCandidate> TradeCandidates(WorkingCompany company, NpcCompanyState plan,
                IReadOnlyList<NpcBusinessState> businesses, RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis,
                NpcGenerationSettings settings, long reserve)
            {
                commercialProspects ??= DiscoverCommercialProspects(world, analysis, settings);
                var assigned = new HashSet<string>(businesses.Select(b => b.AssetId), StringComparer.Ordinal);
                var available = world.Ships.Values.Where(ship => ship.OwnerId == company.Id && ship.DockedPortId != null &&
                    ship.CargoUnits == 0 && ship.Policy == null && ship.IndustrialPolicy == null && ship.Itinerary == null &&
                    !assigned.Contains(ship.Id)).ToArray();

                // Choosing a berth is cheap. Exact inventory-edge totals are limited to the configured shortlist.
                var duration = TravelTimes(world, settings.Speed);
                var yard = world.Economy!.Configuration.ShipwrightPortId;
                var ranked = commercialProspects.OrderByDescending(prospect => prospect.Priority / (1m +
                    (available.Length == 0 ? duration.Days(yard, prospect.Source) :
                        available.Min(ship => TravelTimes(world, ship.Configuration.Speed).Days(ship.DockedPortId!, prospect.Source)))))
                    .ThenBy(prospect => prospect.Source == plan.HomePortId ? 0 : 1)
                    .ThenBy(prospect => prospect.Id, StringComparer.Ordinal).Take(settings.CandidateLimit);
                var hull = available.Length == 0
                    ? world.PreviewShipCommission(company.Id, world.Economy!.Configuration.ShipwrightPortId)
                    : null;
                var commitments = ReadCommercialCommitments(world);
                reserve = TradeWorkingReserve(company, businesses, world, reserve);
                foreach (var prospect in ranked)
                {
                    if (available.Length == 0)
                    {
                        var candidate = ForecastCommercialVoyage(company, world, analysis, settings, reserve,
                            prospect.Source, prospect.Destination, prospect.Good, null, false, hull, commitments);
                        yield return ClassifyRouteExpansion(businesses, candidate);
                        continue;
                    }

                    NpcCandidate? best = null;
                    foreach (var ship in available)
                    {
                        var candidate = ForecastCommercialVoyage(company, world, analysis, settings, reserve,
                            prospect.Source, prospect.Destination, prospect.Good, ship, false, null, commitments);
                        if (best == null || (best.Blocker != null && candidate.Blocker == null) ||
                            ((best.Blocker == null) == (candidate.Blocker == null) &&
                             candidate.ProfitPerDay > best.ProfitPerDay))
                            best = candidate;
                    }
                    if (best != null) yield return ClassifyRouteExpansion(businesses, best);
                }
            }

            private static NpcCandidate ClassifyRouteExpansion(IReadOnlyList<NpcBusinessState> businesses, NpcCandidate candidate)
            {
                if (candidate.Duration == NpcOpportunityDuration.Temporary ||
                    !businesses.Any(b => b.Kind == NpcBusinessKind.Trade && b.Status != NpcBusinessStatus.Draining &&
                        b.SourcePortId == candidate.SourcePortId && b.DestinationPortId == candidate.DestinationPortId &&
                        b.GoodId == candidate.GoodId))
                    return candidate;
                return new NpcCandidate(candidate.Id, NpcOpportunityKind.ExpandRoute, candidate.SourcePortId,
                    candidate.DestinationPortId, candidate.GoodId, candidate.Duration, candidate.ProfitPerDay,
                    candidate.Investment, candidate.Reliability, candidate.AssetId, blocker: candidate.Blocker,
                    quantity: candidate.Quantity, minimumSalePrice: candidate.MinimumSalePrice);
            }

            private NpcCandidate ForecastTrade(WorkingCompany company, RegionalWorldSnapshot world,
                RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve,
                string source, string destination, string good, RegionalShipSnapshot? ship, bool existingRoute = false) =>
                ForecastCommercialVoyage(company, world, analysis, settings, reserve, source, destination, good, ship,
                    existingRoute, ship == null ? world.PreviewShipCommission(company.Id, world.Economy!.Configuration.ShipwrightPortId) : null,
                    existingRoute ? null : ReadCommercialCommitments(world));

            private NpcCandidate ForecastCommercialVoyage(WorkingCompany company, RegionalWorldSnapshot world,
                RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve, string source,
                string destination, string good, RegionalShipSnapshot? ship, bool existingRoute, DevelopmentAttempt? hull,
                CommercialCommitments? commitments)
            {
                var supply = analysis[source, good];
                var demand = analysis[destination, good];
                var sourceMarket = world.Ports[source];
                var destinationMarket = world.Ports[destination];
                var config = world.Economy!.Configuration;
                var step = world.QuantityScale;
                var sourceStock = sourceMarket.Inventory[good];
                var destinationStock = destinationMarket.Inventory[good];
                var speed = ship?.Configuration.Speed ?? config.ShipSpeed;
                var capacity = ship?.CargoCapacity ?? config.ShipCapacity;
                var originReserve = ship?.Configuration.MinimumOriginStock ?? 0;
                var location = ship?.DockedPortId ?? ship?.DestinationPortId ?? config.ShipwrightPortId;
                var times = TravelTimes(world, speed);
                var pathDays = times.Days(source, destination);
                var cycleDays = 2L * pathDays;
                var setupDays = existingRoute ? 0L : (long)times.Days(location, source) +
                    (ship?.RemainingTravelDays ?? config.ShipConstructionDays);
                var invested = hull?.Payment ?? 0;

                // A temporary stock discrepancy may support a voyage even without a repeatable flow.
                // Recurring business requires a lasting supply and somewhere to sell it at each cycle.
                var sourceRate = Math.Max(0m, Math.Max(supply.SustainableMarketSupplyPerDay, supply.Medium.PublicProductionPerDay)
                    - supply.MarketDemandPerDay);
                var destinationRate = demand.ForecastShortagePerDay;
                var mediumMargin = Spread(supply.Medium.AverageAsk, demand.Medium.AverageBid);
                var recurring = IsRecurringCommercialFlow(supply, demand, settings, sourceRate, destinationRate);
                var duration = recurring ? NpcOpportunityDuration.Recurring : NpcOpportunityDuration.Temporary;
                var kind = demand.EffectiveIndustrialDemandPerDay > demand.Medium.IndustrialConsumptionPerDay
                    ? NpcOpportunityKind.SupplyInput
                    : recurring ? NpcOpportunityKind.NewRoute : NpcOpportunityKind.RedistributeSurplus;
                var id = CommercialOpportunityId(source, destination, good);
                var reliability = recurring ? Math.Min(100, 50 + supply.Medium.Days * 50 / settings.MediumObservationDays) :
                    Math.Max(10, 40 - (int)Math.Min(30L, (setupDays + pathDays) * 2));

                NpcCandidate Blocked(string reason) => new NpcCandidate(id, kind, source, destination, good,
                    duration, 0, invested, reliability, ship?.Id, blocker: reason);

                if (pathDays == int.MaxValue || setupDays >= int.MaxValue) return Blocked("No usable sea connection");
                if (ship == null)
                {
                    if (hull?.Outcome != DevelopmentOutcome.Started)
                        return Blocked(hull?.Reason ?? "No ship available");
                    if (!recurring) return Blocked("Temporary spread cannot support a hull order");
                }
                if (sourceStock < Math.Max(step, originReserve)) return Blocked("Insufficient source stock for one shipment");
                if (destinationMarket.MarketCash == 0) return Blocked("Destination market cannot pay");
                if (company.Cash <= reserve || company.Cash - reserve <= invested)
                    return Blocked("Operating reserve protects remaining cash");

                var budget = company.Cash - reserve - invested;
                var maximum = Math.Min(capacity, Math.Min(sourceStock, int.MaxValue - destinationStock)) / step;

                // Existing sales and inbound cargo are already in the market forecast. An additional
                // route can replenish only the remaining funded shortage at its planned arrival cadence.
                var flow = Math.Min(sourceRate, destinationRate);
                if (recurring && !existingRoute)
                {
                    var creditedInbound = Math.Max(demand.RecurringDeliveriesPerDay, demand.ExpectedInboundPerDay);
                    var additionalInbound = Math.Max(0, (commitments?.Inbound(destination, good) ?? 0) - creditedInbound);
                    flow = RemainingCommercialFlow(sourceRate, destinationRate,
                        commitments?.Outbound(source, good) ?? 0, additionalInbound);
                    if (flow == 0) return Blocked("Committed shipping covers the recurring flow");
                    maximum = Math.Min(maximum, (int)Math.Max(1m, Math.Min(maximum, decimal.Floor(flow * cycleDays / step))));
                }

                var buy = sourceMarket.Quotes[good];
                var sell = destinationMarket.Quotes[good];
                var feeDenominator = world.Circulation?.Configuration.FeesEnabled == true
                    ? CirculationConfiguration.FeeDenominator : 0;
                var lots = LargestAvailableShipment(buy, sell, sourceStock, destinationStock, step, maximum,
                    budget, destinationMarket.MarketCash, feeDenominator);
                if (lots == 0) return Blocked("No whole shipment clears both marginal prices and cash limits");

                var quantity = checked(lots * step);
                var purchase = buy.Price(new TradeCommand(TradeDirection.Buy, good, quantity), sourceStock);
                var sale = sell.Price(new TradeCommand(TradeDirection.Sell, good, quantity), destinationStock);
                var conservativeFee = feeDenominator == 0 ? 0 :
                    sale.TotalAmount / feeDenominator + (sale.TotalAmount % feeDenominator == 0 ? 0 : 1);
                var grossBreakEven = feeDenominator == 0 ? (decimal)purchase.TotalAmount :
                    decimal.Ceiling((decimal)purchase.TotalAmount * feeDenominator / (feeDenominator - 1));
                var floor = Math.Max(1, (long)decimal.Ceiling(grossBreakEven / quantity));
                var lotProfit = sale.TotalAmount - conservativeFee - purchase.TotalAmount;

                // De-rate a good current quote whenever the medium average shows a weaker edge.
                // The hypothetical shipment is still valued using executable bulk quotes.
                var currentMargin = Spread(supply.Ask, demand.Bid);
                var historyReduction = supply.Medium.Days == 0 || demand.Medium.Days == 0 ? 0m :
                    Math.Min(lotProfit / 2m, Math.Max(0m, currentMargin - mediumMargin) * quantity / 4m);
                var riskAdjustedProfit = lotProfit - historyReduction;
                var expectedProfit = recurring
                    ? riskAdjustedProfit * Math.Min(1m, flow * cycleDays / quantity) /
                      (cycleDays + (decimal)setupDays / Math.Max(1, settings.MediumObservationDays / cycleDays))
                    : riskAdjustedProfit / (setupDays + pathDays);

                return new NpcCandidate(id, kind, source, destination, good, duration, (long)expectedProfit,
                    checked(invested + purchase.TotalAmount), reliability, ship?.Id, quantity: quantity, minimumSalePrice: floor);
            }

            private static long TradeWorkingReserve(WorkingCompany company, IReadOnlyList<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, long reserve)
            {
                var step = world.QuantityScale;
                var balance = Math.Max(0, company.Cash - reserve);
                var remaining = balance;
                foreach (var business in businesses)
                {
                    if (remaining == 0 || business.Kind != NpcBusinessKind.Trade || business.Status == NpcBusinessStatus.Draining)
                        continue;
                    // Loaded routes already funded this trip. Protect only stock that can actually
                    // be bought, at no more than the route's expected break-even price.
                    if (world.Ships.TryGetValue(business.AssetId, out var ship) && ship.CargoUnits != 0)
                        continue;
                    var source = world.Ports[business.SourcePortId];
                    var good = business.GoodId;
                    var stock = source.Inventory[good];
                    var quantity = Math.Min(stock, business.ShipmentQuantity);
                    quantity -= quantity % step;
                    if (quantity == 0) continue;
                    var ask = source.Quotes[good].AtStock(stock).Ask;
                    if (!ask.HasValue || ask.Value > business.MinimumSalePrice) continue;
                    remaining -= (long)Math.Min(remaining, quantity * (decimal)business.MinimumSalePrice);
                }
                return checked(reserve + (balance - remaining));
            }

            private CommercialCommitments ReadCommercialCommitments(RegionalWorldSnapshot world)
            {
                var result = new CommercialCommitments();
                foreach (var business in Companies.Values.SelectMany(c => c.Npc?.Businesses ?? Array.Empty<NpcBusinessState>()))
                {
                    // A paid hull, positioning vessel or profitable route already imposes a claim on
                    // the sustainable flow forecast. At the customer, credit observed/inbound volumes
                    // first so the route's expected capacity is not added a second time.
                    if (business.Kind != NpcBusinessKind.Trade || business.Duration == NpcOpportunityDuration.Temporary ||
                        business.ExpectedProfitPerDay <= 0 ||
                        (business.Status != NpcBusinessStatus.Building && business.Status != NpcBusinessStatus.Positioning &&
                         business.Status != NpcBusinessStatus.Active)) continue;
                    var speed = world.Ships.TryGetValue(business.AssetId, out var ship) ? ship.Configuration.Speed :
                        world.Economy!.Configuration.ShipSpeed;
                    var days = TravelTimes(world, speed).Days(business.SourcePortId, business.DestinationPortId);
                    if (days > 0 && days != int.MaxValue) result.Add(business, business.ShipmentQuantity / (2m * days));
                }
                return result;
            }

            private IReadOnlyList<CommercialProspect> DiscoverCommercialProspects(RegionalWorldSnapshot world,
                RegionalEconomicAnalysis analysis, NpcGenerationSettings settings)
            {
                var result = new List<CommercialProspect>();
                var townIds = world.Ports.Keys.ToArray();
                var times = TravelTimes(world, settings.Speed);
                foreach (var source in townIds)
                {
                    foreach (var good in world.Ports[source].Quotes.Keys.OrderBy(id => id, StringComparer.Ordinal))
                    {
                        var supply = analysis[source, good];
                        if (supply.MarketStock < world.QuantityScale || supply.Ask == null) continue;
                        foreach (var destination in townIds)
                        {
                            if (source == destination || !world.Ports[destination].Quotes.ContainsKey(good)) continue;
                            var demand = analysis[destination, good];
                            var spread = Spread(supply.Ask, demand.Bid);
                            if (spread <= 0) continue;
                            var distance = times.Days(source, destination);
                            if (distance == int.MaxValue) continue;
                            var priority = spread / distance * (demand.ForecastShortagePerDay > 0 ? 2m : 1m);
                            result.Add(new CommercialProspect(CommercialOpportunityId(source, destination, good),
                                source, destination, good, priority));
                        }
                    }
                }
                return result;
            }

            private CommercialTravelTimes TravelTimes(RegionalWorldSnapshot world, int speed)
            {
                if (!commercialTravelTimes.TryGetValue(speed, out var distances))
                    commercialTravelTimes.Add(speed, distances = new CommercialTravelTimes(world, speed));
                return distances;
            }
        }

        internal static bool IsRecurringCommercialFlow(RegionalCommodityEconomy supply, RegionalCommodityEconomy demand,
            NpcGenerationSettings settings, decimal sourceRate, decimal destinationRate)
        {
            var mediumMargin = Spread(supply.Medium.AverageAsk, demand.Medium.AverageBid);
            var longMargin = Spread(supply.Long.AverageAsk, demand.Long.AverageBid);
            return sourceRate > 0 && destinationRate > 0 && mediumMargin > 0 &&
                (longMargin > 0 || supply.Long.Days < settings.MediumObservationDays) &&
                supply.Medium.Days >= Math.Max(1, settings.ShortObservationDays / 2);
        }

        internal static decimal RemainingCommercialFlow(decimal sourceRate, decimal destinationRate,
            decimal committedOutbound, decimal committedInbound) =>
            Math.Max(0m, Math.Min(sourceRate - committedOutbound, destinationRate - committedInbound));

        private static decimal Spread(decimal? ask, decimal? bid) =>
            ask.HasValue && bid.HasValue ? bid.Value - ask.Value : 0m;

        internal static int LargestAvailableShipment(MarketQuote buy, MarketQuote sell, int sourceStock,
            int destinationStock, int step, int maximum, long budget, long marketCash,
            int feeDenominator)
        {
            // Successively larger lots have a dearer last purchase and a cheaper last sale.
            // The paid cost of an additional whole unit is bounded by those price edges.
            var lower = 0;
            var upper = maximum;
            while (lower < upper)
            {
                var middle = lower + (int)(((long)upper - lower + 1) / 2);
                var quantity = checked(middle * step);
                var ask = buy.Pricing?.PriceAtEdge(TradeDirection.Buy, checked(sourceStock - quantity + 1)) ?? buy.Ask;
                var bid = sell.Pricing?.PriceAtEdge(TradeDirection.Sell, checked(destinationStock + quantity)) ?? sell.Bid;
                var netLastBid = feeDenominator == 0 ? bid : (decimal)bid * (feeDenominator - 1) / feeDenominator;
                if (netLastBid > ask && buy.FitsBudget(TradeDirection.Buy, sourceStock, quantity, budget) &&
                    sell.FitsBudget(TradeDirection.Sell, destinationStock, quantity, marketCash))
                    lower = middle;
                else
                    upper = middle - 1;
            }
            return lower;
        }

        private sealed class CommercialCommitments
        {
            private readonly Dictionary<(string Port, string Good), decimal> outbound = new Dictionary<(string Port, string Good), decimal>();
            private readonly Dictionary<(string Port, string Good), decimal> inbound = new Dictionary<(string Port, string Good), decimal>();

            internal decimal Outbound(string port, string good) => Read(outbound, port, good);
            internal decimal Inbound(string port, string good) => Read(inbound, port, good);

            internal void Add(NpcBusinessState business, decimal quantityPerDay)
            {
                var good = business.GoodId;
                var source = business.SourcePortId;
                var destination = business.DestinationPortId;
                outbound[(source, good)] = Outbound(source, good) + quantityPerDay;
                inbound[(destination, good)] = Inbound(destination, good) + quantityPerDay;
            }

            private static decimal Read(Dictionary<(string Port, string Good), decimal> values, string port, string good) =>
                values.TryGetValue((port, good), out var value) ? value : 0m;
        }

        private sealed class CommercialTravelTimes
        {
            private readonly Dictionary<string, int> ports;
            private readonly int[,] distances;

            internal CommercialTravelTimes(RegionalWorldSnapshot world, int speed)
            {
                ports = world.Ports.Keys.Select((port, index) => (port, index))
                    .ToDictionary(row => row.port, row => row.index, StringComparer.Ordinal);
                distances = new int[ports.Count, ports.Count];
                for (var source = 0; source < ports.Count; source++)
                    for (var destination = 0; destination < ports.Count; destination++)
                        distances[source, destination] = source == destination ? 0 : int.MaxValue;
                foreach (var lane in world.Routes)
                {
                    var source = ports[lane.OriginPortId];
                    var destination = ports[lane.DestinationPortId];
                    distances[source, destination] = distances[destination, source] = lane.DurationDays(speed);
                }
                for (var via = 0; via < ports.Count; via++)
                    for (var source = 0; source < ports.Count; source++)
                        for (var destination = 0; destination < ports.Count; destination++)
                        {
                            var candidate = (long)distances[source, via] + distances[via, destination];
                            if (candidate < distances[source, destination]) distances[source, destination] = (int)candidate;
                        }
            }

            internal int Days(string source, string destination) => distances[ports[source], ports[destination]];
        }

        private readonly struct CommercialProspect
        {
            internal string Id { get; }
            internal string Source { get; }
            internal string Destination { get; }
            internal string Good { get; }
            internal decimal Priority { get; }

            internal CommercialProspect(string id, string source, string destination, string good, decimal priority)
            { Id = id; Source = source; Destination = destination; Good = good; Priority = priority; }
        }
    }
}
