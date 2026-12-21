using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using SaltAndLedger.Simulation;
using Xunit;
using Xunit.Abstractions;
using static SaltAndLedger.Simulation.Tests.OpportunityTestWorld;

namespace SaltAndLedger.Simulation.Tests;

// Isolate player interventions in the measured seed. These are deliberately
// short paired observations. Whether they work is never an assertion.
public sealed class Economy35FreightTests(ITestOutputHelper output)
{
    private const int Unit = EconomicUnits.QuantityScale;
    private static readonly ContentCatalog Full = Content().ForExpandingEconomy();
    private readonly RegionalWorldState world = RunScenario.Create(Full,
        new RunIdentity(null, RunScenario.MerchantCharter, seed: 42, livingPricingMode: LivingPricingMode.StockOnly, model: SettlementModel.A));
    private RegionalWorldSnapshot State => world.Snapshot();
    private string Dock => State.Ships[Ship].DockedPortId!;
    private readonly List<object> actions = new();
    private static string Digest(RegionalWorldState w) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(WorldSaveCodec.Save(w))));

    private void Visit(string target)
    {
        if (Dock == target) return;
        var origin = Dock;
        var start = State.Day;
        Sail(world, target);
        actions.Add(new { start, origin, target, arrival = State.Day, cargo = State.Ships[Ship].CargoUnits });
    }

    private int Trade(string good, TradeDirection side, int crates)
    {
        var before = State;
        var port = Dock;
        var amount = Math.Min(crates * Unit, before.MaximumTradeQuantity(Ship, port, side, good));
        if (amount > 0)
        {
            var step = world.ExecuteTrade(Ship, port, new TradeCommand(side, good, amount), before);
            Assert.Equal(TradeOutcome.Traded, step.Trades.Single().Trade.Outcome);
            Assert.Equal(before.TotalCash, step.After.TotalCash);
            Assert.Equal(amount, Math.Abs(step.After.Ships[Ship].Cargo[good] - before.Ships[Ship].Cargo[good]));
        }
        actions.Add(new { before.Day, port, good, side = side.ToString(), crates, amount,
            cashChange = State.Companies[Owner].Cash - before.Companies[Owner].Cash,
            market = before.Ports[port].MarketCash, local = before.Ports[port].Inventory[good] });
        return amount / Unit;
    }

    private void Record(string trial, string opening, RegionalWorldState control, object results)
    {
        while (control.Snapshot().Day < State.Day) control.AdvanceDay();
        Assert.Equal(control.Snapshot().Day, State.Day);
        Assert.Equal(control.Snapshot().TotalCash, State.TotalCash);
        Assert.Equal(WorldSaveCodec.Save(world), WorldSaveCodec.Save(Reload(world)));
        object Values(RegionalWorldSnapshot s) => new { s.Day, cash = s.Companies[Owner].Cash,
            value = s.CompanyValue(Owner).Total, s.Ships[Ship].CargoUnits,
            tools = s.Ports.Values.Sum(p => (long)p.Inventory["tools"]), s.Economy!.MintedCurrency,
            fees = s.Accounting.Companies[Owner].FeesPaid, playerSites = s.PrivateFacilities.Values.Count(f => f.OwnerId == Owner) };
        output.WriteLine("Freight35=" + JsonConvert.SerializeObject(new { trial, opening, actions, results,
            intervention = Values(State), passive = Values(control.Snapshot()) }));
    }

    [Fact]
    public void PaidDeliveryAtTheObservedFoodInterruption()
    {
        var opening = Digest(world);
        while (State.Day < 54) world.AdvanceDay();
        var control = Reload(world);
        const string target = "town_005";
        Visit("town_004");
        var load = Trade("fish", TradeDirection.Buy, 6);
        Visit(target);
        var sold = Trade("fish", TradeDirection.Sell, load);
        if (sold == 0 && load > 0)
            Assert.Same(State, world.ExecuteTrade(Ship, target, new TradeCommand(TradeDirection.Sell, "fish", Unit)).After);
        while (control.Snapshot().Day < State.Day) control.AdvanceDay();
        var days = new List<object>();
        for (int i = 0; i < 28; i++)
        {
            var a = world.AdvanceDay().After;
            var b = control.AdvanceDay().After;
            object Food(RegionalWorldSnapshot s)
            {
                var food = s.Towns[target].Baskets.Single(q => q.Category == "Food");
                return new { food.Basic, food.Floor, food.Paid, food.StockGap, food.CashGap,
                    market = s.Ports[target].MarketCash, households = s.Ports[target].City!.HouseholdCash };
            }
            days.Add(new { a.Day, control = Food(b), actual = Food(a) });
        }
        Record("food", opening, control, days);
    }

    [Theory]
    [InlineData("industrial")]
    [InlineData("industrial_buyer")]
    [InlineData("industrial_supply")]
    [InlineData("industrial_buffer")]
    public void PaidIndustrialSupplyFromAStandardMerchantOpening(string trial)
    {
        var checkBuyer = trial != "industrial";
        var opening = Digest(world);
        var control = Reload(world);
        string Town(string recipe) => State.Ports.Values.Where(p => p.Facilities.Any(f =>
            f.Configuration.Instance.RecipeId == recipe)).OrderByDescending(p => p.Inventory["logs"])
            .ThenBy(p => p.Id, StringComparer.Ordinal).First().Id;
        int WaitFor(string good, int crates)
        {
            var start = State.Day;
            while (State.Day < start + 14 && State.Ports[Dock].Inventory[good] < crates * Unit)
                world.AdvanceDay();
            actions.Add(new { start, waited = State.Day - start, good, dock = Dock, stock = State.Ports[Dock].Inventory[good] });
            return Trade(good, TradeDirection.Buy, crates);
        }
        var smelter = Town("smelt_iron");
        var shop = Town("forge_tools");
        Visit(Town("mine_iron_ore"));
        var ore = WaitFor("iron_ore", 5);
        var fuel = State.Ports[smelter].Inventory["logs"] < 3 * Unit ? Trade("logs", TradeDirection.Buy, 3) : 0;
        Visit(smelter);
        Trade("iron_ore", TradeDirection.Sell, ore);
        if (fuel > 0) Trade("logs", TradeDirection.Sell, fuel);
        var metal = WaitFor("iron", 3);
        Visit(shop);
        Trade("iron", TradeDirection.Sell, metal);
        var tools = WaitFor("tools", 1);
        var choices = (from b in State.IndustryBlueprints.Values
                       where b.BuildingId == "lumber_camp"
                       from p in b.EligiblePortIds
                       let stock = State.Ports[p].Inventory["planks"]
                       let depth = State.MaximumTradeQuantity(Ship, p, TradeDirection.Sell, "tools")
                       orderby checkBuyer && depth >= Unit descending, stock descending, p
                       select new { b, p, stock, depth, cash = State.Ports[p].MarketCash }).ToArray();
        actions.Add(new { State.Day, locations = choices.Select(c => new { c.p, c.stock, c.depth, c.cash }) });
        var site = choices.First();
        if (tools > 0)
        {
            if (trial == "industrial_supply" || trial == "industrial_buffer")
            {
                var kit = State.PreviewBill(Owner, site.p, site.b.Id);
                var shortfall = kit.Lines.Single(l => l.Good == "planks").Missing;
                var source = State.Ports.Values.Where(p => p.Id != site.p && p.Inventory["planks"] >= Unit)
                    .OrderByDescending(p => p.Inventory["planks"]).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
                if (source != null && shortfall > 0)
                {
                    Visit(source.Id);
                    // Same route and bills. In the buffer arm carry the whole kit's
                    // Planks as insurance against competing withdrawals in transit.
                    var required = Full.GetBuilding(site.b.BuildingId).Kit!.Materials.Single(l => l.GoodId == "planks");
                    var amount = trial == "industrial_buffer" ? required.Quantity : shortfall;
                    var boards = Trade("planks", TradeDirection.Buy, (amount + Unit - 1) / Unit);
                    Visit(site.p);
                    Trade("planks", TradeDirection.Sell, boards);
                }
            }
            Visit(site.p);
            Trade("tools", TradeDirection.Sell, tools);
        }
        var start = State;
        var bill = start.PreviewBill(Owner, site.p, site.b.Id);
        var result = world.ConstructFacility(Owner, site.p, site.b.Id, "freight_camp", start);
        if (!bill.Available) Assert.Same(start, result.After);
        if (result.After != start)
            Assert.Equal(bill.Payment, start.Companies[Owner].Cash - State.Companies[Owner].Cash);
        var date = start.Day;
        while (State.Day < 90) world.AdvanceDay();
        Record(trial, opening, control, new { smelter, shop, site = site.p, date, bill.Lines,
            bill.Payment, built = result.After != start });
    }
}
