using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    /// <summary>A market's current stock, measured flows and a separate conditional capacity estimate.</summary>
    public sealed class RegionalCommodityEconomy
    {
        public string PortId { get; }
        public string GoodId { get; }
        public int MarketStock { get; }
        public long? Bid { get; }
        public long? Ask { get; }
        public long MarketCash { get; }
        public long HouseholdCash { get; }
        public EconomicObservationWindow Short { get; }
        public EconomicObservationWindow Medium { get; }
        public EconomicObservationWindow Long { get; }
        public decimal HouseholdDemandPerDay { get; internal set; }
        public decimal IndustrialDemandPerDay { get; internal set; }
        public decimal InstitutionalDemandPerDay { get; internal set; }
        public decimal PotentialDemandPerDay => HouseholdDemandPerDay + IndustrialDemandPerDay + InstitutionalDemandPerDay;
        public decimal EffectiveDemandPerDay { get; internal set; }
        public decimal EffectiveIndustrialDemandPerDay { get; internal set; }
        public decimal MarketDemandPerDay { get; internal set; }
        public decimal PendingDemandPerDay { get; internal set; }
        public decimal ActualDemandPerDay => Medium.ConsumptionPerDay;
        public decimal UnservedDemandPerDay => Math.Max(0, EffectiveDemandPerDay - ActualDemandPerDay);
        public decimal ActualProductionPerDay => Medium.ProductionPerDay;
        public decimal InstalledProductionPerDay { get; internal set; }
        public decimal SustainableSupplyPerDay { get; internal set; }
        public decimal SustainableMarketSupplyPerDay { get; internal set; }
        public decimal StockConstrainedReplenishmentPerDay { get; internal set; }
        public decimal PendingSupplyPerDay { get; internal set; }
        public decimal PendingMarketSupplyPerDay { get; internal set; }
        public decimal ExpectedInboundPerDay { get; internal set; }
        public decimal CommittedInboundPerDay { get; internal set; }
        public decimal ExpectedDeliveriesPerDay => Math.Max(RecurringDeliveriesPerDay, Math.Max(ExpectedInboundPerDay, CommittedInboundPerDay));
        public decimal RecurringDeliveriesPerDay => Math.Min(Medium.DeliveredPerDay,
            Math.Max(Short.DeliveredPerDay, Long.DeliveredPerDay));
        public decimal ExpectedMarketSupplyPerDay => SustainableMarketSupplyPerDay + PendingMarketSupplyPerDay +
            ExpectedDeliveriesPerDay;
        public decimal ForecastShortagePerDay => Math.Max(0, MarketDemandPerDay - ExpectedMarketSupplyPerDay);
        public decimal ForecastSurplusPerDay => Math.Max(0, ExpectedMarketSupplyPerDay - MarketDemandPerDay);

        internal RegionalCommodityEconomy(RegionalPortSnapshot port, MarketQuote quote,
            RegionalEconomicHistory? history, NpcGenerationSettings settings)
        {
            PortId = port.Id;
            GoodId = quote.GoodId;
            MarketCash = port.MarketCash;
            HouseholdCash = port.City?.HouseholdCash ?? 0;
            MarketStock = port.Inventory[GoodId];
            var price = quote.AtStock(MarketStock);
            Bid = price.Bid;
            Ask = price.Ask;
            Short = history?.Measure(PortId, GoodId, settings.ShortObservationDays) ?? EconomicObservationWindow.Empty;
            Medium = history?.Measure(PortId, GoodId, settings.MediumObservationDays) ?? EconomicObservationWindow.Empty;
            Long = history?.Measure(PortId, GoodId, settings.LongObservationDays) ?? EconomicObservationWindow.Empty;
        }
    }

    /// <summary>Shared, read-only observed economics. Rates are physical subunits per simulated day.</summary>
    public sealed class RegionalEconomicAnalysis
    {
        private readonly RegionalWorldSnapshot world;
        private readonly int horizon;
        private readonly Dictionary<(string Port, string Good), RegionalCommodityEconomy> markets;
        private readonly Dictionary<(string Port, string Good), decimal> marketFeed;
        private readonly Dictionary<string, decimal> remainingBudgets = new Dictionary<string, decimal>(StringComparer.Ordinal);
        private readonly Dictionary<(string Store, string Good), decimal> privateStocks = new Dictionary<(string Store, string Good), decimal>();
        private readonly Dictionary<string, FacilityAllocation> facilityAllocations = new Dictionary<string, FacilityAllocation>(StringComparer.Ordinal);
        private readonly Dictionary<(string Store, string Good), decimal> exportCapacity = new Dictionary<(string Store, string Good), decimal>();

        private readonly Dictionary<(string Store, string Good), decimal> internalDeliveries = new Dictionary<(string Store, string Good), decimal>();
        private readonly Dictionary<(string Port, string Good), decimal> freightPurchases = new Dictionary<(string Port, string Good), decimal>();
        private readonly Dictionary<(string Store, string Good), decimal> localWarehouseUse = new Dictionary<(string Store, string Good), decimal>();
        private readonly Dictionary<(string Store, string Good), decimal> warehouseExports = new Dictionary<(string Store, string Good), decimal>();

        public long Day => world.Day;
        public decimal InternalDeliveries(string owner, string port, string good) =>
            RecordedFlow(internalDeliveries, (CompanyStockpileSnapshot.StoreId(owner, port), good));

        private static decimal RecordedFlow(Dictionary<(string, string), decimal> rates, (string, string) key) =>
            rates.TryGetValue(key, out var rate) ? rate : 0;
        public IReadOnlyList<RegionalCommodityEconomy> Markets { get; }
        public RegionalCommodityEconomy this[string portId, string goodId] => markets[(portId, goodId)];

        public static RegionalEconomicAnalysis Build(RegionalWorldSnapshot world, ContentCatalog content)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (content == null) throw new ArgumentNullException(nameof(content));
            return new RegionalEconomicAnalysis(world, content);
        }

        /// <summary>
        /// Conditional gross output in stock subunits from one public mode, over at most
        /// 30 days after selling the given inputs to this market. Compare against an
        /// empty delivery for the incremental output. The buyer must cover the full
        /// gross price before payroll. No future sales, levies, or deliveries are funded
        /// here. Recheck actual stock, prices and competing buyers on arrival.
        /// </summary>
        public int EstimatePublicOutput(string port, string recipeId, string goodId,
            IReadOnlyDictionary<string, int> deliveries, int days) =>
            RegionalWorldState.ForecastPublicOutput(world, port, recipeId, goodId, deliveries, days);

        private RegionalEconomicAnalysis(RegionalWorldSnapshot world, ContentCatalog content)
        {
            this.world = world;
            var settings = world.RunIdentity?.GenerationConfiguration.Npc ?? new NpcGenerationSettings();
            horizon = settings.MediumObservationDays;
            var rows = world.Ports.Values.SelectMany(port => port.Quotes.Values.OrderBy(q => q.GoodId, StringComparer.Ordinal)
                .Select(quote => new RegionalCommodityEconomy(port, quote, world.EconomicHistory, settings))).ToArray();
            Markets = Array.AsReadOnly(rows);
            markets = rows.ToDictionary(r => (r.PortId, r.GoodId));
            foreach (var port in world.Ports.Values) ObserveHouseholds(port, content);
            ObserveInstitutions(settings.MaximumShips, content);
            ObserveInboundCargo();
            ObserveExportCapacity();
            ObservePlannedLogistics(content);

            var facilities = ReadFacilities(content);
            marketFeed = rows.ToDictionary(r => (r.PortId, r.GoodId), r => Math.Max(0,
                r.Medium.PublicProductionPerDay + r.ExpectedDeliveriesPerDay +
                (decimal)r.MarketStock / horizon - r.MarketDemandPerDay - RecordedFlow(freightPurchases, (r.PortId, r.GoodId))));
            ForecastIndustry(facilities);
        }

        /// <summary>Estimated input-feasible batches per day at a prospective site before paying its capital or wages.</summary>
        public decimal EstimateNewSupply(string portId, RecipeDefinition recipe, int interval, int rate)
        {
            if (!world.Ports.ContainsKey(portId) || interval <= 0 || rate < 0 || rate > 100)
                throw new ArgumentException("Invalid prospective production parameters.");
            var batches = rate / (100m * interval);
            if (world.Towns.TryGetValue(portId, out var town) && town.Funded > 0)
                batches *= town.Hired / (decimal)town.Funded;
            foreach (var input in recipe.Inputs)
                batches = Math.Min(batches, marketFeed.TryGetValue((portId, input.GoodId), out var supply) ?
                    supply / ((decimal)input.Units(world.QuantityScale)) : 0);
            return batches;
        }

        /// <summary>Feasible production using this site's allocation, without reclaiming inputs reserved by other sites.</summary>
        public decimal EstimateExistingSupply(string facilityId, int rate)
        {
            if (rate < 0 || rate > 100) throw new ArgumentOutOfRangeException(nameof(rate));
            var allocation = facilityAllocations[facilityId];
            if (rate == allocation.Site.Rate) return allocation.Batches;
            return EstimateFacilitySupply(allocation, rate, null);
        }

        internal decimal EstimateSupportedSupply(string facilityId, int rate, string good, decimal additionalInputPerDay) =>
            EstimateFacilitySupply(facilityAllocations[facilityId], rate, (good, additionalInputPerDay));

        private decimal EstimateFacilitySupply(FacilityAllocation allocation, int rate, (string Good, decimal Quantity)? delivery)
        {
            var site = allocation.Site;
            var batches = Scheduled(site, rate);
            if (delivery == null && rate < site.Rate) return Math.Min(batches, allocation.Batches);
            batches = Math.Min(batches, allocation.Headroom);
            var budget = remainingBudgets.TryGetValue(site.Employer, out var residual) ? residual : (decimal)site.Cash / horizon;
            budget += allocation.Budget;
            var inputs = new List<InputAllocation>(site.Recipe.Inputs.Count);
            foreach (var input in site.Recipe.Inputs)
            {
                var good = input.GoodId;
                var key = (site.Port, good);
                if (!marketFeed.TryGetValue(key, out var feed)) return 0;
                var quantity = checked(input.Units(world.QuantityScale));
                allocation.Inputs.TryGetValue(good, out var own);
                var held = 0m;
                if (site.Store != null && !privateStocks.TryGetValue((site.Store.Id, good), out held))
                    held = OpeningPrivateFlow(site, good);
                // A facility's own output cannot be used as extra upstream capacity for itself.
                var selfOutput = site.Recipe.Outputs.Where(o => o.GoodId == good).Sum(o => (decimal)o.Units(world.QuantityScale)) * allocation.Batches;
                if (site.Store == null || site.Store.Policy.Rules.Any(r => r.GoodId == good && r.SellEnabled))
                    feed = Math.Max(0, feed - selfOutput);
                else held = Math.Max(0, held - selfOutput);
                held = Math.Max(0, held) + Math.Min(own.Held, allocation.Batches * quantity);
                if (delivery.HasValue && delivery.Value.Good == good) held = Math.Max(0, held + delivery.Value.Quantity);
                feed += Math.Max(0, allocation.Batches * quantity - own.Held);
                batches = Math.Min(batches, (held + feed) / quantity);
                inputs.Add(new InputAllocation(quantity, feed, held, InputPrice(key, quantity)));
            }
            var funded = AffordableBatches(batches, site.Wage, budget, inputs);
            return delivery?.Quantity >= 0 || (delivery == null && rate > site.Rate) ? Math.Max(allocation.Batches, funded) : funded;
        }

        private void ObserveHouseholds(RegionalPortSnapshot port, ContentCatalog content)
        {
            var city = port.City;
            // Income is extrapolated from recorded wages and never increases actual purchasing power in execution.
            var budget = city == null ? 0 : Math.Min(long.MaxValue,
                city.HouseholdCash + (decimal)(world.RunIdentity?.DailyLocalIncome(city.Population) ?? 0) * horizon +
                (decimal)city.TotalWagesReceived * horizon / Math.Max(1, world.Day));
            var daily = content.Daily != null && world.RunIdentity != null && city != null && port.Consumption.Count > 3;
            if (daily)
            {
                // A single representative day's offers compete for one household purse.
                // Potential includes unserved needs. Effective demand adds stock gaps
                // only when the basket still has funds to pay for a substitute.
                var old = world.Towns.TryGetValue(port.Id, out var town) ? town : new TownDay();
                var wealth = DailyRetail.Wealth(content.Daily!, city!.Configuration.InitialProsperity * 50, old.Window,
                    world.RunIdentity!.LocalIncomeRate);
                var estimate = new TownDay();
                var offers = DailyRetail.Shop(content, city.Population, wealth, (long)(budget / horizon), port.Quotes,
                    g => port.Inventory[g], old, estimate);
                var residual = (long)(budget / horizon) - offers.Sum(o => o.Paid);
                foreach (var basket in estimate.Baskets)
                {
                    var group = offers.Where(o => o.Good.Household == basket.Category).ToArray();
                    if (group.Length == 0) continue;
                    var unmet = Math.Max(0, basket.Target - basket.Met);
                    foreach (var offer in group)
                    {
                        var row = markets[(port.Id, offer.Good.Id)];
                        row.HouseholdDemandPerDay += offer.Bought + unmet / (decimal)(group.Length * offer.Good.Price);
                        decimal effective = offer.Bought;
                        if (offer.Missing > 0 && residual > 0)
                        {
                            var quote = offer.Quote;
                            var amount = TradeQuantityCalculator.Maximum(quote, TradeDirection.Buy, offer.Missing,
                                0, 0, residual, int.MaxValue, offer.Missing);
                            if (amount > 0)
                            {
                                residual -= quote.Price(new TradeCommand(TradeDirection.Buy, offer.Good.Id, amount), offer.Missing).TotalAmount;
                                effective += amount;
                            }
                        }
                        row.EffectiveDemandPerDay += effective;
                        row.MarketDemandPerDay += effective;
                    }
                }
            }
            foreach (var rule in port.Consumption.OrderBy(c => c.Configuration.Kind == ConsumptionKind.Essential ? 0 : 1)
                .ThenBy(c => c.Configuration.Id, StringComparer.Ordinal))
            {
                var config = rule.Configuration;
                if (daily && config.Kind != ConsumptionKind.Municipal) continue;
                var opportunities = EconomicSignals.ScheduledOpportunities(Math.Max(world.Day + 1, rule.NextDueDay),
                    checked(world.Day + horizon), config.IntervalDays);
                if (opportunities == 0 || (config.Kind == ConsumptionKind.Luxury && city?.LuxuryEnabled != true) ||
                    !markets.TryGetValue((port.Id, config.GoodId), out var row)) continue;
                var household = config.Kind == ConsumptionKind.Essential || config.Kind == ConsumptionKind.Luxury;
                var remainder = rule.DemandRemainder;
                decimal potential = 0;
                decimal effective = 0;
                for (var slot = 0L; slot < opportunities; slot++)
                {
                    var desired = config.PreviewDemand(city?.Population ?? 0, remainder);
                    remainder = desired.Remainder;
                    potential += desired.Quantity;
                    if (!household) { effective += desired.Quantity; continue; }
                    var quote = port.Quotes[config.GoodId];
                    // An absent good can still be an unmet, funded need. Price against a market containing
                    // the desired batch, then bound purchases by the remaining household budget.
                    var hypotheticalStock = Math.Max(row.MarketStock, desired.Quantity);
                    var affordable = TradeQuantityCalculator.Maximum(quote, TradeDirection.Buy, hypotheticalStock,
                        0, 0, (long)budget, int.MaxValue, desired.Quantity);
                    effective += affordable;
                    if (affordable > 0)
                        budget -= quote.Price(new TradeCommand(TradeDirection.Buy, config.GoodId, affordable), hypotheticalStock).TotalAmount;
                }
                if (household) row.HouseholdDemandPerDay += potential / horizon;
                else row.InstitutionalDemandPerDay += potential / horizon;
                row.EffectiveDemandPerDay += effective / horizon;
                row.MarketDemandPerDay += effective / horizon;
            }
        }

        private void ObserveInstitutions(int maximumNpcShips, ContentCatalog content)
        {
            if (world.Economy == null) return;
            var economy = world.Economy;
            var configuration = economy.Configuration;
            if (content.Daily != null && world.RunIdentity != null)
            {
                foreach (var line in content.Daily.Bills["kit_small_ship"].Materials)
                    if (markets.TryGetValue((configuration.ShipwrightPortId, line.GoodId), out var material))
                    {
                        material.InstitutionalDemandPerDay += material.Medium.ShipbuildingPerDay;
                        material.EffectiveDemandPerDay += material.Medium.ShipbuildingPerDay;
                        material.MarketDemandPerDay += material.Medium.ShipbuildingPerDay;
                    }
            }
            else if (markets.TryGetValue((configuration.ShipwrightPortId, ExpandingEconomyConfiguration.ShipMaterialGoodId), out var ship))
            {
                var remainingBuyers = world.Companies.Values.Count(c =>
                    c.Cash >= configuration.ShipCost && world.Ships.Values.Count(s => s.OwnerId == c.Id) +
                    economy.ShipOrders.Count(o => o.OwnerId == c.Id) <
                    (c.Npc == null ? configuration.MaximumPlayerShips : maximumNpcShips));
                var observedRate = Math.Min(ship.Medium.ShipbuildingPerDay, (decimal)remainingBuyers * configuration.ShipPlanks / horizon);
                ship.InstitutionalDemandPerDay += observedRate;
                ship.EffectiveDemandPerDay += observedRate;
                ship.MarketDemandPerDay += observedRate;
            }
            if (economy.MintStatus == MintStatus.Active && markets.TryGetValue((configuration.MintPortId,
                ExpandingEconomyConfiguration.MintInputGoodId), out var mint))
            {
                var opportunities = Math.Min(configuration.MaximumMintBatches - economy.MintBatches,
                    EconomicSignals.ScheduledOpportunities(Math.Max(world.Day + 1, economy.NextMintDay),
                        checked(world.Day + horizon), configuration.MintIntervalDays));
                var rate = configuration.SilverPerBatch * (decimal)opportunities / horizon;
                mint.InstitutionalDemandPerDay += rate;
                mint.EffectiveDemandPerDay += rate;
                // The Mint buys directly from docked ships using its own authorizations, not ordinary local market cash.
            }
        }

        private void ObserveInboundCargo()
        {
            var remainingCash = world.Ports.Values.ToDictionary(p => p.Id, p => p.MarketCash, StringComparer.Ordinal);
            var proposedStock = new Dictionary<(string Port, string Good), int>();
            foreach (var ship in world.Ships.Values.Where(s => s.AutomationEnabled &&
                s.DestinationPortId != null && s.RemainingTravelDays <= horizon))
            {
                var destination = ship.DestinationPortId!;
                var policy = ship.Policy;
                var industrial = ship.IndustrialPolicy;
                if (policy != null)
                {
                    var leg = destination == policy.DestinationPortId ? policy.Outbound : policy.ReturnLeg;
                    if (leg != null) Add(leg.GoodId, leg.MinSellPrice);
                }
                if (industrial != null)
                {
                    var leg = destination == industrial.DestinationPortId ? industrial.Outbound : industrial.ReturnLeg;
                    if (leg?.DestinationKind == IndustrialEndpointKind.Market) Add(leg.GoodId, leg.MinimumSellPrice);
                }
                if (ship.Itinerary != null)
                {
                    var stop = ship.Itinerary.Stops.FirstOrDefault(s => s.PortId == destination);
                    if (stop != null)
                        foreach (var order in stop.Commands.Where(c => c.Kind == CargoItineraryCommandKind.SellToMarket)
                            .GroupBy(c => c.GoodId, StringComparer.Ordinal).Select(g => g.First()))
                            Add(order.GoodId, order.MarginalPriceLimit, order.MaximumQuantity, order.ProtectCostBasis);
                }

                void Add(string good, long minimumPrice, int maximumQuantity = int.MaxValue, bool protectBasis = false)
                {
                    var row = this[destination, good];
                    var stock = ship.Cargo[good];
                    var key = (destination, good);
                    if (!proposedStock.TryGetValue(key, out var marketStock)) marketStock = row.MarketStock;
                    var quote = world.Ports[destination].Quotes[good];
                    var amount = TradeQuantityCalculator.Maximum(quote, TradeDirection.Sell, marketStock, stock,
                        remainingCash[destination], ship.Cash, 0, maximumQuantity, minimumPrice, model: world.Model,
                        saleLimit: Math.Max(0, world.SaleLimit(destination, good, TradeDirection.Sell, true) - (marketStock - row.MarketStock)));
                    amount -= amount % world.QuantityScale;
                    if (amount == 0) return;
                    var gross = quote.Price(new TradeCommand(TradeDirection.Sell, good, amount), marketStock).TotalAmount;
                    if (protectBasis)
                    {
                        var net = gross - (world.Circulation?.Configuration.FeesEnabled == true ? gross / CirculationConfiguration.FeeDenominator : 0);
                        if (world.Accounting.Stores["ship:" + ship.Id].GetFifoCost(good, amount) > net) return;
                    }
                    if (world.Model == SettlementModel.A) remainingCash[destination] -= gross;
                    proposedStock[key] = marketStock + amount;
                    row.ExpectedInboundPerDay += (decimal)amount / horizon;
                }
            }
        }

        private void ObserveExportCapacity()
        {
            foreach (var ship in world.Ships.Values.Where(s => s.AutomationEnabled && s.IndustrialPolicy != null))
            {
                var policy = ship.IndustrialPolicy!;
                var cycle = 2m * world.GetPath(policy.OriginPortId, policy.DestinationPortId, ship.Configuration.Speed).DurationDays + 2;
                Add(policy.Outbound, policy.DestinationPortId, cycle);
                if (policy.ReturnLeg != null) Add(policy.ReturnLeg, policy.OriginPortId, cycle);

                void Add(IndustrialRouteLeg leg, string destination, decimal days)
                {
                    if (leg.SourceFacilityId == null || leg.DestinationKind != IndustrialEndpointKind.Market) return;
                    var market = this[destination, leg.GoodId];
                    if ((world.Model == SettlementModel.A && market.MarketCash == 0) || !market.Bid.HasValue || market.Bid.Value < leg.MinimumSellPrice) return;
                    var capacity = Math.Min(world.SaleLimit(destination, leg.GoodId, TradeDirection.Sell, true),
                        Math.Min(ship.CargoCapacity, leg.MaximumShipmentQuantity)) / days;
                    var key = (world.GetFacilityStorage(leg.SourceFacilityId).Id, leg.GoodId);
                    exportCapacity.TryGetValue(key, out var old);
                    exportCapacity[key] = old + Math.Min(capacity, Math.Max(market.MarketDemandPerDay, market.RecurringDeliveriesPerDay));
                }
            }
        }

        private decimal OpeningPrivateFlow(FacilityForecast site, string good)
        {
            var key = (site.Store!.Id, good);
            return (decimal)site.Stock[good] / horizon + RecordedFlow(internalDeliveries, key) - RecordedFlow(warehouseExports, key);
        }

        private void ObservePlannedLogistics(ContentCatalog content)
        {
            var outbound = new Dictionary<(string Port, string Good), decimal>();
            var marketBudgets = world.Ports.Values.ToDictionary(port => port.Id, port => (decimal)port.MarketCash / horizon, StringComparer.Ordinal);
            foreach (var company in world.Companies.Values.Where(c => c.Npc != null))
            foreach (var business in company.Npc!.Businesses.Where(b => b.Status != NpcBusinessStatus.Draining))
            {
                var route = business.ReplacementRoute ?? business.Route;
                if (route == null || business.Duration == NpcOpportunityDuration.Temporary) continue;
                foreach (var leg in route.Legs)
                {
                    var source = this[leg.Origin, leg.GoodId];
                    var target = this[leg.Destination, leg.GoodId];
                    var planned = Math.Min(leg.Quantity / (decimal)route.CycleDays, leg.RepeatableUnitsPerDay);
                    var rate = planned;
                    if (leg.Source == NpcFreightEndpoint.Market)
                    {
                        var key = (leg.Origin, leg.GoodId);
                        var available = source.Medium.PublicProductionPerDay + (decimal)source.MarketStock / horizon - source.MarketDemandPerDay;
                        rate = Math.Min(rate, Math.Max(0, available - RecordedFlow(outbound, key)));
                        if (source.Ask.HasValue && source.Ask.Value > 0)
                            rate = Math.Min(rate, company.Cash / (source.Ask.Value * (decimal)horizon) + planned / 2);
                        if (leg.Target == NpcFreightEndpoint.Warehouse) Record(freightPurchases, key, rate);
                        Record(outbound, key, rate);
                    }
                    else
                    {
                        var storeId = CompanyStockpileSnapshot.StoreId(company.Id, leg.Origin);
                        if (!world.CompanyStockpiles.TryGetValue(storeId, out var store)) continue;
                        var availability = (decimal)Math.Max(0, store.Inventory[leg.GoodId] - leg.WarehouseReserve) / horizon;
                        var facility = leg.SourceFacilityId == null ? null : world.PrivateFacilities[leg.SourceFacilityId];
                        if (facility?.Enabled == true && company.Cash >= facility.Blueprint.WagePerBatch)
                        {
                            var recipe = content.GetRecipe(facility.Blueprint.RecipeId);
                            var output = recipe.Outputs.First(o => o.GoodId == leg.GoodId);
                            var projected = (decimal)output.Units(world.QuantityScale) * facility.OperatingRate /
                                (100m * facility.Blueprint.IntervalDays);
                            // Equipment whose inputs have actually run out cannot promise its nominal output.
                            if (recipe.Inputs.All(i => (long)store.Inventory[i.GoodId] + this[leg.Origin, i.GoodId].MarketStock >=
                                (long)i.Units(world.QuantityScale)))
                                availability += projected;
                        }
                        var key = (storeId, leg.GoodId);
                        rate = Math.Min(rate, Math.Max(0, availability - RecordedFlow(warehouseExports, key)));
                        Record(warehouseExports, key, rate);
                        Record(exportCapacity, key, rate);
                    }
                    if (leg.Target == NpcFreightEndpoint.Warehouse)
                    {
                        var destination = CompanyStockpileSnapshot.StoreId(company.Id, leg.Destination);
                        Record(internalDeliveries, (destination, leg.GoodId), rate);
                    }
                    else if ((world.Model != SettlementModel.A || target.MarketCash > 0) && target.Bid.GetValueOrDefault() > 0)
                    {
                        var bid = target.Bid!.Value;
                        var affordable = world.Model == SettlementModel.A ? Math.Min(rate, marketBudgets[leg.Destination] / bid) :
                            world.Model == SettlementModel.B ? rate : Math.Min(rate,
                                Math.Max(0, world.PurchaseDemandAt(leg.Destination, leg.GoodId).WholeLimit / (decimal)route.CycleDays - target.CommittedInboundPerDay));
                        if (world.Model == SettlementModel.A) marketBudgets[leg.Destination] -= affordable * bid;
                        target.CommittedInboundPerDay += affordable;
                    }
                }
            }

            static void Record(Dictionary<(string, string), decimal> rates, (string, string) key, decimal rate)
            {
                if (rate > 0) rates[key] = RecordedFlow(rates, key) + rate;
            }
        }

        private FacilityForecast[] ReadFacilities(ContentCatalog content)
        {
            var facilities = new List<FacilityForecast>();
            foreach (var port in world.Ports.Values)
            {
                foreach (var site in port.Facilities)
                {
                    var plan = site.Configuration;
                    facilities.Add(new FacilityForecast(null, port.Id, "market:" + port.Id,
                        content.GetRecipe(world.Model == SettlementModel.C && world.Sites.TryGetValue(plan.Instance.Id, out var current)
                            ? current.NextMode ?? current.Mode : plan.Instance.RecipeId), plan.IntervalDays, LocalWage(port.Id, plan.WagePerBatch, 0),
                        site.NextDueDay, site.Enabled ? 100 : 0, 0, false, plan.OutputStockLimit, port.Inventory,
                        port.MarketCash, null));
                }
            }
            foreach (var site in world.PrivateFacilities.Values.OrderByDescending(f => f.Priority).ThenBy(f => f.Id, StringComparer.Ordinal))
            {
                var plan = site.Blueprint;
                var store = world.GetFacilityStorage(site.Id);
                facilities.Add(new FacilityForecast(site.Id, site.PortId, "company:" + site.OwnerId,
                    content.GetRecipe(world.Sites.TryGetValue(site.Id, out var actual) ? actual.NextMode ?? actual.Mode : plan.RecipeId),
                    plan.IntervalDays, LocalWage(site.PortId, plan.WagePerBatch, actual?.PremiumPercent ?? 0),
                    site.IsOperational ? site.NextProductionDay : site.FirstProductionDay,
                    site.Enabled ? site.OperatingRate : 0, site.ProductionCredit, !site.IsOperational,
                    site.IsOperational ? world.FacilityOutputStockLimit(site.Id) : site.Blueprint.OutputStockLimit,
                    store.Inventory, world.Companies[site.OwnerId].Cash, store));
            }
            return world.DailyContent == null
                ? facilities.OrderBy(f => f.Pending).ThenBy(f => f.Recipe.Inputs.Count != 0).ToArray()
                : facilities.OrderBy(f => f.Pending).ToArray();
        }

        private void ForecastIndustry(FacilityForecast[] facilities)
        {
            var creditedPublic = new Dictionary<(string Port, string Good), decimal>();

            // Potential uses only schedules. Installed output includes presently disabled sites, while
            // potential input usage includes sites that can currently admit a batch.
            foreach (var site in facilities)
            {
                var scheduled = Scheduled(site);
                foreach (var input in site.Recipe.Inputs)
                {
                    if (!markets.TryGetValue((site.Port, input.GoodId), out var row)) continue;
                    var rate = scheduled * input.Units(world.QuantityScale);
                    if (site.Pending) row.PendingDemandPerDay += rate;
                    else row.IndustrialDemandPerDay += rate;
                    if (site.Store != null)
                    {
                        var key = (site.Store.Id, input.GoodId);
                        localWarehouseUse[key] = RecordedFlow(localWarehouseUse, key) + rate;
                    }
                }
                foreach (var output in site.Recipe.Outputs)
                    if (markets.TryGetValue((site.Port, output.GoodId), out var row))
                        row.InstalledProductionPerDay += (decimal)output.Units(world.QuantityScale) / site.Interval;
            }

            foreach (var site in facilities)
            {
                var scheduled = Scheduled(site);
                var headroom = OutputHeadroom(site);
                var perInput = new Dictionary<string, InputAllocation>(StringComparer.Ordinal);
                var allocation = new FacilityAllocation(site, headroom, perInput);
                if (site.Id != null) facilityAllocations.Add(site.Id, allocation);
                if (scheduled == 0 || site.Recipe.Inputs.Any(i => !markets.ContainsKey((site.Port, i.GoodId)))) continue;
                if (!remainingBudgets.TryGetValue(site.Employer, out var budget))
                    budget = (decimal)site.Cash / horizon;
                foreach (var input in site.Recipe.Inputs)
                {
                    var good = input.GoodId;
                    var quantity = input.Units(world.QuantityScale);
                    var key = (site.Port, good);
                    var market = markets[key];
                    var held = 0m;
                    if (site.Store != null)
                    {
                        if (!privateStocks.TryGetValue((site.Store.Id, good), out held))
                            held = OpeningPrivateFlow(site, good);
                    }
                    held = Math.Max(0, held);
                    var price = site.Store == null && market.MarketStock >= quantity ? 0 : InputPrice(key, quantity);
                    perInput.Add(good, new InputAllocation(quantity, marketFeed[key], held, price));
                }

                var staffed = world.Towns.TryGetValue(site.Port, out var town) && town.Funded > 0
                    ? scheduled * town.Hired / town.Funded : scheduled;
                var independent = site.Store == null && world.Model == SettlementModel.C;
                var funded = independent ? Math.Min(staffed, headroom) : AffordableBatches(Math.Min(staffed, headroom), site.Wage, budget, perInput.Values);
                // A paying public extractor with full stock can replenish after a real shipment.
                // Keep this counterfactual out of installed market deliveries until a route draws stock.
                var replenishment = site.Store == null && perInput.Count == 0 && headroom < scheduled
                    ? Math.Max(0, (independent ? staffed : AffordableBatches(staffed, site.Wage, budget, perInput.Values)) - funded) : 0;
                var achievable = funded;
                foreach (var input in perInput.Values)
                    achievable = Math.Min(achievable, (input.Feed + input.Held) / input.Quantity);
                allocation.Batches = achievable;
                allocation.Budget = BatchCost(funded, site.Wage, perInput.Values);
                remainingBudgets[site.Employer] = Math.Max(0, budget - allocation.Budget);

                foreach (var item in perInput)
                {
                    var good = item.Key;
                    var input = item.Value;
                    var row = this[site.Port, good];
                    var usefulBatches = funded;
                    foreach (var other in perInput)
                        if (other.Key != good) usefulBatches = Math.Min(usefulBatches, (other.Value.Feed + other.Value.Held) / other.Value.Quantity);
                    if (!site.Pending)
                    {
                        row.EffectiveIndustrialDemandPerDay += usefulBatches * input.Quantity;
                        row.EffectiveDemandPerDay += usefulBatches * input.Quantity;
                        row.MarketDemandPerDay += Math.Max(0, usefulBatches * input.Quantity - input.Held);
                    }
                    var used = achievable * input.Quantity;
                    marketFeed[(site.Port, good)] = Math.Max(0, marketFeed[(site.Port, good)] - Math.Max(0, used - input.Held));
                    if (site.Store != null && input.Held > 0) privateStocks[(site.Store.Id, good)] = Math.Max(0, input.Held - used);
                }
                foreach (var output in site.Recipe.Outputs)
                {
                    var key = (site.Port, output.GoodId);
                    if (!markets.TryGetValue(key, out var row)) continue;
                    var rate = achievable * output.Units(world.QuantityScale);
                    var marketRate = rate;
                    if (site.Store != null)
                    {
                        var storeKey = (site.Store.Id, output.GoodId);
                        if (!privateStocks.TryGetValue(storeKey, out var held))
                            held = OpeningPrivateFlow(site, output.GoodId);
                        var sell = site.Store.Policy.Rules.Any(rule => rule.GoodId == output.GoodId && rule.SellEnabled);
                        var retained = sell ? Math.Min(rate, Math.Max(0, RecordedFlow(localWarehouseUse, storeKey) - held)) : rate;
                        marketRate = rate - retained;
                        if (!site.Pending) privateStocks[storeKey] = held + retained;
                    }
                    if (site.Pending)
                    {
                        row.PendingSupplyPerDay += rate;
                        var pledgedInternal = site.Store != null && RecordedFlow(warehouseExports, (site.Store.Id, output.GoodId)) > 0;
                        // A paid, unconfigured site can put surplus on the market. Output
                        // promised to its own supply chain is never counted twice.
                        row.PendingMarketSupplyPerDay += marketRate > 0 || pledgedInternal ? marketRate : rate / 2;
                    }
                    else
                    {
                        row.SustainableSupplyPerDay += rate;
                        row.SustainableMarketSupplyPerDay += marketRate;
                        row.StockConstrainedReplenishmentPerDay += replenishment * output.Units(world.QuantityScale);
                        if (site.Store == null)
                        {
                            creditedPublic.TryGetValue(key, out var previouslyCredited);
                            var total = previouslyCredited + rate;
                            marketFeed[key] += Math.Max(0, total - row.Medium.PublicProductionPerDay) -
                                Math.Max(0, previouslyCredited - row.Medium.PublicProductionPerDay);
                            creditedPublic[key] = total;
                        }
                        else marketFeed[key] += marketRate;
                    }
                }
            }
        }

        private long LocalWage(string port, long wage, int premium) => world.Towns.TryGetValue(port, out var t)
            ? (long)(wage * (decimal)t.NextFactor * (100 + premium) / 100000000) : wage;

        private decimal Scheduled(FacilityForecast site, int? rate = null) => world.DailyContent != null ?
            Math.Max(0, world.Day + horizon - Math.Max(world.Day + 1, site.NextDue) + 1) * (rate ?? site.Rate) / (100m * horizon)
            : (decimal)FactoryProduction.Opportunities(
            Math.Max(world.Day + 1, site.NextDue), checked(world.Day + horizon), site.Interval, rate ?? site.Rate, site.Credit) / horizon;

        private static decimal BatchCost(decimal batches, long wage, IEnumerable<InputAllocation> inputs) =>
            batches * wage + inputs.Sum(input => Math.Max(0, batches * input.Quantity - input.Held) * input.Price);

        private static decimal AffordableBatches(decimal maximum, long wage, decimal budget, IEnumerable<InputAllocation> inputs)
        {
            if (BatchCost(maximum, wage, inputs) <= budget) return maximum;
            // At the upper bound the active input set gives a linear cost. Solve it and repeat
            // only if an input falls entirely within owned stock at that lower operating rate.
            while (maximum > 0)
            {
                var marginal = (decimal)wage;
                var stockCredit = 0m;
                foreach (var input in inputs)
                {
                    if (input.Held >= maximum * input.Quantity) continue;
                    marginal += input.Quantity * input.Price;
                    stockCredit += input.Held * input.Price;
                }
                if (marginal == 0) return maximum;
                var affordable = (budget + stockCredit) / marginal;
                if (affordable >= maximum || !inputs.Any(i => i.Held < maximum * i.Quantity && i.Held > affordable * i.Quantity))
                    return Math.Min(maximum, affordable);
                maximum = affordable;
            }
            return 0;
        }

        private decimal InputPrice((string Port, string Good) key, int quantity)
        {
            var row = markets[key];
            var quote = world.Ports[key.Port].Quotes[key.Good];
            var stock = Math.Max(quantity, row.MarketStock);
            return quote.Pricing == null ? quote.Ask :
                (decimal)quote.Pricing.CalculateTotal(TradeDirection.Buy, stock, quantity) / quantity;
        }

        private decimal OutputHeadroom(FacilityForecast site)
        {
            var limit = (decimal)int.MaxValue;
            foreach (var output in site.Recipe.Outputs)
            {
                if (!markets.TryGetValue((site.Port, output.GoodId), out var row)) return 0;
                var amount = (decimal)output.Units(world.QuantityScale);
                var draw = site.Store == null ? Math.Max(row.Medium.ConsumptionPerDay + row.Medium.ShipPurchasesPerDay,
                    row.MarketDemandPerDay) : 0;
                if (site.Store != null)
                {
                    if (site.Store.Policy.Rules.Any(r => r.GoodId == output.GoodId && r.SellEnabled))
                        draw = Math.Max(0, row.MarketDemandPerDay - row.SustainableMarketSupplyPerDay);
                    draw += RecordedFlow(exportCapacity, (site.Store.Id, output.GoodId));
                    draw += RecordedFlow(localWarehouseUse, (site.Store.Id, output.GoodId));
                }
                if (site.Pending) draw = Math.Max(draw, row.MarketDemandPerDay);
                if (site.OutputLimit.HasValue)
                {
                    var room = (decimal)Math.Max(0, site.OutputLimit.Value - site.Stock[output.GoodId]) / horizon;
                    limit = Math.Min(limit, (room + draw) / amount);
                }
                if (site.Store != null)
                {
                    var net = amount - site.Recipe.Inputs.Where(i => i.GoodId == output.GoodId)
                        .Sum(i => (decimal)i.Units(world.QuantityScale));
                    if (net > 0)
                        limit = Math.Min(limit, ((decimal)(site.Store.Capacity - site.Store.StoredUnits) / horizon + draw) / net);
                }
            }
            return limit;
        }

        private sealed class FacilityForecast
        {
            internal string? Id { get; }
            internal string Port { get; }
            internal string Employer { get; }
            internal RecipeDefinition Recipe { get; }
            internal int Interval { get; }
            internal long Wage { get; }
            internal long NextDue { get; }
            internal int Rate { get; }
            internal int Credit { get; }
            internal bool Pending { get; }
            internal int? OutputLimit { get; }
            internal IReadOnlyDictionary<string, int> Stock { get; }
            internal long Cash { get; }
            internal CompanyStockpileSnapshot? Store { get; }

            internal FacilityForecast(string? id, string port, string employer, RecipeDefinition recipe,
                int interval, long wage, long nextDue, int rate, int credit, bool pending, int? outputLimit,
                IReadOnlyDictionary<string, int> stock, long cash, CompanyStockpileSnapshot? store)
            {
                Id = id; Port = port; Employer = employer; Recipe = recipe; Interval = interval;
                Wage = wage; NextDue = nextDue; Rate = rate; Credit = credit; Pending = pending;
                OutputLimit = outputLimit; Stock = stock; Cash = cash; Store = store;
            }
        }

        private sealed class FacilityAllocation
        {
            internal FacilityForecast Site { get; }
            internal decimal Headroom { get; }
            internal IReadOnlyDictionary<string, InputAllocation> Inputs { get; }
            internal decimal Batches { get; set; }
            internal decimal Budget { get; set; }

            internal FacilityAllocation(FacilityForecast site, decimal headroom, IReadOnlyDictionary<string, InputAllocation> inputs)
            { Site = site; Headroom = headroom; Inputs = inputs; }
        }

        private readonly struct InputAllocation
        {
            internal decimal Quantity { get; }
            internal decimal Feed { get; }
            internal decimal Held { get; }
            internal decimal Price { get; }

            internal InputAllocation(decimal quantity, decimal feed, decimal held, decimal price)
            { Quantity = quantity; Feed = feed; Held = held; Price = price; }
        }
    }
}
