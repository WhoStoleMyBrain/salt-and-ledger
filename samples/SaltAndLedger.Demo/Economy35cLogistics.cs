using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Linq;
using Newtonsoft.Json;
using SaltAndLedger.Simulation;

// Opt-in, bounded diagnostics. No altered fleet or special order enters a playable scenario.
internal static partial class Economy35cLanes
{
    private const int U = EconomicUnits.QuantityScale;
    private const string Player = WorldIds.PlayerOwnerId, Hull = WorldIds.PlayerShipId;
    private const string Extra = "extra_freighter", Independent = "independent_carrier";

    private sealed record Chain(int Seed, string Ship, string Source, string Target, string Good, string Next);
    private static readonly Chain[] Cases =
    {
        new(7, "merchant_002", "town_002", "town_004", "clay", "town_005"),
        new(42, "merchant_003", "town_006", "town_002", "iron_ore", "town_004")
    };

    internal static int Run(ContentCatalog content, string path, int? requested)
    {
        if (Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any())
            throw new InvalidOperationException("Use an empty directory for a new logistics diagnostic.");
        Directory.CreateDirectory(path);
        var income = requested ?? RunIdentity.DefaultLocalIncomeRate;
        var clock = Stopwatch.StartNew();
        using var process = Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        var binaries = Economy35.Binaries();
        Economy35.Write(Path.Combine(path, "lanes.json"), new
        {
            version = 1, income, defaultsOnly = !requested.HasValue, binaries, content = content.Daily!.Fingerprint,
            generation = WorldGenerationConfiguration.Default.Fingerprint, Cases, start = 0, days = 90,
            charter = RunScenario.MerchantCharter, model = "C", horizon = 10
        });
        foreach (var chain in Cases)
        {
            if (!requested.HasValue)
            {
                // Final play-card verification must enter the real default path.
                var merchant = RunScenario.Create(content, new RunIdentity(null, RunScenario.MerchantCharter, seed: chain.Seed));
                new Trial(content, merchant, chain).Run(path, "merchant", Economy35.SaveHash(merchant));
                if (chain.Seed == 42)
                {
                    var industrial = RunScenario.Create(content, new RunIdentity(null, RunScenario.IndustrialCharter, seed: chain.Seed));
                    new Trial(content, industrial, chain).Run(path, "industrial", Economy35.SaveHash(industrial));
                }
                continue;
            }
            var id = new RunIdentity(null, RunScenario.MerchantCharter, seed: chain.Seed, localIncomeRate: income);
            var baseline = RunScenario.Create(content, id);
            var state = baseline.Snapshot();
            var initial = Economy35.SaveHash(baseline);
            foreach (var arm in new[] { "ordinary", "redirect", "fleet", "split", "merchant" })
            {
                var world = arm == "ordinary" ? baseline : arm is "fleet" or "split"
                    ? AddHull(content, state, chain, arm == "split") : RunScenario.Create(content, id);
                if (arm is "redirect" or "merchant" && Economy35.SaveHash(world) != initial)
                    throw new InvalidOperationException("Different opening before assigned trip.");
                new Trial(content, world, chain).Run(path, arm, initial);
            }
            if (chain.Seed == 42)
            {
                new Trial(content, RunScenario.Create(content, id), chain).Run(path, "fish", initial);
                var factory = RunScenario.Create(content,
                    new RunIdentity(null, RunScenario.IndustrialCharter, seed: chain.Seed, localIncomeRate: income));
                new Trial(content, factory, chain).Run(path, "industrial", Economy35.SaveHash(factory));
            }
        }
        if (requested.HasValue) Economy35.Tailor(content, path, SettlementModel.C, income);
        if (!binaries.SequenceEqual(Economy35.Binaries())) throw new InvalidOperationException("Build changed.");
        Economy35.Write(Path.Combine(path, "cost.json"), new { seconds = clock.Elapsed.TotalSeconds,
            cpu = (process.TotalProcessorTime - cpu).TotalSeconds, process.PeakWorkingSet64 });
        return 0;
    }

