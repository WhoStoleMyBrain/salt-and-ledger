using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;

namespace SaltAndLedger.Simulation.Tests;

// Synthetic market, independent of generator availability. Flat edge prices,
// fixed populations, no scripted deliveries, no automatic stock or pay.
internal static class MarketFixture
{
    internal const string Town = "town", Other = "other", Ship = WorldIds.PlayerShipId, Owner = WorldIds.PlayerOwnerId;
    internal const int Unit = EconomicUnits.QuantityScale;
    internal static readonly ContentCatalog Full = ContentLoader.Load(ContentLoaderTests.CanonicalJson()).ForExpandingEconomy();

    internal static RegionalWorldState Create(SettlementModel model,
        long marketCash = 0, long householdCash = 10000000, long companyCash = 0,
        Dictionary<string, int>? stock = null, Dictionary<string, int>? cargo = null, Dictionary<string, long>? prices = null,
        string[]? sites = null, string[]? otherSites = null, int residents = 40, int otherResidents = 40,
        long otherCash = 0, int days = 10, string? privateRecipe = null, Dictionary<string, int>? privateStock = null,
        bool starter = true, Dictionary<string, int>? otherStock = null, int ceiling = 20 * Unit, int distance = 100,
        ContentCatalog? catalogue = null, Dictionary<string, int>? rivalCargo = null,
        int localIncomeRate = 0, bool demographics = false)
    {
        var content = catalogue ?? Full;
        var identity = new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, model: model, replenishmentDays: days,
            localIncomeRate: localIncomeRate);
        var quotes = content.Goods.Select(g =>
        {
            long price = prices?.GetValueOrDefault(g.Id, g.Price) ?? g.Price;
            return new MarketQuote(g.Id, price, price);
        }).ToArray();
        RegionalPortConfiguration Port(string id, Dictionary<string, int>? goods, string[]? recipes, int population, long cash)
        {
            var schedules = (recipes ?? Array.Empty<string>()).Select((r, i) => new ScheduledFacilityConfiguration(
                new BuildingInstance(id + "_" + i, content.GetRecipe(r).BuildingId, r), 1, outputStockLimit: ceiling,
                wagePerBatch: content.GetBuilding(content.GetRecipe(r).BuildingId).Workers * Unit / 2)).ToArray();
            var needs = content.Goods.Where(g => g.Household != "None").Select(g =>
                new ConsumptionConfiguration(id + "_needs_" + g.Id, g.Id, 1, 1,
                    kind: g.Household is "Food" or "Everyday" ? ConsumptionKind.Essential : ConsumptionKind.Luxury));
            return new RegionalPortConfiguration(new PortConfiguration(id, quotes, marketCash,
                schedules.Select(s => s.Instance), goods ?? new()), id, 0, 0, schedules, needs,
                settlement: new SettlementConfiguration(population, cash, minimumPopulation: demographics ? 1 : population,
                    maximumPopulation: demographics ? 120 : population, quantityScale: Unit));
        }
        var ship = new RegionalShipConfiguration(new ShipConfiguration(Ship, 12 * Unit, Town, cargo),
            Owner, "Cargo", 0, 100, isPlayer: true);
        var ships = new List<RegionalShipConfiguration> { ship };
        var companies = new List<CompanyConfiguration> { new CompanyConfiguration(Owner, companyCash) };
        if (rivalCargo != null)
        {
            ships.Add(new RegionalShipConfiguration(new ShipConfiguration("rival_ship", 12 * Unit, Town, rivalCargo),
                "rival", "Second merchant", 0, 100));
            companies.Add(new CompanyConfiguration("rival", 0));
        }
        var blueprints = new List<IndustryBlueprint>();
        var facilities = new List<PrivateFacilityConfiguration>();
        if (privateRecipe != null)
        {
            var building = content.GetBuilding(content.GetRecipe(privateRecipe).BuildingId);
            blueprints.Add(new IndustryBlueprint("private", building.Id, privateRecipe, building.Cash * Unit,
                1, 40 * Unit, new[] { Town }, ceiling, building.Workers * Unit / 2));
            if (starter)
                facilities.Add(new PrivateFacilityConfiguration("workshop", Owner, Town, "private", privateStock ?? new()));
        }
        return new RegionalWorldState(content, new[]
        {
            Port(Town, stock, sites, residents, householdCash), Port(Other, otherStock, otherSites, otherResidents, otherCash)
        }, new[] { new SeaRoute(Town, Other, distance) }, ships,
            companies: companies, industryBlueprints: blueprints,
            initialFacilities: facilities, runIdentity: identity, economy: ExpandingEconomyConfiguration.CreateDefault(Other, Town),
            circulation: new CirculationConfiguration());
    }
}
