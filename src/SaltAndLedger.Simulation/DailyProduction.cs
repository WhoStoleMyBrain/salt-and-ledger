using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SaltAndLedger.Simulation
{
    // One million ticks per fully staffed day. Cumulative prefixes keep input prepayment
    // and output carry on the original recipe, including across mode changes.
    public sealed class RecipeWork
    {
        public const int Day = 1000000;
        public long Ticks { get; }
        public long OptionalUsed { get; }
        // Fractions of an optional subunit never include a missed whole dose.
        // Paid input is already out of stock even while no output lot can be released.
        public int OptionalRemainder { get; }
        public long PendingBasis { get; internal set; }
        public bool ShouldSerializeOptionalRemainder() => OptionalRemainder != 0;
        public bool ShouldSerializePendingBasis() => PendingBasis != 0;
        [JsonConstructor] public RecipeWork(long ticks, long optionalUsed, int optionalRemainder = 0, long pendingBasis = 0)
        {
            if (ticks < 0 || optionalUsed < 0 || optionalRemainder < 0 || optionalRemainder >= Day || pendingBasis < 0)
                throw new ArgumentOutOfRangeException();
            Ticks = ticks;
            OptionalUsed = optionalUsed;
            OptionalRemainder = optionalRemainder;
            PendingBasis = pendingBasis;
        }

        internal long Amount(RecipeDefinition r, RecipeQuantity line, bool output)
        {
            var option = r.Optional;
            var baseAmount = (decimal)Ticks * line.Quantity / Day;
            if (option != null && OptionalUsed != 0 && (option.Throughput || output && line == r.Outputs[0]))
                baseAmount += (decimal)OptionalUsed * line.Quantity * option.Numerator / (option.Maximum * (decimal)option.Denominator);
            return checked((long)(output ? decimal.Floor(baseAmount) : decimal.Ceiling(baseAmount)));
        }
    }

    public sealed class SiteDay
    {
        [JsonProperty] public string Mode { get; internal set; } = "";
        [JsonProperty] public string? NextMode { get; internal set; }
        [JsonProperty] public BoostPolicy Policy { get; internal set; }
        [JsonProperty] public int PremiumPercent { get; internal set; }
        [JsonProperty] public int Requested { get; internal set; }
        [JsonProperty] public int Funded { get; internal set; }
        [JsonProperty] public int Hired { get; internal set; }
        [JsonProperty] public long Wage { get; internal set; }
        [JsonProperty] public long TotalWage { get; internal set; }
        [JsonProperty] public int BaseTicks { get; internal set; }
        [JsonProperty] public int BoostUsed { get; internal set; }
        [JsonProperty] public long BoostValue { get; internal set; }
        [JsonProperty] public string Limit { get; internal set; } = "Opening";
        [JsonProperty] public string BoostReason { get; internal set; } = "Unavailable";
        [JsonProperty] public IReadOnlyDictionary<string, RecipeWork> Work { get; internal set; } =
            AccountingCollections.Dictionary(new Dictionary<string, RecipeWork>());
        internal SiteDay Copy() => (SiteDay)MemberwiseClone();
    }

    internal static class DailyProduction
    {
        internal const int Day = RecipeWork.Day;

        internal static int Maximum(int upper, Func<int, bool> fits)
        {
            if (upper <= 0 || fits(upper)) return Math.Max(0, upper);
            var low = 0;
            while (low + 1 < upper)
            {
                var mid = low + (upper - low) / 2;
                if (fits(mid)) low = mid;
                else upper = mid;
            }
            return low;
        }

        internal static RecipeDefinition? Plan(RecipeDefinition recipe, SiteDay site, int staffed,
            Func<string, int> stock, int free, int ceiling, Func<string, int, long> sale, Func<string, int, long> cost)
        {
            var previous = site.Work.TryGetValue(recipe.Id, out var saved) ? saved : new RecipeWork(0, 0);
            var option = recipe.Optional;
            var limit = staffed == 0 ? "Payroll" : staffed < Day ? "Staff or rate" : "None";
            site.BaseTicks = site.BoostUsed = 0;
            site.BoostValue = 0;
            site.BoostReason = "No base work";
            RecipeWork Prefix(int ticks, int extra) => new RecipeWork(checked(previous.Ticks + ticks), checked(previous.OptionalUsed + extra));
            int Delta(RecipeWork end, RecipeQuantity line, bool output) =>
                checked((int)(end.Amount(recipe, line, output) - previous.Amount(recipe, line, output)));
            bool Fits(int ticks, int extra)
            {
                var end = Prefix(ticks, extra);
                long space = (long)free + extra;
                foreach (var i in recipe.Inputs)
                {
                    var q = Delta(end, i, false);
                    if (q > stock(i.GoodId)) { limit = "Input " + i.GoodId; return false; }
                    space += q;
                }
                // A zero-integer-output prefix is still work. Do not earn it when
                // all storage is occupied and this step frees no input space.
                if (ticks > 0 && space == 0) { limit = "Storage"; return false; }
                foreach (var o in recipe.Outputs)
                {
                    var q = Delta(end, o, true);
                    if (ticks > 0 && (stock(o.GoodId) >= ceiling || q > (long)ceiling - stock(o.GoodId))) { limit = "Output " + o.GoodId; return false; }
                    space -= q;
                }
                if (space < 0) { limit = "Storage"; return false; }
                return true;
            }

            var u = Maximum(staffed, ticks => Fits(ticks, 0));
            site.Limit = limit;
            var normal = Prefix(u, 0);
            if (u == 0) return null;
            var extra = 0;
            var remainder = previous.OptionalRemainder;
            site.BoostReason = option == null ? "No option" : "Off";
            if (option != null && site.Policy != BoostPolicy.Off)
            {
                var scaled = (long)option.Maximum * u + remainder;
                var available = stock(option.GoodId);
                var offered = Math.Min(available, (int)(scaled / Day));
                extra = Maximum(offered, n => Fits(u, n));
                site.BoostReason = available == 0 ? "No stock" : offered == 0 ? "Fractional dose" :
                    extra == 0 ? "No headroom" : "Applied";
                if (extra > 0)
                {
                    var boosted = Prefix(u, extra);
                    long value = -cost(option.GoodId, extra);
                    foreach (var o in recipe.Outputs)
                    {
                        var n = Delta(boosted, o, true) - Delta(normal, o, true);
                        if (n > 0) value = checked(value + sale(o.GoodId, n));
                    }
                    foreach (var i in recipe.Inputs)
                    {
                        var n = Delta(boosted, i, false) - Delta(normal, i, false);
                        if (n > 0) value = checked(value - cost(i.GoodId, n));
                    }
                    site.BoostValue = value;
                    if (value <= 0 && site.Policy == BoostPolicy.Auto)
                    {
                        extra = 0;
                        site.BoostReason = "No positive margin";
                    }
                }
                if (available > 0 && extra == scaled / Day) remainder = (int)(scaled % Day);
            }
            var final = new RecipeWork(normal.Ticks, checked(previous.OptionalUsed + extra), remainder, previous.PendingBasis);
            var inputs = recipe.Inputs.Select(i => new RecipeQuantity(i.GoodId, Delta(final, i, false), true)).Where(q => q.Quantity > 0).ToList();
            if (extra > 0) inputs.Add(new RecipeQuantity(option!.GoodId, extra, true));
            var outputs = recipe.Outputs.Select(o => new RecipeQuantity(o.GoodId, Delta(final, o, true), true)).Where(q => q.Quantity > 0).ToArray();
            if (outputs.Length == 0) site.Limit = "Fractional work";
            var work = site.Work.ToDictionary(p => p.Key, p => p.Value);
            work[recipe.Id] = final;
            site.Work = AccountingCollections.Dictionary(work);
            site.BaseTicks = u;
            site.BoostUsed = extra;
            return new RecipeDefinition(recipe.Id, recipe.Name, recipe.Description, recipe.BuildingId, recipe.Kind, inputs, outputs);
        }
    }

    internal sealed class Job
    {
        internal readonly string Id, Port, Account;
        internal readonly int Workers, Priority;
        internal readonly decimal UnitWage;
        internal readonly SiteDay Site;
        // Transient public pre-hire forecast. Never serialized as produced work.
        internal int UsefulTicks;
        internal string? PlannedLimit;
        internal Job(string id, string port, string account, int workers, int rate, int priority, decimal wage, SiteDay site)
        {
            Id = id; Port = port; Account = account; Workers = workers; Priority = priority; Site = site;
            Site.Requested = checked(workers * rate * 10000);
            UnitWage = wage * (100 + site.PremiumPercent) / 100;
        }

        internal static void Allocate(IEnumerable<Job> jobs, Func<string, long> budget, Func<string, int> workers,
            bool publicWagesIssued = false)
        {
            const int scale = RecipeWork.Day;
            var ordered = jobs.OrderBy(j => j.Id, StringComparer.Ordinal).ToArray();
            foreach (var account in ordered.GroupBy(j => j.Account))
            {
                if (publicWagesIssued && account.Key.StartsWith("market:", StringComparison.Ordinal))
                {
                    foreach (var j in account) j.Site.Funded = j.Site.Requested;
                    continue;
                }
                decimal remaining = budget(account.Key);
                foreach (var group in account.GroupBy(j => j.Priority).OrderByDescending(g => g.Key))
                {
                    var demand = group.Sum(j => j.UnitWage * j.Site.Requested / scale);
                    var funding = Math.Min(remaining, demand);
                    foreach (var j in group)
                    {
                        // Multiply before dividing. Rounding a repeating share first can
                        // leave every site one tick short even at an integral allocation.
                        j.Site.Funded = funding == demand ? j.Site.Requested :
                            (int)decimal.Floor(j.Site.Requested * funding / demand);
                        remaining -= j.UnitWage * j.Site.Funded / scale;
                    }
                }
            }
            foreach (var town in ordered.GroupBy(j => j.Port))
            {
                long available = workers(town.Key) * (long)scale;
                foreach (var tier in town.GroupBy(j => j.Site.PremiumPercent).OrderByDescending(g => g.Key))
                {
                    long demand = tier.Sum(j => (long)j.Site.Funded);
                    long fill = Math.Min(demand, available);
                    long prefix = 0, assigned = 0;
                    foreach (var j in tier)
                    {
                        prefix += j.Site.Funded;
                        long end = demand == 0 ? 0 : (long)decimal.Floor((decimal)prefix * fill / demand);
                        j.Site.Hired = (int)(end - assigned);
                        assigned = end;
                    }
                    available -= fill;
                }
            }
            foreach (var account in ordered.GroupBy(j => j.Account))
            {
                decimal due = 0;
                foreach (var j in account)
                {
                    var start = (long)due;
                    due += j.UnitWage * j.Site.Hired / scale;
                    j.Site.Wage = (long)due - start;
                    j.Site.TotalWage = checked(j.Site.TotalWage + j.Site.Wage);
                }
            }
        }
    }
}
