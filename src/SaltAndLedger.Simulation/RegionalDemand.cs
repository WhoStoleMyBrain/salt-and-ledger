using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    /// <summary>
    /// Physical quantities in subunits. Remaining applies to local sales.
    /// WholeLimit includes at most one final, indivisible cargo unit.
    /// Household is this good's assigned stock plus the shared affordable
    /// shortfall expressed in this good. Never sum it across substitutes.
    /// </summary>
    public readonly struct PurchaseDemand
    {
        public int Household { get; }
        public int Industry { get; }
        public int Municipal { get; }
        public int Construction { get; }
        public int Stock { get; }
        public int Inbound { get; }
        public int Remaining { get; }
        public int WholeLimit { get; }
        public string Reason { get; }

        internal PurchaseDemand(int household, int industry, int municipal, int construction,
            int stock, int inbound, int remaining, string reason)
        {
            Household = household;
            Industry = industry;
            Municipal = municipal;
            Construction = construction;
            Stock = stock;
            Inbound = inbound;
            Remaining = remaining;
            const int scale = EconomicUnits.QuantityScale;
            WholeLimit = (int)Math.Min(int.MaxValue / scale, ((long)remaining + scale - 1) / scale) * scale;
            Reason = reason;
        }
    }

    public sealed partial class RegionalWorldSnapshot
    {
        private Dictionary<(string Port, string Good), PurchaseDemand>? demand;

        /// <summary>Model C absorption for this exact state, before seller and command limits.</summary>
        public PurchaseDemand PurchaseDemandAt(string portId, string goodId) =>
            System.Threading.LazyInitializer.EnsureInitialized(ref demand,
                () => RegionalWorldState.CalculateDemand(this))![(portId, goodId)];
    }

    public sealed partial class RegionalWorldState
    {
        internal static Dictionary<(string, string), PurchaseDemand> CalculateDemand(RegionalWorldSnapshot snapshot)
        {
            var content = snapshot.DailyContent ?? throw new InvalidOperationException("Daily market required.");
            var work = new WorkingWorld(content, snapshot);
            return work.CalculateDemand();
        }

        private sealed partial class WorkingWorld
        {

            // Separate household reference satisfaction from per-good physical claims.
            // Scheduling may start on a physical basic need. Ordinary retail restocking
            // and exports require the independent budget calculation below.
            private sealed class HouseholdUse
            {
                internal long Need, Affordable, Assigned, Released;

                internal void Release(long value)
                {
                    // A final whole cargo crate may cover more than the household gap.
                    // Only the part that was actually needed can support another job.
                    var covered = Math.Min(Need, Assigned);
                    Assigned -= value;
                    Released += covered - Math.Min(Need, Assigned);
                }
            }

            private sealed class UseLine
            {
                internal readonly GoodDefinition Good;
                internal readonly int Stock;
                internal long Incoming, Municipal, Construction, Industry, Deliveries;
                internal int DeliveryDays;
                internal long HouseholdStock, HouseholdGap, Exports, Assigned;
                internal HouseholdUse? Households;
                internal UseLine(GoodDefinition good, int stock) { Good = good; Stock = stock; }
                internal long Available => Stock + Incoming - HouseholdStock;
                internal long Uses => Municipal + Construction + Industry;
                internal long Direct => Math.Max(0, Uses - Available);
                internal long Surplus => Math.Max(0, Math.Min(Stock, Available - Uses) - Exports);
                private long Unassigned => Math.Max(0, Direct - Assigned);
                internal long Shortage(bool local)
                {
                    if (Households == null) return Unassigned;
                    var pool = Households;
                    var remaining = (local ? pool.Need : pool.Affordable) - pool.Assigned;
                    return Unassigned + Math.Max(0, Math.Min(local ? long.MaxValue : HouseholdGap, remaining / Good.Price));
                }
                internal long Claim(long quantity)
                {
                    var take = Math.Min(Unassigned, quantity);
                    Assigned += take;
                    // A rounded-up shipment of an industrial good has no household claim.
                    if (quantity == take || Households == null) return 0;
                    Households.Assigned += (quantity - take) * Good.Price;
                    return quantity - take;
                }

                internal PurchaseDemand Quote()
                {
                    static int Bound(long n) => (int)Math.Min(int.MaxValue, n);
                    var gap = Direct + HouseholdGap;
                    var reason = Stock == int.MaxValue ? "Market storage full" :
                        gap > 0 ? "Remaining local demand" :
                        Incoming > 0 ? "Contract delivery covers this need" :
                        Households != null && Households.Need >= Good.Price ? "Households cannot afford more" :
                        Stock > 0 ? "Already enough in stock" :
                        Households != null && Good.Household != "Comfort" && Good.Household != "Luxury"
                            ? "Equivalent goods cover this need" : "No current use";
                    return new PurchaseDemand(Bound(HouseholdStock + HouseholdGap), Bound(Industry),
                        Bound(Municipal), Bound(Construction), Stock, Bound(Incoming), Bound(gap), reason);
                }
            }

            private sealed class DemandBook
            {
                internal readonly Dictionary<string, Dictionary<string, UseLine>> Towns =
                    new Dictionary<string, Dictionary<string, UseLine>>(StringComparer.Ordinal);
                internal readonly PublicSchedule? Schedule;
                internal DemandBook(PublicSchedule? schedule) => Schedule = schedule;
                internal UseLine this[string port, string good] => Towns[port][good];
            }

            internal PurchaseDemand PurchaseDemandAt(string portId, string goodId) =>
                PlanDemand()[portId, goodId].Quote();

            internal Dictionary<(string, string), PurchaseDemand> CalculateDemand()
            {
                var book = PlanDemand();
                var result = new Dictionary<(string, string), PurchaseDemand>();
                foreach (var town in book.Towns)
                    foreach (var line in town.Value)
                        result.Add((town.Key, line.Key), line.Value.Quote());
                return result;
            }

            private DemandBook PlanDemand(PublicSchedule? schedule = null)
            {
                var book = new DemandBook(schedule);
                var days = before.RunIdentity!.ReplenishmentDays;
                foreach (var p in Ports)
                {
                    var rows = new Dictionary<string, UseLine>(p.Value.Quotes.Count, StringComparer.Ordinal);
                    foreach (var good in content.Goods)
                        if (p.Value.Quotes.ContainsKey(good.Id))
                            rows.Add(good.Id, new UseLine(good, p.Value.Inventory.GetQuantity(good.Id)));
                    book.Towns.Add(p.Key, rows);
                    foreach (var entry in p.Value.Consumption)
                    {
                        var rule = entry.Configuration;
                        if (rule.Kind == ConsumptionKind.Municipal)
                            rows[rule.GoodId].Municipal += (long)rule.Quantity * EconomicSignals.ScheduledOpportunities(
                                entry.NextDueDay, checked(Day + days), rule.IntervalDays);
                    }
                }
                // Domestic accepted contracts reserve actual payment. Only their
                // current deliverable line can bind this horizon. No itinerary,
                // construction delivery or Royal export is promised market stock.
                if (Opportunities != null)
                    foreach (var entry in Opportunities.Entries)
                    {
                        if (entry.IsProject || entry.Status != OpportunityStatus.Active || entry.ReservedCash <= 0 ||
                            before.IsRoyalOpportunity(entry.Id)) continue;
                        var recurring = entry.Kind == OpportunityKind.RecurringSupply;
                        var deadline = recurring ? entry.CurrentWindowDeadlineDay : entry.DeadlineDay;
                        if (deadline < Day || deadline > Day + days) continue;
                        var remaining = recurring ? entry.RequiredQuantity / entry.WindowCount - entry.WindowDelivered :
                            entry.RemainingQuantity;
                        book[entry.PortId, entry.GoodId].Incoming += remaining;
                    }

                foreach (var p in Ports) ForecastHomes(book.Towns[p.Key], p.Value, days);
                ForecastIndustryUse(book, days);
                return book;
            }

            private void ForecastHomes(Dictionary<string, UseLine> rows, WorkingPort port, int days)
            {
                var city = port.City!;
                var prior = Towns.TryGetValue(port.Configuration.Id, out var saved) ? saved : new TownDay();
                var rules = content.Daily!;
                var identity = before.RunIdentity!;
                var wealth = DailyRetail.Wealth(rules, city.Configuration.InitialProsperity * 50, prior.Window, identity.LocalIncomeRate);
                // One opening balance, plus the observed mean wage flow. An offer
                // cannot rely on its own handling fees or the jobs it might unlock.
                var income = prior.Window.Count == 0 ? 0m : prior.Window.Average(t => (decimal)t.Pay);
                // The in-progress retail day belongs to this horizon. When already credited
                // its payment is in cash. A committed snapshot starts a fresh forward horizon.
                var budget = DailyRetail.ForecastBudget(city.Cash, income, identity.DailyLocalIncome(city.Population),
                    days, port.IncomeToday > 0);
                var proposed = new TownDay();
                int Stock(string id)
                {
                    var row = rows[id];
                    return (int)Math.Min(int.MaxValue, row.Stock + row.Incoming);
                }
                var purchases = DailyRetail.Shop(content, city.Population, wealth, budget, port.Quotes,
                    Stock, prior, proposed, days: days);
                var available = budget - proposed.Baskets.Sum(b => b.Paid);
                foreach (var basket in proposed.Baskets)
                {
                    var group = new HouseholdUse();
                    // StockGap already deducts equivalent goods, including
                    // unaffordable stock. Respect the separate discretionary caps.
                    var basics = !basket.Covered;
                    var funds = basics ? available : Math.Max(0, basket.Allocation - (basket.Paid - basket.BasicPaid));
                    long reserve = 0;
                    var unaffordable = basket.CashGap;
                    foreach (var offer in purchases)
                    {
                        var good = offer.Good;
                        if (good.Household != basket.Category) continue;
                        var line = rows[good.Id];
                        line.Households = group;
                        var held = Math.Min(offer.Left, (unaffordable + good.Price - 1) / good.Price);
                        unaffordable = Math.Max(0, unaffordable - held * good.Price);
                        line.HouseholdStock = offer.Bought + held;
                        if (basket.StockGap < good.Price || funds <= 0) continue;
                        // Worst marginal ask for the last subunit. Hold the
                        // largest alternative cost once for this category.
                        var ask = offer.Quote.Pricing?.PriceAtEdge(TradeDirection.Buy, 1) ?? offer.Quote.Ask;
                        line.HouseholdGap = Math.Min(basket.StockGap / good.Price, funds / ask);
                        reserve = Math.Max(reserve, line.HouseholdGap * ask);
                        group.Affordable = Math.Max(group.Affordable, line.HouseholdGap * good.Price);
                    }
                    if (basics) available -= reserve;
                    group.Need = basics ? basket.StockGap : group.Affordable;
                }
            }

            // No pending paid asset needs another bill. Unbuilt sites have no
            // reservation or click-state. Infer at most one presently affordable
            // build per owner from its local presence or standing NPC charter.
            private decimal PotentialBill(DemandBook book, WorkingCompany owner, decimal cash,
                Dictionary<(string, string), int> earmarked)
            {
                if (Economy == null) return 0;
                var settings = before.RunIdentity!.GenerationConfiguration.Npc;
                var npc = owner.Npc;
                if (npc != null) cash -= npc.OperatingReserve(settings);
                if (cash <= 0) return 0;
                var ports = new HashSet<string>(StringComparer.Ordinal);
                if (npc?.BlueprintId != null) ports.Add(npc.HomePortId);
                int hulls = Economy.Orders.Count(o => o.OwnerId == owner.Id);
                foreach (var ship in Ships.Values)
                    if (ship.Configuration.OwnerId == owner.Id)
                    {
                        hulls++;
                        if (ship.Dock != null) ports.Add(ship.Dock);
                    }
                foreach (var store in CompanyStockpiles.Values)
                    if (store.OwnerId == owner.Id) ports.Add(store.PortId);

                var limit = npc == null ? Economy.Configuration.MaximumPlayerShips : settings.MaximumShips;
                var sitesAllowed = npc == null || PrivateFacilities.Values.Count(f => f.OwnerId == owner.Id) < settings.MaximumIndustries;
                MaterialBill? selected = null;
                WorkingStockpile? warehouse = null;
                string place = "";
                long missing = long.MaxValue;
                int preference = int.MaxValue;
                decimal outlay = decimal.MaxValue;
                foreach (var portId in ports.OrderBy(s => s, StringComparer.Ordinal))
                {
                    CompanyStockpiles.TryGetValue(CompanyStockpileSnapshot.StoreId(owner.Id, portId), out var pool);
                    var port = Ports[portId];
                    var rows = book.Towns[portId];
                    void Consider(MaterialBill bill, long capital, int rank)
                    {
                        if (rank > preference || capital > cash) return;
                        decimal cost = capital;
                        long needed = 0;
                        foreach (var line in bill.Materials)
                        {
                            var id = line.GoodId;
                            if (!rows.TryGetValue(id, out var row)) return;
                            var qty = Math.Max(0, line.Quantity - (pool?.Inventory.GetQuantity(id) ?? 0));
                            if (qty == 0) continue;
                            needed += Math.Max(0, qty - row.Surplus);
                            var stock = Math.Max(qty, (int)row.Surplus);
                            var quote = port.Quotes[id];
                            cost += quote.Pricing == null ? (decimal)qty * quote.Ask :
                                (decimal)quote.Pricing.CalculateTotal(TradeDirection.Buy, stock, qty);
                            if (cost > cash) return;
                        }
                        if (rank == preference && (needed > missing || needed == missing && cost >= outlay)) return;
                        selected = bill;
                        warehouse = pool;
                        place = portId;
                        preference = rank;
                        missing = needed;
                        outlay = cost;
                    }
                    if (hulls < limit && portId == Economy.Configuration.ShipwrightPortId)
                        foreach (var bill in content.Daily!.Bills.Values.Where(b => b.Id.EndsWith("_ship", StringComparison.Ordinal))
                            .OrderBy(b => b.Id, StringComparer.Ordinal))
                            Consider(bill, bill.Cash, 1);
                    if (!sitesAllowed) continue;
                    foreach (var blueprint in before.IndustryBlueprints.Values)
                    {
                        if (!blueprint.EligiblePortIds.Contains(portId)) continue;
                        var target = npc?.BlueprintId == blueprint.Id && npc.HomePortId == portId;
                        // A passing NPC trader has no automatic plan to build.
                        if (npc != null && !target) continue;
                        if (PrivateFacilities.Values.Any(f => f.OwnerId == owner.Id && f.PortId == portId &&
                            f.Blueprint.Id == blueprint.Id)) continue;
                        Consider(content.GetBuilding(blueprint.BuildingId).Kit!, blueprint.ConstructionCost, target ? 0 : 2);
                    }
                }
                if (selected == null) return 0;
                foreach (var line in selected.Materials)
                {
                    var held = Math.Min(line.Quantity, warehouse?.Inventory.GetQuantity(line.GoodId) ?? 0);
                    if (held > 0) earmarked[(warehouse!.Id, line.GoodId)] = held;
                    book[place, line.GoodId].Construction += line.Quantity - held;
                }
                return outlay;
            }


            // Direct recipients never enter an ordinary bid. An actual, funded
            // obligation can still pull public output at a source from which a
            // player can carry it. Count the player's existing cargo only once.
            private void DirectDeliveries(DemandBook book, int days)
            {
                if (Economy == null) return;
                var config = Economy.Configuration;
                var aboard = new Dictionary<string, long>(StringComparer.Ordinal);
                void Claim(string port, string good, long amount, long expiry)
                {
                    if (amount <= 0 || !book.Towns[port].TryGetValue(good, out var row)) return;
                    if (!aboard.TryGetValue(good, out var cargo))
                        cargo = Ships.Values.Where(s => s.Configuration.IsPlayer).Sum(s => (long)s.Cargo.GetQuantity(good));
                    aboard[good] = Math.Max(0, cargo - amount);
                    var needed = Math.Max(0, amount - cargo);
                    if (needed == 0) return;
                    row.Deliveries += needed;
                    row.DeliveryDays = Math.Max(row.DeliveryDays, (int)Math.Min(int.MaxValue, expiry - Day));
                }
                if (Economy.Status == MintStatus.Active)
                {
                    var count = Math.Min(config.MaximumMintBatches - Economy.Batches,
                        EconomicSignals.ScheduledOpportunities(Math.Max(Day, Economy.NextMint), Day + days - 1, config.MintIntervalDays));
                    Claim(config.MintPortId, ExpandingEconomyConfiguration.MintInputGoodId,
                        count * config.SilverPerBatch, long.MaxValue);
                }
                var perCrate = config.TreasuryPlankPrice * EconomicUnits.QuantityScale;
                Claim(config.MintPortId, "planks", Math.Min(config.TreasuryPlankRequirement - Economy.TreasuryPlanks,
                    Economy.Treasury / perCrate * EconomicUnits.QuantityScale), long.MaxValue);
                if (Opportunities != null)
                    foreach (var entry in Opportunities.Entries)
                        if (!entry.IsProject && entry.Status == OpportunityStatus.Active && entry.ReservedCash > 0)
                        {
                            var recurring = entry.Kind == OpportunityKind.RecurringSupply;
                            var amount = recurring ? entry.RequiredQuantity / entry.WindowCount - entry.WindowDelivered : entry.RemainingQuantity;
                            Claim(entry.PortId, entry.GoodId, amount, recurring ? entry.CurrentWindowDeadlineDay : entry.DeadlineDay);
                        }
                foreach (var row in book.Towns.Values.SelectMany(rows => rows.Values))
                {
                    if (row.Deliveries <= 0) continue;
                    var cover = Math.Min(row.Surplus / EconomicUnits.QuantityScale * EconomicUnits.QuantityScale, row.Deliveries);
                    row.Deliveries -= cover;
                    row.Exports += cover;
                }
            }

            // Capacity is conditional. Existing output at a producer can cover
            // exports first. Only the remainder can support further employment.
            // One regional envelope of real cargo-slot days limits all exports.
            private sealed class Shipping
            {
                private readonly Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.Ordinal);
                private readonly int[,] travel;
                private readonly int load, horizon;
                private long slots;

                internal Shipping(WorkingWorld world, int days)
                {
                    horizon = days;
                    int speed = 0;
                    foreach (var ship in world.Ships.Values)
                    {
                        var capacity = ship.Configuration.Ship.CargoCapacity;
                        speed = Math.Max(speed, ship.Configuration.Speed);
                        load = Math.Max(load, capacity);
                        slots += (long)capacity * Math.Max(0, days - ship.Remaining);
                    }
                    var n = world.Ports.Count;
                    travel = new int[n, n];
                    if (slots == 0) return;
                    foreach (var port in world.Ports.Keys) index.Add(port, index.Count);
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < n; j++) travel[i, j] = i == j ? 0 : int.MaxValue / 2;
                    foreach (var edge in world.before.Routes)
                    {
                        int a = index[edge.OriginPortId], b = index[edge.DestinationPortId];
                        travel[a, b] = travel[b, a] = Math.Min(int.MaxValue / 2, edge.DurationDays(speed));
                    }
                    for (int k = 0; k < n; k++)
                        for (int i = 0; i < n; i++)
                            for (int j = 0; j < n; j++)
                                travel[i, j] = Math.Min(travel[i, j], travel[i, k] + travel[k, j]);
                }

                internal long Assign(DemandBook book, string source, string good, long production,
                    string? site = null, long local = 0)
                {
                    const int crate = EconomicUnits.QuantityScale;
                    var row = book[source, good];
                    long assigned = 0;
                    if (slots < crate || row.Surplus + production < crate) return 0;
                    foreach (var pair in book.Towns)
                    {
                        if (pair.Key == source || !pair.Value.TryGetValue(good, out var market)) continue;
                        var travelDays = travel[index[source], index[pair.Key]];
                        var direct = market.DeliveryDays > travelDays ? market.Deliveries : 0;
                        var need = direct + (travelDays <= horizon ? market.Shortage(false) : 0);
                        if (need <= 0) continue;
                        var available = Math.Min(row.Surplus + production - assigned, Math.Min(load, slots / travelDays));
                        var send = Math.Min(available / crate, (need + crate - 1) / crate) * crate;
                        if (send <= 0) continue;
                        var existing = Math.Min(send, row.Surplus);
                        row.Exports += existing;
                        assigned += send - existing;
                        slots -= travelDays * send;
                        market.Deliveries -= Math.Min(send, direct);
                        if (send > direct)
                        {
                            var household = market.Claim(send - direct);
                            // Existing stock and specific orders come first. Only the
                            // household tail supplied by new production can fall through.
                            if (site != null)
                                book.Schedule?.Record(site, market, local + assigned, Math.Min(household, send - existing));
                        }
                        if (row.Surplus + production - assigned < crate) break;
                    }
                    return assigned;
                }
            }

            private sealed class Capacity
            {
                internal readonly string Port, Id;
                internal readonly RecipeDefinition Recipe;
                internal readonly int Ceiling, Workers;
                internal readonly WorkingFacility? Factory;
                internal int Ticks;
                internal Capacity(string port, string id, RecipeDefinition recipe, int ticks, int ceiling, int workers,
                    WorkingFacility? factory = null)
                {
                    Port = port; Id = id; Recipe = recipe; Ticks = ticks; Ceiling = ceiling; Workers = workers; Factory = factory;
                }
            }

            private void ForecastIndustryUse(DemandBook book, int days)
            {
                const int scale = RecipeWork.Day;
                var available = Companies.Values.ToDictionary(c => c.Id, c => (decimal)c.Cash);
                var held = new Dictionary<(string, string), int>();
                var labour = new Dictionary<string, long>(StringComparer.Ordinal);
                var room = new Dictionary<(string, string), int>();
                var space = new Dictionary<string, int>(StringComparer.Ordinal);
                var sites = new List<Capacity>();
                foreach (var p in Ports)
                {
                    labour.Add(p.Key, (long)Workforce(p.Value) * days * scale);
                    foreach (var f in p.Value.Facilities)
                    {
                        if (!f.Enabled || f.NextDueDay > Day + days) continue;
                        var instance = f.Configuration.Instance;
                        var recipe = content.GetRecipe(instance.RecipeId);
                        var count = Math.Min(days, Day + days - f.NextDueDay + 1);
                        sites.Add(new Capacity(p.Key, instance.Id, recipe, (int)count * scale,
                            f.Configuration.OutputStockLimit ?? int.MaxValue, content.GetBuilding(recipe.BuildingId).Workers));
                    }
                }
                // Do not pledge the same private cash to a kit and continuing work.
                foreach (var factory in PrivateFacilities.Values.OrderByDescending(f => f.Priority).ThenBy(f => f.Id, StringComparer.Ordinal))
                {
                    if (!factory.Enabled || factory.OperatingRate == 0 ||
                        factory.ConstructionStatus != FacilityConstructionStatus.Operational) continue;
                    var site = Site(factory.Id, factory.Blueprint.RecipeId);
                    var recipe = content.GetRecipe(site.NextMode ?? site.Mode);
                    var workers = content.GetBuilding(recipe.BuildingId).Workers;
                    var cost = Wage(factory.PortId) * workers * (100 + site.PremiumPercent) / 100;
                    int ticks = (int)Math.Min(days * factory.OperatingRate * 10000,
                        decimal.Floor(available[factory.OwnerId] * scale / cost));
                    if (ticks <= 0) continue;
                    available[factory.OwnerId] -= cost * ticks / scale;
                    var ceiling = RegionalWorldSnapshot.AggregateOutputLimit(PrivateFacilities.Values.Where(other =>
                        other.OwnerId == factory.OwnerId && other.PortId == factory.PortId &&
                        other.ConstructionStatus == FacilityConstructionStatus.Operational &&
                        (Site(other.Id, other.Blueprint.RecipeId).NextMode ?? Site(other.Id, other.Blueprint.RecipeId).Mode) == recipe.Id)
                        .Select(other => other.Blueprint.OutputStockLimit));
                    sites.Add(new Capacity(factory.PortId, factory.Id, recipe, ticks, ceiling ?? int.MaxValue, workers, factory));
                    space[factory.StoreId] = factory.Capacity - factory.StoredUnits;
                }
                foreach (var company in Companies.Values)
                    available[company.Id] -= PotentialBill(book, company, available[company.Id], held);

                // Propagate only from independent uses, once, in reverse recipe
                // order. Optional inputs never participate in this graph. Even a
                // cyclic extension cannot recursively create fresh demand.
                var depth = new Dictionary<string, int>(StringComparer.Ordinal);
                var recipes = new Dictionary<string, List<RecipeDefinition>>(StringComparer.Ordinal);
                foreach (var recipe in content.Recipes)
                    foreach (var output in recipe.Outputs)
                    {
                        if (!recipes.TryGetValue(output.GoodId, out var list))
                            recipes.Add(output.GoodId, list = new List<RecipeDefinition>());
                        list.Add(recipe);
                    }
                int Depth(RecipeDefinition recipe)
                {
                    if (depth.TryGetValue(recipe.Id, out var rank)) return rank;
                    depth[recipe.Id] = 0;
                    foreach (var input in recipe.Inputs)
                        if (recipes.TryGetValue(input.GoodId, out var sources))
                            foreach (var source in sources) rank = Math.Max(rank, Depth(source) + 1);
                    return depth[recipe.Id] = rank;
                }
                DirectDeliveries(book, days);
                var shipping = new Shipping(this, days);
                foreach (var layer in sites.OrderByDescending(f => Depth(f.Recipe)).GroupBy(f => Depth(f.Recipe)))
                {
                    foreach (var site in layer)
                        if (site.Factory == null)
                            foreach (var output in site.Recipe.Outputs)
                                shipping.Assign(book, site.Port, output.GoodId, 0);
                    foreach (var site in layer.OrderBy(s => s.Recipe.Inputs.Count(i =>
                        (s.Factory?.Inventory ?? Ports[s.Port].Inventory).GetQuantity(i.GoodId) < i.Quantity)))
                    {
                        var factory = site.Factory;
                        var warehouse = factory?.StoreId ?? site.Port;
                        var inventory = factory?.Inventory ?? Ports[site.Port].Inventory;
                        var recipe = site.Recipe;
                        int ticks = (int)Math.Min(site.Ticks, labour[site.Port] / site.Workers);
                        foreach (var output in recipe.Outputs)
                        {
                            var id = output.GoodId;
                            room.TryGetValue((warehouse, id), out var used);
                            var free = Math.Max(0, (long)site.Ceiling - inventory.GetQuantity(id) - used);
                            ticks = (int)Math.Min(ticks, free * scale / output.Quantity);
                        }
                        int Unclaimed(string id)
                        {
                            held.TryGetValue((warehouse, id), out var reserved);
                            return Math.Max(0, inventory.GetQuantity(id) - reserved);
                        }
                        int Input(int work, RecipeQuantity line)
                        {
                            // A material subunit prepaid by the last fractional
                            // step cannot justify a fresh whole ship delivery.
                            if (!Sites.TryGetValue(site.Id, out var daily) || !daily.Work.TryGetValue(recipe.Id, out var start))
                                return checked((int)(((long)work * line.Quantity + scale - 1) / scale));
                            var end = new RecipeWork(checked(start.Ticks + work), start.OptionalUsed);
                            return checked((int)(end.Amount(recipe, line, false) - start.Amount(recipe, line, false)));
                        }
                        if (factory != null)
                        {
                            var budget = available[factory.OwnerId];
                            var quotes = Ports[site.Port].Quotes;
                            bool Fits(int n)
                            {
                                decimal cost = 0;
                                long storage = space[warehouse];
                                long purchased = 0;
                                foreach (var line in recipe.Inputs)
                                {
                                    var total = Input(n, line);
                                    var own = Math.Min(total, Unclaimed(line.GoodId));
                                    storage += own;
                                    purchased += total - own;
                                    if (total == own) continue;
                                    var quote = quotes[line.GoodId];
                                    cost += (decimal)(total - own) * (quote.Pricing?.PriceAtEdge(TradeDirection.Buy, 1) ?? quote.Ask);
                                }
                                foreach (var output in recipe.Outputs)
                                    storage -= (long)n * output.Quantity / scale;
                                return cost <= budget && storage >= 0 && purchased <= space[warehouse];
                            }
                            ticks = DailyProduction.Maximum(ticks, Fits);
                        }
                        if (ticks <= 0) continue;
                        long required = 0;
                        foreach (var output in recipe.Outputs)
                        {
                            var id = output.GoodId;
                            var local = book[site.Port, id];
                            var possible = (long)ticks * output.Quantity / scale;
                            var claim = Math.Min(possible, local.Shortage(factory == null));
                            var household = local.Claim(claim);
                            if (factory == null) book.Schedule?.Record(site.Id, local, claim, household);
                            if (factory == null && possible > claim)
                                claim += shipping.Assign(book, site.Port, id, possible - claim, site.Id, claim);
                            required = Math.Max(required, (claim * scale + output.Quantity - 1) / output.Quantity);
                        }
                        ticks = (int)Math.Min(required, ticks);
                        if (ticks == 0) continue;
                        labour[site.Port] -= (long)ticks * site.Workers;
                        if (factory == null && book.Schedule != null) book.Schedule.Work[site.Id] = ticks;
                        foreach (var line in recipe.Inputs)
                        {
                            var id = line.GoodId;
                            int amount = Input(ticks, line);
                            if (factory != null)
                            {
                                var own = Math.Min(amount, Unclaimed(id));
                                held.TryGetValue((warehouse, id), out var prior);
                                held[(warehouse, id)] = prior + own;
                                amount -= own;
                                space[warehouse] += own;
                                var quote = Ports[site.Port].Quotes[id];
                                available[factory.OwnerId] -= amount * (decimal)(quote.Pricing?.PriceAtEdge(TradeDirection.Buy, 1) ?? quote.Ask);
                            }
                            book[site.Port, id].Industry += amount;
                        }
                        foreach (var output in recipe.Outputs)
                        {
                            var units = checked((int)((long)ticks * output.Quantity / scale));
                            room.TryGetValue((warehouse, output.GoodId), out var used);
                            room[(warehouse, output.GoodId)] = checked(used + units);
                            if (factory != null) space[warehouse] -= units;
                        }
                    }
                }
            }

        }
    }
}
