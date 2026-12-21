using System;
using System.IO;
using System.Linq;
using SaltAndLedger.Simulation;

const string usage = "Usage: dotnet run --project samples/SaltAndLedger.Demo -- data/content.json [--economy-35 --suite baseline|income|confirm|lanes|matched|all|panel|focus|campaign|shocks|access|legacy|investigate|tailor [--model A|B|C] [--income C0|C1|C2|C3|C4] [--horizon N] [--research] --days N --out path | --world-generation [--config file.json] [--seed int32] [--days 0..10000] [--check] [output.json] | --adaptive-report [--save file.json | [--config file.json] [--seed int32]] [--days 0..10000] | --npc-companies [--check] [output.json] | --adaptive-logistics [--check] [output.json] | --grand-commission [--check] | --economic-circulation [--check] [output.json] | --expanding-economy [--reinvestment] [--deep] [--check] [output.json]]";
if (args.Length == 0) { Console.Error.WriteLine(usage); return 1; }
try
{
    var content = ContentLoader.Load(File.ReadAllText(args[0]));
    var mode = args.Length == 1 ? "--grand-commission" : args[1];
    if (mode == "--economy-35") return Economy35.Run(content, args.Skip(2).ToArray());
    if (mode == "--world-generation") return WorldGenerationReport.Run(content, args.Skip(2).ToArray());
    if (mode == "--adaptive-report") return AdaptiveReport.Run(content, args.Skip(2).ToArray());
    var options = args.Skip(2).ToList();
    var reinvestment = options.Remove("--reinvestment");
    var deep = options.Remove("--deep");
    var check = options.Remove("--check");
    if (options.Count > 1 || options.Any(v => v.StartsWith("--", StringComparison.Ordinal)) ||
        (mode != "--expanding-economy" && (reinvestment || deep)))
        throw new ArgumentException(usage);
    switch (mode)
    {
        case "--grand-commission" when options.Count == 0:
            return GrandCommissionWitness.Run(content);
        case "--adaptive-logistics":
            return AdaptiveLogisticsWitness.Run(content, options.SingleOrDefault(), check);
        case "--npc-companies":
            return AdaptiveCompanyWitness.Run(content, options.SingleOrDefault(), check);
        case "--economic-circulation":
            return EconomicCirculationExperiments.Run(content, options.SingleOrDefault(), check);
        case "--expanding-economy":
            return ExpandingEconomyExperiments.Run(content, options.SingleOrDefault(), check, deep, reinvestment);
        default: throw new ArgumentException(usage);
    }
}
catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
    exception is ContentValidationException || exception is OverflowException || exception is WorldSaveException ||
    exception is ArgumentException || exception is InvalidOperationException || exception is System.Collections.Generic.KeyNotFoundException)
{
    Console.Error.WriteLine("Verification failed: " + exception);
    return 1;
}
