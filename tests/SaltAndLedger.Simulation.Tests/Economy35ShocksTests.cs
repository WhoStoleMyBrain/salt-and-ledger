using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using SaltAndLedger.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace SaltAndLedger.Simulation.Tests;

public sealed class Economy35ShocksTests(ITestOutputHelper output)
{
    private static readonly ContentCatalog Full = ContentLoader.Load(ContentLoaderTests.CanonicalJson()).ForExpandingEconomy();
    private const int Unit = EconomicUnits.QuantityScale;

    [Fact]
    public void FullBillsKeepTheExactLineCursorAndFinitePremium()
    {
        var orders = Full.Daily!.Bills.Values.Where(b => b.Days > 0).ToArray();
        Assert.Equal(16, orders.Length);
        Assert.Equal(63, orders.Sum(o => o.Materials.Count));
        Assert.Equal(6, orders.Count(o => o.Cash > 1200L * Unit));
        var core = ContentLoader.Load(ContentLoaderTests.CanonicalJson()).ForCore();
        Assert.Equal(12, core.Daily!.Bills.Values.Count(b => b.Days > 0));
        Assert.DoesNotContain("kit_ocean_ship", core.Daily.Bills.Keys);
        foreach (var order in orders)
        {
            var o = new OpportunitySnapshot { BillId = order.Id };
            o.SelectLine();
            long receipts = 0;
            foreach (var line in order.Materials)
            {
                Assert.Equal(line.GoodId, o.GoodId);
                Assert.Equal(line.Quantity, o.RemainingQuantity);
                for (int n = 0; n < line.Quantity; n += Unit)
                {
                    Assert.Equal(n, o.Delivered(line.GoodId));
                    receipts += o.UnitPrice * Unit;
                    o.DeliveredQuantity += Unit;
                    o.SelectLine();
                    Assert.Equal(order.Cash, o.FundingRequired);
                }
                Assert.Equal(line.Quantity, o.Delivered(line.GoodId));
            }
            Assert.Equal(0, o.RemainingQuantity);
            Assert.Equal(o.RequiredQuantity, o.DeliveredQuantity);
            Assert.Equal(order.Reference, receipts);
            Assert.Equal(decimal.Ceiling(receipts * 1.15m / Unit) * Unit, o.FundingRequired);
        }
    }

    [Fact]
    public void LocalFoodAndFundingShocksHaveDistinctAccountingAndNoCarriedDebt()
    {
        // Three independent one-day price cases. Next apply an interruption to a
        // four-day sequence. Each opening stock and purse is an explicit test input.
        var observations = new List<object>();
        TownDay Run(string name, int price, int food, long cash, int jewelry = 100000, TownDay? prior = null)
        {
            var town = new TownDay();
            var quotes = new[] { "meat", "olive_oil", "beer", "jewelry" }.ToDictionary(g => g, g =>
            {
                var p = g == "meat" ? price : Full.GetGood(g).Price;
                return new MarketQuote(g, p, p);
            });
            var deals = DailyRetail.Shop(Full, 400, 5000, cash, quotes, id =>
                id == "meat" ? food : id == "jewelry" ? jewelry : 100000, prior ?? new TownDay(), town);
            var paid = deals.Sum(x => x.Paid);
            Assert.InRange(paid, 0, cash);
            Assert.Equal(town.Baskets.Sum(b => b.Paid), paid);
            var jewels = deals.Single(o => o.Good.Id == "jewelry");
            Assert.Equal(jewelry, jewels.Bought + jewels.Left);
            var luxury = town.Baskets[3];
            observations.Add(new { name, price, cash, food, town.ExtraPool, luxury.Allocation, luxury.Paid,
                jewels.Bought, jewels.Left, saved = cash - paid, marketReceipts = paid,
                town.Baskets[0].StockGap, town.Baskets[0].CashGap });
            return town;
        }
        var high = Run("expensive", 26, 100000, 1600000);
        var normal = Run("reference", 20, 100000, 1600000);
        var low = Run("cheap", 14, 100000, 1600000);
        Assert.True(low.Baskets[3].Paid > normal.Baskets[3].Paid && normal.Baskets[3].Paid > high.Baskets[3].Paid);
        var noSupplier = Run("missing_jewelry", 20, 100000, 1600000, 0);
        Assert.Equal(normal.Baskets[3].Allocation, noSupplier.Baskets[3].Allocation);
        Assert.Equal(0, noSupplier.Baskets[3].Paid);
        var poor = Run("no_cash", 20, 100000, 0);
        Assert.Equal(640000, poor.Baskets[0].CashGap);
        Assert.Equal(0, poor.Baskets[0].StockGap);
        var empty = Run("interruption_1", 20, 0, 1600000, prior: normal);
        empty = Run("interruption_2", 20, 0, 1600000, prior: empty);
        Assert.Equal(640000, empty.Baskets[0].StockGap);
        Assert.Equal(0, empty.Baskets[0].CashGap);
        Assert.Equal(0, empty.ExtraPool);
        var back = Run("restored", 20, 100000, 1600000, prior: empty);
        Assert.Equal(normal.Baskets[0].Basic, back.Baskets[0].Basic);
        Assert.True(back.Baskets[3].Paid > 0);
        output.WriteLine("Shock35=" + JsonConvert.SerializeObject(observations));
    }

