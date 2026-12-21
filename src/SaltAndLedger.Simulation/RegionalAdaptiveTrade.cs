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

            private NpcCandidate ForecastTrade(WorkingCompany company, RegionalWorldSnapshot world,
                RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve,
                string source, string destination, string good, RegionalShipSnapshot? ship, bool existingRoute = false) =>
                ForecastCommercialVoyage(company, world, analysis, settings, reserve, source, destination, good, ship,
                    existingRoute, ship == null ? world.PreviewShipCommission(company.Id, world.Economy!.Configuration.ShipwrightPortId) : null,
                    existingRoute ? null : ReadCommercialCommitments(world));

            private NpcCandidate ForecastCommercialVoyage(WorkingCompany company, RegionalWorldSnapshot world,
                RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve, string source,
                string destination, string good, RegionalShipSnapshot? ship, bool existingRoute, DevelopmentAttempt? hull,
                CommercialCommitments? commitments, int? fullCycleDays = null)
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
                var cycleDays = fullCycleDays ?? 2L * pathDays;
                var setupDays = existingRoute ? 0L : (long)times.Days(location, source) +
                    (ship?.RemainingTravelDays ?? config.ShipConstructionDays);
                var invested = hull?.Payment ?? 0;

                // A temporary stock discrepancy may support a voyage even without a repeatable flow.
                // Recurring business requires a lasting supply and somewhere to sell it at each cycle.
                var sourceRate = Math.Max(0m, Math.Max(supply.SustainableMarketSupplyPerDay + supply.StockConstrainedReplenishmentPerDay, supply.Medium.PublicProductionPerDay)
                    - supply.MarketDemandPerDay);
                var destinationRate = existingRoute
                    ? Math.Max(demand.ForecastShortagePerDay, Math.Min(demand.MarketDemandPerDay, demand.ExpectedDeliveriesPerDay))
                    : demand.ForecastShortagePerDay;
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

                if (pathDays == int.MaxValue || cycleDays >= int.MaxValue || setupDays >= int.MaxValue) return Blocked("No usable sea connection");
                if (ship == null)
                {
                    if (hull?.Outcome != DevelopmentOutcome.Started)
                        return Blocked(hull?.Reason ?? "No ship available");
                    if (!recurring) return Blocked("Temporary spread cannot support a hull order");
                }
                if (sourceStock < Math.Max(step, originReserve)) return Blocked("Insufficient source stock for one shipment");
                if (world.Model == SettlementModel.A && destinationMarket.MarketCash == 0) return Blocked("Destination market cannot pay");
                if (company.Cash <= reserve || company.Cash - reserve <= invested)
                    return Blocked("Operating reserve protects remaining cash");

                var budget = company.Cash - reserve - invested;
                var maximum = Math.Min(capacity, Math.Min(sourceStock, int.MaxValue - destinationStock)) / step;

                if (world.Model == SettlementModel.C)
                {
                    maximum = Math.Min(maximum, world.PurchaseDemandAt(destination, good).WholeLimit / step);
                    if (maximum == 0) return Blocked("Demand already covered");
                }

                // Existing sales and inbound cargo are already in the market forecast. An additional
                // route can replenish only the remaining funded shortage at its planned arrival cadence.
                var flow = Math.Min(sourceRate, destinationRate);
                if (recurring)
                {
                    var creditedInbound = demand.ExpectedDeliveriesPerDay;
                    var additionalInbound = Math.Max(0, (commitments?.Inbound(destination, good) ?? 0) - creditedInbound);
                    flow = RemainingCommercialFlow(sourceRate, destinationRate,
                        commitments?.Outbound(source, good) ?? 0, additionalInbound);
                    if (existingRoute)
                        flow = Math.Min(sourceRate, Math.Max(destinationRate, Math.Max(demand.RecurringDeliveriesPerDay, demand.ExpectedInboundPerDay)));
                    if (flow == 0) return Blocked("Committed shipping covers the recurring flow");
                    maximum = Math.Min(maximum, (int)Math.Max(1m, Math.Min(maximum, decimal.Floor(flow * cycleDays / step))));
                }

                var buy = sourceMarket.Quotes[good];
                var sell = destinationMarket.Quotes[good];
                var feeDenominator = world.Circulation?.Configuration.FeesEnabled == true
                    ? CirculationConfiguration.FeeDenominator : 0;
                var lots = LargestAvailableShipment(buy, sell, sourceStock, destinationStock, step, maximum,
                    budget, destinationMarket.MarketCash, feeDenominator, world.Model);
                if (lots == 0) return Blocked("No whole shipment clears both marginal prices and cash limits");

                var quantity = checked(lots * step);
                var purchase = buy.Price(new TradeCommand(TradeDirection.Buy, good, quantity), sourceStock);
                var sale = sell.Price(new TradeCommand(TradeDirection.Sell, good, quantity), destinationStock);
                var conservativeFee = feeDenominator == 0 ? 0 :
                    sale.TotalAmount / feeDenominator + (sale.TotalAmount % feeDenominator == 0 ? 0 : 1);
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

                var leg = new NpcFreightLeg(source, destination, good, quantity, NpcFreightEndpoint.Market,
                    NpcFreightEndpoint.Market, null, null, 0, 0, purchase.TotalAmount, sale.TotalAmount - conservativeFee,
                    0, reliability, recurring ? (int)Math.Min(int.MaxValue, flow) : 0);
                var route = new NpcRoutePlan(new[] { leg }, checked((int)cycleDays), (int)setupDays, quantity,
                    purchase.TotalAmount, lotProfit, 0, (long)expectedProfit, 0);
                return new NpcCandidate(id, kind, source, destination, good, duration, (long)expectedProfit,
                    checked(invested + purchase.TotalAmount), reliability, ship?.Id, quantity: quantity, route: route);
            }

            private static long TradeWorkingReserve(WorkingCompany company, IReadOnlyList<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, long reserve, string? excludedShip = null)
            {
                var balance = Math.Max(0, company.Cash - reserve);
                var remaining = balance;
                foreach (var business in businesses)
                {
                    if (remaining == 0 || business.AssetId == excludedShip || business.Route == null ||
                        business.Status == NpcBusinessStatus.Draining) continue;
                    if (world.Ships.TryGetValue(business.AssetId, out var ship) && ship.CargoUnits != 0) continue;
                    remaining -= Math.Min(remaining, (business.ReplacementRoute ?? business.Route).WorkingCapital);
                }
                return checked(reserve + (balance - remaining));
            }

            private static CommercialCommitments ReadCommercialCommitments(RegionalWorldSnapshot world, string? excludedShip = null)
            {
                var result = new CommercialCommitments();
                foreach (var business in world.Companies.Values.SelectMany(c => c.Npc?.Businesses ?? Array.Empty<NpcBusinessState>()))
                {
                    var route = business.ReplacementRoute ?? business.Route;
                    if (route == null || business.AssetId == excludedShip || business.Duration == NpcOpportunityDuration.Temporary ||
                        business.Status == NpcBusinessStatus.Draining) continue;
                    foreach (var leg in route.Legs)
                        if (leg.Commercial) result.Add(leg, Math.Min(leg.RepeatableUnitsPerDay, leg.Quantity / (decimal)route.CycleDays));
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
                            if (world.DailyContent != null)
                            {
                                // A nominally wealthy household cannot pay a ship. A penniless
                                // market must not displace executable business from the shortlist.
                                var unit = world.QuantityScale;
                                if ((world.Model == SettlementModel.A && demand.MarketCash < unit) || demand.MarketStock > int.MaxValue - unit) continue;
                                var sell = world.Ports[destination].Quotes[good];
                                if (world.Model == SettlementModel.C && world.PurchaseDemandAt(destination, good).WholeLimit < unit) continue;
                                if (world.Model == SettlementModel.A && demand.MarketCash < (decimal)demand.Bid!.Value * unit &&
                                    !sell.FitsBudget(TradeDirection.Sell, demand.MarketStock, unit, demand.MarketCash)) continue;
                                var buy = world.Ports[source].Quotes[good];
                                var askEdge = buy.Pricing?.PriceAtEdge(TradeDirection.Buy, supply.MarketStock - unit + 1) ?? buy.Ask;
                                var bidEdge = sell.Pricing?.PriceAtEdge(TradeDirection.Sell, demand.MarketStock + unit) ?? sell.Bid;
                                spread = bidEdge - (world.Circulation?.Configuration.FeesEnabled == true
                                    ? (decimal)bidEdge / CirculationConfiguration.FeeDenominator : 0) - askEdge;
                                if (spread <= 0) continue;
                            }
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
            int feeDenominator, SettlementModel model = SettlementModel.A)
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
                    (model != SettlementModel.A || sell.FitsBudget(TradeDirection.Sell, destinationStock, quantity, marketCash)))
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

            internal void Add(NpcFreightLeg leg, decimal quantityPerDay)
            {
                var good = leg.GoodId;
                var source = leg.Origin;
                var destination = leg.Destination;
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
