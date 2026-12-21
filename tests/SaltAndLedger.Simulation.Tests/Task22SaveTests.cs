using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;

namespace SaltAndLedger.Simulation.Tests;

public sealed class Task22SaveTests
{
    private const string Owner = WorldIds.PlayerOwnerId;
    private const string Ship = WorldIds.PlayerShipId;
    private static ContentCatalog Content() => ContentLoader.Load(ContentLoaderTests.CanonicalJson());
    private static RegionalWorldState World(bool commission = true, string charter = RunScenario.IndustrialCharter,
        CompanyStorageRules storage = CompanyStorageRules.Pooled, WorldGenerationConfiguration? configuration = null,
        SettlementModel model = SettlementModel.C)
    {
        var draft = GrandCommissionDraft.Generate(42, configuration: configuration);
        return RunScenario.Create(Content(), new RunIdentity(commission ? GrandCommission.ChallengeId : null,
            charter, RunWorldMode.ExpandingEconomy, 42, RunDifficulty.SlowFoundations,
            livingPricingMode: LivingPricingMode.Coverage,
            commission: commission ? draft.Resolve(draft.Rounds.Select(r => r.Offers[0].TemplateId)) : null,
            companyStorageRules: storage, generationConfiguration: configuration, model: model));
    }


    [Theory]
    [InlineData(false, RunScenario.MerchantCharter)]
    [InlineData(false, RunScenario.IndustrialCharter)]
    [InlineData(true, RunScenario.MerchantCharter)]
    [InlineData(true, RunScenario.IndustrialCharter)]
    [InlineData(true, RunScenario.IndependentCharter)]
    public void PooledIdentitySelectsCurrentSchemaAndRecreatesExactInitialWorld(bool commission, string charter)
    {
        var world = World(commission, charter);
        var saved = WorldSaveCodec.Save(world);
        var json = JObject.Parse(saved);
        Assert.Equal(WorldSaveCodec.SchemaVersion, (int)json["SchemaVersion"]!);
        Assert.Equal((int)CompanyStorageRules.Pooled, (int)json["Identity"]!["CompanyStorageRules"]!);
        Assert.NotNull(json["CompanyStockpiles"]);
        Assert.Equal(commission, json["CommissionHistory"] != null);
        var restored = WorldSaveCodec.Load(Content(), saved);
        Assert.Equal(saved, WorldSaveCodec.Save(restored));
        Assert.Equal(world.Snapshot().RunIdentity, restored.Snapshot().RunIdentity);
        Assert.Contains("/storage-v2", restored.Snapshot().RunIdentity!.ComparisonGroup);
        Assert.Equal(saved, WorldSaveCodec.Save(RunScenario.Create(Content(), restored.Snapshot().RunIdentity!)));
        AdvanceBoth(world, restored);
    }

