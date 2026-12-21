using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            private readonly Dictionary<(string PortId, string GoodId, string? ExcludedSiteId), decimal> industryDemand =
                new Dictionary<(string PortId, string GoodId, string? ExcludedSiteId), decimal>();

            private const string MissingKit = "Missing local construction materials";

            private sealed class IndustryEstimate
            {
                internal long ProfitPerDay { get; set; }
                internal long WorkingCapital { get; set; }
                internal int Rate { get; set; }
                internal int Reliability { get; set; }
                internal int ShipmentQuantity { get; set; }
                internal string? Blocker { get; set; }
            }

            private IEnumerable<NpcCandidate> IndustryCandidates(WorkingCompany company, IReadOnlyList<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve)
            {
                var ownSites = PrivateFacilities.Values.Where(f => f.OwnerId == company.Id).ToArray();
                var fleet = world.Ships.Values.Where(ship => ship.OwnerId == company.Id && ship.CargoUnits == 0 &&
                    !ship.AutomationEnabled && ship.Policy == null && ship.IndustrialPolicy == null && ship.Itinerary == null &&
                    !businesses.Any(business => business.AssetId == ship.Id)).ToArray();
                var sites = before.IndustryBlueprints.Values
                    .SelectMany(blueprint => blueprint.EligiblePortIds.Select(port => (Blueprint: blueprint, PortId: port, Existing: (WorkingFacility?)null)))
                    .Where(site => ownSites.Length < settings.MaximumIndustries)
                    .Concat(ownSites.Where(site => !site.Enabled && site.ConstructionStatus == FacilityConstructionStatus.Operational &&
                        !businesses.Any(business => business.Kind == NpcBusinessKind.Distribution && business.LinkedFacilityId == site.Id))
                        .Select(site => (site.Blueprint, site.PortId, Existing: (WorkingFacility?)site)));

                // Shortlist paying outlets by the value of usable flow. Choosing solely by volume
                // can bind a facility to a low-price market despite a better route from the same site.
                var shortlist = sites.SelectMany(site => Outlets(site.Blueprint, site.PortId, site.Existing))
                    .OrderByDescending(outlet => outlet.IndicativeRevenue)
                    .ThenBy(outlet => outlet.PortId, StringComparer.Ordinal)
                    .ThenBy(outlet => outlet.Blueprint.Id, StringComparer.Ordinal)
                    .ThenBy(outlet => outlet.Target, StringComparer.Ordinal).Take(settings.CandidateLimit);
                var evaluations = new List<NpcCandidate>();

                IEnumerable<(IndustryBlueprint Blueprint, string PortId, WorkingFacility? Existing,
                    string GoodId, string Target, RegionalShipSnapshot? Distributor, decimal IndicativeRevenue)> Outlets(
                    IndustryBlueprint blueprint, string portId, WorkingFacility? existing)
                {
                    var recipe = existing == null ? content.GetRecipe(blueprint.RecipeId) : ActiveRecipe(existing);
                    var output = recipe.Outputs.OrderBy(item => item.GoodId, StringComparer.Ordinal).First();
                    var good = output.GoodId;
                    var nominal = (decimal)output.Units(before.QuantityScale) / blueprint.IntervalDays;
                    if (existing == null)
                    {
                        var local = analysis[portId, good];
                        var volume = Math.Min(nominal, IndustryDemand(analysis, portId, good, settings, null));
                        yield return (blueprint, portId, null, good, portId, null, volume * (local.Bid ?? 0));
                    }
                    if (fleet.Length == 0) yield break;
                    foreach (var target in world.Ports.Keys.Where(port => port != portId))
                    {
                        var market = analysis[target, good];
                        if (market.Bid.GetValueOrDefault() == 0 || (world.Model == SettlementModel.A && market.MarketCash == 0)) continue;
                        var demand = Math.Min(nominal, IndustryDemand(analysis, target, good, settings, existing));
                        if (demand <= 0) continue;
                        RegionalShipSnapshot? bestHull = null;
                        var volume = 0m;
                        foreach (var hull in fleet)
                        {
                            var cycle = IndustryRouteDays(world, portId, target, hull);
                            var positioning = IndustryPositioningDays(world, portId, hull);
                            if (cycle == long.MaxValue || positioning == long.MaxValue) continue;
                            var usable = Math.Min(demand, hull.CargoCapacity / (decimal)cycle) *
                                settings.MediumObservationDays / (settings.MediumObservationDays + (decimal)positioning);
                            if (usable <= volume) continue;
                            bestHull = hull;
                            volume = usable;
                        }
                        if (bestHull != null)
                            yield return (blueprint, portId, existing, good, target, bestHull, volume * market.Bid!.Value);
                    }
                }

                foreach (var site in shortlist)
                {
                    var good = site.GoodId;
                    var row = analysis[site.Target, good];
                    var estimate = EstimateIndustry(company, world, analysis, settings, site.PortId, site.Blueprint, site.Existing, reserve,
                        site.Target, site.Distributor);
                    var bill = site.Existing == null && content.Daily != null ? world.PreviewBill(company.Id, site.PortId, site.Blueprint.Id) : null;
                    var funds = IndustryInvestment(site.Existing == null ? bill?.Payment ?? site.Blueprint.ConstructionCost : 0, estimate.WorkingCapital);
                    var expanding = ownSites.Any(f => f.PortId == site.PortId && f.Blueprint.Id == site.Blueprint.Id);
                    var integrated = site.Existing != null || ownSites.Any(f => f.PortId == site.Target &&
                        ActiveRecipe(f).Inputs.Any(i => i.GoodId == good));
                    var blocker = row.Medium.Days < settings.ShortObservationDays
                        ? "Collecting observations before investing in fixed capacity"
                        : estimate.Blocker;
                    if (bill != null && !bill.Available) blocker ??= MissingKit;
                    if (blocker == null && (funds > company.Cash || company.Cash - funds < reserve))
                        blocker = "Insufficient cash after operating reserve and initial payroll and inputs";
                    var identity = site.Existing == null ? IndustryOpportunityId(site.PortId, site.Blueprint.Id) :
                        "resume:" + site.Existing.Id;
                    evaluations.Add(new NpcCandidate(identity,
                        integrated ? NpcOpportunityKind.SupportProduction : expanding ? NpcOpportunityKind.ExpandProduction : NpcOpportunityKind.NewProduction,
                        site.PortId, site.Target, good, NpcOpportunityDuration.Structural, estimate.ProfitPerDay,
                        funds, estimate.Reliability, assetId: site.Distributor?.Id, blueprintId: site.Blueprint.Id,
                        blocker: blocker, quantity: estimate.Rate,
                        distributionQuantity: estimate.ShipmentQuantity, linkedFacilityId: site.Existing?.Id));
                }

                // Alternatives share one physical investment and one reservation identity.
                return evaluations.GroupBy(candidate => candidate.Id, StringComparer.Ordinal).Select(group => group
                    .OrderBy(candidate => candidate.Blocker != null).ThenByDescending(candidate => candidate.ProfitPerDay)
                    .ThenBy(candidate => candidate.DestinationPortId, StringComparer.Ordinal).First());
            }

            private IEnumerable<NpcCandidate> SupplyProjects(WorkingCompany company, List<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings,
                long reserve, IReadOnlyList<NpcCandidate> industry)
            {
                if (world.DailyContent == null || !world.UsesPooledCompanyStorage || world.RunIdentity!.ItineraryVersion == 0)
                    yield break;
                var hull = world.Ships.Values.Where(s => s.OwnerId == company.Id && s.DockedPortId != null &&
                    !s.AutomationEnabled && s.Itinerary == null && s.Policy == null && s.IndustrialPolicy == null &&
                    s.CargoUnits == 0 && !businesses.Any(b => b.AssetId == s.Id))
                    .OrderByDescending(s => s.CargoCapacity).ThenBy(s => s.Id, StringComparer.Ordinal).FirstOrDefault();
                if (hull == null) yield break;
                var budgetReserve = TradeWorkingReserve(company, businesses, world, reserve);
                var proposal = industry.Where(c => c.BlueprintId != null && c.LinkedFacilityId == null &&
                    c.Blocker == MissingKit && c.ProfitPerDay > 0 && c.Investment <= company.Cash - budgetReserve &&
                    c.ProfitPerDay * (decimal)settings.MaximumPaybackDays >= c.Investment &&
                    c.Reliability >= 10 + (100 - company.Npc!.Personality.RiskTolerance) / 3)
                    .OrderByDescending(c => c.ProfitPerDay).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
                if (proposal == null) yield break;

                // Only one prospective project per eligible review. Rebuild the dependency
                // path each time from public state. No pinning future public output, and no
                // guaranteed sales when deciding what the company can afford.
                var target = proposal.SourcePortId;
                var blueprint = proposal.BlueprintId!;
                var working = proposal.Investment - world.PreviewBill(company.Id, target, blueprint).Payment;
                var path = ProcurementSearch.Find(world, hull.Id, target, blueprint, budgetReserve + working, true, analysis);
                if (path.Blocker != null || path.Legs.Count == 0) yield break;
                var first = path.Legs[0];
                if (first.WaitDays != 0 || path.Days >= settings.MaximumPaybackDays ||
                    path.RequiredCash + working > proposal.ProfitPerDay * (decimal)(settings.MaximumPaybackDays - path.Days))
                    yield break;
                // The first leg must itself clear real prices, commercial fees and the
                // company's profit hurdle. Do not book future receipts as route margin.
                var priced = ForecastTrade(company, world, analysis, settings, budgetReserve,
                    first.Source, first.Destination, first.GoodId, hull);
                if (priced.Route == null || priced.Quantity < first.Quantity || first.Net <= first.Cost) yield break;
                var source = world.Ports[first.Source];
                var quote = source.Quotes[first.GoodId];
                var cap = quote.Pricing?.PriceAtEdge(TradeDirection.Buy,
                    source.Inventory[first.GoodId] - first.Quantity + 1) ?? quote.Ask;
                var leg = new NpcFreightLeg(first.Source, first.Destination, first.GoodId, first.Quantity,
                    NpcFreightEndpoint.Market, NpcFreightEndpoint.Market, null, null, 0, cap, first.Cost,
                    first.Net, 0, priced.Reliability, 0);
                var profit = Math.Min(priced.ProfitPerDay, (first.Net - first.Cost) / Math.Max(1, first.Days));
                var route = new NpcRoutePlan(new[] { leg }, priced.Route.CycleDays, priced.Route.PositioningDays,
                    first.Quantity, first.Cost, first.Net - first.Cost, 0, profit, 0);
                yield return new NpcCandidate(priced.Id, NpcOpportunityKind.SupplyInput, first.Source,
                    first.Destination, first.GoodId, NpcOpportunityDuration.Temporary, profit, first.Cost,
                    priced.Reliability, hull.Id, blueprint, quantity: first.Quantity, route: route);
            }

            private static string IndustryOpportunityId(string portId, string blueprintId) => "production:" + portId + ":" + blueprintId;

            private static long IndustryInvestment(long construction, long workingCapital) =>
                construction > long.MaxValue - workingCapital ? long.MaxValue : construction + workingCapital;

            private decimal IndustryDemand(RegionalEconomicAnalysis analysis, string portId, string goodId,
                NpcGenerationSettings settings, WorkingFacility? excludedSite)
            {
                var key = (portId, goodId, excludedSite?.Id);
                if (industryDemand.TryGetValue(key, out var cached)) return cached;
                var row = analysis[portId, goodId];
                var competing = Math.Max(row.SustainableMarketSupplyPerDay, row.Medium.PublicProductionPerDay);
                var deliveries = row.ExpectedDeliveriesPerDay;
                if (excludedSite != null && excludedSite.Enabled)
                {
                    var own = ActiveRecipe(excludedSite).Outputs.First(o => o.GoodId == goodId);
                    var rate = (decimal)own.Units(before.QuantityScale) * excludedSite.OperatingRate /
                        (100m * excludedSite.Blueprint.IntervalDays);
                    if (excludedSite.PortId == portId)
                        competing = Math.Max(row.Medium.PublicProductionPerDay, competing - rate);
                    else
                        deliveries = Math.Max(0, deliveries - rate);
                }
                // Production and inward shipments describe separate sources. Market sales and warehouse
                // procurement are not added as economic demand or supply, since they can be intermediates.
                var committedDelivery = 0m;
                foreach (var company in Companies.Values.Where(c => c.Npc != null))
                foreach (var route in company.Npc!.Businesses.Where(b => b.Kind == NpcBusinessKind.Distribution &&
                    b.Status != NpcBusinessStatus.Draining && b.DestinationPortId == portId && b.GoodId == goodId &&
                    b.LinkedFacilityId != excludedSite?.Id))
                {
                    var site = PrivateFacilities[route.LinkedFacilityId!];
                    if (!site.Enabled || !before.Ships.TryGetValue(route.AssetId, out var hull)) continue;
                    var recipe = ActiveRecipe(site);
                    var output = recipe.Outputs.First(item => item.GoodId == goodId);
                    var batches = before.PrivateFacilities.ContainsKey(site.Id)
                        ? analysis.EstimateExistingSupply(site.Id, site.OperatingRate)
                        : analysis.EstimateNewSupply(site.PortId, recipe, site.Blueprint.IntervalDays, site.OperatingRate);
                    var cycle = IndustryRouteDays(before, site.PortId, portId, hull);
                    if (cycle == long.MaxValue) continue;
                    committedDelivery += Math.Min(checked(output.Units(before.QuantityScale)) * batches,
                        route.Route!.Legs[0].Quantity / (decimal)cycle);
                }
                deliveries = Math.Max(deliveries, committedDelivery);
                var pending = row.PendingMarketSupplyPerDay;
                foreach (var site in PrivateFacilities.Values.Where(f => f.Id != excludedSite?.Id && !before.PrivateFacilities.ContainsKey(f.Id)))
                {
                    var target = Companies[site.OwnerId].Npc?.Businesses.FirstOrDefault(b => b.Kind == NpcBusinessKind.Industry &&
                        b.AssetId == site.Id)?.DestinationPortId ?? site.PortId;
                    if (target != site.PortId || site.PortId != portId) continue;
                    var recipe = ActiveRecipe(site);
                    var output = recipe.Outputs.FirstOrDefault(o => o.GoodId == goodId);
                    if (output != null)
                        pending += checked(output.Units(before.QuantityScale)) * analysis.EstimateNewSupply(
                            site.PortId, recipe, site.Blueprint.IntervalDays, site.OperatingRate);
                }
                // Observe the excess sitting in public stock over the medium horizon. A single inventory
                // drawdown never creates the flow deficit required for permanent expansion.
                var fundedHouseholdUse = Math.Max(0, row.Medium.HouseholdDemandPerDay - row.Medium.HouseholdAffordabilityShortfallPerDay);
                var observedUse = Math.Max(row.Medium.ConsumptionPerDay, fundedHouseholdUse +
                    row.Medium.IndustrialConsumptionPerDay + row.Medium.InstitutionalConsumptionPerDay);
                var flow = excludedSite != null || row.Medium.InputFailures > 0
                    ? row.MarketDemandPerDay : Math.Min(row.MarketDemandPerDay, observedUse);
                var inventoryBuffer = Math.Max(0, row.MarketStock - row.MarketDemandPerDay * settings.ShortObservationDays);
                var effective = Math.Max(0, flow - competing - pending - deliveries - inventoryBuffer / settings.MediumObservationDays);
                industryDemand.Add(key, effective);
                return effective;
            }

            private IndustryEstimate EstimateIndustry(WorkingCompany company, RegionalWorldSnapshot world,
                RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, string portId,
                IndustryBlueprint blueprint, WorkingFacility? existing, long reserve, string? destination = null,
                RegionalShipSnapshot? distributor = null)
            {
                var choice = existing != null && Sites.TryGetValue(existing.Id, out var mode) ? mode : null;
                var recipe = content.GetRecipe(choice?.NextMode ?? choice?.Mode ?? blueprint.RecipeId);
                var payroll = content.Daily == null ? blueprint.WagePerBatch : (long)decimal.Ceiling(Wage(portId) * content.GetBuilding(recipe.BuildingId).Workers *
                    (100 + (choice?.PremiumPercent ?? 0)) / 100);
                var port = Ports[portId];
                var scale = before.QuantityScale;
                var batches = existing == null ? analysis.EstimateNewSupply(portId, recipe, blueprint.IntervalDays, 100)
                    : analysis.EstimateExistingSupply(existing.Id, 100);
                var estimate = new IndustryEstimate();
                var available = Math.Max(0, company.Cash - reserve);
                if (existing == null) available = Math.Max(0, available - blueprint.ConstructionCost);
                if (payroll > available)
                {
                    estimate.Blocker = "Insufficient cash for payroll after operating reserve";
                    return estimate;
                }
                var inputCost = 0L;
                var openingInputCost = 0L;
                foreach (var input in recipe.Inputs)
                {
                    var required = checked(input.Units(scale));
                    var owned = existing?.Inventory.GetQuantity(input.GoodId) ?? 0;
                    var market = port.Inventory.GetQuantity(input.GoodId);
                    var missing = Math.Max(0, required - owned);
                    var incoming = existing == null ? 0 : analysis.InternalDeliveries(company.Id, portId, input.GoodId);
                    if (market < missing && incoming * settings.ShortObservationDays < missing - market)
                    {
                        estimate.Blocker = "Insufficient input inventory or incoming freight for a complete batch: " + input.GoodId;
                        return estimate;
                    }
                    missing = Math.Min(missing, market);
                    var quote = port.Quotes[input.GoodId];
                    var budget = available - payroll - openingInputCost;
                    if (missing > 0 && !quote.FitsBudget(TradeDirection.Buy, market, missing, budget))
                    {
                        estimate.Blocker = "Insufficient funds for a complete input basket: " + input.GoodId;
                        return estimate;
                    }
                    if (missing > 0) openingInputCost += quote.Price(new TradeCommand(TradeDirection.Buy, input.GoodId, missing), market).TotalAmount;
                    // Owned material has an opportunity cost. Use the full replacement basket rather
                    // than counting the existing stock as free or charging both its basis and its price.
                    var replacementStock = Math.Max(required, market);
                    if (!quote.FitsBudget(TradeDirection.Buy, replacementStock, required, long.MaxValue - inputCost))
                    {
                        estimate.Blocker = "Replacement input cost exceeds numeric bounds";
                        return estimate;
                    }
                    var localReplacement = quote.Price(new TradeCommand(TradeDirection.Buy, input.GoodId, required), replacementStock).TotalAmount;
                    var deliveredShare = Math.Min(1, incoming * blueprint.IntervalDays / required);
                    var supplied = company.Npc?.Businesses.Where(b => b.Status != NpcBusinessStatus.Draining && b.Route != null)
                        .SelectMany(b => b.Route!.Legs).FirstOrDefault(leg => leg.DestinationFacilityId == existing?.Id &&
                            leg.Target == NpcFreightEndpoint.Warehouse && leg.GoodId == input.GoodId);
                    var deliveredCost = (decimal)localReplacement;
                    if (supplied != null && supplied.Source == NpcFreightEndpoint.Market)
                        deliveredCost = supplied.PurchaseCost * (decimal)required / supplied.Quantity;
                    else if (supplied?.SourceFacilityId != null)
                    {
                        var upstream = PrivateFacilities[supplied.SourceFacilityId];
                        var produced = ActiveRecipe(upstream).Outputs.First(o => o.GoodId == input.GoodId);
                        if (TrySourceCosts(world, upstream.PortId, upstream.Blueprint, out var sourceCost))
                            deliveredCost = sourceCost * required / ((decimal)produced.Units(scale));
                    }
                    inputCost = IndustryInvestment(inputCost, (long)Math.Min(long.MaxValue,
                        localReplacement * (1 - deliveredShare) + deliveredCost * deliveredShare));
                }
                estimate.WorkingCapital = checked(openingInputCost + payroll);
                if (batches <= 0)
                {
                    estimate.Blocker = "Installed inputs cannot sustain this recipe";
                    return estimate;
                }

                var operatingCost = (decimal)inputCost + payroll;
                var gross = 0m;
                var payingMarket = destination != null ? Ports[destination] : port;
                var localBudget = port.Cash;
                var exportBudget = payingMarket.Cash;
                foreach (var output in recipe.Outputs.OrderBy(item => item.GoodId, StringComparer.Ordinal))
                {
                    var units = checked(output.Units(scale));
                    var export = distributor != null && payingMarket != port && estimate.ShipmentQuantity == 0;
                    var customer = export ? payingMarket : port;
                    var demand = IndustryDemand(analysis, customer.Configuration.Id, output.GoodId, settings, existing);
                    if (demand <= 0)
                    {
                        estimate.Blocker = "Effective demand is covered by stock, deliveries, active or committed production: " + output.GoodId;
                        return estimate;
                    }
                    // Use a complete batch as the price-impact unit. Forecast fewer batches if the
                    // daily demand is smaller rather than valuing every subunit at the first bid.
                    var market = customer.Inventory.GetQuantity(output.GoodId);
                    var quote = customer.Quotes[output.GoodId];
                    var room = world.SaleLimit(customer.Configuration.Id, output.GoodId, TradeDirection.Sell, export);
                    var shipment = Math.Min(units, room);
                    if (shipment == 0)
                    {
                        estimate.Blocker = "Current demand is covered for " + output.GoodId;
                        return estimate;
                    }
                    if (!export) batches = Math.Min(batches, (decimal)shipment / units);
                    if (export)
                    {
                        var cycle = IndustryRouteDays(world, portId, customer.Configuration.Id, distributor!);
                        var cargo = Math.Min(Math.Min(room, distributor!.CargoCapacity), Math.Min(demand, batches * units) * cycle);
                        shipment = (int)(cargo / scale) * scale;
                        if (shipment < scale)
                        {
                            estimate.Blocker = "Expected output cannot support a whole shipment";
                            return estimate;
                        }
                        estimate.ShipmentQuantity = shipment;
                        batches = Math.Min(batches, shipment / (decimal)cycle / units);
                        var positioning = IndustryPositioningDays(world, portId, distributor);
                        batches *= settings.MediumObservationDays / (decimal)(settings.MediumObservationDays + positioning);
                    }
                    var budget = export ? exportBudget : localBudget;
                    if (shipment > int.MaxValue - market || (world.Model == SettlementModel.A && !quote.FitsBudget(TradeDirection.Sell, market, shipment, budget)))
                    {
                        estimate.Blocker = "Local paying market cannot absorb a complete batch: " + output.GoodId;
                        return estimate;
                    }
                    var revenue = quote.Price(new TradeCommand(TradeDirection.Sell, output.GoodId, shipment), market).TotalAmount;
                    var fee = before.Circulation?.Configuration.FeesEnabled == true ? revenue / CirculationConfiguration.FeeDenominator : 0;
                    if (world.Model == SettlementModel.A)
                    {
                        if (export) exportBudget -= revenue;
                        else localBudget -= revenue;
                    }
                    gross += (revenue - fee) * (decimal)units / shipment;
                    batches = Math.Min(batches, demand / units);
                }

                estimate.ProfitPerDay = checked((long)decimal.Truncate((gross - operatingCost) * batches));
                estimate.Rate = Math.Max(1, Math.Min(100, (int)decimal.Floor(batches * blueprint.IntervalDays * 100)));
                estimate.Reliability = Math.Max(1, Math.Min(100, (int)decimal.Floor(batches * blueprint.IntervalDays * 100)));
                return estimate;
            }

            private long IndustryRouteDays(RegionalWorldSnapshot world, string origin, string destination,
                RegionalShipSnapshot distributor)
            {
                var outbound = TravelTimes(world, distributor.Configuration.Speed).Days(origin, destination);
                return outbound == int.MaxValue ? long.MaxValue : 1L + 2L * outbound;
            }

            private long IndustryPositioningDays(RegionalWorldSnapshot world, string source, RegionalShipSnapshot ship)
            {
                var port = ship.DockedPortId ?? ship.DestinationPortId!;
                var relocation = TravelTimes(world, ship.Configuration.Speed).Days(port, source);
                return relocation == int.MaxValue ? long.MaxValue : (long)ship.RemainingTravelDays + relocation;
            }

            private bool CommitIndustry(WorkingCompany company, List<NpcBusinessState> businesses, NpcCandidate candidate, long reserve)
            {
                if (candidate.BlueprintId == null || candidate.Investment > company.Cash || company.Cash - candidate.Investment < reserve)
                    return false;
                var blueprint = before.IndustryBlueprints[candidate.BlueprintId];
                var settings = before.RunIdentity!.GenerationConfiguration.Npc;
                var integratedRoute = candidate.Route;
                if (candidate.AssetId != null && ((integratedRoute == null && candidate.DistributionQuantity < before.QuantityScale) ||
                    !Ships.TryGetValue(candidate.AssetId, out var hull) || hull.Configuration.OwnerId != company.Id ||
                    hull.CargoUnits != 0 || hull.AutomationEnabled || businesses.Any(b => b.AssetId == candidate.AssetId))) return false;
                WorkingFacility facility;
                var reviewDay = checked(Day + settings.CommitmentDays);
                if (candidate.LinkedFacilityId == null)
                {
                    var paid = PrivateFacilities.Values.Count(f => f.OwnerId == company.Id && !f.IsStarterGrant);
                    var id = company.Id + "_site_" + (paid + 1).ToString(CultureInfo.InvariantCulture);
                    Construct(company.Id, candidate.SourcePortId, blueprint.Id, id);
                    if (!PrivateFacilities.TryGetValue(id, out var created)) return false;
                    facility = created;
                    businesses.Add(IndustryBusiness(facility, candidate.GoodId, integratedRoute == null ? candidate.ProfitPerDay : 0,
                        reviewDay, integratedRoute == null ? candidate.DestinationPortId : facility.PortId));
                }
                else
                {
                    if (!PrivateFacilities.TryGetValue(candidate.LinkedFacilityId, out var existing) || existing.Enabled ||
                        existing.OwnerId != company.Id || existing.Blueprint.Id != blueprint.Id ||
                        existing.PortId != candidate.SourcePortId) return false;
                    var index = businesses.FindIndex(b => b.Kind == NpcBusinessKind.Industry && b.AssetId == existing.Id);
                    if (index < 0) return false;
                    facility = existing;
                    var previous = businesses[index];
                    businesses[index] = previous.With(status: NpcBusinessStatus.Active, expectedProfitPerDay: candidate.ProfitPerDay,
                        reviewDay: reviewDay, destinationPortId: candidate.DestinationPortId, lastReviewedProfit: previous.RealizedProfit,
                        lastMeasurementDay: Day);
                }
                ConfigureCompanyProduction(facility, true, Math.Max(1, Math.Min(100, candidate.Quantity)));
                if (candidate.AssetId != null)
                {
                    if (integratedRoute != null)
                    {
                        var proposed = integratedRoute.Legs[0];
                        var leg = new NpcFreightLeg(proposed.Origin, proposed.Destination, proposed.GoodId, proposed.Quantity,
                            proposed.Source, proposed.Target, facility.Id, proposed.DestinationFacilityId, proposed.WarehouseReserve,
                            proposed.BuyCeiling, proposed.PurchaseCost, proposed.NetSale, proposed.IndustrialContribution,
                            proposed.Reliability, proposed.RepeatableUnitsPerDay);
                        var route = new NpcRoutePlan(new[] { leg }, integratedRoute.CycleDays, integratedRoute.PositioningDays,
                            integratedRoute.PeakCargo, integratedRoute.WorkingCapital, 0, integratedRoute.IndustrialContribution,
                            integratedRoute.ProfitPerDay, Math.Max(0, candidate.CurrentContribution));
                        businesses.Add(NewShippingBusiness(candidate.AssetId, route, NpcOpportunityDuration.Structural, settings));
                    }
                    else
                    {
                        var distribution = DistributionPlan(before, candidate.AssetId, facility, candidate.DestinationPortId,
                            candidate.GoodId, candidate.DistributionQuantity, candidate.ProfitPerDay);
                        businesses.Add(NewShippingBusiness(candidate.AssetId, distribution, NpcOpportunityDuration.Structural, settings, facility.Id));
                    }
                }
                ConfigureCompanyWarehouse(company.Id, facility.PortId, reserve, businesses);
                industryDemand.Clear();
                return true;
            }

            private NpcBusinessState IndustryBusiness(WorkingFacility facility, string goodId, long predicted, long reviewDay, string destination) =>
                new NpcBusinessState(facility.Id, NpcBusinessKind.Industry, facility.Id, facility.PortId, destination,
                    goodId, facility.Blueprint.Id, facility.CreatedDay, predicted, 0,
                    facility.ConstructionStatus == FacilityConstructionStatus.UnderConstruction ? NpcBusinessStatus.Building :
                        facility.Enabled ? NpcBusinessStatus.Active : NpcBusinessStatus.Suspended, reviewDay, lastMeasurementDay: Day);

            private void ReviewCompanyIndustries(WorkingCompany company, List<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, RegionalEconomicAnalysis analysis, NpcGenerationSettings settings, long reserve, bool strategyReview)
            {
                var ownSites = PrivateFacilities.Values.Where(f => f.OwnerId == company.Id).ToArray();
                foreach (var facility in ownSites)
                {
                    var index = businesses.FindIndex(b => b.Kind == NpcBusinessKind.Industry && b.AssetId == facility.Id);
                    if (index < 0)
                    {
                        var recipe = ActiveRecipe(facility);
                        var good = recipe.Outputs.OrderBy(o => o.GoodId, StringComparer.Ordinal).First().GoodId;
                        var estimate = EstimateIndustry(company, world, analysis, settings, facility.PortId, facility.Blueprint, facility, reserve);
                        businesses.Add(IndustryBusiness(facility, good, estimate.ProfitPerDay, checked(Day + settings.CommitmentDays), facility.PortId));
                        continue;
                    }
                    var business = businesses[index];
                    if (facility.ConstructionStatus == FacilityConstructionStatus.UnderConstruction) continue;
                    if (business.Status == NpcBusinessStatus.Building)
                    {
                        business = business.With(status: NpcBusinessStatus.Active);
                        businesses[index] = business;
                    }
                    if (Day < business.ReviewDay) continue;
                    var distribution = businesses.FirstOrDefault(b => b.Kind == NpcBusinessKind.Distribution && b.LinkedFacilityId == facility.Id);
                    var distributor = distribution == null || distribution.Status == NpcBusinessStatus.Draining
                        ? null : world.Ships[distribution.AssetId];
                    var destination = distributor == null ? facility.PortId : business.DestinationPortId;
                    var supportingFreight = businesses.Where(b => b.Status != NpcBusinessStatus.Draining && b.Route != null)
                        .SelectMany(b => b.Route!.Legs).Any(l => l.SourceFacilityId == facility.Id && l.Target == NpcFreightEndpoint.Warehouse);
                    var forecast = EstimateIndustry(company, world, analysis, settings, facility.PortId, facility.Blueprint, facility,
                        reserve, destination, distributor);
                    var duration = Math.Max(1, Day - business.LastMeasurementDay);
                    var actual = (business.RealizedProfit - business.LastReviewedProfit) / duration;
                    var minProfit = EconomicUnits.Coins(settings.MinimumProfitPerDay);
                    var resumeProfit = minProfit + (long)((decimal)minProfit * settings.SwitchingImprovementPercent / 100);
                    if (facility.Enabled && actual <= 0 && forecast.ProfitPerDay <= 0 && !supportingFreight)
                        ConfigureCompanyProduction(facility, false, facility.OperatingRate);
                    else if (!facility.Enabled && distribution == null && forecast.Rate > 0 &&
                        (forecast.ProfitPerDay >= resumeProfit || (forecast.ProfitPerDay > 0 && business.ExpectedProfitPerDay > 0)))
                        ConfigureCompanyProduction(facility, true, forecast.Rate);
                    else if (facility.Enabled && forecast.Rate > 0 && forecast.ProfitPerDay > 0 &&
                        (strategyReview || Math.Abs(forecast.Rate - facility.OperatingRate) >= settings.SwitchingImprovementPercent))
                        ConfigureCompanyProduction(facility, true, forecast.Rate);
                    businesses[index] = business.With(expectedProfitPerDay: forecast.ProfitPerDay, observedProfitPerDay: actual,
                        status: facility.Enabled ? NpcBusinessStatus.Active : NpcBusinessStatus.Suspended,
                        reviewDay: checked(Day + settings.BusinessIntervalDays), lastReviewedProfit: business.RealizedProfit,
                        destinationPortId: destination, lastMeasurementDay: Day);
                }
                foreach (var portId in ownSites.Select(f => f.PortId).Distinct(StringComparer.Ordinal))
                    ConfigureCompanyWarehouse(company.Id, portId, reserve, businesses);
            }

            private void ConfigureCompanyProduction(WorkingFacility facility, bool enabled, int rate)
            {
                if (facility.Enabled == enabled && facility.OperatingRate == rate) return;
                FactoryProduction.Validate(rate, facility.Priority);
                facility.Enabled = enabled;
                facility.OperatingRate = rate;
                if (!enabled && facility.ConstructionStatus == FacilityConstructionStatus.Operational)
                    facility.LastOutcome = ScheduledProductionOutcome.Disabled;
                industryDemand.Clear();
                Changed = true;
            }

            private void ConfigureCompanyWarehouse(string ownerId, string portId, long companyReserve, IReadOnlyList<NpcBusinessState> businesses)
            {
                var store = CompanyStockpiles[CompanyStockpileSnapshot.StoreId(ownerId, portId)];
                var sites = PrivateFacilities.Values.Where(f => f.OwnerId == ownerId && f.PortId == portId).ToArray();
                var scale = before.QuantityScale;
                var inputs = new SortedDictionary<string, long>(StringComparer.Ordinal);
                var outputs = new SortedSet<string>(StringComparer.Ordinal);
                var freightReserves = businesses.Where(b => b.Status != NpcBusinessStatus.Draining && b.Route != null)
                    .SelectMany(b => b.Route!.Legs).Where(leg => leg.Origin == portId && leg.Source == NpcFreightEndpoint.Warehouse &&
                        (leg.SourceFacilityId == null || PrivateFacilities[leg.SourceFacilityId].Enabled))
                    .GroupBy(leg => leg.GoodId).ToDictionary(g => g.Key, g => g.Sum(l => (long)l.Quantity), StringComparer.Ordinal);
                var payroll = 0L;
                var largestOutputGrowth = 0L;
                foreach (var site in sites)
                {
                    var recipe = ActiveRecipe(site);
                    foreach (var output in recipe.Outputs) outputs.Add(output.GoodId);
                    largestOutputGrowth = Math.Max(largestOutputGrowth,
                        recipe.Outputs.Sum(o => (long)o.Units(scale)) - recipe.Inputs.Sum(i => (long)i.Units(scale)));
                    if (!site.Enabled || site.OperatingRate == 0) continue;
                    payroll = IndustryInvestment(payroll, DailyPayroll(site.PortId, site.Blueprint));
                    foreach (var input in recipe.Inputs)
                    {
                        var target = (long)input.Units(scale);
                        if (site.LastOutcome == ScheduledProductionOutcome.InputShortage) target *= 2;
                        inputs[input.GoodId] = (inputs.TryGetValue(input.GoodId, out var old) ? old : 0) + target;
                    }
                }

                // Allocate one pooled procurement budget in commodity order while leaving room for a
                // completed batch. Sales retain inputs claimed by any active factory in this port.
                var capacity = Math.Max(0, store.Capacity - largestOutputGrowth);
                var desired = inputs.Values.Sum();
                var rules = new List<WarehouseCommodityRule>();
                long prefix = 0;
                foreach (var good in inputs.Keys.Concat(outputs).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal))
                {
                    var wanted = inputs.TryGetValue(good, out var amount) ? amount : 0;
                    var target = desired > capacity
                        ? (int)(capacity * (decimal)(prefix + wanted) / desired) - (int)(capacity * (decimal)prefix / desired)
                        : (int)wanted;
                    prefix += wanted;
                    freightReserves.TryGetValue(good, out var freight);
                    var saleReserve = (int)Math.Min(capacity, target + freight);
                    rules.Add(new WarehouseCommodityRule(good, target > 0, target, 0, outputs.Contains(good), saleReserve, 0));
                }
                var policy = new WarehousePolicy(IndustryInvestment(companyReserve, payroll), rules);
                policy.Validate(store.Inventory.Snapshot(), store.Capacity);
                if (store.Policy.Equivalent(policy)) return;
                store.Policy = policy;
                Changed = true;
            }

            internal void RecordIndustrialPerformance()
            {
                if (Accounting.EventCount == 0 || before.RunIdentity?.GenerationConfiguration.Npc.MaximumCount == 0 ||
                    !Companies.Values.Any(company => company.Npc != null)) return;
                var margins = Accounting.RealizedIndustryMargins();
                foreach (var company in Companies.Values.Where(company => company.Npc != null))
                {
                    var plan = company.Npc!;
                    if (!plan.Businesses.Any(business => business.Kind == NpcBusinessKind.Industry &&
                        margins.ContainsKey((company.Id, business.AssetId)))) continue;
                    company.Npc = plan.With(businesses: plan.Businesses.Select(business =>
                        business.Kind == NpcBusinessKind.Industry && margins.TryGetValue((company.Id, business.AssetId), out var margin)
                            ? business.With(realizedProfit: checked(business.RealizedProfit + margin)) : business).ToArray());
                    Changed = true;
                }
            }

            private NpcRoutePlan DistributionPlan(RegionalWorldSnapshot world, string shipId, WorkingFacility site, string destination,
                string good, int quantity, long profitPerDay)
            {
                var hull = world.Ships[shipId];
                var cycle = checked((int)IndustryRouteDays(world, site.PortId, destination, hull));
                var position = checked((int)IndustryPositioningDays(world, site.PortId, hull));
                var contribution = (long)Math.Min(long.MaxValue, Math.Max(0, profitPerDay) * (decimal)cycle);
                var port = world.Ports[destination];
                var stock = port.Inventory[good];
                var quote = port.Quotes[good];
                var canSell = quantity <= int.MaxValue - stock && quantity <= world.SaleLimit(destination, good, TradeDirection.Sell, true) &&
                    (world.Model != SettlementModel.A || quote.FitsBudget(TradeDirection.Sell, stock, quantity, port.MarketCash));
                var proceeds = canSell ? BulkPrice(port, good, TradeDirection.Sell, quantity) : 0;
                var fee = world.Circulation?.Configuration.FeesEnabled == true ? proceeds / CirculationConfiguration.FeeDenominator : 0;
                var leg = new NpcFreightLeg(site.PortId, destination, good, quantity, NpcFreightEndpoint.Warehouse,
                    NpcFreightEndpoint.Market, site.Id, null, LocalInputReserve(site.OwnerId, site.PortId, good),
                    0, 0, proceeds - fee, contribution, 80, quantity / cycle);
                return new NpcRoutePlan(new[] { leg }, cycle, position, quantity, 0, 0, contribution, profitPerDay, 0);
            }
        }
    }
}
