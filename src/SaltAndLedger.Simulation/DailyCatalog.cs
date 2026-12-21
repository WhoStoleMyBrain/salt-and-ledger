using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace SaltAndLedger.Simulation
{
    public enum BoostPolicy { Auto, Off, On }

    public sealed class OptionalInput
    {
        public string GoodId { get; }
        public int Maximum { get; }
        public bool Throughput { get; }
        public int Numerator { get; }
        public int Denominator { get; }
        internal OptionalInput(JToken row)
        {
            GoodId = (string)row["goodId"]!;
            Maximum = DailyCatalog.Units(row["quantity"]!);
            Throughput = (string?)row["effect"] == "Throughput";
            var ratio = ((string)row["uplift"]!).Split('/');
            Numerator = int.Parse(ratio[0], CultureInfo.InvariantCulture);
            Denominator = int.Parse(ratio[1], CultureInfo.InvariantCulture);
            DailyCatalog.Check(ratio.Length == 2 && Numerator > 0 && Numerator <= Denominator && Denominator <= 10000 &&
                (Throughput || (string?)row["effect"] == "Yield") && (string?)row["policy"] == "Auto", "optional uplift or policy");
        }
    }

    public sealed class MaterialBill
    {
        public string Id { get; }
        public string Name { get; }
        public int Days { get; }
        public long Cash { get; }
        public long Reference { get; }
        public IReadOnlyList<RecipeQuantity> Materials { get; }
        internal MaterialBill(JToken row, IDictionary<string, GoodDefinition> goods)
        {
            Id = (string)row["id"]!;
            Name = (string?)row["name"] ?? Id;
            Days = (int?)row["days"] ?? 0;
            Cash = checked(10000L * (int)(row["cash"] ?? row["bid"])!);
            Materials = Array.AsReadOnly(row["materials"]!.Select(m => new RecipeQuantity(
                (string)m["goodId"]!, checked(10000 * (int)m["quantity"]!), true)).ToArray());
            Reference = Materials.Sum(m => (long)m.Quantity * goods[m.GoodId].Price);
            DailyCatalog.Check(Materials.Count > 0 && Materials.All(m => m.Quantity > 0) &&
                Materials.Select(m => m.GoodId).Distinct().Count() == Materials.Count && Cash >= 0 &&
                (Days == 0 || (Days > 0 && Cash == Math.Ceiling(Reference * 1.15m / 10000) * 10000)), Id);
        }
    }

    public sealed class DemandCurve
    {
        public string Category { get; }
        public decimal Essential { get; }
        public decimal Base { get; }
        public decimal Threshold { get; }
        public decimal Slope { get; }
        public decimal Cap { get; }
        internal DemandCurve(JToken t)
        {
            Category = (string)t["category"]!;
            Essential = DailyCatalog.Number(t["essential"]!);
            Base = DailyCatalog.Number(t["base"]!);
            Threshold = DailyCatalog.Number(t["threshold"]!);
            Slope = DailyCatalog.Number(t["slope"]!);
            Cap = DailyCatalog.Number(t["cap"]!);
            DailyCatalog.Check(Cap >= Essential && Cap >= Base, Category);
        }
        public decimal Target(int population, decimal wealth) => population *
            Math.Max(Essential, Math.Min(Cap, Base + Math.Max(0, wealth - Threshold) * Slope));
    }

    public sealed class DailyCatalog
    {
        public string Profile { get; }
        public string Fingerprint { get; }
        public IReadOnlyDictionary<string, MaterialBill> Bills { get; }
        public IReadOnlyDictionary<string, decimal> Labour { get; }
        public IReadOnlyList<DemandCurve> Curves { get; }
        public IReadOnlyDictionary<string, IReadOnlyList<string>> Uses { get; }
        public int WealthDays { get; }
        internal static void Check(bool condition, string field)
        {
            if (!condition) throw new ContentValidationException("Invalid daily economy " + field);
        }
        internal static decimal Number(JToken t)
        {
            Check(t.Type == JTokenType.String && t.ToString().Length <= 80 &&
                System.Text.RegularExpressions.Regex.IsMatch(t.ToString(), @"\A[0-9]+(?:\.[0-9]{1,4})?\z"), t.Path);
            var n = decimal.Parse(t.ToString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            Check(t.Type == JTokenType.String && n >= 0 && n <= 10000 && n * 10000 % 1 == 0, t.Path);
            return n;
        }
        internal static int Units(JToken t)
        {
            var n = checked((int)(Number(t) * 10000));
            Check(n > 0, t.Path);
            return n;
        }

        private DailyCatalog(JObject data, bool full, IEnumerable<MaterialBill> bills, IEnumerable<GoodDefinition> goods,
            IEnumerable<RecipeDefinition> recipes, IReadOnlyDictionary<string, OptionalInput> options)
        {
            Profile = full ? "Full" : "Core";
            Fingerprint = WorldSaveCodec.Fingerprint(new { Profile, data });
            Bills = AccountingCollections.Dictionary(bills.ToDictionary(b => b.Id, StringComparer.Ordinal));
            Labour = AccountingCollections.Dictionary(((JObject)data["labour"]!).Properties().ToDictionary(p => p.Name, p => Number(p.Value)));
            WealthDays = (int)data["wealthDays"]!;
            Curves = Array.AsReadOnly(data["curves"]!.OrderBy(c => (int)c["order"]!).Select(c => new DemandCurve(c)).ToArray());
            Check(WealthDays >= 20 && WealthDays <= 30 && string.Join(",", Curves.Select(c => c.Category)) == "Food,Everyday,Comfort,Luxury" &&
                Labour.Count == 16 && Labour.Values.All(v => v > 0) &&
                Labour["migration_review"] % 1 == 0 && Labour["migration_review"] <= WealthDays &&
                Labour["workforce_share"] <= 1 && Labour["minimum_wage_factor"] <= 1 &&
                Labour["maximum_wage_factor"] >= 1 && Labour["hiring_premium"] <= 1 &&
                Labour.Where(p => p.Key.EndsWith("_floor", StringComparison.Ordinal) || p.Key.EndsWith("_cap", StringComparison.Ordinal) ||
                    p.Key == "maximum_growth").All(p => p.Value <= 1), "curves or labour");
            Uses = AccountingCollections.Dictionary(goods.ToDictionary(g => g.Id, g => (IReadOnlyList<string>)Array.AsReadOnly(
                recipes.Where(r => r.Outputs.Any(l => l.GoodId == g.Id)).Select(r => "Source " + r.Name)
                .Concat(recipes.Where(r => r.Inputs.Any(l => l.GoodId == g.Id)).Select(r => "Input " + r.Name))
                .Concat(options.Where(p => p.Value.GoodId == g.Id).Select(p => "Optional for " + recipes.Single(r => r.Id == p.Key).Name))
                .Concat(Bills.Values.Where(b => b.Materials.Any(m => m.GoodId == g.Id)).Select(b => b.Name == b.Id ? b.Id.Replace("kit_", "").Replace("_", " ") + " kit" : b.Name))
                .Concat(g.Household == "None" ? Array.Empty<string>() : new[] { g.Household })
                .Concat(g.Id == "silver" ? new[] { "Royal Mint" } : Array.Empty<string>()).ToArray())));
        }

        internal static ContentCatalog Read(JObject d, ContentCatalog fixture, bool full, ContentCatalog? core = null)
        {
            try
            {
                IEnumerable<JToken> Rows(string key) => d[key]!.Where(t =>
                {
                    var r = (string?)t["release"];
                    Check(r == "Later" || r == "Core", key);
                    return full || r == "Core";
                });
                var ids = new HashSet<string>(StringComparer.Ordinal) { "royal_mint" };
                string Id(JToken t)
                {
                    var id = (string)t["id"]!;
                    Check(System.Text.RegularExpressions.Regex.IsMatch(id, @"\A[a-z][a-z0-9_]*\z") && ids.Add(id), id);
                    return id;
                }
                var goods = Rows("goods").OrderBy(t => (int)t["ordinal"]!).Select(t =>
                    new GoodDefinition(Id(t), (string)t["name"]!, (string)t["role"]!, (int)t["ordinal"]!,
                        (int)t["price"]!, (string)t["household"]!)).ToDictionary(g => g.Id);
                Check(goods.Values.Select(g => g.Ordinal).Distinct().Count() == goods.Count &&
                    goods.Values.All(g => g.Ordinal > 0 && g.Price > 0 && g.Price <= 10000 &&
                    new[] { "None", "Food", "Everyday", "Comfort", "Luxury" }.Contains(g.Household)), "goods");
                var kits = Rows("kits").ToArray();
                var orders = Rows("orders").ToArray();
                Check(kits.Length == (full ? 10 : 9) && orders.Length == (full ? 16 : 12), "kit or order count");
                var bills = kits.Concat(orders).ToDictionary(Id, t => new MaterialBill(t, goods));
                var buildings = Rows("industries").Select(t => new BuildingDefinition(Id(t), (string)t["name"]!, (string)t["site"]!,
                    (int)t["workers"]!, (int)t["cash"]!, bills[(string)t["kit"]!])).ToDictionary(i => i.Id);
                var options = Rows("optional").ToDictionary(t => (string)t["recipeId"]!, t => new OptionalInput(t));
                var recipes = Rows("recipes").Select(t =>
                {
                    var id = Id(t);
                    var b = buildings[(string)t["buildingId"]!];
                    RecipeQuantity[] Lines(string key) => t[key]!.Select(l => new RecipeQuantity(goods[(string)l["goodId"]!].Id,
                        Units(l["quantity"]!), true)).ToArray();
                    var ins = Lines("inputs");
                    var outs = Lines("outputs");
                    Check(outs.Length > 0 && outs.Concat(ins).Select(l => l.GoodId).Distinct().Count() == ins.Length + outs.Length, id);
                    options.TryGetValue(id, out var option);
                    Check(option == null || goods.ContainsKey(option.GoodId) && !ins.Concat(outs).Any(l => l.GoodId == option.GoodId), id);
                    return new RecipeDefinition(id, (string)t["name"]!, (string)t["group"]!, b.Id,
                        ins.Length == 0 ? RecipeKind.Extraction : RecipeKind.Transformation, ins, outs, option);
                }).ToArray();
                var available = new HashSet<string>();
                foreach (var _ in recipes)
                    foreach (var r in recipes)
                        if (r.Inputs.All(i => available.Contains(i.GoodId))) available.UnionWith(r.Outputs.Select(o => o.GoodId));
                Check((int)d["version"]! == 4 && available.SetEquals(goods.Keys) &&
                    buildings.Values.All(b => b.Workers > 0 && b.Cash >= 0 && b.Kit!.Days == 0 && recipes.Any(r => r.BuildingId == b.Id)) &&
                    goods.Count == (full ? 39 : 32) && buildings.Count == (full ? 37 : 30) && recipes.Length == (full ? 41 : 32) &&
                    options.Count == (full ? 12 : 11) && options.Keys.All(k => recipes.Any(r => r.Id == k)), "profile closure");
                var rules = new DailyCatalog(d, full, bills.Values, goods.Values, recipes, options);
                return new ContentCatalog(goods.Values.OrderBy(g => g.Ordinal), buildings.Values.Concat(new[] { fixture.GetBuilding("royal_mint") }),
                    recipes, isExpandingEconomy: true, daily: rules, core: core, fixture: fixture);
            }
            catch (Exception e) when (!(e is ContentValidationException))
            {
                throw new ContentValidationException("Malformed daily catalogue. " + e.Message, e);
            }
        }
    }
}