    // At D0 these two generated Merchant worlds have no private sites or voyages.
    // Reuse every actual port, opening NPC state, original hull and assignment.
    private static RegionalWorldState AddHull(ContentCatalog content, RegionalWorldSnapshot s, Chain chain, bool split)
    {
        var ship = s.Ships[chain.Ship];
        var owner = s.Companies[ship.OwnerId];
        var npc = owner.Npc!;
        if (s.Day != 0 || s.PrivateFacilities.Count != 0 || s.Ships.Values.Any(h => h.CargoUnits != 0 || h.DockedPortId == null) ||
            s.Ships.Values.Count(h => h.OwnerId == owner.Id) >= s.RunIdentity!.GenerationConfiguration.Npc.MaximumShips)
            throw new InvalidOperationException("Not the expected uncommitted opening with cap room.");
        long share = split ? owner.Cash / 2 : 0;
        var firms = s.Companies.Values.Select(c =>
            new CompanyConfiguration(c.Id, c.Cash - (c.Id == owner.Id ? share : 0), c.Npc)).ToList();
        if (split)
            firms.Add(new CompanyConfiguration(Independent, share, new NpcCompanyState("Independent carrier",
                npc.Profile, npc.HomePortId, npc.DestinationPortId, npc.GoodId, npc.BlueprintId, npc.NextReviewDay,
                personality: npc.Personality, nextStrategyDay: npc.NextStrategyDay, randomState: npc.RandomState)));
        var added = new RegionalShipConfiguration(new ShipConfiguration(Extra, ship.CargoCapacity, ship.DockedPortId!),
            split ? Independent : owner.Id, "Additional carrier", 0, ship.Configuration.Speed, ship.Configuration.Priority);
        var test = new RegionalWorldState(content, s.Ports.Values.Select(p => p.Configuration), s.Routes,
            s.Ships.Values.Select(h => h.Configuration).Append(added), companies: firms,
            industryBlueprints: s.IndustryBlueprints.Values, initialGrantProvenance: s.RunIdentity!.CharterId,
            runIdentity: s.RunIdentity, economy: s.Economy!.Configuration, circulation: s.Circulation!.Configuration);
        var after = test.Snapshot();
        static string Markets(RegionalWorldSnapshot opening) => JsonConvert.SerializeObject(opening.Ports.Values
            .Select(p => new { p.Id, p.Inventory, p.MarketCash, p.City, p.Facilities, p.Consumption }));
        if (after.TotalCash != s.TotalCash || after.Ships.Count != s.Ships.Count + 1 ||
            after.Companies.Values.Sum(c => c.Cash) != s.Companies.Values.Sum(c => c.Cash) ||
            Markets(after) != Markets(s) ||
            JsonConvert.SerializeObject(after.Opportunities) != JsonConvert.SerializeObject(s.Opportunities))
            throw new InvalidOperationException("Hull intervention changed the local economy.");
        return test;
    }

    private sealed partial class Trial
    {
        private readonly Chain chain;
        private readonly RegionalWorldState world;
        private readonly Economy35Metrics audit;
        private readonly ContentCatalog content;
        private readonly List<object> commands = new(), trades = new(), departures = new(), days = new(), offers = new();
        private readonly Dictionary<string, Utilization> utilization = new();
        private RegionalWorldSnapshot S => world.Snapshot();
        private long Day => S.Day;
        private int checkedSales;
        private long released = -1;

        internal Trial(ContentCatalog catalog, RegionalWorldState world, Chain chain)
        {
            this.world = world;
            this.chain = chain;
            content = catalog;
            audit = new Economy35Metrics(catalog, S, -1);
        }

        private object Accounts() => S.Companies.Values.Select(c =>
        {
            var a = S.Accounting.Companies[c.Id];
            return new
            {
                c.Id, c.Cash, value = S.CompanyValue(c.Id).Total, a.SalesRevenue, a.CostOfGoodsSold,
                a.InventoryPurchases, a.FeesPaid, a.WagesPaid, a.OperatingSurplusAfterExpenses, a.HeldInventoryCost,
                reserve = c.Npc?.OperatingReserve(S.RunIdentity!.GenerationConfiguration.Npc),
                ships = S.Ships.Values.Where(h => h.OwnerId == c.Id).Select(h => new
                {
                    h.Id, h.DockedPortId, h.DestinationPortId, h.CargoCapacity, h.Configuration.Speed,
                    cargo = h.Cargo.Where(g => g.Value > 0).ToArray()
                }).ToArray()
            };
        }).ToArray();

        internal void Run(string path, string arm, string control)
        {
            var file = Path.Combine(path, chain.Seed + "-" + arm + ".json");
            var opening = Accounts();
            try
            {
                if (arm == "redirect") Supply(chain.Ship);
                if (arm == "merchant" && chain.Seed == 7) Supply(Hull);
                if (arm == "merchant" && chain.Seed == 42)
                {
                    var policy = new Economy35Policy("merchant", content, true);
                    while (Day < 90) { policy.Act(world, Observe); Advance(); }
                }
                if (arm == "fish") Fish();
                if (arm == "industrial") Industrial();
                while (Day < 90) Advance();
                audit.Record(S);
                foreach (var u in utilization.Values)
                    if (u.Loaded + u.Empty + u.Docked != u.Capacity || u.Occupied > u.Loaded)
                        throw new InvalidOperationException("Unreconciled slot-days.");
                Economy35.Write(file, new
                {
                    arm, chain.Seed, control, end = Day, opening, closing = Accounts(), checkedSales, released,
                    utilization, commands, trades, departures, days, offers,
                    final = arm is "fleet" or "split" ? null : Economy35.SaveHash(world)
                });
                Console.WriteLine($"Lanes {chain.Seed} {arm} D{Day} checked {checkedSales} itinerary sales");
            }
            catch (Exception ex)
            {
                Economy35.Write(file + ".error", new { arm, Day, S.Revision, error = ex.ToString(), commands,
                    last = days.TakeLast(3), orders = trades.TakeLast(8) });
                throw;
            }
        }
    }
}
