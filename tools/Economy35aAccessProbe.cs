// Diagnostic host for the two seed-42 access policies. No scripted ship commands.
// The frozen Demo assembly supplies the actual policy implementation.
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;

const string ship = WorldIds.PlayerShipId, owner = WorldIds.PlayerOwnerId;
const string origin = "town_001", target = "town_004", processor = "town_006", good = "planks";
const int unit = EconomicUnits.QuantityScale;
var files = args[0];
var catalog = ContentLoader.Load(File.ReadAllText("data/content.json")).ForExpandingEconomy();
var policyType = Assembly.Load("SaltAndLedger.Demo").GetType("Economy35Policy", true)!;
var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
var results = new List<object>();
var detours = new List<object>();

static string SaveHash(RegionalWorldState world) =>
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(WorldSaveCodec.Save(world))));

static long Price(RegionalWorldSnapshot s, string port, string id, TradeDirection side, int quantity)
{
    var market = s.Ports[port];
    return market.Quotes[id].Pricing!.Quote(side, market.Inventory[id], quantity).TotalAmount;
}

object View(RegionalWorldSnapshot s)
{
    var src = s.Ports[origin];
    var dest = s.Ports[target];
    var mill = s.Ports[processor];
    var boat = s.Ships[ship];
    var b = s.IndustryBlueprints.Values.Single(x => x.BuildingId == "lumber_camp");
    var bill = s.PreviewBill(owner, target, b.Id);
    var wage = (long)decimal.Ceiling(catalog.GetBuilding(b.BuildingId).Workers *
        catalog.Daily!.Labour["base_wage"] * unit * s.Towns[target].NextFactor / RecipeWork.Day);
    var maximum = s.MaximumTradeQuantity(ship, origin, TradeDirection.Buy, good);
    return new {
        s.Day, boat.DockedPortId, boat.DestinationPortId, boat.RemainingTravelDays, boat.Cash,
        boat.CargoUnits, free = boat.CargoCapacity - boat.CargoUnits, maximum,
        sourceStock = src.Inventory[good], sourceMoney = src.MarketCash,
        targetStock = dest.Inventory[good], targetMoney = dest.MarketCash, tools = dest.Inventory["tools"],
        reserve = bill.Payment + wage, bill.Available,
        askThree = src.Inventory[good] >= 3 * unit ? (long?)Price(s, origin, good, TradeDirection.Buy, 3 * unit) : null,
        askFour = src.Inventory[good] >= 4 * unit ? (long?)Price(s, origin, good, TradeDirection.Buy, 4 * unit) : null,
        grossThree = Price(s, target, good, TradeDirection.Sell, 3 * unit),
        grossFour = Price(s, target, good, TradeDirection.Sell, 4 * unit),
        buyerCratesThroughFour = Enumerable.Range(1,4).Count(i => Price(s, target, good, TradeDirection.Sell, i * unit) <= dest.MarketCash),
        millCash = mill.MarketCash, millLogs = mill.Inventory["logs"],
        grossOneLog = Price(s, processor, "logs", TradeDirection.Sell, unit),
        PlanksByPort = s.Ports.ToDictionary(p => p.Key, p => p.Value.Inventory[good])
    };
}

// Separate scripted sensitivity only. Start from exactly the measured D77 dock,
// load the same three crates, try one extra supplier and attempt one immediate sale.
object Detour(RegionalWorldState original, string port)
{
    var clone = WorldSaveCodec.Load(catalog, WorldSaveCodec.Save(original));
    var legs = new List<object>();
    var purchases = new List<object>();
    void Sail(string destination)
    {
        var before = clone.Snapshot();
        clone.Depart(ship, destination);
        while (clone.Snapshot().Ships[ship].DockedPortId == null)
        {
            if (clone.Snapshot().Day > before.Day + 100) throw new Exception("Path bound");
            clone.AdvanceDay();
        }
        legs.Add(new { before.Day, destination, arrival = clone.Snapshot().Day });
    }
    void Load(int request)
    {
        var s = clone.Snapshot();
        var where = s.Ships[ship].DockedPortId!;
        var amount = Math.Min(request,s.MaximumTradeQuantity(ship,where,TradeDirection.Buy,good));
        if (amount > 0) clone.ExecuteTrade(ship,where,new TradeCommand(TradeDirection.Buy,good,amount),s);
        var cash = clone.Snapshot().Companies[owner].Cash;
        if (clone.Snapshot().Ships[ship].Cargo[good] - s.Ships[ship].Cargo[good] != amount)
            throw new Exception("Physical loading differs");
        purchases.Add(new { s.Day, where, available = s.Ports[where].Inventory[good], amount,
            cost = s.Companies[owner].Cash - cash });
    }
    Load(3 * unit);
    Sail(port);
    Load(unit);
    Sail(target);
    var arrival = clone.Snapshot();
    var cargo = arrival.Ships[ship].Cargo[good];
    var sold = arrival.MaximumTradeQuantity(ship,target,TradeDirection.Sell,good);
    if (sold > 0) clone.ExecuteTrade(ship,target,new TradeCommand(TradeDirection.Sell,good,sold),arrival);
    var end = clone.Snapshot();
    if (cargo - end.Ships[ship].Cargo[good] != sold) throw new Exception("Physical unloading differs");
    var site = end.IndustryBlueprints.Values.Single(x => x.BuildingId == "lumber_camp");
    var bill = end.PreviewBill(owner,target,site.Id);
    return new { port, legs, purchases, cashBeforeSale = arrival.Ports[target].MarketCash,
        requestedGross = Price(arrival,target,good,TradeDirection.Sell,cargo), cargo, sold,
        net = end.Companies[owner].Cash - arrival.Companies[owner].Cash, planks = end.Ports[target].Inventory[good],
        bill.Available, bill.Payment, canPay = bill.Available && bill.Payment <= end.Companies[owner].Cash };
}