    [Fact]
    public void FractionalPooledLotsPendingIndustryVoyageAndFleetResumeWithoutDuplicateStock()
    {
        // Explicit custom separation-off fixture preserves mixed local Mill/Bakery FIFO contention.
        var json = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
        json["enforceProductionSeparation"] = false;
        json["townCount"]!["min"] = 8;
        json["townCount"]!["max"] = 8;
        foreach (var industry in (JArray)json["industries"]!)
            if ((string?)industry["industryId"] is "mill" or "bakery" or "lumber_camp")
            { industry["privateTowns"]!["min"] = 8; industry["privateTowns"]!["max"] = 8; }
        json["startingInventories"]!["grain"]!["min"] = 10;
        json["startingInventories"]!["grain"]!["max"] = 10;
        json["startingInventories"]!["planks"]!["min"] = 20;
        json["startingInventories"]!["planks"]!["max"] = 20;
        DailyFixture.Supply(json);
        var configuration = WorldGenerationConfiguration.Parse(json.ToString());
        // Historical FIFO witness requires repurchasing Grain in a fully stocked town.
        var world = World(configuration: configuration, model: SettlementModel.A);
        var port = world.Snapshot().Ships[Ship].DockedPortId!;
        var generation = ExpandingEconomyGeneration.Generate(42, configuration: configuration);
        world.ConstructFacility(Owner, port, ExpandingEconomyGeneration.MillBlueprint, "pooled_save_mill");
        Assert.Equal(TradeOutcome.Traded, world.ExecuteWarehouseTrade(Owner, "pooled_save_mill",
            new TradeCommand(TradeDirection.Buy, "grain", 52501)).WarehouseTrades.Single().Trade.Outcome);
        world.ExecuteWarehouseTrade(Owner, RunScenario.StarterBakery,
            new TradeCommand(TradeDirection.Sell, "grain", 2501));
        world.TransferGoods(Owner, Ship, RunScenario.StarterBakery, TransferDirection.WarehouseToShip, "grain", 10000);
        world.CommissionShip(Owner, world.Snapshot().Economy!.Configuration.ShipwrightPortId);
        world.Depart(Ship, generation.RecoveryPortId);
        var before = world.Snapshot();
        var pool = Assert.Single(before.CompanyStockpiles.Values, stock => stock.OwnerId == Owner);
        Assert.Equal(40000, pool.Inventory["grain"]);
        Assert.Equal(800000, pool.Capacity);
        Assert.All(before.PrivateFacilities.Values, f => Assert.All(f.Inventory.Values, q => Assert.Equal(0, q)));
        Assert.All(before.PrivateFacilities.Values.Where(f => f.OwnerId == Owner), f => Assert.Equal(pool.Id, f.SharedStockpileId));
        Assert.DoesNotContain(before.Accounting.Stores.Keys, id => id.StartsWith("facility:", StringComparison.Ordinal));
        var cargoLot = Assert.Single(before.Accounting.Stores["ship:" + Ship].Goods["grain"].Lots);
        Assert.Equal(2501, cargoLot.Start);
        Assert.Equal(FacilityConstructionStatus.UnderConstruction, before.PrivateFacilities["pooled_save_mill"].ConstructionStatus);
        Assert.Null(before.Ships[Ship].DockedPortId);
        Assert.Single(before.Economy!.ShipOrders);
        var saved = WorldSaveCodec.Save(world);
        var restored = WorldSaveCodec.Load(Content(), saved);
        Assert.Equal(saved, WorldSaveCodec.Save(restored));
        for (var day = 0; day < 12; day++)
        {
            AdvanceBoth(world, restored);
            if (day == 3)
            {
                // Save all interacting features together, not only in successive phases of the run.
                var secondShip = world.Snapshot().Ships.Values.Single(s => s.IsPlayer && s.Id != Ship).Id;
                foreach (var current in new[] { world, restored })
                {
                    Assert.Equal(ConstructionOutcome.Started, current.ConstructFacility(Owner, port,
                        ExpandingEconomyGeneration.LumberBlueprint, "pooled_save_camp").Construction.Single().Outcome);
                    current.Depart(secondShip, current.Snapshot().Ports.Keys.First(id => id != current.Snapshot().Ships[secondShip].DockedPortId));
                }
                var combined = world.Snapshot();
                Assert.Equal(2, combined.Ships.Values.Count(s => s.IsPlayer));
                Assert.Null(combined.Ships[secondShip].DockedPortId);
                Assert.Equal(FacilityConstructionStatus.UnderConstruction,
                    combined.PrivateFacilities["pooled_save_camp"].ConstructionStatus);
                Assert.True(combined.CompanyStockpiles.Values.Single(s => s.OwnerId == Owner).StoredUnits > 0);
                Assert.NotEmpty(combined.Accounting.Stores[pool.Id].Goods.Values.SelectMany(g => g.Lots));
                Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(restored));
            }
            restored = WorldSaveCodec.Load(Content(), WorldSaveCodec.Save(restored));
        }
        Assert.Equal(2, restored.Snapshot().Ships.Values.Count(s => s.IsPlayer));
        Assert.True(restored.Snapshot().PrivateFacilities["pooled_save_mill"].BatchesProduced > 0);
        Assert.True(restored.Snapshot().PrivateFacilities[RunScenario.StarterBakery].BatchesProduced > 1);
        Assert.Equal(world.Snapshot().CompanyValue(Owner).Total, restored.Snapshot().CompanyValue(Owner).Total);
        Assert.Equal(world.Snapshot().Accounting.Companies[Owner].HeldInventoryCost,
            restored.Snapshot().Accounting.Companies[Owner].HeldInventoryCost);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PooledTerminalSaveRetainsFrozenLifecycleAndFreshRetry(bool abandon)
    {
        var world = World();
        if (abandon) world.AbandonChallenge();
        else while (world.Snapshot().Challenge!.Status == ChallengeStatus.Active) world.AdvanceDay();
        var saved = WorldSaveCodec.Save(world);
        var restored = WorldSaveCodec.Load(Content(), saved);
        Assert.Equal(saved, WorldSaveCodec.Save(restored));
        Assert.Equal(abandon ? ChallengeStatus.Abandoned : ChallengeStatus.Failed, restored.Snapshot().Challenge!.Status);
        Assert.Throws<InvalidOperationException>(() => restored.AdvanceDay());
        Assert.Throws<InvalidOperationException>(() => restored.ExecuteWarehouseTrade(Owner,
            RunScenario.StarterBakery, new TradeCommand(TradeDirection.Buy, "grain", 1)));
        Assert.Equal(saved, WorldSaveCodec.Save(restored));
        var retry = RunScenario.Create(Content(), restored.Snapshot().RunIdentity!);
        Assert.Equal(WorldSaveCodec.Save(World()), WorldSaveCodec.Save(retry));
    }

