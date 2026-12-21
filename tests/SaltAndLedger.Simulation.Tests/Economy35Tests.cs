using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace SaltAndLedger.Simulation.Tests;

public sealed class Economy35Tests
{
    private static readonly ContentCatalog Full = ContentLoader.Load(ContentLoaderTests.CanonicalJson()).ForExpandingEconomy();
    private static readonly JObject Expected = JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appendix-35.json")));
    private const int Day = RecipeWork.Day;
    private static decimal Number(JToken t) => decimal.Parse(t.ToString(), CultureInfo.InvariantCulture);
    private static long Flat(string id, int qty) => (long)Full.GetGood(id).Price * qty;

    private static RecipeDefinition? Make(string mode, SiteDay site, int ticks = Day,
        int space = int.MaxValue, int limit = int.MaxValue, Func<string, int>? stock = null,
        Func<string, int, long>? cost = null)
    {
        var r = Full.GetRecipe(mode);
        return DailyProduction.Plan(r, site, ticks, stock ?? (id => r.Outputs.Any(o => o.GoodId == id) ? 0 : 100000),
            space, limit, Flat, cost ?? Flat);
    }

    [Theory]
    [InlineData("goods", "price", "12")]
    [InlineData("goods", "price", 12.0)]
    [InlineData("recipes", "name", " ")]
    [InlineData("recipes", "unexpected", "extra")]
    [InlineData("orders", "days", 0)]
    [InlineData("industries", "workers", 2148)]
    [InlineData("industries", "kit", "kit_ocean_ship")]
    [InlineData("optional", "quantity", "0.03000")]
    [InlineData("curves", "order", 2)]
    public void RejectsMalformedDailyRowsBeforeConstructingEitherProfile(string table, string key, object value)
    {
        var data = JObject.Parse(ContentLoaderTests.CanonicalJson());
        data["daily"]![table]![0]![key] = JToken.FromObject(value);
        Assert.Throws<ContentValidationException>(() => ContentLoader.Load(data.ToString()));
    }

    [Fact]
    public void FullAndCoreHaveIndependentClosureAndDailyGains()
    {
        var core = Full.ForCore();
        Assert.Equal((32, 31, 32, 11), (core.Goods.Count, core.Buildings.Count, core.Recipes.Count, core.Recipes.Count(r => r.Optional != null)));
        Assert.Null(core.GetRecipe("make_furniture").Optional);
        Assert.DoesNotContain("resin", core.Daily!.Uses.Keys);
        Assert.Equal((39, 38, 41, 12), (Full.Goods.Count, Full.Buildings.Count, Full.Recipes.Count, Full.Recipes.Count(r => r.Optional != null)));
        Assert.NotEqual(Full.Daily!.Fingerprint, core.Daily.Fingerprint);
        foreach (var row in Expected["A4"]!)
        {
            var r = Full.Recipes.Single(m => m.Name == (string)row[0]!);
            var result = Make(r.Id, new SiteDay { Policy = BoostPolicy.Off })!;
            var gain = result.Outputs.Sum(o => Flat(o.GoodId, o.Quantity))
                - result.Inputs.Sum(i => Flat(i.GoodId, i.Quantity)) - Full.GetBuilding(r.BuildingId).Workers * 5000L;
            Assert.Equal(Number(row[5]!) * 10000, gain);
        }
        foreach (var order in Expected["A7"]!)
        {
            var b = Full.Daily.Bills.Values.Single(k => k.Name == (string)order[0]!);
            Assert.Equal(Number(order[4]!) * 10000, b.Reference);
            Assert.Equal(Number(order[5]!) * 10000, b.Cash);
            Assert.Equal((string)order[1]! == "Core", core.Daily.Bills.ContainsKey(b.Id));
        }
    }

