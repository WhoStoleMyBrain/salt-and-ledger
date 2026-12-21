using System;
using System.Linq;
using SaltAndLedger.Simulation;

namespace SaltAndLedger.UnityHost.Tests
{
    internal static class GeneratedWorldFixture
    {
        // Positive construction controls use a separate, explicitly stocked
        // market. The normal player still pays every ask and construction bill.
        internal static WorldGenerationConfiguration Stocked()
        {
            var json = Newtonsoft.Json.Linq.JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
            foreach (var id in new[] { "tools", "bricks", "planks", "rope", "cloth", "iron" })
                json["startingInventories"][id] = new Newtonsoft.Json.Linq.JObject { ["min"] = 20, ["max"] = 20 };
            return WorldGenerationConfiguration.Parse(json.ToString());
        }

        internal static string Port(RegionalWorldSnapshot world, int index) =>
            world.Ports.Keys.OrderBy(id => id, StringComparer.Ordinal).ElementAt(index % world.Ports.Count);

        internal static string Destination(RegionalWorldSnapshot world)
        {
            var start = RunScenario.GetCharter(world.RunIdentity).StartingPortId;
            return world.Ports.Keys.OrderBy(id => id, StringComparer.Ordinal).First(id => id != start);
        }

        internal static string Npc(RegionalWorldSnapshot world) =>
            world.Ships.Values.Where(ship => !ship.IsPlayer).OrderBy(ship => ship.Id, StringComparer.Ordinal).First().Id;
    }
}
