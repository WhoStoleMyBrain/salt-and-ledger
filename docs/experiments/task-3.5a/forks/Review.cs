using Newtonsoft.Json;
using SaltAndLedger.Simulation;
using System.Security.Cryptography;
using System.Text;

var full = ContentLoader.Load(File.ReadAllText("data/content.json")).ForExpandingEconomy();
var world = RunScenario.Create(full, new RunIdentity(null, RunScenario.MerchantCharter, seed:42));
var rows = new List<object>();
const string target = "town_005";
for (var d = 0; d < 54; d++) world.AdvanceDay();
var saved = WorldSaveCodec.Save(world);
var town = world.Snapshot().Ports[target];
var price = town.Quotes["fish"].Pricing!;
var prices = new[] {0, 60000}.Select(fish => new {
    fish, one = price.Quote(TradeDirection.Sell, fish, 10000).TotalAmount,
    six = price.Quote(TradeDirection.Sell, fish, 60000).TotalAmount });
var sites = town.Facilities.Select(f => f.Configuration.Instance.Id).ToArray();
var disabled = sites.Where(id => world.Snapshot().Sites[id].Limit.StartsWith("Input", StringComparison.Ordinal))
    .OrderByDescending(id => world.Snapshot().Sites[id].Wage).ThenBy(id => id, StringComparer.Ordinal).FirstOrDefault();
foreach (var release in new[] { false, true })
{
    var arm = WorldSaveCodec.Load(full, saved);
    if (release && disabled != null) arm.SetProductionEnabled(target, disabled, false);
    for (var d = 55; d <= 60; d++)
    {
        var s = arm.AdvanceDay().After;
        foreach (var site in sites)
        {
            var a = s.Sites[site];
            rows.Add(new { release, s.Day, site, a.Requested, a.Funded, a.Hired, a.Wage, a.BaseTicks, a.Limit });
        }
    }
}
Console.WriteLine(JsonConvert.SerializeObject(new { fork = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(saved))),
    disabled, prices, rows }));
