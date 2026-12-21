using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SaltAndLedger.Simulation
{
    public sealed class Basket
    {
        [JsonProperty] public string Category { get; internal set; } = "";
        [JsonProperty] public long Target { get; internal set; }
        [JsonProperty] public long Floor { get; internal set; }
        [JsonProperty] public long Basic { get; internal set; }
        [JsonProperty] public long Met { get; internal set; }
        [JsonProperty] public long Paid { get; internal set; }
        [JsonProperty] public long BasicPaid { get; internal set; }
        [JsonProperty] public long Allocation { get; internal set; }
        [JsonProperty] public long StockGap { get; internal set; }
        [JsonProperty] public long CashGap { get; internal set; }
        [JsonProperty] public long BasicCarry { get; internal set; }
        [JsonProperty] public long ExtraCarry { get; internal set; }
        [JsonProperty] public bool Covered { get; internal set; }
        [JsonIgnore] public decimal Coverage => Floor == 0 ? 1 : Math.Min(1, Basic / (decimal)Floor);
    }

    public sealed class WelfareDay
    {
        [JsonProperty] public int Residents { get; internal set; }
        [JsonProperty] public long Pay { get; internal set; }
        [JsonProperty] public long Savings { get; internal set; }
        [JsonProperty] public int Food { get; internal set; }
        [JsonProperty] public int Everyday { get; internal set; }
        [JsonProperty] public int Employment { get; internal set; }
    }

    public sealed class TownDay
    {
        [JsonProperty] public int Wealth { get; internal set; }
        private int? wagesOnlyWealth;
        [JsonProperty] public int WagesOnlyWealth { get => wagesOnlyWealth ?? Wealth; internal set => wagesOnlyWealth = value; }
        [JsonProperty] public long LocalIncome { get; internal set; }
        [JsonProperty] public long IncomeResidentDays { get; internal set; }
        public bool ShouldSerializeWagesOnlyWealth() => LocalIncome != 0;
        public bool ShouldSerializeLocalIncome() => LocalIncome != 0;
        public bool ShouldSerializeIncomeResidentDays() => IncomeResidentDays != 0;

        /// <summary>Cost of the basic floors on the offered stock, ignoring the buyer's wallet.</summary>
        public static (long Cost, bool Available) BasicQuote(ContentCatalog content, int population, int wealth,
            IReadOnlyDictionary<string, MarketQuote> quotes, Func<string, int> stock, TownDay prior)
        {
            var day = new TownDay();
            DailyRetail.Shop(content, population, wealth, long.MaxValue, quotes, stock, prior, day, basicsOnly: true);
            return (day.Baskets.Sum(b => b.BasicPaid), day.Baskets.All(b => b.Covered));
        }
        [JsonProperty] public int NextFactor { get; internal set; } = RecipeWork.Day;
        [JsonProperty] public int Factor { get; internal set; }
        [JsonProperty] public int Workers { get; internal set; }
        [JsonProperty] public long Requested { get; internal set; }
        [JsonProperty] public long Funded { get; internal set; }
        [JsonProperty] public long Hired { get; internal set; }
        [JsonProperty] public long ExtraPool { get; internal set; }
        [JsonProperty] public long Opening { get; internal set; }
        [JsonProperty] public long Transfers { get; internal set; }
        [JsonProperty] public long MigrationCash { get; internal set; }
        [JsonProperty] public int OutflowCarry { get; internal set; }
        [JsonProperty] public int GrowthCarry { get; internal set; }
        [JsonProperty] public IReadOnlyList<WelfareDay> Window { get; internal set; } = Array.Empty<WelfareDay>();
        [JsonProperty] public IReadOnlyList<Basket> Baskets { get; internal set; } = Array.Empty<Basket>();
    }

    internal static class DailyRetail
    {
        internal static long ForecastBudget(long cash, decimal dailyWages, long dailyLocalIncome, int days, bool credited)
        {
            var futureDays = days - (credited ? 1 : 0);
            return (long)Math.Min(long.MaxValue, cash + (decimal)dailyLocalIncome * futureDays + decimal.Floor(days * dailyWages));
        }

        internal static int Factor(DailyCatalog rules, int current, long demand, int workers)
        {
            if (workers == 0) return current;
            var p = demand / (workers * 1000000m);
            var l = rules.Labour;
            var target = 1 + (p - 1) * l[p < 1 ? "slack_market_slope" : "tight_market_slope"];
            var step = l["daily_wage_adjustment"];
            var today = current / 1000000m;
            return (int)decimal.Round(Math.Max(l["minimum_wage_factor"], Math.Min(l["maximum_wage_factor"],
                Math.Max(today - step, Math.Min(today + step, target)))) * 1000000);
        }

        internal static int Wealth(DailyCatalog rules, int seed, IReadOnlyList<WelfareDay> history, int localIncomeRate = 0)
        {
            if (history.Count < rules.WealthDays || history.Any(x => x.Residents <= 0)) return seed;
            var m = rules.Curves.Sum(c => c.Essential);
            // The immutable rate was earned by every resident on each recorded day.
            // Pay remains wages only, including real shipbuilding labour.
            var income = history.Average(x => x.Pay / (x.Residents * 10000m)) + localIncomeRate / 10000m;
            var savings = history.Average(x => x.Savings / (x.Residents * 10000m));
            var coverage = Math.Min(history.Average(x => (decimal)x.Food), history.Average(x => (decimal)x.Everyday)) / 1000000;
            return (int)decimal.Round(Math.Min(5, Math.Max(0, 1 + 4 * (income / m - 1) +
                Math.Min(1, savings / (7 * m)))) * coverage * 1000, 0, MidpointRounding.AwayFromZero);
        }

        internal static long[] Divide(long budget, long[] wants)
        {
            var total = wants.Sum();
            long prefix = 0, spent = 0;
            var result = new long[wants.Length];
            if (total == 0) return result;
            for (int i = 0; i < wants.Length; i++)
            {
                prefix += wants[i];
                long end = (long)((System.Numerics.BigInteger)budget * prefix / total);
                result[i] = end - spent;
                spent = end;
            }
            return result;
        }

        internal sealed class Purchase
        {
            internal GoodDefinition Good;
            internal MarketQuote Quote;
            internal int Left, Bought, Missing, Unfunded;
            internal long Paid;
            internal long Ask => Quote.AtStock(Left).Ask ?? long.MaxValue;
            internal Purchase(GoodDefinition good, MarketQuote quote, int stock)
            { Good = good; Quote = quote; Left = stock; }
        }

        internal static Purchase[] Shop(ContentCatalog content, int population, int wealth, long budget,
            IReadOnlyDictionary<string, MarketQuote> quotes, Func<string, int> stock, TownDay prior, TownDay today,
            bool basicsOnly = false, int days = 1)
        {
            var offers = content.Goods.Where(g => g.Household != "None" && quotes.ContainsKey(g.Id))
                .Select(g => new Purchase(g, quotes[g.Id], stock(g.Id))).ToArray();
            var baskets = content.Daily!.Curves.Select(c => new Basket { Category = c.Category,
                Target = checked(days * (long)(10000 * c.Target(population, wealth / 1000m))),
                Floor = checked(days * (long)(10000 * c.Essential * population)) }).ToArray();
            today.Baskets = Array.AsReadOnly(baskets);

            void Stage(Basket b, bool basic, long desired, long funds)
            {
                var old = prior.Baskets.FirstOrDefault(x => x.Category == b.Category);
                var carry = basic ? old?.BasicCarry : old?.ExtraCarry;
                long left = checked(desired + (carry ?? 0)), cap = left * 2 / 3;
                if (basic) b.Floor = left;
                var group = offers.Where(o => o.Good.Household == b.Category).ToArray();
                for (int pass = 0; pass < 2 && left > 0 && funds > 0; pass++)
                {
                    var ranked = group.Where(o => o.Left > 0).ToArray();
                    Array.Sort(ranked, (a, z) =>
                    {
                        var cmp = ((decimal)a.Ask * z.Good.Price).CompareTo((decimal)z.Ask * a.Good.Price);
                        return cmp == 0 ? a.Good.Ordinal.CompareTo(z.Good.Ordinal) : cmp;
                    });
                    foreach (var o in ranked)
                    {
                        var need = (int)Math.Min(o.Left, (pass == 0 ? Math.Min(cap, left) : left) / o.Good.Price);
                        if (need == 0) continue;
                        var qty = o.Quote.FitsBudget(TradeDirection.Buy, o.Left, need, funds) ? need :
                            TradeQuantityCalculator.Maximum(o.Quote, TradeDirection.Buy, o.Left, 0, 0, funds, int.MaxValue, need);
                        if (qty == 0) continue;
                        var paid = o.Quote.Price(new TradeCommand(TradeDirection.Buy, o.Good.Id, qty), o.Left).TotalAmount;
                        o.Bought += qty; o.Left -= qty; o.Paid += paid;
                        b.Paid += paid; funds -= paid;
                        var met = (long)qty * o.Good.Price;
                        b.Met += met; left -= met;
                        if (left == 0 || funds == 0) break;
                    }
                }
                var remainder = left > 0 && group.Any(o => o.Left > 0 && o.Ask <= funds) &&
                    group.All(o => o.Left == 0 || o.Good.Price > left);
                if (basic)
                {
                    b.Covered = left == 0 || remainder;
                    b.Basic = b.Met; b.BasicPaid = b.Paid;
                    b.BasicCarry = remainder ? left : 0;
                }
                else b.ExtraCarry = remainder ? left : 0;
                if (left > 0 && !remainder)
                {
                    long quantity = Math.Min(left, group.Sum(o => (long)o.Left * o.Good.Price));
                    b.CashGap += quantity; b.StockGap += left - quantity;
                    // Attribute one shared shortfall once, without cloning it onto every substitute.
                    var missing = group.FirstOrDefault(o => o.Left == 0) ?? group.FirstOrDefault();
                    var unfunded = group.FirstOrDefault(o => o.Left > 0);
                    if (missing != null) missing.Missing += (int)((left - quantity) / missing.Good.Price);
                    if (unfunded != null) unfunded.Unfunded += (int)(quantity / unfunded.Good.Price);
                }
            }

            foreach (var b in baskets)
            {
                Stage(b, true, b.Floor, budget);
                budget -= b.BasicPaid;
            }
            if (!basicsOnly && baskets.All(b => b.Covered))
            {
                today.ExtraPool = budget;
                var desires = baskets.Select(b => Math.Max(0, b.Target - b.Basic)).ToArray();
                var allocations = Divide(budget, desires);
                for (int i = 0; i < baskets.Length; i++)
                {
                    baskets[i].Allocation = allocations[i];
                    Stage(baskets[i], false, desires[i], allocations[i]);
                }
            }
            else foreach (var b in baskets)
                b.ExtraCarry = prior.Baskets.FirstOrDefault(x => x.Category == b.Category)?.ExtraCarry ?? 0;
            return offers;
        }
    }
}