    [Fact]
    public void RealPaidHullsAndSitesCannotUseMissingFinishingMaterials()
    {
        var world = RunScenario.Create(Full, new RunIdentity(null, RunScenario.MerchantCharter,
            seed: 42, generationConfiguration: DailyFixture.Stocked("resin", "logs"), model: SettlementModel.A));
        var start = world.Snapshot();
        var yard = start.Economy!.Configuration.ShipwrightPortId;
        const string owner = WorldIds.PlayerOwnerId;
        var ocean = start.PreviewBill(owner, yard, "kit_ocean_ship");
        Assert.False(ocean.Available);
        Assert.Equal(2 * Unit, ocean.Lines.Single(l => l.Good == "planks").Missing);
        Assert.Equal(5 * Unit, ocean.Lines.Single(l => l.Good == "resin").Bought);
        Assert.Equal(777L * Unit, ocean.Cash);
        Assert.Same(start, world.CommissionShip(owner, yard, start, "kit_ocean_ship").After);
        var large = start.PreviewBill(owner, yard, "kit_large_ship");
        Assert.True(large.Available);
        var paid = world.CommissionShip(owner, yard, start, "kit_large_ship");
        Assert.Equal(DevelopmentOutcome.Started, paid.Development.Single().Outcome);
        Assert.Equal(start.TotalCash, paid.After.TotalCash);
        Assert.Equal(start.Companies[owner].Cash - large.Payment, paid.After.Companies[owner].Cash);
        Assert.All(large.Lines, line => Assert.Equal(line.Bought,
            start.Ports[yard].Inventory[line.Good] - paid.After.Ports[yard].Inventory[line.Good]));
        Assert.Same(paid.After, world.CommissionShip(owner, yard).After);
        var loaded = WorldSaveCodec.Load(Full, WorldSaveCodec.Save(world));
        for (int day = 0; day < 4; day++)
        {
            loaded.AdvanceDay();
            world.AdvanceDay();
        }
        Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(loaded));
        Assert.Equal(1712L * Unit + start.CompanyValue(owner).Ships, loaded.Snapshot().CompanyValue(owner).Ships);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 24000, 24000)]
    [InlineData(800000, 0, 800000)]
    [InlineData(800000, 24000, 824000)]
    public void OnlyRemainingWorkersCanTakeSeparatelyFundedServiceJobs(int employer, int service, int payroll)
    {
        var industry = new Job("factory", "port", "company", 120, 100, 0, 8000, new SiteDay());
        var dock = new Job("dock", "port", "harbour", 3, 100, 0, 8000, new SiteDay());
        Job.Allocate(new[] { industry }, _ => employer, _ => 120);
        var remaining = 120 - industry.Site.Hired / RecipeWork.Day;
        Job.Allocate(new[] { dock }, _ => service, _ => remaining);
        Assert.Equal(payroll, industry.Site.Wage + dock.Site.Wage);
        Assert.Equal(employer == 0 ? 0 : 100 * RecipeWork.Day, industry.Site.Hired);
        Assert.Equal(service == 0 ? 0 : 3 * RecipeWork.Day, dock.Site.Hired);
        // The workbook draw moves existing cash into the shopping budget.
        const long opening = 60 * Unit;
        var draw = Math.Min(2 * Unit, opening / 60);
        Assert.Equal(Unit, draw);
        var town = new TownDay();
        DailyRetail.Shop(Full, 400, 5000, payroll + draw, new Dictionary<string, MarketQuote>
        {
            ["meat"] = new MarketQuote("meat", 20, 20)
        }, _ => 100000, new TownDay(), town);
        var paid = town.Baskets.Sum(b => b.Paid);
        Assert.InRange(opening + payroll - paid, opening - draw, opening + payroll);
        Job.Allocate(new[] { dock }, _ => service, _ => 0);
        Assert.Equal(0, dock.Site.Hired);
        Assert.Equal(0, dock.Site.Wage);
    }

    [Fact]
    public void WagesCeaseBeforeHiringAndAnOptionalInputCannotRescueImpossibleBaseWork()
    {
        var job = new Job("closed", "here", "market", 8, 0, 0, 5000, new SiteDay());
        Job.Allocate(new[] { job }, _ => 100000, _ => 10);
        Assert.Equal((0, 0L), (job.Site.Hired, job.Site.Wage));
        var mill = Full.GetRecipe("mill_flour");
        var site = new SiteDay { Policy = BoostPolicy.On };
        var noWork = DailyProduction.Plan(mill, site, RecipeWork.Day, g => g == "tools" ? 220 : 0,
            50000, 50000, (_, _) => 0, (_, _) => 0);
        Assert.Null(noWork);
        Assert.Equal(0, site.BoostUsed);
        Assert.Empty(site.Work);
    }
}
