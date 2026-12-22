using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldSnapshot
    {
        // A passive projection of the next production phase. A whole port browser
        // can read each site's result without repeating shared payroll allocation.
        private Dictionary<string, ScheduledProductionOutcome>? projectedSites;

        internal ScheduledProductionOutcome ProjectedSite(string id) =>
            System.Threading.LazyInitializer.EnsureInitialized(ref projectedSites,
                () => RegionalWorldState.ForecastSites(this))![id];
    }

    public sealed partial class RegionalWorldState
    {
        internal static Dictionary<string, ScheduledProductionOutcome> ForecastSites(RegionalWorldSnapshot snapshot)
        {
            var projection = new WorkingWorld(snapshot.DailyContent!, snapshot);
            projection.RunProduction(checked(snapshot.Day + 1));
            var outcomes = projection.Production.ToDictionary(p => p.FacilityId, p => p.Outcome, StringComparer.Ordinal);
            foreach (var site in projection.PrivateProduction) outcomes.Add(site.FacilityId, site.Outcome);
            return outcomes;
        }

        public RegionalResult ConfigureMode(string owner, string facilityId, string recipeId, BoostPolicy policy,
            int premiumPercent, RegionalWorldSnapshot expected) => Mutate(work =>
        {
            EnsureCurrent(expected);
            var facility = work.OwnedFacility(owner, facilityId);
            if (content.Daily == null || content.GetRecipe(recipeId).BuildingId != facility.Blueprint.BuildingId ||
                !Enum.IsDefined(typeof(BoostPolicy), policy) || premiumPercent < 0 ||
                premiumPercent > content.Daily.Labour["hiring_premium"] * 100)
                throw new ArgumentException("Invalid production mode, policy or wage bid.");
            var site = work.Site(facilityId, facility.Blueprint.RecipeId).Copy();
            if ((site.NextMode ?? site.Mode) == recipeId && site.Policy == policy && site.PremiumPercent == premiumPercent) return;
            site.NextMode = site.Mode == recipeId ? null : recipeId;
            site.Policy = policy;
            site.PremiumPercent = premiumPercent;
            work.Sites[facilityId] = site;
            work.Changed = true;
        });

        internal static int ForecastPublicOutput(RegionalWorldSnapshot snapshot, string portId,
            string recipeId, string goodId, IReadOnlyDictionary<string, int> deliveries, int days)
        {
            if (days < 1 || days > 30) throw new ArgumentOutOfRangeException(nameof(days));
            if (deliveries == null) throw new ArgumentNullException(nameof(deliveries));
            var catalog = snapshot.DailyContent;
            if (catalog == null) return 0;
            var recipe = catalog.GetRecipe(recipeId);
            if (!recipe.Outputs.Any(o => o.GoodId == goodId)) return 0;
            var projection = new WorkingWorld(catalog, snapshot);
            var port = projection.Ports[portId];
            foreach (var delivery in deliveries.OrderBy(d => d.Key, StringComparer.Ordinal))
            {
                if (delivery.Value < 0 || delivery.Value % snapshot.QuantityScale != 0)
                    throw new ArgumentException("Expected whole cargo deliveries.", nameof(deliveries));
                if (delivery.Value == 0) continue;
                var stock = port.Inventory.GetQuantity(delivery.Key);
                if (stock > int.MaxValue - delivery.Value) return 0;
                var gross = port.Quotes[delivery.Key].Price(
                    new TradeCommand(TradeDirection.Sell, delivery.Key, delivery.Value), stock).TotalAmount;
                if (snapshot.Model == SettlementModel.C)
                {
                    if (projection.PurchaseDemandAt(portId, delivery.Key).WholeLimit < delivery.Value) return 0;
                }
                else
                {
                    if (snapshot.Model == SettlementModel.A && gross > port.Cash) return 0;
                    port.Cash -= Math.Min(port.Cash, gross);
                }
                port.Inventory.Commit(new Dictionary<string, int> { [delivery.Key] = stock + delivery.Value });
            }
            // Same payroll allocation, ordered facilities, work prefixes, boost rules and
            // shared public inventory. Hold today's population and next wage fixed.
            for (int d = 1; d <= days; d++)
                projection.RunProduction(checked(snapshot.Day + d), portId);
            return checked(projection.Production.Where(p => p.RecipeId == recipeId)
                .SelectMany(p => p.Changes).Where(c => c.GoodId == goodId && c.Delta > 0).Sum(c => c.Delta));
        }

        private sealed partial class WorkingWorld
        {
            internal readonly Dictionary<string, SiteDay> Sites = new Dictionary<string, SiteDay>(StringComparer.Ordinal);
            internal readonly Dictionary<string, TownDay> Towns = new Dictionary<string, TownDay>(StringComparer.Ordinal);
            internal SiteDay Site(string id, string mode) => Sites.TryGetValue(id, out var s) ? s : new SiteDay { Mode = mode };
            private int Workforce(WorkingPort port) => (int)(port.City!.Population * content.Daily!.Labour["workforce_share"]);
            private decimal Wage(string port) => content.Daily!.Labour["base_wage"] * 10000 *
                (Towns.TryGetValue(port, out var t) ? t.NextFactor : RecipeWork.Day) / RecipeWork.Day;

            private IEnumerable<Job> Jobs(long day, string? projectedPort = null)
            {
                Job Make(string id, string mode, string port, string account, int rate, int priority)
                {
                    var site = Site(id, mode).Copy();
                    site.Mode = site.NextMode ?? site.Mode;
                    site.NextMode = null;
                    var workers = content.GetBuilding(content.GetRecipe(site.Mode).BuildingId).Workers;
                    return new Job(id, port, account, workers, rate, priority, Wage(port), site);
                }
                foreach (var p in Ports)
                    if (projectedPort == null || p.Key == projectedPort)
                    foreach (var f in p.Value.Facilities)
                    {
                        var instance = f.Configuration.Instance;
                        if (f.NextDueDay <= day)
                            yield return Make(instance.Id, instance.RecipeId, p.Key, "market:" + p.Key, f.Enabled ? 100 : 0, 0);
                    }
                foreach (var f in PrivateFacilities.Values)
                    if (f.ConstructionStatus == FacilityConstructionStatus.Operational && f.NextProductionDay <= day)
                        yield return Make(f.Id, f.Blueprint.RecipeId, f.PortId, f.OwnerId, f.Enabled ? f.OperatingRate : 0, (int)f.Priority);
            }

            internal void RunProduction(long day, string? projectedPort = null)
            {
                if (before.DailyContent == null) { Produce(day); ProducePrivate(day); return; }
                bool publicIssuance = before.Model == SettlementModel.C;
                // A single-town projection also needs to check the suppliers behind incoming claims.
                var jobs = Jobs(day, publicIssuance ? null : projectedPort).ToDictionary(j => j.Id);
                if (publicIssuance)
                {
                    PlanPublicWork(jobs);
                    if (projectedPort != null)
                        jobs = jobs.Where(p => p.Value.Port == projectedPort || PrivateFacilities.ContainsKey(p.Key))
                            .ToDictionary(p => p.Key, p => p.Value);
                }
                Job.Allocate(jobs.Values, key => key.StartsWith("market:", StringComparison.Ordinal)
                    ? Ports[key.Substring(7)].Cash : Companies[key].Cash, key => Workforce(Ports[key]), publicIssuance);
                foreach (var job in jobs.Values)
                {
                    Sites[job.Id] = job.Site;
                    PrivateFacilities.TryGetValue(job.Id, out var f);
                    PayWage(Ports[job.Port], job.Site.Wage, job.Id, f?.OwnerId);
                    if (f != null) f.WagesPaid = checked(f.WagesPaid + job.Site.Wage);
                }
                foreach (var p in Ports)
                    if (projectedPort == null || p.Key == projectedPort)
                    for (int i = 0; i < p.Value.Facilities.Length; i++)
                    {
                        var f = p.Value.Facilities[i];
                        if (!jobs.TryGetValue(f.Configuration.Instance.Id, out var job)) continue;
                        var result = Settle(job, null, f.Configuration.OutputStockLimit ?? int.MaxValue);
                        p.Value.Facilities[i] = new ScheduledFacilitySnapshot(f.Configuration, f.Enabled, checked(day + 1), result);
                    }
                if (projectedPort != null) return;
                foreach (var f in PrivateFacilities.Values.OrderBy(f => f.PortId, StringComparer.Ordinal)
                    .ThenByDescending(f => f.Priority).ThenBy(f => f.Id, StringComparer.Ordinal))
                {
                    if (!jobs.TryGetValue(f.Id, out var job)) continue;
                    var ceiling = RegionalWorldSnapshot.AggregateOutputLimit(PrivateFacilities.Values.Where(other =>
                        other.OwnerId == f.OwnerId && other.PortId == f.PortId && other.ConstructionStatus == FacilityConstructionStatus.Operational &&
                        Site(other.Id, other.Blueprint.RecipeId).Mode == job.Site.Mode).Select(other => other.Blueprint.OutputStockLimit));
                    f.LastOutcome = Settle(job, f, ceiling ?? int.MaxValue);
                    f.NextProductionDay = checked(day + 1);
                }
            }

            // Transient only. A site's output can serve several towns. Keep the
            // interval of planned output that each household basket depends on.
            private sealed class PublicSchedule
            {
                internal readonly Dictionary<string, int> Work = new Dictionary<string, int>(StringComparer.Ordinal);
                internal readonly Dictionary<string, RecipeDefinition?> Limited = new Dictionary<string, RecipeDefinition?>();
                private readonly List<(string Site, UseLine Market, long End, long Units)> claims =
                    new List<(string, UseLine, long, long)>();

                internal void Record(string site, UseLine market, long end, long units)
                {
                    if (units > 0) claims.Add((site, market, end, units));
                }

                internal void ReleaseUnfilled()
                {
                    foreach (var claim in claims)
                    {
                        if (!Limited.TryGetValue(claim.Site, out var plan)) continue;
                        var good = claim.Market.Good;
                        var made = plan?.Outputs.FirstOrDefault(o => o.GoodId == good.Id)?.Quantity ?? 0;
                        var missed = Math.Min(claim.Units, claim.End - made);
                        if (missed > 0) claim.Market.Households!.Release(missed * good.Price);
                    }
                }
            }

            private void PlanPublicWork(Dictionary<string, Job> jobs)
            {
                // Keep the prospective input orders. Only the hiring plan can
                // redirect household demand, once, to a local alternative.
                var schedule = new PublicSchedule();
                var book = PlanDemand(schedule);
                foreach (var port in Ports.Values) PlanTown(port, false);
                if (schedule.Limited.Count == 0) return;
                schedule.ReleaseUnfilled();
                foreach (var pair in Ports)
                    if (book.Towns[pair.Key].Values.Any(line => line.Households?.Released > 0))
                        PlanTown(pair.Value, true);

                // Rebuild affected towns in actual settlement order, even when
                // the substitute precedes the blocked site or its distant supplier.
                void PlanTown(WorkingPort port, bool reassign)
                {
                    var shadow = port.Inventory.Snapshot().ToDictionary(p => p.Key, p => p.Value);
                    foreach (var facility in port.Facilities)
                    {
                        if (!jobs.TryGetValue(facility.Configuration.Instance.Id, out var job)) continue;
                        if (!facility.Enabled) { job.PlannedLimit = "Disabled"; continue; }
                        schedule.Work.TryGetValue(job.Id, out job.UsefulTicks);
                        var recipe = content.GetRecipe(job.Site.Mode);
                        var ceiling = facility.Configuration.OutputStockLimit ?? int.MaxValue;
                        var site = job.Site.Copy();
                        var original = Math.Min(job.UsefulTicks, RecipeWork.Day);
                        var ticks = original;
                        if (reassign && schedule.Limited.ContainsKey(job.Id))
                        {
                            // Do not reclaim an obligation we just gave to another producer.
                            ticks = job.Site.Requested / job.Workers;
                            if (ticks == 0) continue;
                        }
                        else if (reassign && ticks < RecipeWork.Day)
                        {
                            foreach (var output in recipe.Outputs)
                            {
                                var line = book[job.Port, output.GoodId];
                                var units = (line.Households?.Released ?? 0) / line.Good.Price;
                                var extra = Math.Min(RecipeWork.Day - original, units * RecipeWork.Day / output.Quantity);
                                ticks = Math.Max(ticks, original + (int)extra);
                            }
                            job.UsefulTicks = ticks;
                            job.PlannedLimit = null;
                        }

                        // Preserve the physical cause even if the same full store
                        // removed all demand from the longer horizon.
                        var plan = PlanSite(job, null, site, ceiling, id => shadow[id], ticks == 0 ? RecipeWork.Day : ticks);
                        if (!reassign && site.BaseTicks < ticks) schedule.Limited.Add(job.Id, plan);
                        if (ticks == 0 || plan == null)
                        {
                            job.Site.Requested = 0;
                            job.PlannedLimit = plan == null ? site.Limit : "No current demand";
                            continue;
                        }
                        job.Site.Requested = checked(site.BaseTicks * job.Workers);
                        if (site.BaseTicks < ticks) job.PlannedLimit = site.Limit;
                        else if (ticks < RecipeWork.Day && job.PlannedLimit == null) job.PlannedLimit = "Demand covered";
                        if (ticks > original && site.BaseTicks > original)
                            foreach (var output in recipe.Outputs)
                            {
                                var line = book[job.Port, output.GoodId];
                                if (line.Households == null) continue;
                                var extra = (long)(site.BaseTicks - original) * output.Quantity;
                                var used = (extra + RecipeWork.Day - 1) / RecipeWork.Day;
                                line.Households.Released = Math.Max(0, line.Households.Released - used * line.Good.Price);
                            }
                        foreach (var i in plan.Inputs) shadow[i.GoodId] -= i.Quantity;
                        foreach (var o in plan.Outputs) shadow[o.GoodId] = checked(shadow[o.GoodId] + o.Quantity);
                    }
                }
            }

            private RecipeDefinition? PlanSite(Job job, WorkingFacility? f, SiteDay site, int ceiling,
                Func<string, int> stockAt, int staffed)
            {
                var port = Ports[job.Port];
                var recipe = content.GetRecipe(site.Mode);
                long Bid(string good, int n)
                {
                    var stock = f == null ? stockAt(good) : port.Inventory.GetQuantity(good);
                    var quote = port.Quotes[good];
                    if (before.Model == SettlementModel.C)
                    {
                        if (f == null)
                        {
                            var output = recipe.Outputs.First(o => o.GoodId == good);
                            if ((long)(job.UsefulTicks - staffed) * output.Quantity < (long)n * RecipeWork.Day) return 0;
                        }
                        else if (PurchaseDemandAt(job.Port, good).Remaining < n) return 0;
                    }
                    var gross = quote.Price(new TradeCommand(TradeDirection.Sell, good, n), stock).TotalAmount;
                    // B lifts the cash test for firms selling to town. An internal public
                    // booster decision is not a settlement, so keep its original valuation.
                    if ((before.Model == SettlementModel.A || (before.Model == SettlementModel.B && f == null)) &&
                        gross > port.Cash) return 0;
                    if (f == null && before.Model == SettlementModel.C) return gross;
                    if (f == null)
                    {
                        var g = content.GetGood(good);
                        var used = port.Consumption.Any(c => c.Configuration.GoodId == good && c.LastConsumedQuantity > 0) ||
                            port.Facilities.Any(p => p.Enabled && content.GetRecipe(p.Configuration.Instance.RecipeId).Inputs.Any(i => i.GoodId == good));
                        return used && stock < (quote.Pricing?.TargetStock ?? ceiling) && (g.Household == "None" || port.City!.Cash >= gross) ? gross : 0;
                    }
                    return gross - (gross + 49) / 50;
                }
                long Cost(string good, int n)
                {
                    var stock = Math.Max(n, f == null ? stockAt(good) : port.Inventory.GetQuantity(good));
                    return port.Quotes[good].Price(new TradeCommand(TradeDirection.Buy, good, n), stock).TotalAmount;
                }
                return DailyProduction.Plan(recipe, site, staffed, stockAt,
                    f == null ? int.MaxValue : f.Capacity - f.StoredUnits, ceiling, Bid, Cost);
            }

            private ScheduledProductionOutcome Settle(Job job, WorkingFacility? f, int ceiling)
            {
                var port = Ports[job.Port];
                var inv = f?.Inventory ?? port.Inventory;
                var site = job.Site;
                var recipe = content.GetRecipe(site.Mode);
                var plan = PlanSite(job, f, site, ceiling, inv.GetQuantity, site.Hired / job.Workers);
                if (job.PlannedLimit != null && site.Hired == site.Requested &&
                    (site.Hired == 0 || site.Limit == "Staff or rate")) site.Limit = job.PlannedLimit;
                var outcome = plan != null ? (plan.Outputs.Count == 0 ? ScheduledProductionOutcome.FractionalWork : ScheduledProductionOutcome.Produced) :
                    site.Limit == "No current demand" ? ScheduledProductionOutcome.NoDemand :
                    site.Requested == 0 && site.Limit.StartsWith("Input ", StringComparison.Ordinal) ? ScheduledProductionOutcome.InputShortage :
                    site.Requested == 0 && site.Limit.StartsWith("Output ", StringComparison.Ordinal) ? ScheduledProductionOutcome.OutputLimit :
                    site.Requested == 0 ? (f != null && f.Enabled ? ScheduledProductionOutcome.RateLimited : ScheduledProductionOutcome.Disabled) :
                    site.Hired == 0 ? ScheduledProductionOutcome.PayrollShortage :
                    site.Limit == "Storage" ? ScheduledProductionOutcome.WarehouseCapacity :
                    site.Limit.StartsWith("Output", StringComparison.Ordinal) ? ScheduledProductionOutcome.OutputLimit : ScheduledProductionOutcome.InputShortage;
                var changes = new List<InventoryChange>();
                if (plan != null)
                {
                    void Move(string id, int delta)
                    {
                        var start = inv.GetQuantity(id);
                        changes.Add(new InventoryChange(id, start, checked(start + delta)));
                    }
                    foreach (var input in plan.Inputs) Move(input.GoodId, -input.Quantity);
                    foreach (var output in plan.Outputs) Move(output.GoodId, output.Quantity);
                    inv.Commit(changes.ToDictionary(c => c.GoodId, c => c.After));
                    if (f != null)
                    {
                        var work = site.Work[recipe.Id]; // new prefix, never shared with the previous snapshot
                        work.PendingBasis = Accounting.Produce(f.StoreId, f.PortId, plan, 1, f.Id, work.PendingBasis);
                        if (plan.Outputs.Count != 0) f.BatchesProduced = checked(f.BatchesProduced + 1);
                        foreach (var i in plan.Inputs) f.Consumed[i.GoodId] = checked(f.Consumed[i.GoodId] + i.Quantity);
                        foreach (var o in plan.Outputs) f.Produced[o.GoodId] = checked(f.Produced[o.GoodId] + o.Quantity);
                        f.StoredUnits = checked(f.StoredUnits + changes.Sum(c => c.Delta));
                    }
                }
                if (f == null) Production.Add(new RegionalProduction(job.Port, job.Id, recipe.Id, outcome, changes));
                else PrivateProduction.Add(new RegionalPrivateProduction(job.Id, f.OwnerId, job.Port, recipe.Id, outcome, changes));
                return outcome;
            }
        }
    }
}
