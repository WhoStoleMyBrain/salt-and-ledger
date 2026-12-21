using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;
using Xunit;
using Xunit.Abstractions;
using static SaltAndLedger.Simulation.Tests.OpportunityTestWorld;

namespace SaltAndLedger.Simulation.Tests;

// Isolated starting purses and market stocks are controlled inputs. These worlds
// never enter a save slot or the neutral panel. All purchases and payments go
// through the same finite accounts and physical cargo commands as the campaign.
public sealed class Economy35DeliveryTests(ITestOutputHelper output)
{
    private const int Unit = EconomicUnits.QuantityScale;
    private static readonly ContentCatalog Full = Content().ForExpandingEconomy();
    private static readonly MaterialBill[] Orders = Full.Daily!.Bills.Values.Where(b => b.Days > 0)
        .OrderBy(b => b.Id, StringComparer.Ordinal).ToArray();

    public static IEnumerable<object[]> Examples()
    {
        var appendix = JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appendix-35.json")));
        foreach (var row in appendix["A7"]!)
            foreach (var model in new[] { SettlementModel.A, SettlementModel.C })
                yield return new object[] { (string)row[0]!, (long)row[3]! * Unit, (long)row[4]! * Unit, (long)row[5]! * Unit, model };
    }

    private static RegionalWorldState Open(int review, long purse, string[] goods, bool rival = false, string? dock = null,
        int stock = 30, string? scarce = null, int scarceCount = 0, SettlementModel model = SettlementModel.A)
    {
        var config = Configuration(json =>
        {
            foreach (var good in goods)
            {
                var count = good == scarce ? scarceCount : stock;
                json["startingInventories"]![good] = new JObject { ["min"] = count, ["max"] = count };
            }
        });
        var start = Create(configuration: config, model: model).Snapshot();
        var economy = start.Economy!.Configuration;
        var ports = start.Ports.Values.Select(p => p.Configuration).ToArray();
        var here = dock ?? ports[(42 + review) % ports.Length].Id;
        RegionalShipConfiguration Vessel(string id, string owner, bool player) => new(
            new ShipConfiguration(id, 10 * Unit, here), owner, id, 0, 100, isPlayer: player);
        var ships = new List<RegionalShipConfiguration> { Vessel(Ship, Owner, true) };
        var companies = new List<CompanyConfiguration> { new(Owner, 1800 * Unit) };
        if (rival)
        {
            ships.Add(Vessel("other_ship", "other_company", false));
            companies.Add(new CompanyConfiguration("other_company", 1800 * Unit));
        }
        return new RegionalWorldState(Full, ports, start.Routes, ships,
            initialDay: review * config.Opportunities.GenerationIntervalDays, companies: companies,
            industryBlueprints: start.IndustryBlueprints.Values, runIdentity: start.RunIdentity,
            circulation: start.Circulation!.Configuration,
            economy: new ExpandingEconomyConfiguration(economy.MintPortId, economy.SilverPortId,
                economy.Contracts, economy.GoodsReferencePrices, initialExternalCash: purse,
                shipwrightPortId: economy.ShipwrightPortId));
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public void EveryNamedLotNeedsThePurseAndSettlesOnlyAgainstPhysicalCargo(string name, long purse, long reference, long bid, SettlementModel model)
    {
        var review = Array.FindIndex(Orders, b => b.Name == name);
        Assert.True(review >= 0);
        var bill = Orders[review];
        var goods = bill.Materials.Select(m => m.GoodId).ToArray();
        var insufficient = Open(review, bid - 1, goods, model: model).Snapshot();
        Assert.DoesNotContain(insufficient.Opportunities!.Entries, e => e.BillId == bill.Id);
        var world = Open(review, purse, goods, model: model);
        var start = world.Snapshot();
        OpportunitySnapshot Lot() => world.Snapshot().Opportunities!.Entries.Single(e => e.BillId == bill.Id);
        var offer = Lot();
        Assert.Equal(start.Day + bill.Days, offer.DeadlineDay);
        Assert.Equal(start.Ships[Ship].DockedPortId, offer.PortId);
        Assert.Equal(bid, offer.FundingRequired);
        world.AcceptOpportunity(Owner, offer.Id, start);
        Assert.Equal(purse - bid, world.Snapshot().Economy!.ExternalCash);
        long cashPaid = 0, received = 0;
        var shipments = 0;
        foreach (var line in bill.Materials)
        {
            var left = line.Quantity;
            while (left > 0)
            {
                var chunk = Math.Min(10 * Unit, left);
                var before = world.Snapshot();
                Assert.Same(before, world.DeliverContract(Ship, offer.Id, chunk, before).After);
                Assert.Equal(line.GoodId, Lot().GoodId);
                Buy(world, offer.PortId, line.GoodId, chunk);
                var loaded = world.Snapshot();
                cashPaid += before.Companies[Owner].Cash - loaded.Companies[Owner].Cash;
                Assert.Equal(chunk, loaded.Ships[Ship].Cargo[line.GoodId]);
                var delivered = world.DeliverContract(Ship, offer.Id, chunk, loaded).After;
                Assert.Equal(loaded.TotalCash, delivered.TotalCash);
                Assert.Equal(0, delivered.Ports[offer.PortId].Flows.MarketPayouts);
                Assert.Equal(model == SettlementModel.C ? -cashPaid : 0, (long)delivered.NetIssuance);
                Assert.Throws<InvalidOperationException>(() => world.DeliverContract(Ship, offer.Id, chunk, loaded));
                Assert.Same(delivered, world.Snapshot());
                received += (long)Full.GetGood(line.GoodId).Price * chunk;
                Assert.Equal(0, delivered.Ships[Ship].CargoUnits);
                Assert.Equal(before.Ports[offer.PortId].Inventory[line.GoodId],
                    delivered.Ports[offer.PortId].Inventory[line.GoodId]);
                Assert.Equal(bid, Lot().ReservedCash + Lot().PaidCash);
                Assert.Equal(received, delivered.Opportunities!.CumulativeDeliveryPayments);
                if (Lot().Status == OpportunityStatus.Active) Assert.Equal(0, delivered.Opportunities.CumulativeRewards);
                Audit(delivered, start.TotalCash);
                left -= chunk;
                shipments++;
            }
        }
        Assert.Equal(reference, received);
        Assert.Equal(OpportunityStatus.Succeeded, Lot().Status);
        Assert.Equal(0, Lot().ReservedCash);
        var final = world.Snapshot();
        Assert.Equal(bid - reference, final.Opportunities!.CumulativeRewards);
        Assert.Equal(bid, final.Economy!.ExternalNetInflow);
        Assert.Equal(purse - bid, final.Economy.ExternalCash);
        Assert.Equal(start.Companies[Owner].Cash - cashPaid + bid, final.Companies[Owner].Cash);
        Assert.Same(final, world.DeliverContract(Ship, offer.Id, Unit, final).After);
        output.WriteLine("Delivery35=" + JsonConvert.SerializeObject(new { bill.Id, offer.CreatedDay, offer.PortId,
            purse, bid, reference, cashPaid, shipments, balance = final.Economy.ExternalCash, model, residual = (long)(final.TotalCash - start.TotalCash - final.NetIssuance) }));
    }

    [Theory]
    [InlineData("furniture", 5)]
    [InlineData("silver", 2)]
    public void IndependentSellersCompeteForTheSameMarket(string good, int crates)
    {
        foreach (var competing in new[] { false, true })
        {
            var w = Open(0, 1200 * Unit, new[] { good }, rival: true, stock: 7);
            var opening = w.Snapshot();
            var origin = opening.Ships[Ship].DockedPortId!;
            var target = opening.Ports.Keys.First(p => p != origin);
            long Trade(string ship, string port, TradeDirection action, int count)
            {
                var before = w.Snapshot();
                var result = w.ExecuteTrade(ship, port, new TradeCommand(action, good, count * Unit));
                Assert.Equal(TradeOutcome.Traded, result.Trades.Single().Trade.Outcome);
                Audit(result.After, opening.TotalCash);
                return result.After.Ships[ship].Cash - before.Ships[ship].Cash;
            }
            var paid = -Trade(Ship, origin, TradeDirection.Buy, 1);
            var rivalPaid = -Trade("other_ship", origin, TradeDirection.Buy, crates);
            w.Depart("other_ship", target);
            Sail(w, target);
            Assert.Equal(target, w.Snapshot().Ships["other_ship"].DockedPortId);
            long rivalSale = competing ? Trade("other_ship", target, TradeDirection.Sell, crates) : 0;
            var marketStock = w.Snapshot().Ports[target].Inventory[good];
            var net = Trade(Ship, target, TradeDirection.Sell, 1);
            var final = w.Snapshot();
            Assert.Equal(competing ? 0 : crates * Unit, final.Ships["other_ship"].Cargo[good]);
            Assert.Equal(opening.Companies[Owner].Cash - paid + net, final.Companies[Owner].Cash);
            Assert.Equal(opening.Companies["other_company"].Cash - rivalPaid + rivalSale, final.Companies["other_company"].Cash);
            output.WriteLine("Competition35=" + JsonConvert.SerializeObject(new { good, competing, origin, target, final.Day,
                paid, net, rivalPaid, rivalSale, marketStock, rivalHeld = final.Ships["other_ship"].Cargo[good] }));
        }
    }

    [Fact]
    public void CompetingSilverAtTheRoyalHarbourCannotClaimASecondIssuance()
    {
        var port = Create().Snapshot().Economy!.Configuration.MintPortId;
        var world = Open(0, 1200 * Unit, new[] { "silver" }, rival: true, dock: port);
        var start = world.Snapshot();
        // Locate the actual Mint in the stock-controlled layout before any trade.
        port = start.Economy!.Configuration.MintPortId;
        if (start.Ships[Ship].DockedPortId != port)
        {
            world.Depart("other_ship", port);
            Sail(world, port);
        }
        Buy(world, port, "silver", Unit);
        Assert.Equal(TradeOutcome.Traded, world.ExecuteTrade("other_ship", port,
            new TradeCommand(TradeDirection.Buy, "silver", Unit)).Trades.Single().Trade.Outcome);
        world.CommissionMint(Owner);
        for (int i = 0; i < 4; i++) world.AdvanceDay();
        var before = world.Snapshot();
        Assert.Throws<InvalidOperationException>(() => world.MintSilver("other_ship"));
        Assert.Same(before, world.Snapshot());
        var final = world.MintSilver(Ship).After;
        Assert.Equal(120L * Unit, final.Economy!.MintedCurrency);
        Assert.Equal(Unit, final.Ships["other_ship"].Cargo["silver"]);
        Assert.Equal(0, final.Ships[Ship].Cargo["silver"]);
        Assert.Equal(Unit, final.Economy.SilverReserve);
        Audit(final, start.TotalCash);
    }

    [Theory]
    [InlineData("salt", 2)]
    [InlineData("rope", 3)]
    public void DelayingACompetingLotPastTheDeadlineLeavesOnlyEarlierLinesPaid(string good, int crates)
    {
        var index = Array.FindIndex(Orders, b => b.Id == "order_naval_expedition");
        var bill = Orders[index];
        foreach (var delay in new[] { 0, bill.Days + 1 })
        {
            var world = Open(index, 875 * Unit, bill.Materials.Select(l => l.GoodId).ToArray(),
                rival: true, scarce: good, scarceCount: crates);
            var start = world.Snapshot();
            OpportunitySnapshot Lot() => world.Snapshot().Opportunities!.Entries.Single(e =>
                e.BillId == bill.Id && e.CreatedDay == start.Day);
            var entry = Lot();
            world.AcceptOpportunity(Owner, entry.Id);
            var place = entry.PortId;
            var buy = new TradeCommand(TradeDirection.Buy, good, crates * Unit);
            Assert.Equal(TradeOutcome.Traded, world.ExecuteTrade("other_ship", place, buy).Trades.Single().Trade.Outcome);
            long earlier = 0;
            foreach (var line in bill.Materials)
            {
                if (line.GoodId == good)
                {
                    Assert.Equal(TradeOutcome.InsufficientMarketInventory, world.ExecuteTrade(Ship, place, buy).Trades.Single().Trade.Outcome);
                    for (int i = 0; i < delay; i++) world.AdvanceDay();
                    if (delay > 0) break;
                    Assert.Equal(TradeOutcome.Traded, world.ExecuteTrade("other_ship", place,
                        new TradeCommand(TradeDirection.Sell, good, crates * Unit)).Trades.Single().Trade.Outcome);
                }
                Buy(world, place, line.GoodId, line.Quantity);
                world.DeliverContract(Ship, entry.Id, line.Quantity);
                earlier += (long)Full.GetGood(line.GoodId).Price * line.Quantity;
            }
            var final = world.Snapshot();
            var settled = Lot();
            Assert.Equal(delay == 0 ? OpportunityStatus.Succeeded : OpportunityStatus.Failed, settled.Status);
            Assert.Equal(delay == 0 ? 749L * Unit : earlier, settled.PaidCash);
            Assert.Equal(875L * Unit - settled.PaidCash, final.Economy!.ExternalCash);
            Assert.Equal(0, settled.ReservedCash);
            Assert.Equal(delay == 0 ? 0 : crates * Unit, final.Ships["other_ship"].Cargo[good]);
            Audit(final, start.TotalCash);
            output.WriteLine("Delay35=" + JsonConvert.SerializeObject(new { good, crates, delay, start.Day,
                place, settled.PaidCash, final.Economy.ExternalCash, rivalHeld = final.Ships["other_ship"].Cargo[good],
                status = settled.Status.ToString() }));
        }
    }
}
