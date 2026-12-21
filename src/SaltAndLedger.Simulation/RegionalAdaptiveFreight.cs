using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            private IEnumerable<NpcCandidate> FreightCandidates(WorkingCompany company, IReadOnlyList<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve,
                RegionalShipSnapshot? ship, DevelopmentAttempt? order)
            {
                var own = PrivateFacilities.Values.Where(site => site.OwnerId == company.Id).ToArray();
                var trials = 0;
                foreach (var site in own.Where(site => before.PrivateFacilities.ContainsKey(site.Id)))
                {
                    var recipe = ActiveRecipe(site);
                    foreach (var input in recipe.Inputs)
                    {
                        var good = input.GoodId;
                        var privateSources = world.CompanyStockpiles.Values.Where(w => w.OwnerId == company.Id && w.PortId != site.PortId)
                            .Select(w => (Warehouse: w, Producer: own.FirstOrDefault(source => source.PortId == w.PortId && source.Enabled &&
                                before.PrivateFacilities.ContainsKey(source.Id) && ActiveRecipe(source)
                                    .Outputs.Any(o => o.GoodId == good))))
                            .Where(s => s.Producer != null || (ship != null && s.Warehouse.Inventory[good] > LocalInputReserve(company.Id, s.Warehouse.PortId, good)))
                            .Select(s => (Port: s.Warehouse.PortId, Producer: (WorkingFacility?)s.Producer, Owned: true));
                        var sources = world.Ports.Values.Where(p => p.Id != site.PortId && p.Inventory[good] >= world.QuantityScale)
                            .OrderBy(p => analysis[p.Id, good].Ask).ThenBy(p => p.Id, StringComparer.Ordinal)
                            .Take(settings.RouteAlternativesPerStop).Select(p => (Port: p.Id, Producer: (WorkingFacility?)null, Owned: false))
                            .Concat(privateSources);
                        foreach (var source in sources)
                        {
                            if (++trials > settings.RouteSearchBudget) yield break;
                            var route = ForecastFreight(company, businesses, world, analysis, settings, reserve, ship, order,
                                source.Port, site, good, source.Producer, ownedStock: source.Owned);
                            if (route != null)
                                yield return RouteCandidate(route, NpcOpportunityKind.InternalFreight, NpcOpportunityDuration.Recurring,
                                    ship?.Id, order?.Payment ?? 0);
                        }
                    }
                }
            }

            private IEnumerable<NpcCandidate> DistributionCandidates(WorkingCompany company, IReadOnlyList<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve,
                RegionalShipSnapshot ship)
            {
                var trials = 0;
                foreach (var site in PrivateFacilities.Values.Where(s => s.OwnerId == company.Id && s.Enabled &&
                    s.ConstructionStatus == FacilityConstructionStatus.Operational && before.PrivateFacilities.ContainsKey(s.Id)))
                {
                    if (businesses.Any(b => b.Status != NpcBusinessStatus.Draining && b.LinkedFacilityId == site.Id)) continue;
                    var recipe = ActiveRecipe(site);
                    var good = recipe.Outputs.OrderBy(o => o.GoodId, StringComparer.Ordinal).First().GoodId;
                    if (businesses.Any(b => b.Status != NpcBusinessStatus.Draining && (b.ReplacementRoute ?? b.Route)?.Legs.Any(l =>
                        l.Origin == site.PortId && l.Source == NpcFreightEndpoint.Warehouse && l.GoodId == good) == true)) continue;
                    var local = EstimateIndustry(company, world, analysis, settings, site.PortId, site.Blueprint, site, reserve);
                    var outlets = world.Ports.Values.Where(p => p.Id != site.PortId && (world.Model != SettlementModel.A || p.MarketCash > 0))
                        .Select(p => (Port: p, Value: IndustryDemand(analysis, p.Id, good, settings, site) * (analysis[p.Id, good].Bid ?? 0)))
                        .Where(o => o.Value > 0).OrderByDescending(o => o.Value).ThenBy(o => o.Port.Id, StringComparer.Ordinal)
                        .Take(settings.RouteAlternativesPerStop);
                    foreach (var outlet in outlets)
                    {
                        if (++trials > settings.RouteSearchBudget) yield break;
                        var estimate = EstimateIndustry(company, world, analysis, settings, site.PortId, site.Blueprint, site, reserve, outlet.Port.Id, ship);
                        var incremental = estimate.ProfitPerDay - Math.Max(0, local.ProfitPerDay);
                        if (incremental <= 0 || estimate.ShipmentQuantity < world.QuantityScale) continue;
                        var route = DistributionPlan(world, ship.Id, site, outlet.Port.Id, good, estimate.ShipmentQuantity, incremental);
                        yield return RouteCandidate(route, NpcOpportunityKind.IndustrialDistribution, NpcOpportunityDuration.Structural, ship.Id);
                    }
                }
            }

            private IEnumerable<NpcCandidate> IntegratedIndustryCandidates(WorkingCompany company, IReadOnlyList<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve)
            {
                var own = PrivateFacilities.Values.Where(site => site.OwnerId == company.Id).ToArray();
                if (own.Length >= settings.MaximumIndustries) yield break;
                var fleet = world.Ships.Values.Where(s => s.OwnerId == company.Id && s.CargoUnits == 0 && !s.AutomationEnabled &&
                    !businesses.Any(b => b.AssetId == s.Id)).ToArray();
                if (fleet.Length == 0) yield break;
                var trials = 0;
                foreach (var site in own.Where(site => before.PrivateFacilities.ContainsKey(site.Id) &&
                    site.ConstructionStatus == FacilityConstructionStatus.Operational))
                foreach (var input in ActiveRecipe(site).Inputs)
                {
                    var good = input.GoodId;
                    if (analysis[site.PortId, good].Medium.Days < settings.ShortObservationDays) continue;
                    foreach (var blueprint in before.IndustryBlueprints.Values.Where(b => content.GetRecipe(b.RecipeId)
                        .Outputs.Any(o => o.GoodId == good)))
                    foreach (var source in blueprint.EligiblePortIds.Where(port => port != site.PortId &&
                        !own.Any(existing => existing.PortId == port && existing.Blueprint.Id == blueprint.Id)))
                    {
                        if (++trials > settings.RouteSearchBudget) yield break;
                        var hull = fleet.OrderBy(s => IndustryPositioningDays(world, source, s)).ThenBy(s => s.Id, StringComparer.Ordinal).First();
                        var route = ForecastFreight(company, businesses, world, analysis, settings, reserve, hull, null,
                            source, site, good, null, blueprint);
                        if (route == null || route.ProfitPerDay < EconomicUnits.Coins(settings.IntegratedInvestmentMinimumProfit)) continue;
                        var alternative = FreightCandidates(company, businesses, world, analysis, settings, reserve, hull, null)
                            .Where(c => c.Route!.Legs[0].DestinationFacilityId == site.Id && c.GoodId == good)
                            .Select(c => c.ProfitPerDay).DefaultIfEmpty(0).Max();
                        var benefit = route.ProfitPerDay - alternative;
                        if (!TrySourceCosts(world, source, blueprint, out var operatingCost)) continue;
                        var operatingBudget = (long)decimal.Ceiling(operatingCost);
                        var bill = world.DailyContent == null ? null : world.PreviewBill(company.Id, source, blueprint.Id);
                        if (bill != null && !bill.Available) continue;
                        var investment = IndustryInvestment(bill?.Payment ?? blueprint.ConstructionCost,
                            IndustryInvestment(operatingBudget, route.WorkingCapital));
                        var reason = benefit < EconomicUnits.Coins(settings.IntegratedInvestmentMinimumProfit)
                            ? "Existing procurement or freight is a better use of industrial capital" : null;
                        yield return new NpcCandidate(IndustryOpportunityId(source, blueprint.Id), NpcOpportunityKind.SupportProduction,
                            source, site.PortId, good, NpcOpportunityDuration.Structural, benefit, investment,
                            settings.FreightReliabilityPercent, hull.Id, blueprint.Id, reason, 100, route: route,
                            currentContribution: alternative);
                    }
                }
            }

            private NpcRoutePlan? ForecastFreight(WorkingCompany company, IReadOnlyList<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve,
                RegionalShipSnapshot? ship, DevelopmentAttempt? order, string origin, WorkingFacility consumer, string good,
                WorkingFacility? producer, IndustryBlueprint? proposedUpstream = null, bool ownedStock = false)
            {
                var config = Economy!.Configuration;
                var times = TravelTimes(world, ship?.Configuration.Speed ?? config.ShipSpeed);
                var destination = consumer.PortId;
                var distance = times.Days(origin, destination);
                var initialLocation = ship?.DockedPortId ?? ship?.DestinationPortId ?? config.ShipwrightPortId;
                var positioning = (long)times.Days(initialLocation, origin) +
                    (ship?.RemainingTravelDays ?? config.ShipConstructionDays);
                if (distance == int.MaxValue || positioning >= int.MaxValue || distance > int.MaxValue / 2) return null;
                var cycle = 2 * distance;
                var scale = world.QuantityScale;
                var capacity = ship?.CargoCapacity ?? config.ShipCapacity;
                var input = ActiveRecipe(consumer).Inputs.First(i => i.GoodId == good);
                var rate = consumer.Enabled ? consumer.OperatingRate : 100;
                var needs = (decimal)input.Units(scale) * rate / (100m * consumer.Blueprint.IntervalDays);
                var routeLegs = businesses.Where(b => b.AssetId != ship?.Id && b.Status != NpcBusinessStatus.Draining &&
                    (b.ReplacementRoute ?? b.Route) != null).Select(b => b.ReplacementRoute ?? b.Route!).ToArray();
                var promised = routeLegs.Sum(route => route.Legs.Where(leg => leg.Target == NpcFreightEndpoint.Warehouse &&
                    leg.Destination == destination && leg.GoodId == good).Sum(leg => leg.Quantity / (decimal)route.CycleDays));
                var targetStore = world.CompanyStockpiles[CompanyStockpileSnapshot.StoreId(company.Id, destination)];
                var targetRoom = Math.Min(targetStore.Capacity, (long)(targetStore.Capacity - targetStore.StoredUnits) +
                    (long)Math.Min(targetStore.Inventory[good], needs * distance));
                var maximum = WholeCargo((int)Math.Min(Math.Min(capacity, targetRoom), Math.Max(0, needs - promised) * cycle));
                if (maximum < scale) return null;
                var source = world.Ports[origin];
                var upstream = producer?.Blueprint ?? proposedUpstream;
                var ownSource = ownedStock || upstream != null;
                if (producer != null && !producer.Enabled) return null;
                var storeReserve = 0;
                decimal sourceCost = 0;
                var invested = IndustryInvestment(order?.Payment ?? 0, proposedUpstream?.ConstructionCost ?? 0);
                var budget = Math.Max(0, company.Cash - reserve - Math.Min(company.Cash, invested));
                var sustainable = analysis[origin, good].SustainableMarketSupplyPerDay -
                    analysis[origin, good].MarketDemandPerDay;
                var sourcePrice = 0L;
                if (upstream != null)
                {
                    var recipe = producer == null ? content.GetRecipe(upstream.RecipeId) : ActiveRecipe(producer);
                    // A proposed complementary site must have a feasible input basket and payroll
                    // before freight can be projected from it.
                    if (proposedUpstream != null && (!TrySourceCosts(world, origin, upstream, out sourceCost) || sourceCost > budget)) return null;
                    var output = recipe.Outputs.First(o => o.GoodId == good);
                    var batches = producer == null ? analysis.EstimateNewSupply(origin, recipe, upstream.IntervalDays, 100)
                        : analysis.EstimateExistingSupply(producer.Id, producer.OperatingRate);
                    if (proposedUpstream != null && recipe.Outputs.Count > 1)
                    {
                        // Charge the whole batch to the proposed supply chain. Other outputs may
                        // use a paying local market or finite storage, without assumed revenue.
                        var workingSpace = Math.Min((long)upstream.WarehouseCapacity,
                            recipe.Inputs.Sum(i => (long)i.Units(scale)) + (long)maximum);
                        var spacePerDay = (upstream.WarehouseCapacity - workingSpace) / (decimal)settings.MediumObservationDays;
                        var unsoldPerBatch = 0m;
                        foreach (var other in recipe.Outputs.Where(o => o.GoodId != good))
                        {
                            var units = checked(other.Units(scale));
                            var demand = IndustryDemand(analysis, origin, other.GoodId, settings, null);
                            var stock = source.Inventory[other.GoodId];
                            if (demand < units * batches || units > int.MaxValue - stock ||
                                units > world.SaleLimit(origin, other.GoodId, TradeDirection.Sell, false) ||
                                world.Model == SettlementModel.A && !source.Quotes[other.GoodId].FitsBudget(TradeDirection.Sell, stock, units, source.MarketCash))
                                unsoldPerBatch += units;
                        }
                        if (unsoldPerBatch > 0) batches = Math.Min(batches, spacePerDay / unsoldPerBatch);
                    }
                    sustainable = batches * output.Units(scale);
                    if (producer != null)
                    {
                        var store = world.CompanyStockpiles[CompanyStockpileSnapshot.StoreId(company.Id, origin)];
                        var policy = store.Policy.Rules.FirstOrDefault(r => r.GoodId == good);
                        storeReserve = LocalInputReserve(company.Id, origin, good);
                        sustainable += Math.Max(0, store.Inventory[good] - storeReserve) / (decimal)settings.MediumObservationDays;
                        // Forgone external receipts matter only for the volume a paying local market can absorb.
                        if (policy?.SellEnabled == true && IndustryDemand(analysis, origin, good, settings, producer) > 0)
                            sourceCost = MarginalPrice(source, good, TradeDirection.Sell, scale) * output.Units(scale);
                        else if (TrySourceCosts(world, origin, upstream, out var replacement))
                            sourceCost = replacement;
                    }
                    var sharedNeed = PrivateFacilities.Values.Where(s => s.OwnerId == company.Id && s.PortId == origin && s.Enabled)
                        .Sum(s => ActiveRecipe(s).Inputs.Where(i => i.GoodId == good)
                            .Sum(i => (decimal)i.Units(scale) * s.OperatingRate / (100m * s.Blueprint.IntervalDays)));
                    sustainable = Math.Max(0, sustainable - sharedNeed);
                    sourceCost /= (decimal)output.Units(scale);
                }
                else if (ownSource)
                {
                    var store = world.CompanyStockpiles[CompanyStockpileSnapshot.StoreId(company.Id, origin)];
                    storeReserve = LocalInputReserve(company.Id, origin, good);
                    sustainable = (decimal)Math.Max(0, store.Inventory[good] - storeReserve) / Math.Max(cycle, settings.ShortObservationDays);
                    if (analysis[origin, good].ForecastShortagePerDay > 0)
                        sourceCost = MarginalPrice(source, good, TradeDirection.Sell, scale);
                }
                else
                {
                    if (source.Inventory[good] < scale) return null;
                    sustainable += (decimal)source.Inventory[good] / settings.MediumObservationDays;
                    var spendable = TradeQuantityCalculator.Maximum(source.Quotes[good], TradeDirection.Buy, source.Inventory[good],
                        0, source.MarketCash, budget, maximum, maximum);
                    maximum = WholeCargo(Math.Min(maximum, spendable));
                }
                var assignedSupply = routeLegs.Sum(route => route.Legs.Where(leg => leg.Origin == origin && leg.GoodId == good &&
                    leg.Source == (ownSource ? NpcFreightEndpoint.Warehouse : NpcFreightEndpoint.Market))
                    .Sum(leg => leg.Quantity / (decimal)route.CycleDays));
                var canCarry = Math.Max(0, sustainable - assignedSupply) * cycle;
                maximum = WholeCargo((int)Math.Min(maximum, canCarry));
                if (maximum < scale) return null;
                if (!ownSource) sourcePrice = BulkPrice(source, good, TradeDirection.Buy, maximum);
                var delivered = Math.Min(needs, maximum / (decimal)cycle);
                var ownArrivals = analysis.InternalDeliveries(company.Id, destination, good);
                var assignedToThisHull = ship == null ? null : businesses.FirstOrDefault(b => b.AssetId == ship.Id)?.Route;
                var oldDelivery = assignedToThisHull?.Legs.Where(l => l.Destination == destination && l.GoodId == good &&
                    l.Target == NpcFreightEndpoint.Warehouse).Sum(l => l.Quantity / (decimal)assignedToThisHull.CycleDays) ?? 0;
                var ownFlow = Math.Min(Math.Max(0, ownArrivals - promised), oldDelivery);
                var current = ownFlow == 0 ? analysis.EstimateExistingSupply(consumer.Id, rate)
                    : analysis.EstimateSupportedSupply(consumer.Id, rate, good, -ownFlow);
                var withFreight = analysis.EstimateSupportedSupply(consumer.Id, rate, good, delivered - ownFlow);
                var recovered = Math.Max(0, withFreight - current);
                var local = world.Ports[destination];
                var netBatch = DownstreamBatchMargin(company, businesses, world, analysis, settings, consumer, good);
                var localQty = Math.Max(0, current * input.Units(scale) -
                    (decimal)targetStore.Inventory[good] / settings.MediumObservationDays - Math.Max(0, ownArrivals - ownFlow));
                var replacementQty = Math.Min(Math.Max(0, delivered - recovered * input.Units(scale)), localQty);
                var avoid = replacementQty * MarginalPrice(local, good, TradeDirection.Buy, scale);
                var value = recovered * netBatch + avoid - sourceCost * delivered - sourcePrice / (decimal)cycle;
                if (value <= 0) return null;
                var lifetime = proposedUpstream == null ? positioning : positioning + (before.RunIdentity?.ConstructionDelayDays ?? 0);
                var reliability = settings.FreightReliabilityPercent;
                var contribution = (long)Math.Min(long.MaxValue, value * cycle * reliability / 100m);
                var daily = (long)(contribution / (cycle + lifetime / (decimal)Math.Max(1, settings.MediumObservationDays / cycle)));
                if (daily <= 0) return null;
                var ceiling = sourcePrice == 0 ? 0L : Math.Max(1, (long)decimal.Ceiling((sourcePrice + contribution) / (decimal)maximum));
                var leg = new NpcFreightLeg(origin, destination, good, maximum,
                    ownSource ? NpcFreightEndpoint.Warehouse : NpcFreightEndpoint.Market,
                    NpcFreightEndpoint.Warehouse, producer?.Id, consumer.Id, storeReserve, ceiling, sourcePrice,
                    0, contribution, reliability, (int)delivered);
                return new NpcRoutePlan(new[] { leg }, cycle, (int)positioning, maximum, sourcePrice, 0, contribution, daily, 0);
            }

            private decimal DownstreamBatchMargin(WorkingCompany company, IReadOnlyList<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings,
                WorkingFacility consumer, string referredGood)
            {
                var local = world.Ports[consumer.PortId];
                var recipe = ActiveRecipe(consumer);
                var outputBusiness = businesses.FirstOrDefault(b => b.Kind == NpcBusinessKind.Distribution && b.LinkedFacilityId == consumer.Id &&
                    b.Status != NpcBusinessStatus.Draining);
                var market = outputBusiness == null ? local : world.Ports[outputBusiness.DestinationPortId];
                var funding = market.MarketCash;
                var revenue = 0m;
                foreach (var output in recipe.Outputs)
                {
                    var units = checked(output.Units(world.QuantityScale));
                    var demand = IndustryDemand(analysis, market.Id, output.GoodId, settings, consumer);
                    units = Math.Min(units, world.SaleLimit(market.Id, output.GoodId, TradeDirection.Sell, false));
                    if (demand <= 0 || units == 0 || world.Model == SettlementModel.A && !market.Quotes[output.GoodId].FitsBudget(TradeDirection.Sell, market.Inventory[output.GoodId], units, funding))
                        continue;
                    var sale = BulkPrice(market, output.GoodId, TradeDirection.Sell, units);
                    if (world.Model == SettlementModel.A) funding -= sale;
                    revenue += sale - (world.Circulation?.Configuration.FeesEnabled == true ? sale / CirculationConfiguration.FeeDenominator : 0);
                }
                var otherCosts = recipe.Inputs.Where(i => i.GoodId != referredGood).Sum(i =>
                    checked(i.Units(world.QuantityScale)) * MarginalPrice(local, i.GoodId, TradeDirection.Buy,
                        checked(i.Units(world.QuantityScale))));
                return Math.Max(0, revenue - otherCosts - DailyPayroll(consumer.PortId, consumer.Blueprint));
            }

            private static decimal MarginalPrice(RegionalPortSnapshot port, string good, TradeDirection direction, int quantity)
            {
                var stock = port.Inventory[good];
                stock = direction == TradeDirection.Buy ? Math.Max(stock, quantity) : Math.Min(stock, int.MaxValue - quantity);
                var quote = port.Quotes[good];
                return quote.Pricing == null ? (direction == TradeDirection.Buy ? quote.Ask : quote.Bid) :
                    (decimal)quote.Pricing.CalculateTotal(direction, stock, quantity) / quantity;
            }

            private bool TrySourceCosts(RegionalWorldSnapshot world, string port, IndustryBlueprint blueprint, out decimal costs)
            {
                var local = world.Ports[port];
                costs = DailyPayroll(port, blueprint);
                foreach (var input in content.GetRecipe(blueprint.RecipeId).Inputs)
                {
                    var quantity = checked(input.Units(world.QuantityScale));
                    if (local.Inventory[input.GoodId] < quantity) return false;
                    costs += MarginalPrice(local, input.GoodId, TradeDirection.Buy, quantity) * quantity;
                }
                return costs <= long.MaxValue;
            }

            private int LocalInputReserve(string owner, string port, string good)
            {
                var scale = before.QuantityScale;
                var needed = PrivateFacilities.Values.Where(site => site.OwnerId == owner && site.PortId == port && site.Enabled)
                    .Sum(site => ActiveRecipe(site).Inputs.Where(i => i.GoodId == good)
                        .Sum(i => (long)i.Units(scale)));
                return (int)Math.Min(needed, int.MaxValue);
            }
        }
    }
}