    [Theory]
    [InlineData("raise_cattle", "20")]
    [InlineData("tan_hides", "28")]
    [InlineData("bake_bread", "14.625")]
    [InlineData("make_furniture", "24")]
    [InlineData("mine_silver", "94.5")]
    public void AutoReconsidersEitherSideOfTheReferenceBreakEven(string mode, string expected)
    {
        var limit = decimal.Parse(expected, CultureInfo.InvariantCulture);
        Assert.Equal(limit, Full.ReferenceBreakEven(mode));
        var option = Full.GetRecipe(mode).Optional!;
        foreach (var difference in new[] { -1, 0, 1 })
        {
            var site = new SiteDay { Policy = BoostPolicy.Auto };
            Make(mode, site, cost: (good, n) => good == option.GoodId ? (long)(n * limit) + difference : Flat(good, n));
            Assert.Equal(-difference, site.BoostValue);
            Assert.Equal(difference < 0 ? option.Maximum : 0, site.BoostUsed);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void EveryPolicyUsesActualStockAndStrictMarginalValue(int halves)
    {
        foreach (var row in Expected["A5"]!)
        {
            var r = Full.Recipes.Single(m => m.Name == (string)row[0]!);
            var option = r.Optional!;
            var net = Number(row[7]!);
            var offered = option.Maximum * halves / 2;
            foreach (var policy in new[] { BoostPolicy.Off, BoostPolicy.Auto, BoostPolicy.On })
            {
                var site = new SiteDay { Policy = policy };
                var plan = Make(r.Id, site, stock: g => g == option.GoodId ? offered : 100000)!;
                var use = policy == BoostPolicy.On || policy == BoostPolicy.Auto && net > 0;
                Assert.Equal(use ? offered : 0, site.BoostUsed);
                // Half the fishing uplift is 687.5 subunits. Report the executable
                // increment and retain the other half subunit on this stream.
                var carry = r.Id == "catch_fish" && halves == 1 ? 15 : 0;
                if (policy != BoostPolicy.Off) Assert.Equal(net * 5000 * halves - carry, site.BoostValue);
                if (!use) Assert.DoesNotContain(plan.Inputs, i => i.GoodId == option.GoodId);
            }
        }
    }

    [Theory]
    [InlineData(10000, 0)]
    [InlineData(11000, 110)]
    [InlineData(12000, 220)]
    public void ThroughputChargesOnlyWhatFits(int grain, int tools)
    {
        var site = new SiteDay { Policy = BoostPolicy.On };
        var result = Make("mill_flour", site, stock: g => g == "grain" ? grain : 220)!;
        Assert.Equal(grain, result.Outputs.Single().Quantity);
        Assert.Equal(tools, site.BoostUsed);
        Assert.Equal(grain, result.Inputs[0].Quantity);
    }

    [Fact]
    public void PhysicalModesJointCapacityAndNoBankedDays()
    {
        var site = new SiteDay { Policy = BoostPolicy.Off };
        Assert.Null(Make("catch_fish", site, 0));
        Assert.Null(Make("catch_fish", site, space: 0));
        Assert.Equal(110000, Enumerable.Range(1, 20).Sum(i => Make("catch_fish", site)!.Outputs[0].Quantity));
        Assert.Equal(5500, Enumerable.Range(1, 100).Sum(i => Make("catch_fish", site, Day / 100)!.Outputs[0].Quantity));
        var cloth = Make("weave_hemp", site, stock: g => g == "hemp" ? 6250 : 100000)!;
        Assert.Equal("hemp", cloth.Inputs.Single().GoodId);
        Assert.Equal(4000, cloth.Outputs.Single().Quantity);
        Assert.Equal(9000, Make("weave_wool", site)!.Outputs.Single().Quantity);
        Assert.Null(Make("raise_cattle", site, limit: 10000, stock: g => g == "hides" ? 10000 : 0));
        var joint = Make("raise_cattle", new SiteDay { Policy = BoostPolicy.Off }, space: 4000)!;
        Assert.Equal(new[] { 3000, 1000 }, joint.Outputs.Select(o => o.Quantity));
        foreach (var feed in new[] { 0, 2000, 4000 })
        {
            var plan = Make("raise_cattle", new SiteDay(), stock: g => g == "grain" ? feed : 0)!;
            Assert.Equal(new[] { 6000 + feed, 2000 }, plan.Outputs.Select(o => o.Quantity));
        }
        var bread = Make("bake_bread", new SiteDay())!;
        Assert.Equal(11500, bread.Outputs.Single().Quantity);
        Assert.Equal(new[] { 10000, 1500, 4000 }, bread.Inputs.Select(i => i.Quantity));
        var tied = new SiteDay();
        Make("make_furniture", tied);
        Assert.Equal(0, tied.BoostUsed);
        Make("make_furniture", tied, cost: (g, n) => 23 * n);
        Assert.Equal(1300, tied.BoostUsed);
    }

    private static Job[] Employment(int workers, decimal wage, int copies = 1)
    {
        var jobs = Enumerable.Range(0, copies).SelectMany(copy => Expected["A4"]!.SelectMany(row =>
        {
            var r = Full.Recipes.Single(s => s.Name == (string)row[0]!);
            return Enumerable.Range(0, (int)row[8]!).Select(i =>
                new Job($"{copy}_{r.Id}_{i}", "port", "payer", Full.GetBuilding(r.BuildingId).Workers, 100, 0, wage, new SiteDay()));
        })).ToArray();
        Job.Allocate(jobs, _ => long.MaxValue, _ => workers);
        return jobs;
    }

    private static TownDay Shop(int population, int wealth, long budget, int meatPrice = 20,
        TownDay? prior = null, int food = 10000000, string type = "meat")
    {
        var quotes = new[] { type, "olive_oil", "beer", "jewelry" }.ToDictionary(g => g, g =>
        {
            var price = g == "meat" ? meatPrice : Full.GetGood(g).Price;
            return new MarketQuote(g, price, price);
        });
        var today = new TownDay();
        DailyRetail.Shop(Full, population, wealth, budget, quotes, id => id == type ? food : 10000000, prior ?? new TownDay(), today);
        return today;
    }

    [Fact]
    public void AppendixEmploymentAndHouseholdSettlement()
    {
        foreach (var row in Expected["A10"]!)
        {
            int workers = (int)row[5]!;
            var jobs = Employment(workers, Number(row[4]!) * 5000);
            Assert.Equal(77, jobs.Length);
            Assert.Equal(531L * Day, jobs.Sum(j => (long)j.Site.Requested));
            Assert.Equal(Number(row[6]!) * Day, jobs.Sum(j => (long)j.Site.Hired));
            long wages = jobs.Sum(j => j.Site.Wage);
            Assert.Equal(Number(row[7]!) * 10000, wages);
            var town = Shop((int)row[2]!, (int)row[3]! * 1000, wages);
            Assert.Equal(Number(row[8]!) * 10000, town.Baskets[0].Floor);
            Assert.Equal(Number(row[9]!) * 10000, town.Baskets[1].Floor);
            if (workers == 400) Assert.InRange(town.ExtraPool, 200000, 200044);
            else
            {
                Assert.Equal(0, town.ExtraPool);
                Assert.InRange(wages - town.Baskets.Sum(b => b.Paid), 0, 44);
            }
        }
        var copies = Employment(1800, 8000, 4);
        Assert.Equal(14400000, copies.Sum(j => j.Site.Wage));
        var four = Shop(3600, 5000, 14400000);
        Assert.InRange(four.ExtraPool, 7200000, 7200044);
        var expected = new[] { 8786100, 2587800, 2087000, 939100 };
        for (int i = 0; i < 4; i++)
            Assert.InRange(four.Baskets[i].Paid, expected[i] - 290, expected[i] + 94);
    }

    [Theory]
    [InlineData(26, 608000, 793)]
    [InlineData(20, 800000, 1043)]
    [InlineData(14, 992000, 1294)]
    public void CostOfFoodConstrainsLuxury(int price, int budget, int cents)
    {
        var town = Shop(400, 5000, 1600000, price);
        Assert.InRange(town.ExtraPool, budget, budget + 44);
        var divisible = DailyRetail.Divide(budget, new long[] { 29, 11, 20, 9 });
        Assert.Equal(cents, decimal.Round(divisible[3] / 100m));
        // A subunit of Olive Oil supplies 45 raw satisfaction. Real basket
        // rounding changes the remaining pool and the Everyday weight.
        Assert.InRange(town.Baskets[3].Allocation, divisible[3] - 8, divisible[3] + 8);
        Assert.True(town.Baskets[3].Paid > 0);
    }

    [Fact]
    public void RoundingCarriesButRealShortagesBlockAndWealthRequiresFullHistory()
    {
        var prior = new TownDay();
        long value = 0;
        for (int i = 1; i <= 60; i++)
        {
            prior = Shop(1, 5000, 50000, prior: prior, type: "bread");
            value += prior.Baskets[0].Basic;
            Assert.Equal(i * 1600, value + prior.Baskets[0].BasicCarry);
            Assert.True(prior.Baskets[3].Paid > 0);
        }
        var empty = Shop(1, 5000, 50000, food: 0);
        Assert.True(empty.Baskets[1].Paid > 0);
        Assert.Equal(0, empty.ExtraPool);
        Assert.Equal(1600, empty.Baskets[0].StockGap);
        var broke = Shop(1, 5000, 1599, type: "bread");
        Assert.True(broke.Baskets[0].CashGap > 0);
        Assert.Equal(0, broke.ExtraPool);
        var days = Enumerable.Repeat(new WelfareDay { Residents = 1, Pay = 2500, Savings = 7000,
            Food = Day, Everyday = Day }, 28).ToArray();
        Assert.Equal(1000, DailyRetail.Wealth(Full.Daily!, 1000, days.Take(27).ToArray()));
        Assert.Equal(2500, DailyRetail.Wealth(Full.Daily!, 1000, days));
        Assert.Equal(1050000, DailyRetail.Factor(Full.Daily!, Day, 60L * Day, 50));
        Assert.Equal(Day, DailyRetail.Factor(Full.Daily!, Day, Day, 0));
        Assert.Equal(600000, DailyRetail.Factor(Full.Daily!, 600000, 0, 100));
        Assert.Equal(2500000, DailyRetail.Factor(Full.Daily!, 2500000, 200L * Day, 50));
    }

    [Fact]
    public void CombinedLoadBuysOnlyAnAffordableCompleteSuffix()
    {
        LoadQuote Preview(int free = 20000, int owned = 8000, int stock = 154000,
            int ask = 12, long cash = 300000, int reserve = 0, long spending = long.MaxValue)
        {
            var c = new CargoItineraryCommand(CargoItineraryCommandKind.LoadWithMarketTopUp, "grain", 20000,
                20000, marginalPriceLimit: 15, maximumExpenditure: spending, warehouseReserve: reserve);
            return new LoadQuote(c, new MarketQuote("grain", ask, ask), owned, free, stock, 0, cash);
        }
        var p = Preview();
        Assert.Equal((8000, 12000, 20000, 144000L), (p.PrivateQuantity, p.MarketQuantity, p.Quantity, p.Cost));
        Assert.Equal((142000, 156000L), (154000 - p.MarketQuantity, 300000 - p.Cost));
        foreach (var fail in new[] { Preview(free: 19999), Preview(ask: 16), Preview(cash: 143999),
            Preview(stock: 11999), Preview(spending: 143999), Preview(reserve: 8000, stock: 12000) })
            Assert.Equal((0, 0L), (fail.Quantity, fail.Cost));
        Assert.Equal(0, Preview(owned: 25000).MarketQuantity);
    }

    [Theory]
    [InlineData("work")]
    [InlineData("hire")]
    [InlineData("mode")]
    [InlineData("policy")]
    [InlineData("welfare")]
    [InlineData("savings")]
    [InlineData("basket")]
    [InlineData("migration")]
    [InlineData("receipt")]
    public void ResealedDailyTamperingIsRejectedBeforeReplacingTheSession(string field)
    {
        var world = RunScenario.Create(Full, new RunIdentity(null, RunScenario.MerchantCharter,
            seed: 42, generationConfiguration: DailyFixture.Stocked(), model: SettlementModel.A));
        var plan = world.Snapshot().IndustryBlueprints[ExpandingEconomyGeneration.LumberBlueprint];
        world.ConstructFacility(WorldIds.PlayerOwnerId, plan.EligiblePortIds[0], plan.Id, "tamper_control");
        world.AdvanceDay();
        var original = world.Snapshot();
        var clean = WorldSaveCodec.Save(world);
        var data = JObject.Parse(clean);
        var site = data["Sites"]!["tamper_control"]!;
        var town = ((JObject)data["Towns"]!).Properties().First().Value;
        switch (field)
        {
            case "work": site["Work"]!["harvest_logs"]!["Ticks"] = Day + 1; break;
            case "hire": site["Hired"] = int.MaxValue; break;
            case "mode": site["NextMode"] = "make_furniture"; break;
            case "policy": site["Policy"] = 99; break;
            case "welfare": town["Window"]![0]!["Employment"] = -1; break;
            case "savings": town["Opening"] = long.MaxValue; break;
            case "basket": town["Baskets"]![0]!["BasicCarry"] = 30000; break;
            case "migration": town["MigrationCash"] = 1; break;
            case "receipt": data["Investments"]!["tamper_control"]!["Lines"]![0]!["Bought"] = 1; break;
        }
        data["StateFingerprint"] = "";
        data["StateFingerprint"] = WorldSaveCodec.Fingerprint(data);
        Assert.Throws<WorldSaveException>(() => WorldSaveCodec.Load(Full, data.ToString(Newtonsoft.Json.Formatting.None)));
        Assert.Same(original, world.Snapshot());
        Assert.Equal(clean, WorldSaveCodec.Save(world));
    }

    [Theory]
    [InlineData("weavery", 2)]
    [InlineData("tailor", 3)]
    [InlineData("soap_works", 2)]
    public void ExclusiveNextDayModeAndWageBidSurviveReload(string building, int count)
    {
        var world = RunScenario.Create(Full, new RunIdentity(null, RunScenario.MerchantCharter,
            seed: 42, generationConfiguration: DailyFixture.Stocked("hemp", "wool", "cloth", "dyes", "silk", "olive_oil", "salt", "fish"), model: SettlementModel.A));
        var plan = world.Snapshot().IndustryBlueprints.Values.Single(b => b.BuildingId == building);
        var port = plan.EligiblePortIds[0];
        const string owner = WorldIds.PlayerOwnerId, site = "mode_control";
        Assert.Equal(ConstructionOutcome.Built, world.ConstructFacility(owner, port, plan.Id, site).Construction.Single().Outcome);
        var modes = Full.Recipes.Where(r => r.BuildingId == building).ToArray();
        Assert.Equal(count, modes.Length);
        foreach (var m in modes.OrderBy(r => r.Id == plan.RecipeId))
        {
            foreach (var input in m.Inputs)
                Assert.Equal(TradeOutcome.Traded, world.ExecuteWarehouseTrade(owner, site,
                    new TradeCommand(TradeDirection.Buy, input.GoodId, input.Quantity)).WarehouseTrades.Single().Trade.Outcome);
            var prior = world.Snapshot();
            var old = prior.Sites.TryGetValue(site, out var saved) ? saved.Mode : plan.RecipeId;
            world.ConfigureMode(owner, site, m.Id, BoostPolicy.Off, 20, prior);
            var pending = world.Snapshot();
            Assert.Equal(old, pending.Sites[site].Mode);
            Assert.Equal(m.Id, pending.Sites[site].NextMode);
            Assert.Throws<InvalidOperationException>(() => world.ConfigureMode(owner, site, old, BoostPolicy.Auto, 0, prior));
            Assert.Same(pending, world.Snapshot());
            var reload = WorldSaveCodec.Load(Full, WorldSaveCodec.Save(world));
            var before = pending.Sites[site].Work;
            world.AdvanceDay();
            reload.AdvanceDay();
            Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(reload));
            var settled = world.Snapshot().Sites[site];
            Assert.Equal(m.Id, settled.Mode);
            Assert.Null(settled.NextMode);
            Assert.True(settled.Wage > 0);
            Assert.True(settled.BaseTicks > 0);
            Assert.Equal(20, settled.PremiumPercent);
            foreach (var pair in before.Where(x => x.Key != m.Id))
                Assert.Equal(pair.Value.Ticks, settled.Work[pair.Key].Ticks);
        }
    }

    [Fact]
    public void SharedEmployerFundingAndPremiumArePaidOnce()
    {
        var normal = new Job("a", "here", "owner", 60, 100, 0, 8000, new SiteDay());
        var away = new Job("b", "away", "owner", 60, 100, 0, 8000, new SiteDay());
        var higher = new Job("c", "here", "other", 10, 100, 0, 8000, new SiteDay { PremiumPercent = 20 });
        Job.Allocate(new[] { normal, away, higher }, id => id == "owner" ? 800000 : 96000, _ => 50);
        Assert.Equal(100 * Day, normal.Site.Funded + away.Site.Funded);
        Assert.Equal(40 * Day, normal.Site.Hired);
        Assert.Equal(96000, higher.Site.Wage);
        Assert.Equal(720000, normal.Site.Wage + away.Site.Wage);
        Job.Allocate(new[] { normal }, _ => 0, _ => 50);
        Assert.Equal(0, normal.Site.Wage);
        Assert.Equal(0, normal.Site.Hired);
    }
}
