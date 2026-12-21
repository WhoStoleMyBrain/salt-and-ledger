using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            private RecipeDefinition ActiveRecipe(WorkingFacility facility) =>
                content.GetRecipe(Sites.TryGetValue(facility.Id, out var current)
                    ? current.NextMode ?? current.Mode : facility.Blueprint.RecipeId);

            private long DailyPayroll(string port, IndustryBlueprint blueprint) =>
                before.DailyContent == null ? blueprint.WagePerBatch :
                    checked((long)decimal.Ceiling(Wage(port) * content.GetBuilding(blueprint.BuildingId).Workers));

            // Only a private site's owner may choose a new recipe. Do not invalidate the
            // inputs or outputs of an active, draining or queued freight commitment.
            private void ReviewModes(WorkingCompany company, List<NpcBusinessState> businesses,
                RegionalWorldSnapshot world, long reserve)
            {
                if (world.DailyContent == null || !world.UsesPooledCompanyStorage) return;
                foreach (var site in PrivateFacilities.Values.Where(f => f.OwnerId == company.Id &&
                    f.ConstructionStatus == FacilityConstructionStatus.Operational && f.OperatingRate > 0))
                {
                    if (!Sites.TryGetValue(site.Id, out var status) || status.NextMode != null) continue;
                    var alternatives = content.Recipes.Where(r => r.BuildingId == site.Blueprint.BuildingId).ToArray();
                    var index = businesses.FindIndex(b => b.AssetId == site.Id && b.Kind == NpcBusinessKind.Industry);
                    bool Links(NpcRoutePlan? route) => route != null && route.Legs.Any(l =>
                        l.SourceFacilityId == site.Id || l.DestinationFacilityId == site.Id);
                    if (index < 0 || alternatives.Length < 2 || businesses.Any(b =>
                        Links(b.Route) || Links(b.ReplacementRoute))) continue;
                    var port = world.Ports[site.PortId];
                    var current = ActiveRecipe(site);
                    var store = world.CompanyStockpiles[CompanyStockpileSnapshot.StoreId(company.Id, site.PortId)];
                    if (!world.Towns.TryGetValue(port.Id, out var town) || town.Workers == 0) continue;
                    var share = Math.Min(1m, town.Workers * (decimal)RecipeWork.Day / Math.Max(1L, town.Funded));
                    var ticks = (int)(share * RecipeWork.Day * site.OperatingRate / 100);
                    var wage = decimal.Ceiling(DailyPayroll(site.PortId, site.Blueprint) *
                        (100m + status.PremiumPercent) * ticks / (100m * RecipeWork.Day));
                    long Margin(RecipeDefinition recipe)
                    {
                        if (ticks == 0 || wage > company.Cash - reserve) return 0;
                        var trial = status.Copy();
                        // Score the base mode alone. Optional stock never licenses a switch.
                        trial.Policy = BoostPolicy.Off;
                        int Stock(string g) => recipe.Inputs.Any(i => i.GoodId == g)
                            ? (int)Math.Min(int.MaxValue, (long)store.Inventory[g] + port.Inventory[g]) : store.Inventory[g];
                        var daily = DailyProduction.Plan(recipe, trial, ticks, Stock, store.Capacity - store.StoredUnits,
                            site.Blueprint.OutputStockLimit ?? int.MaxValue, (g, n) => 0, (g, n) => 0);
                        if (daily == null || daily.Outputs.Count == 0) return 0;
                        var cost = wage;
                        var available = store.Capacity - store.StoredUnits;
                        foreach (var input in daily.Inputs)
                        {
                            var missing = Math.Max(0, input.Quantity - store.Inventory[input.GoodId]);
                            available -= missing;
                            cost += input.Quantity * MarginalPrice(port, input.GoodId, TradeDirection.Buy, input.Quantity);
                        }
                        if (available < 0 || cost > company.Cash - reserve) return 0;
                        var proceeds = 0m;
                        foreach (var output in daily.Outputs)
                        {
                            var stock = port.Inventory[output.GoodId];
                            var n = output.Quantity;
                            var good = content.GetGood(output.GoodId);
                            if (world.Model == SettlementModel.C)
                            {
                                n = Math.Min(n, world.PurchaseDemandAt(port.Id, output.GoodId).Remaining);
                                if (n <= 0) return 0;
                            }
                            else if (good.Household != "None")
                            {
                                var basket = town.Baskets.FirstOrDefault(b => b.Category == good.Household);
                                if (basket == null) return 0;
                                var funded = basket.StockGap > 0 && (basket.Floor > basket.Basic || basket.Allocation > basket.Paid)
                                    ? basket.StockGap : 0;
                                n = (int)Math.Min(n, (funded + basket.Met) / good.Price);
                                if (n <= 0 || port.City!.HouseholdCash <= 0) return 0;
                            }
                            if (stock > int.MaxValue - n || world.Model == SettlementModel.A && !port.Quotes[output.GoodId].FitsBudget(
                                TradeDirection.Sell, stock, n, port.MarketCash - (long)proceeds)) return 0;
                            proceeds += BulkPrice(port, output.GoodId, TradeDirection.Sell, n);
                        }
                        var fee = world.Circulation?.Configuration.FeesEnabled == true
                            ? decimal.Ceiling(proceeds / CirculationConfiguration.FeeDenominator) : 0;
                        return (long)Math.Max(0m, proceeds - fee - cost);
                    }

                    var best = current;
                    long margin = Margin(current);
                    foreach (var alternative in alternatives.Where(r => r.Id != current.Id))
                    {
                        var profit = Margin(alternative);
                        if (profit <= margin) continue;
                        margin = profit;
                        best = alternative;
                    }
                    if (best.Id == current.Id) continue;
                    var selected = status.Copy();
                    selected.NextMode = best.Id;
                    Sites[site.Id] = selected;
                    businesses[index] = businesses[index].With(goodId: best.Outputs[0].GoodId,
                        expectedProfitPerDay: margin, status: NpcBusinessStatus.Active);
                    ConfigureCompanyProduction(site, true, site.OperatingRate);
                    industryDemand.Clear();
                    Changed = true;
                }
            }
        }
    }
}
