using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SaltAndLedger.Simulation;

internal static class AdaptiveReport
{
    internal static int Run(ContentCatalog content, string[] args)
    {
        string? save = null;
        var configuration = WorldGenerationConfiguration.Default;
        var seed = 42;
        int? days = null;
        var used = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < args.Length; index += 2)
        {
            var option = args[index];
            if (!used.Add(option) || index + 1 == args.Length)
                throw new ArgumentException("Expected one value for each adaptive report option.");
            var value = args[index + 1];
            switch (option)
            {
                case "--save": save = File.ReadAllText(value); break;
                case "--config": configuration = WorldGenerationConfiguration.Parse(File.ReadAllText(value)); break;
                case "--seed":
                    if (!SeededArchipelago.TryParseSeed(value, out seed)) throw new ArgumentException("--seed requires an ASCII int32.");
                    break;
                case "--days":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count < 0 || count > 10000)
                        throw new ArgumentException("--days must be between 0 and 10000.");
                    days = count;
                    break;
                default: throw new ArgumentException("Unknown adaptive report option " + option + ".");
            }
        }
        if (save != null && (used.Contains("--seed") || used.Contains("--config")))
            throw new ArgumentException("The save supplies its own seed and configuration.");
        var world = save == null
            ? RunScenario.Create(content, new RunIdentity(null, RunScenario.MerchantCharter, seed: seed,
                generationConfiguration: configuration))
            : WorldSaveCodec.Load(content, save);
        var horizon = days ?? (save == null ? 90 : 0);
        for (var day = 0; day < horizon &&
            (world.Snapshot().Challenge?.Status ?? ChallengeStatus.Active) == ChallengeStatus.Active; day++)
            world.AdvanceDay();
        // The input save, if supplied, remains on disk untouched.
        Console.WriteLine(RunDiagnosticReport.Create(content, world.Snapshot()));
        return 0;
    }
}