    [Fact]
    public void GenuinePooledCommissionVictoryRestoresFrozenWithoutReissuingMoneyOrProgress()
    {
        var world = GrandCommissionWitness.Victory(Content(), 42);
        Assert.Equal(ChallengeStatus.Succeeded, world.Snapshot().Challenge!.Status);
        Assert.Equal(4, GrandCommission.Progress(world.Snapshot()).CurrentlyMetCount);
        Assert.Equal(EconomicUnits.Coins(120), world.Snapshot().Economy!.MintedCurrency);
        var saved = WorldSaveCodec.Save(world);
        var restored = WorldSaveCodec.Load(Content(), saved);
        Assert.Equal(saved, WorldSaveCodec.Save(restored));
        Assert.True(restored.Snapshot().CompanyStockpiles.Count >= 2);
        Assert.Throws<InvalidOperationException>(() => restored.AdvanceDay());
        Assert.Throws<InvalidOperationException>(() => restored.MintSilver(Ship));
        Assert.Equal(saved, WorldSaveCodec.Save(restored));
    }

    [Theory]
    [InlineData("schema_two")]
    [InlineData("missing_rules")]
    [InlineData("unknown_rules")]
    [InlineData("missing_pools")]
    [InlineData("extra_pool")]
    [InlineData("wrong_owner")]
    [InlineData("wrong_port")]
    [InlineData("wrong_capacity")]
    [InlineData("duplicate_inventory")]
    [InlineData("wrong_reference")]
    [InlineData("fifo_quantity")]
    [InlineData("duplicate_fifo")]
    public void ResealedPooledStorageCorruptionRejectsWithoutReplacingTheActiveWorld(string corruption)
    {
        var world = World();
        var before = world.Snapshot();
        var saved = WorldSaveCodec.Save(world);
        var root = JObject.Parse(saved);
        var pools = (JArray)root["CompanyStockpiles"]!;
        var pool = pools[0]!;
        var facility = root["Facilities"]![0]!;
        var stores = (JArray)root["Stores"]!;
        var fifo = stores.Single(s => (string)s["Id"]! == (string)pool["Id"]!);
        switch (corruption)
        {
            case "schema_two": root["SchemaVersion"] = 2; break;
            case "missing_rules": ((JObject)root["Identity"]!).Remove("CompanyStorageRules"); break;
            case "unknown_rules": root["Identity"]!["CompanyStorageRules"] = 8; break;
            case "missing_pools": root.Remove("CompanyStockpiles"); break;
            case "extra_pool": pools.Add(pool.DeepClone()); break;
            case "wrong_owner": pool["OwnerId"] = "grain_company"; break;
            case "wrong_port": pool["PortId"] = before.Ports.Keys.First(p => p != (string)pool["PortId"]!); break;
            case "wrong_capacity": pool["Capacity"] = (int)pool["Capacity"]! + 10000; break;
            case "duplicate_inventory": facility["Inventory"]!["flour"] = 20000; break;
            case "wrong_reference": facility["SharedStockpileId"] = "company:grain_company:" + (string)pool["PortId"]!; break;
            case "fifo_quantity": fifo["Goods"]![0]!["Lots"]![0]!["Quantity"] = 1; break;
            case "duplicate_fifo": var duplicate = fifo.DeepClone();
                duplicate["Id"] = "facility:" + (string)facility["Id"]!; stores.Add(duplicate); break;
        }
        Rechecksum(root);
        Assert.Throws<WorldSaveException>(() => WorldSaveCodec.Load(Content(), root.ToString(Formatting.None)));
        Assert.Same(before, world.Snapshot());
        Assert.Equal(saved, WorldSaveCodec.Save(world));
    }

    private static void AdvanceBoth(RegionalWorldState first, RegionalWorldState second)
    {
        Assert.Equal(Events(first.AdvanceDay()), Events(second.AdvanceDay()));
        Assert.Equal(WorldSaveCodec.Save(first), WorldSaveCodec.Save(second));
    }

    private static string Events(RegionalResult result) => JsonConvert.SerializeObject(new
    {
        result.EconomicEvents, result.CashTransfers, result.CityChanges, result.Trades,
        result.WarehouseTrades, result.Production, result.Consumption, result.Movements,
        result.PrivateProduction, result.Construction, result.Transfers, result.Development
    });

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static void Rechecksum(JObject root)
    {
        root["StateFingerprint"] = "";
        static JToken Canonical(JToken token) => token switch
        {
            JObject obj => new JObject(obj.Properties().OrderBy(p => p.Name, StringComparer.Ordinal)
                .Select(p => new JProperty(p.Name, Canonical(p.Value)))),
            JArray array => new JArray(array.Select(Canonical)),
            _ => token.DeepClone()
        };
        root["StateFingerprint"] = Hash(Canonical(root).ToString(Formatting.None));
    }
}