foreach (var arm in new[] { "deficit", "fullbill" })
{
    var measured = JObject.Parse(File.ReadAllText(Path.Combine(files, $"full-{arm}-42.json")));
    var policy = Activator.CreateInstance(policyType, flags, null, new object[] { arm, catalog, true }, null)!;
    var act = policyType.GetMethod("Act", flags)!.CreateDelegate<Action<RegionalWorldState,Action<RegionalResult>>>(policy);
    var world = RunScenario.Create(catalog, new RunIdentity(null, RunScenario.MerchantCharter,
        seed: 42, livingPricingMode: LivingPricingMode.StockOnly));
    var initial = SaveHash(world);
    if ((string)measured["Initial"]! != initial) throw new Exception("Opening differs");
    var checks = new List<object>();
    var views = new List<object>();
    var changes = new List<object>();
    var nextStock = new Dictionary<string, long>();
    var shipTime = world.Snapshot().GetPath(origin, target, world.Snapshot().Ships[ship].Configuration.Speed).DurationDays;
    int peakAfter90 = 0;
    for (var day = 0; day <= 720; day++)
    {
        var s = world.Snapshot();
        if (day == 90 || day == 180)
        {
            var c = measured["Metrics"]!["Checks"]!.Single(x => (int)x["Day"]! == day);
            var held = s.Ships.Values.Sum(v => v.Cargo[good]);
            var market = s.Ports.Values.Sum(v => v.Inventory[good]);
            var cash = s.Companies[owner].Cash;
            if (market != (int)c["Goods"]![good]!["Market"]! || held != (int)c["Goods"]![good]!["Cargo"]! ||
                cash != (long)c["Companies"]!.Single(x => (string)x["Id"]! == owner)["Cash"]! ||
                c["Towns"]!.Any(t => (long)t["MarketCash"]! != s.Ports[(string)t["Id"]!].MarketCash))
                throw new Exception("Checkpoint differs");
            checks.Add(new { day, market, held, cash });
        }
        if (day == 720) break;
        if (day >= 91)
        {
            peakAfter90 = Math.Max(peakAfter90,s.Ports[target].Inventory[good]);
            foreach (var p in s.Ports.Values)
                if (p.Id != target && p.Inventory[good] >= unit) nextStock.TryAdd(p.Id,day);
        }
        if (day == 77 && arm == "fullbill")
        {
            foreach (var p in s.Ports.Values.Where(p => p.Id != target && p.Id != origin && p.Inventory[good] >= unit))
                detours.Add(Detour(world,p.Id));
        }
        if (day is 64 or 77 or 80 or 90 or 96 or 103 or 109 or 112 or 116 or 122 or 128 or 180)
            views.Add(View(s));
        act(world, _ => { });
        var after = world.Snapshot();
        if (day is 77 or 90) views.Add(View(after));
        var step = world.AdvanceDay();
        if (day < 64 || day >= 180) continue;
        foreach (var p in new[] { origin, target, processor, "town_008" })
        {
            var from = after.Ports[p].Inventory[good];
            var to = step.After.Ports[p].Inventory[good];
            var actors = step.EconomicEvents.Where(e => e.PortId == p && e.GoodId == good)
                .Select(e => new { e.CompanyId, kind = e.Kind.ToString(), e.Quantity, e.CashTotal }).ToArray();
            var publicWork = step.Production.Where(x => x.PortId == p)
                .SelectMany(x => x.Changes.Where(i => i.GoodId == good).Select(i => new { x.RecipeId, i.Delta })).ToArray();
            var local = step.Consumption.Where(x => x.PortId == p && x.GoodId == good && x.ConsumedQuantity > 0)
                .Select(x => new { kind = x.Kind.ToString(), x.ConsumedQuantity, x.Payment }).ToArray();
            if (to != from || actors.Length > 0 || publicWork.Length > 0)
                changes.Add(new { fromDay = day, toDay = day + 1, p, from, to, actors, publicWork, local });
        }
    }
    var final = SaveHash(world);
    var actions = JToken.FromObject(policyType.GetProperty("History", flags)!.GetValue(policy)!);
    if (final != (string)measured["Final"]! || !JToken.DeepEquals(actions, measured["Procurement"]))
        throw new Exception("Action history or save differs");
    results.Add(new { arm, initial, final, equalHistoryCount = actions.Count(), checks, shipTime,
        nextStock, peakAfter90, views, changes, detours });
}
File.WriteAllText(args[1], JsonConvert.SerializeObject(results));
