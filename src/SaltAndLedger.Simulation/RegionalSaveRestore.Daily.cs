using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    internal static partial class RegionalSaveRestore
    {
        private static void ValidateDaily(RegionalWorldSnapshot world, ContentCatalog content)
        {
            if (content.Daily == null) return;
            var publicSites = world.Ports.Values.SelectMany(p => p.Facilities)
                .ToDictionary(f => f.Configuration.Instance.Id);
            foreach (var pair in world.Sites)
            {
                var s = pair.Value;
                s.Work = AccountingCollections.Dictionary(s.Work.ToDictionary(p => p.Key, p => p.Value));
                Require(!string.IsNullOrEmpty(s.Limit) && s.Limit.Length <= 128 &&
                    !string.IsNullOrEmpty(s.BoostReason) && s.BoostReason.Length <= 64,
                    "Invalid settlement explanation.");
                world.PrivateFacilities.TryGetValue(pair.Key, out var factory);
                var building = factory?.Blueprint.BuildingId ?? publicSites[pair.Key].Configuration.Instance.BuildingId;
                Require(content.GetRecipe(s.Mode).BuildingId == building &&
                    (s.NextMode == null || content.GetRecipe(s.NextMode).BuildingId == building) &&
                    s.PremiumPercent >= 0 && s.PremiumPercent <= 100 * content.Daily.Labour["hiring_premium"] && s.Wage >= 0 && s.Wage <= s.TotalWage &&
                    s.Hired >= 0 && s.Hired <= s.Funded && s.Funded <= s.Requested &&
                    s.Requested <= content.GetBuilding(building).Workers * RecipeWork.Day &&
                    s.BaseTicks >= 0 && s.BaseTicks <= s.Hired / content.GetBuilding(building).Workers &&
                    s.BoostUsed >= 0 && s.BoostUsed * (long)RecipeWork.Day <
                        (content.GetRecipe(s.Mode).Optional?.Maximum ?? 0) * (long)s.BaseTicks + RecipeWork.Day &&
                    (s.BaseTicks == 0 || s.Work.TryGetValue(s.Mode, out var current) &&
                        current.Ticks >= s.BaseTicks && current.OptionalUsed >= s.BoostUsed),
                    "Invalid job, production stream or premium.");
                Defined(s.Policy);
                Require(s.Work.Sum(w => w.Value.Ticks) <= (decimal)world.Day * RecipeWork.Day, "Excess work.");
                var inputs = new Dictionary<string, long>();
                var outputs = new Dictionary<string, long>();
                foreach (var work in s.Work)
                {
                    var r = content.GetRecipe(work.Key);
                    Require(r.BuildingId == building && work.Value.OptionalUsed * (decimal)RecipeWork.Day + work.Value.OptionalRemainder <=
                        (decimal)(r.Optional?.Maximum ?? 0) * work.Value.Ticks, "Invalid recipe history.");
                    Require(work.Value.PendingBasis == 0 || (factory != null && work.Value.Ticks > 0 &&
                        (r.Inputs.Count > 0 || work.Value.OptionalUsed > 0)), "Invalid pending material basis.");
                    void Add(Dictionary<string, long> store, string id, long amount) =>
                        store[id] = checked((store.TryGetValue(id, out var n) ? n : 0) + amount);
                    foreach (var i in r.Inputs) Add(inputs, i.GoodId, work.Value.Amount(r, i, false));
                    if (r.Optional != null) Add(inputs, r.Optional.GoodId, work.Value.OptionalUsed);
                    foreach (var o in r.Outputs) Add(outputs, o.GoodId, work.Value.Amount(r, o, true));
                }
                if (factory == null)
                {
                    Require(s.Mode == publicSites[pair.Key].Configuration.Instance.RecipeId && s.NextMode == null &&
                        s.PremiumPercent == 0 && s.Policy == BoostPolicy.Auto, "Unexpected public mode.");
                    continue;
                }
                Require(factory.ProductionCredit == 0 && factory.WagesPaid == s.TotalWage &&
                    s.Work.Sum(w => w.Value.Ticks) <= Math.Max(0, world.Day - factory.ConstructionCompletionDay) * (decimal)RecipeWork.Day &&
                    outputs.Values.Sum() >= factory.BatchesProduced, "Invalid site settlement.");
                foreach (var g in content.Goods)
                    Require(Get(inputs, g.Id) == Get(factory.ConsumedQuantities, g.Id) &&
                        Get(outputs, g.Id) == Get(factory.ProducedQuantities, g.Id), "Site recipe totals differ.");
            }
            Require(world.PrivateFacilities.Values.All(f => f.ProductionCredit == 0 &&
                (world.Sites.ContainsKey(f.Id) || f.ConstructionCompletionDay >= world.Day)), "Missing site history.");
            Require(world.Towns.Count == (world.Day == 0 ? 0 : world.Ports.Count) &&
                world.Towns.Values.Sum(t => t.MigrationCash) == 0, "Invalid town history.");
            foreach (var pair in world.Towns)
            {
                var t = pair.Value;
                t.Window = Array.AsReadOnly(t.Window.ToArray());
                t.Baskets = Array.AsReadOnly(t.Baskets.ToArray());
                var port = world.Ports[pair.Key];
                var city = port.City!;
                var jobs = port.Facilities.Select(f => f.Configuration.Instance.Id)
                    .Concat(world.PrivateFacilities.Values.Where(f => f.PortId == pair.Key).Select(f => f.Id))
                    .Where(world.Sites.ContainsKey).Select(id => world.Sites[id]).ToArray();
                Require(t.Requested == jobs.Sum(s => (long)s.Requested) && t.Hired == jobs.Sum(s => (long)s.Hired) &&
                    t.Funded == jobs.Sum(s => (long)s.Funded), "Local employment differs from the individual sites.");
                Require(t.Wealth >= 0 && t.Wealth <= 5000 && t.Factor >= 600000 && t.Factor <= 2500000 &&
                    t.Hired >= 0 && t.Hired <= t.Funded && t.Funded <= t.Requested &&
                    t.Hired <= t.Workers * 1000000L && t.OutflowCarry >= 0 && t.OutflowCarry < 1000000 &&
                    t.GrowthCarry >= 0 && t.GrowthCarry < 1000000 &&
                    t.NextFactor == DailyRetail.Factor(content.Daily, t.Factor, t.Funded, t.Workers) &&
                    t.Window.Count == Math.Min(world.Day, content.Daily.WealthDays) &&
                    t.Window.All(w => w.Residents > 0 && w.Savings >= 0 && w.Pay >= 0 &&
                        w.Food >= 0 && w.Food <= 1000000 && w.Everyday >= 0 && w.Everyday <= 1000000 &&
                        w.Employment >= 0 && w.Employment <= 1000000), "Invalid town welfare.");
                Require(t.Baskets.Select(b => b.Category).SequenceEqual(content.Daily.Curves.Select(c => c.Category)) &&
                    t.Opening >= 0 && t.ExtraPool >= 0 && t.Baskets.All(b => b.Allocation >= 0) &&
                    t.Baskets.Sum(b => b.Allocation) <= t.ExtraPool && t.Baskets.Sum(b => b.Paid) == city.LastRetailSpend &&
                    t.Baskets.All(b => b.Paid >= b.BasicPaid && b.BasicPaid >= 0 && b.Met >= b.Basic &&
                        b.Basic >= 0 && b.Basic <= b.Floor && b.Floor <= b.Target && b.StockGap >= 0 &&
                        b.CashGap >= 0 && b.BasicCarry >= 0 && b.ExtraCarry >= 0 &&
                        b.BasicCarry < 10000 && b.ExtraCarry < 10000), "Invalid household settlement.");
                var last = t.Window.Last();
                var rate = world.RunIdentity!.LocalIncomeRate;
                long observedResidents = t.Window.Sum(w => (long)w.Residents);
                var olderDays = world.Day - t.Window.Count;
                Require(t.WagesOnlyWealth >= 0 && t.WagesOnlyWealth <= 5000 &&
                    t.LocalIncome == world.RunIdentity.DailyLocalIncome(last.Residents) &&
                    (rate == 0 ? t.IncomeResidentDays == 0 && t.WagesOnlyWealth == t.Wealth :
                        t.IncomeResidentDays >= observedResidents + (decimal)olderDays * city.Configuration.MinimumPopulation &&
                        t.IncomeResidentDays <= observedResidents + (decimal)olderDays * city.Configuration.MaximumPopulation) &&
                    (decimal)t.IncomeResidentDays * rate == port.Flows.LocalIncome,
                    "Local income disagrees with resident history, recorded rate or payments.");
                Require(t.Workers == (int)(last.Residents * content.Daily.Labour["workforce_share"]) &&
                    last.Food == (int)(t.Baskets[0].Coverage * 1000000) &&
                    last.Everyday == (int)(t.Baskets[1].Coverage * 1000000) &&
                    last.Employment == (t.Workers == 0 ? 0 : t.Hired / t.Workers) &&
                    last.Savings == checked(t.Opening + t.Transfers + t.LocalIncome + last.Pay - city.LastRetailSpend) &&
                    (t.Baskets.All(b => b.Covered) || t.ExtraPool == 0), "Inconsistent last completed day.");
                for (int i = 0; i < t.Baskets.Count; i++)
                {
                    var b = t.Baskets[i];
                    var curve = content.Daily.Curves[i];
                    long floor = (long)(10000 * curve.Essential * last.Residents);
                    Require(b.Target == (long)(10000 * curve.Target(last.Residents, t.Wealth / 1000m)) &&
                        b.Floor >= floor && b.Floor - floor < 10000 &&
                        b.BasicCarry <= b.Floor - b.Basic && b.Covered == (b.Basic + b.BasicCarry == b.Floor) &&
                        b.Paid - b.BasicPaid <= b.Allocation, "Invalid daily target, carry or allocation.");
                }
            }
        }
    }
}
