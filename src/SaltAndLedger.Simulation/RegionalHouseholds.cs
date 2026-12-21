using System;
using System.Collections.Generic;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            // Executed exactly once by AdvanceDay. Previews never enter this phase.
            internal void CreditLocalIncome()
            {
                var identity = before.RunIdentity;
                if (identity == null || identity.LocalIncomeRate == 0) return;
                foreach (var pair in Ports)
                {
                    var port = pair.Value;
                    var city = port.City!;
                    port.IncomeResidents = before.Ports[pair.Key].City!.Population;
                    var amount = identity.DailyLocalIncome(port.IncomeResidents);
                    if (amount == 0) continue;
                    port.IncomeToday = amount;
                    city.Cash = checked(city.Cash + amount);
                    port.Flows = port.Flows.Add(localIncome: amount);
                    CashTransfers.Add(new CityCashTransfer(CityCashTransferKind.LocalIncome,
                        "local_income", "households:" + pair.Key, pair.Key, amount));
                }
            }

            private void Retail(WorkingPort port, long day)
            {
                var id = port.Configuration.Id;
                var city = port.City!;
                var rules = content.Daily!;
                var previous = Towns.TryGetValue(id, out var t) ? t : new TownDay();
                var rate = before.RunIdentity?.LocalIncomeRate ?? 0;
                var seed = city.Configuration.InitialProsperity * 50;
                var priorWages = DailyRetail.Wealth(rules, seed, previous.Window);
                var today = new TownDay
                {
                    Wealth = rate == 0 ? priorWages : DailyRetail.Wealth(rules, seed, previous.Window, rate),
                    WagesOnlyWealth = priorWages,
                    LocalIncome = port.IncomeToday,
                    IncomeResidentDays = checked(previous.IncomeResidentDays + port.IncomeResidents),
                    Workers = Workforce(port), Factor = previous.NextFactor,
                    Opening = before.Ports[id].City!.HouseholdCash,
                    MigrationCash = previous.MigrationCash, OutflowCarry = previous.OutflowCarry, GrowthCarry = previous.GrowthCarry
                };
                today.Transfers = checked(city.Cash - today.Opening - city.LastWages - today.LocalIncome);
                foreach (var key in port.Facilities.Select(f => f.Configuration.Instance.Id)
                    .Concat(PrivateFacilities.Values.Where(f => f.PortId == id).Select(f => f.Id)))
                {
                    if (!Sites.TryGetValue(key, out var job)) continue;
                    today.Requested += job.Requested; today.Funded += job.Funded; today.Hired += job.Hired;
                }
                today.NextFactor = DailyRetail.Factor(rules, today.Factor, today.Funded, today.Workers);
                var offers = DailyRetail.Shop(content, city.Population, today.Wealth, city.Cash, port.Quotes,
                    port.Inventory.GetQuantity, previous, today).ToDictionary(o => o.Good.Id);
                for (int i = 0; i < port.Consumption.Length; i++)
                {
                    var c = port.Consumption[i];
                    var rule = c.Configuration;
                    if (day < c.NextDueDay) continue;
                    var good = rule.GoodId;
                    var stock = port.Inventory.GetQuantity(good);
                    int n, missing, unfunded;
                    long paid;
                    if (rule.Kind == ConsumptionKind.Municipal)
                    {
                        n = Math.Min(stock, rule.Quantity); missing = rule.Quantity - n; paid = unfunded = 0;
                    }
                    else
                    {
                        var o = offers[good];
                        n = o.Bought; paid = o.Paid; missing = o.Missing; unfunded = o.Unfunded;
                    }
                    var gap = checked(missing + unfunded);
                    var desired = checked(n + gap);
                    if (n > 0) port.Inventory.Commit(new Dictionary<string, int> { [good] = stock - n });
                    if (paid > 0)
                    {
                        city.PayRetail(paid);
                        if (before.Model == SettlementModel.C) port.Flows = port.Flows.Add(retail: paid);
                        else port.Cash = checked(port.Cash + paid);
                        CashTransfers.Add(new CityCashTransfer(CityCashTransferKind.Retail, "households:" + id,
                            (before.Model == SettlementModel.C ? "retail:" : "market:") + id, id, paid, good: good));
                    }
                    port.Consumption[i] = new ConsumptionSnapshot(rule, checked(day + rule.IntervalDays), gap,
                        checked(c.TotalUnmetQuantity + gap), desired, n, paid, missing, unfunded,
                        checked(c.TotalDesiredQuantity + desired), checked(c.TotalConsumedQuantity + n),
                        checked(c.TotalPayment + paid), checked(c.TotalUnmetStock + missing), checked(c.TotalUnmetAffordability + unfunded));
                    Consumption.Add(new RegionalConsumption(id, rule, n, desired, paid, missing, unfunded));
                }
                var food = today.Baskets[0];
                var aff = (int)Math.Min(food.Floor - food.Basic, food.CashGap);
                city.Observe(new NeedObservation(day, (int)food.Floor, (int)food.Basic,
                    (int)(city.Configuration.InitialPopulation * rules.Curves[0].Essential * 10000),
                    (int)(food.Floor - food.Basic) - aff, aff, food.BasicPaid), food.BasicPaid + aff);
                city.Prosperity = today.Wealth / 50;
                city.Luxury = today.Baskets[3].Allocation > 0;
                var sample = new WelfareDay
                {
                    Residents = rate == 0 ? city.Population : port.IncomeResidents, Savings = city.Cash, Pay = city.LastWages,
                    Food = (int)(food.Coverage * 1000000), Everyday = (int)(today.Baskets[1].Coverage * 1000000),
                    Employment = today.Workers == 0 ? 0 : (int)(today.Hired / today.Workers)
                };
                today.Window = Array.AsReadOnly(previous.Window.Skip(Math.Max(0, previous.Window.Count + 1 - rules.WealthDays))
                    .Concat(new[] { sample }).ToArray());
                Towns[id] = today;
            }

            private void ReviewTowns(long day)
            {
                var l = content.Daily!.Labour;
                int period = (int)l["migration_review"];
                bool Healthy(TownDay t) => t.Window.Count >= period && t.Window.Skip(t.Window.Count - period).All(o =>
                    o.Food >= l["food_coverage_floor"] * 1000000 && o.Everyday >= l["everyday_coverage_floor"] * 1000000 &&
                    o.Employment >= l["jobs_coverage_floor"] * 1000000);
                if (day % period == 0)
                {
                    foreach (var port in Ports.Values)
                    {
                        port.City!.LastDemographicDay = day;
                        port.City.PopulationDelta = 0;
                    }
                    var openings = Towns.ToDictionary(p => p.Key, p => Healthy(p.Value)
                        ? (int)Math.Max(0, p.Value.Funded / 1000000 - p.Value.Workers) : 0);
                    foreach (var p in Ports)
                    {
                        var id = p.Key;
                        var city = p.Value.City!;
                        var town = Towns[id];
                        if (Healthy(town))
                        {
                            if (openings[id] <= 0) continue;
                            town.GrowthCarry += (int)(town.Window.Last().Residents * l["maximum_growth"] * period * 1000000);
                            int growth = Math.Min(openings[id], Math.Min(town.GrowthCarry / 1000000, city.Configuration.MaximumPopulation - city.Population));
                            town.GrowthCarry %= 1000000;
                            city.Population += growth; city.PopulationDelta += growth; openings[id] -= growth;
                            continue;
                        }
                        var to = Ports.Keys.Where(k => openings[k] > 0 && Towns[k].Window.Last().Food >= town.Window.Last().Food &&
                            Towns[k].Window.Last().Everyday >= town.Window.Last().Everyday)
                            .OrderByDescending(k => openings[k]).ThenBy(k => k, StringComparer.Ordinal).FirstOrDefault();
                        if (to == null) continue;
                        var dest = Ports[to].City!;
                        town.OutflowCarry += (int)(city.Population * l["distressed_outflow_cap"] * 1000000);
                        var move = Math.Min(town.OutflowCarry / 1000000, Math.Min(openings[to],
                            Math.Min(city.Population - city.Configuration.MinimumPopulation, dest.Configuration.MaximumPopulation - dest.Population)));
                        town.OutflowCarry %= 1000000;
                        if (move == 0) continue;
                        var savings = (long)decimal.Floor((decimal)city.Cash * move / city.Population);
                        city.Cash -= savings; dest.Cash = checked(dest.Cash + savings);
                        town.MigrationCash = checked(town.MigrationCash - savings);
                        Towns[to].MigrationCash = checked(Towns[to].MigrationCash + savings);
                        city.Population -= move; city.PopulationDelta -= move;
                        dest.Population += move; dest.PopulationDelta += move;
                        openings[to] -= move;
                    }
                }
                foreach (var p in Ports)
                {
                    var city = p.Value.City!;
                    var snapshot = city.Snapshot();
                    CityChanges.Add(new CityChange(p.Key, day, before.Ports[p.Key].City!, snapshot));
                    p.Value.Quotes = LivingCityPricing.Derive(p.Value.Configuration, snapshot, Circulation?.Configuration.Version ?? 0);
                }
            }
        }
    }
}
