using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;

namespace SaltAndLedger.Simulation.Tests;

// Isolate positive construction paths from the separate opening-supply experiments.
// These are real market inventories. Buyers pay the normal inventory-edge prices.
internal static class DailyFixture
{
    internal static void Supply(JObject config, params string[] goods)
    {
        foreach (var id in goods.Length == 0 ? new[] { "planks", "bricks", "tools", "cloth", "rope", "iron" } : goods)
            config["startingInventories"]![id] = new JObject { ["min"] = 20, ["max"] = 20 };
    }

    internal static WorldGenerationConfiguration Materials()
    {
        var json = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
        foreach (var id in new[] { "tools", "bricks", "planks", "cloth", "rope", "grain" })
            json["startingInventories"]![id] = new JObject { ["min"] = 80, ["max"] = 80 };
        return WorldGenerationConfiguration.Parse(json.ToString());
    }

    internal static WorldGenerationConfiguration Stocked(params string[] goods)
    {
        var config = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
        Supply(config);
        if (goods.Length > 0) Supply(config, goods);
        return WorldGenerationConfiguration.Parse(config.ToString());
    }
}
