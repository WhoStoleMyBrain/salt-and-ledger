using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;

internal static partial class Economy35
{
    internal static readonly int[] Panel = new[] { -734282136, -42, 42, 99 }
        .Concat(Enumerable.Range(1, 97).Where(i => i != 42)).ToArray();
    private static readonly int[] Checkpoints = { 7, 30, 60, 90, 140, 180, 360, 365, 500, 540, 660, 720 };
    internal static string Hash(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    private static string Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));
    internal static string SaveHash(RegionalWorldState w) => Hash(WorldSaveCodec.Save(w));
    private static string ToolVersion(string command, string args)
    {
        using var git = Process.Start(new ProcessStartInfo(command, args) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
        string result = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        return git.ExitCode == 0 ? result.TrimEnd() : "unknown";
    }
    internal static void Write(string file, object value)
    {
        File.WriteAllText(file + ".part", JsonConvert.SerializeObject(value));
        File.Move(file + ".part", file, true);
    }

    internal static int Run(ContentCatalog content, string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        string Option(string key, string fallback)
        {
            var i = Array.IndexOf(args, "--" + key);
            if (i < 0) return fallback;
            if (i + 1 == args.Length || string.IsNullOrEmpty(args[i + 1]) || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException("Expected a value after --" + key);
            return args[i + 1];
        }
        var suite = Option("suite", "baseline");
        var legacyFixture = suite is "investigate" or "tailor" or "shocks";
        var choice = Option("model", legacyFixture ? "A" : "C").ToUpperInvariant();
        if (choice is not ("A" or "B" or "C")) throw new ArgumentException("Expected settlement policy A, B or C.");
        var model = Enum.Parse<SettlementModel>(choice);
        var panel = suite is "income" or "confirm";
        var historical = legacyFixture || suite is "focus" or "panel" or "legacy" or "access" or "all";
        var rate = Option("income", "");
        if (args.Count(x => x == "--income") > 1 || rate != "" && (model != SettlementModel.C || historical))
            throw new ArgumentException("Only a new Model C run can override income.");
        if (suite == "lanes" && model != SettlementModel.C)
            throw new ArgumentException("The logistics study requires Model C.");
        if (panel && rate == "")
            throw new ArgumentException("Specify --income C0, C1, C2, C3 or C4.");
        int? requested = rate.ToUpperInvariant() switch
        {
            "C0" => 0, "C1" => 800, "C2" => 1200, "C3" => 1600, "C4" => 2000,
            "" => historical || model != SettlementModel.C ? 0 : null,
            _ => throw new ArgumentException("Expected --income C0, C1, C2, C3 or C4.")
        };
        var income = requested ?? RunIdentity.DefaultLocalIncomeRate;
        var horizon = int.Parse(Option("horizon", "10"));
        if ((legacyFixture && model != SettlementModel.A || horizon != 10 &&
            (historical || panel || suite is "campaign" or "lanes")))
            throw new ArgumentException("Historical fixtures require A. Fixed comparisons require horizon 10.");
        var root = Option("out", "work/economy-35c/" + choice + "/" + suite + "/" + income);
        if (suite == "lanes") return Economy35cLanes.Run(content.ForExpandingEconomy(), root, requested);
        if (suite is "focus" or "campaign")
        {
            Directory.CreateDirectory(root);
            var elapsed = Stopwatch.StartNew();
            using var self = Process.GetCurrentProcess();
            var cpuAtStart = self.TotalProcessorTime;
            Write(Path.Combine(root, "study.json"), new { suite, model = choice, horizon, income, IncomeVersion = income > 0 ? 1 : 0, Command = args,
                binaries = Binaries(), content = Hash(File.ReadAllBytes("data/content.json")),
                full = WorldGenerationConfiguration.Default.Fingerprint, schema = model == SettlementModel.A ? 12 : WorldSaveCodec.SchemaVersion });
            var code = suite == "focus" ? Focus(content.ForExpandingEconomy(), root, model) :
                Campaign(content.ForExpandingEconomy(), root, model, requested);
            Write(Path.Combine(root, "cost.json"), new { code, Seconds = elapsed.Elapsed.TotalSeconds,
                CpuSeconds = (self.TotalProcessorTime - cpuAtStart).TotalSeconds, self.PeakWorkingSet64 });
            return code;
        }
        if (suite == "tailor") { Directory.CreateDirectory(root); Tailor(content.ForExpandingEconomy(), root); return 0; }
        if (suite == "investigate") return Investigate(content.ForExpandingEconomy(), root);
        if (suite == "shocks") return Shocks(content.ForExpandingEconomy(), root);
        var research = panel || args.Contains("--research") || suite is "access" or "panel";
        if (!panel && suite != "panel" && suite != "access" && suite != "legacy" && suite != "baseline" && suite != "all" && suite != "matched")
            throw new ArgumentException("Expected baseline, income, confirm, lanes, panel, focus, all, matched, access, legacy, investigate, tailor, shocks or campaign.");
        var days = int.Parse(Option("days", "720"));
        var degree = int.Parse(Option("workers", "4"));
        var trace = int.Parse(Option("trace", "-1"));
        var charter = Option("charter", RunScenario.MerchantCharter);
        var difficulty = Enum.Parse<RunDifficulty>(Option("ascension", "0"));
        var pricing = Enum.Parse<LivingPricingMode>(Option("pricing", "StockOnly"), true);
        var shard = Option("shard", "0/1").Split('/').Select(int.Parse).ToArray();
        if (Panel.Distinct().Count() != 100 || days < 1 || days > 10000 || degree < 1 || degree > 32 ||
            shard.Length != 2 || shard[0] < 0 || shard[0] >= shard[1]) throw new ArgumentException("Invalid panel options.");
        var selected = Option("seeds", Option("seed", ""));
        if (panel && (days != 720 || charter != RunScenario.MerchantCharter || difficulty != RunDifficulty.Normal ||
            pricing != LivingPricingMode.StockOnly || Option("policy", "neutral") != "neutral" ||
            Option("profile", "full") != "full" || selected != ""))
            throw new ArgumentException("Fixed income comparison requires the unmodified Sandbox roster and settings.");
        var seeds = suite == "confirm" ? Enumerable.Range(101, 10).ToArray() : selected == "" ? Panel.Take(suite == "baseline" || suite == "all" || suite == "panel" && model == SettlementModel.C ? 100 : 10).ToArray() :
            selected.Split(',').Select(int.Parse).ToArray();
        if (seeds.Distinct().Count() != seeds.Length) throw new ArgumentException("Duplicate seeds.");
        var cases = new List<(int Seed, string Profile, string Policy)>();
        foreach (var seed in seeds)
        {
            if (suite == "access" || suite == "legacy")
            {
                foreach (var strategy in suite == "access" ? new[] { "local", "deficit", "fullbill" } :
                    new[] { "specialist", "integrated", "value" }) cases.Add((seed, "full", strategy));
            }
            else if (suite == "panel" && model != SettlementModel.C)
            {
                cases.Add((seed, "full", "neutral"));
                cases.Add((seed, "full", "merchant"));
            }
            else if (suite == "all" || suite == "panel")
            {
                cases.Add((seed, "full", "neutral"));
                if (Panel.Take(10).Contains(seed))
                {
                    cases.Add((seed, "core", "neutral"));
                    foreach (var strategy in new[] { "merchant", "specialist", "integrated", "value" }) cases.Add((seed, "full", strategy));
                }
            }
            else cases.Add((seed, Option("profile", "full"), Option("policy", "neutral")));
        }
        if (suite == "legacy" && research) throw new ArgumentException("Legacy requires the original policies.");
        if (cases.Any(c => c.Profile != "core" && c.Profile != "full" ||
            !new[] { "neutral", "merchant", "specialist", "integrated", "value", "local", "deficit", "fullbill" }.Contains(c.Policy))) throw new ArgumentException("Unknown policy/profile.");
        Directory.CreateDirectory(root);
        var source = ToolVersion("git", "rev-parse HEAD");
        var binaries = Binaries();
        var core = WorldGenerationConfiguration.Core;
        var full = WorldGenerationConfiguration.Default;
        var contract = new { Version = 4, suite, model = choice, horizon, income, IncomeVersion = income > 0 ? 1 : 0, schema = model == SettlementModel.A ? 12 : WorldSaveCodec.SchemaVersion, research, source, binaries, charter, difficulty, pricing, days,
            Trace = trace, Replay = args.Contains("--replay"), Shards = shard[1],
            Core = core.Fingerprint, Full = full.Fingerprint, Catalog = content.ForExpandingEconomy().Daily!.Fingerprint,
            RawContent = Hash(File.ReadAllBytes("data/content.json")), Checkpoints };
        var key = Hash(JsonConvert.SerializeObject(contract));
        var manifest = new { contract, key, Command = args, SDK = ToolVersion("dotnet", "--version"),
            SourceFiles = SourceFiles(),
            Platform = Environment.OSVersion.ToString(), Runtime = Environment.Version.ToString(), Cases = cases.Select(x => new { x.Seed, x.Profile, x.Policy }) };
        var manifestPath = Path.Combine(root, "manifest-" + shard[0] + ".json");
        if (panel && File.Exists(manifestPath) && !args.Contains("--resume"))
            throw new InvalidOperationException("Use a fresh output directory or --resume.");
        if (args.Contains("--resume") && !File.Exists(manifestPath) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new InvalidOperationException("Resume requires the original manifest in a nonempty directory.");
        if (args.Contains("--resume") && File.Exists(manifestPath))
        {
            var prior = ReadResume(manifestPath);
            if ((string?)prior["key"] != key || !JToken.DeepEquals(prior["contract"], JObject.FromObject(contract)) ||
                !JToken.DeepEquals(prior["Cases"], JArray.FromObject(manifest.Cases)))
                throw new InvalidOperationException("Resume requires the original build, settings and ordered cases. Use a separate output directory.");
        }
        else Write(manifestPath, manifest);
        var timer = Stopwatch.StartNew();
        var process = Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        string CasePath((int Seed, string Profile, string Policy) c) =>
            Path.Combine(root, $"{c.Profile}-{c.Policy}-{c.Seed}.json");
        var batch = cases.Where((_, i) => i % shard[1] == shard[0]).ToArray();
        var finished = new HashSet<string>(StringComparer.Ordinal);
        // Check every existing row before any worker can replace a partial result.
        if (args.Contains("--resume"))
        {
            foreach (var c in batch)
            {
                var path = CasePath(c);
                if (!File.Exists(path)) continue;
                var catalog = c.Profile == "core" ? content.ForCore() : content.ForExpandingEconomy();
                var policy = new Economy35Policy(c.Policy, catalog, research);
                var old = ReadResume(path);
                if ((string?)old["key"] != key || (int?)old["income"] != income || (string?)old["model"] != choice ||
                    (int?)old["Seed"] != c.Seed || (string?)old["PolicyVersion"] != policy.Version ||
                    (string?)old["Profile"] != c.Profile || (string?)old["Policy"] != c.Policy)
                    throw new InvalidOperationException("Resume inputs changed for " + path);
                if (old["Error"]?.Type == JTokenType.Null && (int?)old["Days"] == days &&
                    old["Final"]?.Type == JTokenType.String && old["Metrics"]?["Checks"]?.Last?["Day"]?.Value<int>() == days)
                    finished.Add(path);
            }
        }
        int completed = finished.Count, failures = 0;
        Parallel.ForEach(batch, new ParallelOptions { MaxDegreeOfParallelism = degree }, c =>
        {
            var path = CasePath(c);
            if (finished.Contains(path)) return;
            var catalog = c.Profile == "core" ? content.ForCore() : content.ForExpandingEconomy();
            var policy = new Economy35Policy(c.Policy, catalog, research);
            RegionalWorldState? world = null;
            Economy35Metrics? metrics = null;
            string? error = null, initial = null, final = null, signature = null, physical = null, close = null;
            object? quality = null, late = null, failure = null;
            var configuration = c.Profile == "core" ? core : full;
            try
            {
                var identity = new RunIdentity(null, charter, seed: c.Seed, difficulty: difficulty,
                    livingPricingMode: pricing, generationConfiguration: configuration, model: model, replenishmentDays: horizon, localIncomeRate: requested);
                var g = ExpandingEconomyGeneration.Generate(c.Seed, pricingMode: pricing, economicRulesVersion: 1,
                    configuration: configuration, content: catalog);
                signature = g.Signature;
                quality = g.Quality;
                world = RunScenario.Create(catalog, identity);
                var opening = world.Snapshot();
                initial = SaveHash(world);
                physical = Comparable(WorldSaveCodec.Save(world));
                metrics = new Economy35Metrics(catalog, opening, trace, model == SettlementModel.C && !historical);
                policy.SalesRefused = metrics.Trade.RefusedPlayer;
                for (int day = 1; day <= days; day++)
                {
                    if (historical && day == 501 && c.Policy == "neutral" && c.Profile == "full" && c.Seed == 42)
                        late = LateInvestment(catalog, world, days);
                    policy.Act(world, metrics.Observe);
                    var result = world.AdvanceDay();
                    if (result.After.TotalCash != opening.TotalCash + result.After.Economy!.MintedCurrency + result.After.NetIssuance)
                        throw new InvalidOperationException("Nonzero all-account residual.");
                    metrics.Observe(result);
                    if (Checkpoints.Contains(day) || day == days) metrics.Record(result.After);
                }
                var save = WorldSaveCodec.Save(world);
                final = Hash(save);
                close = Comparable(save);
                if (WorldSaveCodec.Save(WorldSaveCodec.Load(catalog, save)) != save)
                    throw new InvalidOperationException("Final save round-trip differs.");
                if (args.Contains("--replay"))
                {
                    var duplicate = RunScenario.Create(catalog, identity, true);
                    var replay = new Economy35Policy(c.Policy, catalog, research);
                    for (int d = 0; d < days; d++)
                    {
                        if (d == days / 2) duplicate = WorldSaveCodec.Load(catalog, WorldSaveCodec.Save(duplicate));
                        replay.Act(duplicate, _ => { });
                        duplicate.AdvanceDay();
                    }
                    if (final != SaveHash(duplicate)) throw new InvalidOperationException("Uninstrumented replay diverged.");
                }
            }
            catch (Exception e)
            {
                error = e.ToString();
                var last = world?.Snapshot();
                failure = new { Day = last?.Day, Revision = last?.Revision, TraceFrom = Math.Max(1L, (last?.Day ?? 0L) - 6),
                    Recent = metrics?.FailureTrace() };
                Interlocked.Increment(ref failures);
            }
            var row = new { key, model = choice, income, physical, close, c.Seed, c.Profile, c.Policy, Days = world?.Snapshot().Day ?? 0,
                Initial = initial, Final = final, Signature = signature, Quality = quality, Error = error, Late = late, Failure = failure,
                PolicyVersion = policy.Version, Procurement = policy.History, Strategy = new { policy.Reviews, policy.MissingMaterials, policy.Unaffordable, policy.Idle, policy.NoBuyer,
                    policy.Moves, policy.TargetLoads, policy.Entries, policy.FirstBuild, policy.FirstProfit, policy.Recovery },
                Metrics = metrics };
            Write(path, row);
            Console.WriteLine($"{Interlocked.Increment(ref completed)}/{cases.Count} {c.Profile} {c.Policy} {c.Seed} D{row.Days} {error ?? final}");
        });
        Write(Path.Combine(root, "performance-" + shard[0] + ".json"), new { completed, failures, degree,
            Seconds = timer.Elapsed.TotalSeconds, CpuSeconds = (process.TotalProcessorTime - cpu).TotalSeconds, process.PeakWorkingSet64 });
        if (contract.RawContent != Hash(File.ReadAllBytes("data/content.json")) ||
            full.Fingerprint != WorldGenerationConfiguration.Parse(File.ReadAllText("data/world-generation.default.json")).Fingerprint)
            throw new InvalidOperationException("Content or configuration changed during run.");
        return failures == 0 ? 0 : 1;
    }

    private static JObject ReadResume(string path)
    {
        try { return JObject.Parse(File.ReadAllText(path)); }
        catch (JsonException ex) { throw new InvalidOperationException("Invalid resume JSON in " + path, ex); }
    }

    internal static string[] Binaries() => new[] { typeof(RegionalWorldState), typeof(Economy35) }
        .Select(t => Hash(File.ReadAllBytes(t.Assembly.Location))).ToArray();

    private static Dictionary<string, string> SourceFiles() =>
        ToolVersion("git", "ls-files -co --exclude-standard -- src samples data")
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(File.Exists).OrderBy(f => f, StringComparer.Ordinal).ToDictionary(f => f, f => Hash(File.ReadAllBytes(f)));

    // Compare every mutable economic field, including pending choices and random streams.
    // The generation signature separately identifies immutable geography and endowments.
    private static string Comparable(string save)
    {
        var state = JObject.Parse(save);
        foreach (var k in new[] { "SchemaVersion", "ConfigurationFingerprint", "StateFingerprint" })
            state.Remove(k);
        foreach (var k in new[] { "Model", "ReplenishmentDays", "SettlementVersion", "LocalIncomeRate", "IncomeVersion" })
            ((JObject)state["Identity"]!).Remove(k);
        foreach (var p in state["Ports"]!.Cast<JObject>()) p.Remove("Flows");
        return Hash(state.ToString(Formatting.None));
    }

    private static int Campaign(ContentCatalog content, string root, SettlementModel model, int? requested)
    {
        Directory.CreateDirectory(root);
        var launches = from charter in new[] { RunScenario.MerchantCharter, RunScenario.IndustrialCharter, RunScenario.IndependentCharter }
                       from difficulty in new[] { RunDifficulty.Normal, RunDifficulty.SlowFoundations }
                       from pricing in new[] { LivingPricingMode.StockOnly, LivingPricingMode.Coverage }
                       select (charter, difficulty, pricing);
        var results = launches.AsParallel().AsOrdered().WithDegreeOfParallelism(3).Select(c =>
        {
            var draft = GrandCommissionDraft.Generate(42);
            var choices = draft.Rounds.Select(r => r.Offers.First().Id).ToArray();
            var identity = new RunIdentity(GrandCommission.ChallengeId, c.charter, seed: 42, difficulty: c.difficulty,
                livingPricingMode: c.pricing, commission: draft.Resolve(choices), model: model, localIncomeRate: requested);
            string? error = null, final = null;
            long day = 0;
            try
            {
                var world = RunScenario.Create(content, identity);
                while (world.Snapshot().Challenge!.Status == ChallengeStatus.Active)
                {
                    if (day > 720) throw new InvalidOperationException("Commission deadline passed without resolution.");
                    day = world.AdvanceDay().After.Day;
                    if (day == 28 || day == 719)
                        world = WorldSaveCodec.Load(content, WorldSaveCodec.Save(world));
                }
                var frozen = world.Snapshot();
                if (day != 720 || frozen.Challenge!.Status != ChallengeStatus.Failed)
                    throw new InvalidOperationException("Passive campaign should fail on the deadline.");
                try { world.AdvanceDay(); }
                catch (InvalidOperationException) when (ReferenceEquals(frozen, world.Snapshot()))
                {
                    final = SaveHash(world);
                }
                if (final == null || SaveHash(WorldSaveCodec.Load(content, WorldSaveCodec.Save(world))) != final)
                    throw new InvalidOperationException("The terminal state did not freeze and reload exactly.");
            }
            catch (Exception ex) { error = ex.Message; }
            return new { identity.ComparisonGroup, choices, day, final, error };
        }).ToArray();
        Write(Path.Combine(root, "campaign.json"), results);
        foreach (var r in results) Console.WriteLine($"{r.ComparisonGroup} D{r.day} {r.error ?? r.final}");
        return results.All(r => r.error == null) ? 0 : 1;
    }

    private static object LateInvestment(ContentCatalog catalog, RegionalWorldState control, int days)
    {
        var world = WorldSaveCodec.Load(catalog, WorldSaveCodec.Save(control));
        const string owner = Economy35Policy.Player;
        var w = world.Snapshot();
        var site = (from b in w.IndustryBlueprints.Values from p in b.EligiblePortIds
                    let bill = w.PreviewBill(owner, p, b.Id)
                    where bill.Available && bill.Payment <= w.Companies[owner].Cash
                    orderby bill.Payment, b.Id, p select (b, p, bill)).FirstOrDefault();
        if (site.b == null) return new { Feasible = false, Day = 500 };
        world.ConstructFacility(owner, site.p, site.b.Id, "late_investment", w);
        var r = catalog.GetRecipe(site.b.RecipeId);
        world.ConfigureWarehouse(owner, site.p, new WarehousePolicy(0,
            r.Inputs.Select(i => new WarehouseCommodityRule(i.GoodId, true, i.Quantity, 0, false, 0, 0))
            .Concat(r.Outputs.Select(o => new WarehouseCommodityRule(o.GoodId, false, 0, 0, true, 0, 0)))));
        long? recovery = null;
        while (world.Snapshot().Day < days)
        {
            var next = world.AdvanceDay().After;
            if (next.Companies[owner].Cash >= w.Companies[owner].Cash) recovery ??= next.Day;
        }
        var account = world.Snapshot().Accounting.Companies[owner];
        return new { Feasible = true, site.p, site.b.Id, site.bill.Payment, recovery, account.WagesPaid,
            account.SalesRevenue, account.FeesPaid, account.InventoryPurchases, account.OperatingSurplusAfterExpenses,
            Value = world.Snapshot().CompanyValue(owner), final = SaveHash(world) };
    }
}
