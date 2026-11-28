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
        public decimal PendingSupplyPerDay { get; internal set; }
        public decimal PendingMarketSupplyPerDay { get; internal set; }
        public decimal ExpectedInboundPerDay { get; internal set; }
        public decimal RecurringDeliveriesPerDay => Math.Min(Medium.DeliveredPerDay,
            Math.Max(Short.DeliveredPerDay, Long.DeliveredPerDay));
        public decimal ExpectedMarketSupplyPerDay => SustainableMarketSupplyPerDay + PendingMarketSupplyPerDay +
            Math.Max(RecurringDeliveriesPerDay, ExpectedInboundPerDay);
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
        private readonly Dictionary<(string Store, string Good), decimal> exportCapacity = new Dictionary<(string Store, string Good), decimal>();

        public long Day => world.Day;
        public IReadOnlyList<RegionalCommodityEconomy> Markets { get; }
        public RegionalCommodityEconomy this[string portId, string goodId] => markets[(portId, goodId)];

        public static RegionalEconomicAnalysis Build(RegionalWorldSnapshot world, ContentCatalog content)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (content == null) throw new ArgumentNullException(nameof(content));
            return new RegionalEconomicAnalysis(world, content);
        }

        private RegionalEconomicAnalysis(RegionalWorldSnapshot world, ContentCatalog content)
        {
            this.world = world;
            var settings = world.RunIdentity?.GenerationConfiguration.Npc ?? new NpcGenerationSettings();
            horizon = settings.MediumObservationDays;
            var rows = world.Ports.Values.SelectMany(port => port.Quotes.Values.OrderBy(q => q.GoodId, StringComparer.Ordinal)
                .Select(quote => new RegionalCommodityEconomy(port, quote, world.EconomicHistory, settings))).ToArray();
            Markets = Array.AsReadOnly(rows);
            markets = rows.ToDictionary(r => (r.PortId, r.GoodId));
            foreach (var port in world.Ports.Values) ObserveHouseholds(port);
            ObserveInstitutions(settings.MaximumShips);
            ObserveInboundCargo();
            ObserveExportCapacity();

            var facilities = ReadFacilities(content);
            marketFeed = rows.ToDictionary(r => (r.PortId, r.GoodId), r => Math.Max(0,
                r.Medium.PublicProductionPerDay + Math.Max(r.RecurringDeliveriesPerDay, r.ExpectedInboundPerDay) +
                (decimal)r.MarketStock / horizon - r.MarketDemandPerDay));
            ForecastIndustry(facilities);
        }

        /// <summary>Estimated input-feasible batches per day at a prospective site before paying its capital or wages.</summary>
        public decimal EstimateNewSupply(string portId, RecipeDefinition recipe, int interval, int rate)
        {
            if (!world.Ports.ContainsKey(portId) || interval <= 0 || rate < 0 || rate > 100)
                throw new ArgumentException("Invalid prospective production parameters.");
            var batches = rate / (100m * interval);
            foreach (var input in recipe.Inputs)
                batches = Math.Min(batches, marketFeed.TryGetValue((portId, input.GoodId), out var supply) ?
                    supply / (input.Quantity * (decimal)world.QuantityScale) : 0);
            return batches;
        }

        private void ObserveHouseholds(RegionalPortSnapshot port)
        {
            var city = port.City;
            // Income is extrapolated from recorded wages and never increases actual purchasing power in execution.
            var budget = city == null ? 0 : Math.Min(long.MaxValue,
                city.HouseholdCash + (decimal)city.TotalWagesReceived * horizon / Math.Max(1, world.Day));
            foreach (var rule in port.Consumption.OrderBy(c => c.Configuration.Kind == ConsumptionKind.Essential ? 0 : 1)
                .ThenBy(c => c.Configuration.Id, StringComparer.Ordinal))
            {
                var config = rule.Configuration;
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

        private void ObserveInstitutions(int maximumNpcShips)
        {
            if (world.Economy == null) return;
            var economy = world.Economy;
            var configuration = economy.Configuration;
            if (markets.TryGetValue((configuration.ShipwrightPortId, ExpandingEconomyConfiguration.ShipMaterialGoodId), out var ship))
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
                            Add(order.GoodId, order.MarginalPriceLimit, order.MaximumQuantity);
                }

                void Add(string good, long minimumPrice, int maximumQuantity = int.MaxValue)
                {
                    var row = this[destination, good];
                    var stock = ship.Cargo[good];
                    var key = (destination, good);
                    if (!proposedStock.TryGetValue(key, out var marketStock)) marketStock = row.MarketStock;
                    var quote = world.Ports[destination].Quotes[good];
                    var amount = TradeQuantityCalculator.Maximum(quote, TradeDirection.Sell, marketStock, stock,
                        remainingCash[destination], ship.Cash, 0, maximumQuantity, minimumPrice);
                    amount -= amount % world.QuantityScale;
                    if (amount == 0) return;
                    remainingCash[destination] -= quote.Price(new TradeCommand(TradeDirection.Sell, good, amount), marketStock).TotalAmount;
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
                    if (market.MarketCash == 0 || !market.Bid.HasValue || market.Bid.Value < leg.MinimumSellPrice) return;
                    var capacity = Math.Min(ship.CargoCapacity, leg.MaximumShipmentQuantity) / days;
                    var key = (world.GetFacilityStorage(leg.SourceFacilityId).Id, leg.GoodId);
                    exportCapacity.TryGetValue(key, out var old);
                    exportCapacity[key] = old + Math.Min(capacity, Math.Max(market.MarketDemandPerDay, market.RecurringDeliveriesPerDay));
                }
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
                    facilities.Add(new FacilityForecast(port.Id, "market:" + port.Id,
                        content.GetRecipe(plan.Instance.RecipeId), plan.IntervalDays, plan.WagePerBatch,
                        site.NextDueDay, site.Enabled ? 100 : 0, 0, false, plan.OutputStockLimit, port.Inventory,
                        port.MarketCash, null));
                }
            }
            foreach (var site in world.PrivateFacilities.Values.OrderByDescending(f => f.Priority).ThenBy(f => f.Id, StringComparer.Ordinal))
            {
                var plan = site.Blueprint;
                var store = world.GetFacilityStorage(site.Id);
                facilities.Add(new FacilityForecast(site.PortId, "company:" + site.OwnerId,
                    content.GetRecipe(plan.RecipeId), plan.IntervalDays, plan.WagePerBatch,
                    site.IsOperational ? site.NextProductionDay : site.FirstProductionDay,
                    site.Enabled ? site.OperatingRate : 0, site.ProductionCredit, !site.IsOperational,
                    site.IsOperational ? world.FacilityOutputStockLimit(site.Id) : site.Blueprint.OutputStockLimit,
                    store.Inventory, world.Companies[site.OwnerId].Cash, store));
            }
            return facilities.OrderBy(f => f.Pending).ThenBy(f => f.Recipe.Inputs.Count != 0).ToArray();
        }

        private void ForecastIndustry(FacilityForecast[] facilities)
        {
            var remainingBudgets = new Dictionary<string, decimal>(StringComparer.Ordinal);
            var privateStocks = new Dictionary<(string Store, string Good), decimal>();
            var creditedPublic = new Dictionary<(string Port, string Good), decimal>();

            // Potential uses only schedules. Installed output includes presently disabled sites, while
            // potential input usage includes sites that can currently admit a batch.
            foreach (var site in facilities)
            {
                var scheduled = Scheduled(site);
                foreach (var input in site.Recipe.Inputs)
                {
                    if (!markets.TryGetValue((site.Port, input.GoodId), out var row)) continue;
                    var rate = scheduled * input.Quantity * world.QuantityScale;
                    if (site.Pending) row.PendingDemandPerDay += rate;
                    else row.IndustrialDemandPerDay += rate;
                }
                foreach (var output in site.Recipe.Outputs)
                    if (markets.TryGetValue((site.Port, output.GoodId), out var row))
                        row.InstalledProductionPerDay += output.Quantity * (decimal)world.QuantityScale / site.Interval;
            }

            foreach (var site in facilities)
            {
                var scheduled = Scheduled(site);
                if (scheduled == 0 || site.Recipe.Inputs.Any(i => !markets.ContainsKey((site.Port, i.GoodId)))) continue;
                if (!remainingBudgets.TryGetValue(site.Employer, out var budget))
                    budget = (decimal)site.Cash / horizon;
                var fullBatchCosts = (decimal)site.Wage;
                var perInput = new Dictionary<string, (decimal Quantity, decimal Feed, decimal PrivateStock)>(StringComparer.Ordinal);
                foreach (var input in site.Recipe.Inputs)
                {
                    var good = input.GoodId;
                    var quantity = input.Quantity * world.QuantityScale;
                    var key = (site.Port, good);
                    var market = markets[key];
                    var held = 0m;
                    if (site.Store != null)
                    {
                        if (!privateStocks.TryGetValue((site.Store.Id, good), out held))
                            held = (decimal)site.Stock[good] / horizon;
                    }
                    var unheld = Math.Clamp(quantity - held / scheduled, 0, quantity);
                    if (unheld > 0 && (site.Store != null || market.MarketStock < quantity))
                        fullBatchCosts += unheld * InputPrice(key, quantity);
                    perInput.Add(good, (quantity, marketFeed[key] + held, held));
                }

                var funded = fullBatchCosts == 0 ? scheduled : Math.Min(scheduled, budget / fullBatchCosts);
                funded = Math.Min(funded, OutputHeadroom(site));
                var achievable = funded;
                foreach (var input in perInput.Values)
                    achievable = Math.Min(achievable, input.Feed / input.Quantity);
                remainingBudgets[site.Employer] = Math.Max(0, budget - funded * fullBatchCosts);

                foreach (var item in perInput)
                {
                    var good = item.Key;
                    var input = item.Value;
                    var row = this[site.Port, good];
                    var usefulBatches = funded;
                    foreach (var other in perInput)
                        if (other.Key != good) usefulBatches = Math.Min(usefulBatches, other.Value.Feed / other.Value.Quantity);
                    if (!site.Pending)
                    {
                        row.EffectiveIndustrialDemandPerDay += usefulBatches * input.Quantity;
                        row.EffectiveDemandPerDay += usefulBatches * input.Quantity;
                        row.MarketDemandPerDay += Math.Max(0, usefulBatches * input.Quantity - input.PrivateStock);
                    }
                    var used = achievable * input.Quantity;
                    marketFeed[(site.Port, good)] = Math.Max(0, marketFeed[(site.Port, good)] - Math.Max(0, used - input.PrivateStock));
                    if (site.Store != null) privateStocks[(site.Store.Id, good)] = Math.Max(0, input.PrivateStock - used);
                }
                foreach (var output in site.Recipe.Outputs)
                {
                    var key = (site.Port, output.GoodId);
                    if (!markets.TryGetValue(key, out var row)) continue;
                    var rate = achievable * output.Quantity * world.QuantityScale;
                    var marketSale = site.Store == null || site.Store.Policy.Rules.Any(rule =>
                        rule.GoodId == output.GoodId && rule.SellEnabled);
                    if (site.Pending)
                    {
                        row.PendingSupplyPerDay += rate;
                        // An unconfigured paid site still represents committed capacity, with no promise its whole output reaches this market.
                        row.PendingMarketSupplyPerDay += marketSale ? rate : rate / 2;
                    }
                    else
                    {
                        row.SustainableSupplyPerDay += rate;
                        if (marketSale) row.SustainableMarketSupplyPerDay += rate;
                        if (site.Store == null)
                        {
                            creditedPublic.TryGetValue(key, out var previouslyCredited);
                            var total = previouslyCredited + rate;
                            marketFeed[key] += Math.Max(0, total - row.Medium.PublicProductionPerDay) -
                                Math.Max(0, previouslyCredited - row.Medium.PublicProductionPerDay);
                            creditedPublic[key] = total;
                        }
                        else if (marketSale) marketFeed[key] += rate;
                        // Internally produced stock can feed another site sharing this pool. The same forecast
                        // units are credited either to that pool or to the public market, depending on sales policy.
                        else
                        {
                            var storeKey = (site.Store.Id, output.GoodId);
                            if (!privateStocks.TryGetValue(storeKey, out var held))
                                held = (decimal)site.Stock[output.GoodId] / horizon;
                            privateStocks[storeKey] = held + rate;
                        }
                    }
                }
            }
        }

        private decimal Scheduled(FacilityForecast site) => (decimal)FactoryProduction.Opportunities(
            Math.Max(world.Day + 1, site.NextDue), checked(world.Day + horizon), site.Interval, site.Rate, site.Credit) / horizon;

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
                var amount = output.Quantity * (decimal)world.QuantityScale;
                var draw = site.Store == null ? Math.Max(row.Medium.ConsumptionPerDay + row.Medium.ShipPurchasesPerDay,
                    row.MarketDemandPerDay) : 0;
                if (site.Store != null)
                {
                    if (site.Store.Policy.Rules.Any(r => r.GoodId == output.GoodId && r.SellEnabled))
                        draw = Math.Max(0, row.MarketDemandPerDay - row.SustainableMarketSupplyPerDay);
                    if (exportCapacity.TryGetValue((site.Store.Id, output.GoodId), out var exports)) draw += exports;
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
                        .Sum(i => i.Quantity * (decimal)world.QuantityScale);
                    if (net > 0)
                        limit = Math.Min(limit, ((decimal)(site.Store.Capacity - site.Store.StoredUnits) / horizon + draw) / net);
                }
            }
            return limit;
        }

        private sealed class FacilityForecast
        {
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

            internal FacilityForecast(string port, string employer, RecipeDefinition recipe,
                int interval, long wage, long nextDue, int rate, int credit, bool pending, int? outputLimit,
                IReadOnlyDictionary<string, int> stock, long cash, CompanyStockpileSnapshot? store)
            {
                Port = port; Employer = employer; Recipe = recipe; Interval = interval;
                Wage = wage; NextDue = nextDue; Rate = rate; Credit = credit; Pending = pending;
                OutputLimit = outputLimit; Stock = stock; Cash = cash; Store = store;
            }
        }
    }
}
