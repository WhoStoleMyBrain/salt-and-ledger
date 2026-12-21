using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using SaltAndLedger.Simulation;

internal static partial class Economy35
{
    // Public sites have no commercial owner with mode authority. Only this
    // isolated paired test replaces a schedule before the first hiring step.
    internal static void Tailor(ContentCatalog content, string root, SettlementModel model = SettlementModel.A, int income = 0)
    {
        var config = JObject.Parse(WorldGenerationConfiguration.Default.ToJson());
        foreach (var key in new[] { "tradersPerTownPermille", "minimumCount", "maximumCount" }) config["npc"]![key] = 0;
        var id = new RunIdentity(null, RunScenario.MerchantCharter, seed: 42,
            generationConfiguration: WorldGenerationConfiguration.Parse(config.ToString()), model: model, localIncomeRate: income);
        var start = RunScenario.Create(content, id).Snapshot();
        var port = start.Ports.Values.First(p => p.Facilities.Any(f => f.Configuration.Instance.BuildingId == "tailor"));
        var site = port.Facilities.First(f => f.Configuration.Instance.BuildingId == "tailor").Configuration.Instance;
        var rows = new List<object>();
        foreach (bool stocked in new[] { false, true })
        foreach (var mode in new[] { site.RecipeId, "sew_clothing" })
        {
            RegionalPortConfiguration Replace(RegionalPortConfiguration p)
            {
                if (p.Id != port.Id) return p;
                var stock = p.Market.InitialQuantities.ToDictionary(k => k.Key, k => k.Value);
                if (stocked) { stock["cloth"] = 6 * U; stock["dyes"] = 2 * U; }
                var scheduled = p.Facilities.Select(f => f.Instance.Id != site.Id ? f :
                    new ScheduledFacilityConfiguration(new BuildingInstance(site.Id, site.BuildingId, mode, site.Priority),
                    f.IntervalDays, f.OutputStockLimit, f.FirstDueDay, f.WagePerBatch)).ToArray();
                return new RegionalPortConfiguration(new PortConfiguration(p.Id,p.Market.Quotes.Values,p.Market.InitialMarketCash,
                    scheduled.Select(f => f.Instance), stock), p.Name,p.X,p.Y,scheduled,p.Consumption,p.Role,p.Settlement);
            }
            var run = new RegionalWorldState(content, start.Ports.Values.Select(p => Replace(p.Configuration)), start.Routes,
                start.Ships.Values.Select(s => s.Configuration), companies: new[] { new CompanyConfiguration(Firm,start.Companies[Firm].Cash) },
                industryBlueprints: start.IndustryBlueprints.Values, runIdentity: id, economy: start.Economy!.Configuration,
                circulation: start.Circulation!.Configuration);
            for (int i = 0; i < 7; i++)
            {
                var step = run.AdvanceDay();
                var t = step.After.Towns[port.Id];
                var s = step.After.Sites[site.Id];
                var prod = step.Production.Single(x => x.FacilityId == site.Id);
                var use = step.Consumption.Single(c => c.PortId == port.Id && c.GoodId == "clothing");
                rows.Add(new { stocked, mode, port.Id, step.After.Day, s.Wage, s.Hired, s.Limit, prod.Changes,
                    use.ConsumedQuantity, use.Payment, food = t.Baskets[0].Basic, everyday = t.Baskets[1].Basic,
                    t.ExtraPool, spent = t.Baskets.Sum(b => b.Paid - b.BasicPaid), t.Wealth });
            }
        }
        Write(Path.Combine(root,"tailor.json"),rows);
    }
}