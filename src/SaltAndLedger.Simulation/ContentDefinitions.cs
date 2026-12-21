using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed class GoodDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }

        public int Price { get; }
        public string Household { get; }
        public int Ordinal { get; }
        internal GoodDefinition(string id, string name, string description, int ordinal = 0, int price = 0, string household = "None")
        {
            Ordinal = ordinal; Price = price; Household = household;
            Id = id;
            Name = name;
            Description = description;
        }
    }

    public sealed class BuildingDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }

        public int Workers { get; }
        public int Cash { get; }
        public MaterialBill? Kit { get; }
        public long Outlay => checked(Cash * 10000L + (Kit?.Reference ?? 0));
        internal BuildingDefinition(string id, string name, string description, int workers = 0, int cash = 0, MaterialBill? kit = null)
        {
            Workers = workers; Cash = cash; Kit = kit;
            Id = id;
            Name = name;
            Description = description;
        }
    }

    public sealed class RecipeQuantity
    {
        public string GoodId { get; }
        public int Quantity { get; }

        private readonly bool raw;
        public int Units(int scale) => raw ? Quantity : checked(Quantity * scale);
        internal RecipeQuantity(string goodId, int quantity, bool raw = false)
        {
            this.raw = raw;
            GoodId = goodId;
            Quantity = quantity;
        }
    }

    public enum RecipeKind
    {
        Transformation,
        Extraction
    }

    public sealed class RecipeDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public string BuildingId { get; }
        public RecipeKind Kind { get; }
        public IReadOnlyList<RecipeQuantity> Inputs { get; }
        public IReadOnlyList<RecipeQuantity> Outputs { get; }

        public OptionalInput? Optional { get; }
        internal RecipeDefinition(string id, string name, string description,
            string buildingId, RecipeKind kind, IEnumerable<RecipeQuantity> inputs, IEnumerable<RecipeQuantity> outputs, OptionalInput? optional = null)
        {
            Optional = optional;
            Id = id;
            Name = name;
            Description = description;
            BuildingId = buildingId;
            Kind = kind;
            Inputs = Array.AsReadOnly(inputs.ToArray());
            Outputs = Array.AsReadOnly(outputs.ToArray());
        }
    }

    public sealed class ContentCatalog
    {
        private readonly Dictionary<string, GoodDefinition> goodsById;
        private readonly Dictionary<string, BuildingDefinition> buildingsById;
        private readonly Dictionary<string, RecipeDefinition> recipesById;
        private readonly ContentCatalog? expandingCatalog;

        private readonly ContentCatalog? core;
        private readonly ContentCatalog? fixture;
        public DailyCatalog? Daily { get; }
        public ContentCatalog ForCore() => ForExpandingEconomy().core ?? ForExpandingEconomy();
        public ContentCatalog ForBatchFixtures() => ForExpandingEconomy().fixture ?? ForExpandingEconomy();
        internal ContentCatalog Scope(WorldGenerationConfiguration settings) =>
            settings.IsCore ? ForCore() : ForExpandingEconomy();

        public int SchemaVersion => 1;
        public IReadOnlyList<GoodDefinition> Goods { get; }
        public IReadOnlyList<BuildingDefinition> Buildings { get; }
        public IReadOnlyList<RecipeDefinition> Recipes { get; }
        public bool IsExpandingEconomy { get; }
        public bool HasExpandingEconomy => IsExpandingEconomy || expandingCatalog != null;

        internal ContentCatalog(IEnumerable<GoodDefinition> goods, IEnumerable<BuildingDefinition> buildings,
            IEnumerable<RecipeDefinition> recipes, ContentCatalog? expandingCatalog = null,
            bool isExpandingEconomy = false, DailyCatalog? daily = null, ContentCatalog? core = null, ContentCatalog? fixture = null)
        {
            Daily = daily; this.core = core; this.fixture = fixture;
            this.expandingCatalog = expandingCatalog;
            IsExpandingEconomy = isExpandingEconomy;
            Goods = Array.AsReadOnly(goods.ToArray());
            Buildings = Array.AsReadOnly(buildings.ToArray());
            Recipes = Array.AsReadOnly(recipes.ToArray());
            goodsById = Goods.ToDictionary(good => good.Id, StringComparer.Ordinal);
            buildingsById = Buildings.ToDictionary(building => building.Id, StringComparer.Ordinal);
            recipesById = Recipes.ToDictionary(recipe => recipe.Id, StringComparer.Ordinal);
        }

        public GoodDefinition GetGood(string id) => goodsById[id];
        public BuildingDefinition GetBuilding(string id) => buildingsById[id];
        public RecipeDefinition GetRecipe(string id) => recipesById[id];

        /// <summary>Maximum optional unit cost at flat reference prices before freight and fees.</summary>
        public decimal? ReferenceBreakEven(string recipeId)
        {
            var r = GetRecipe(recipeId);
            var boost = r.Optional;
            if (boost == null) return null;
            decimal Value(RecipeQuantity q) => (decimal)GetGood(q.GoodId).Price * q.Quantity;
            var gross = boost.Throughput ? r.Outputs.Sum(Value) - r.Inputs.Sum(Value) : Value(r.Outputs[0]);
            return gross * boost.Numerator / (boost.Denominator * (decimal)boost.Maximum);
        }

        /// <summary>Select the active economy without changing low-level fixture enumeration.</summary>
        public ContentCatalog ForExpandingEconomy() => IsExpandingEconomy ? this : expandingCatalog
            ?? throw new InvalidOperationException("The canonical Expanding Economy content extension is missing.");
    }
}
