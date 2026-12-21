using System;
using System.Linq;
using System.Collections.Generic;

namespace SaltAndLedger.Simulation
{
    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            private RegionalEconomicHistory? economicHistory;
            private RegionalEconomicHistory? CurrentEconomicHistory => economicHistory ?? before.EconomicHistory;

            // Capture only executed market trades and true material sinks/sources from this staged operation.
            // Transfers between company stores are never consumption, sales or production.
            internal void ObserveEconomy()
            {
                var history = CurrentEconomicHistory;
                if (history == null) return;
                var closingDay = Day > before.Day;
                if (!closingDay && Accounting.EventCount == 0 && Development.Count == 0) return;
                var rows = history.PendingRows() ?? history.NewRows();
                var written = new bool[rows.Length];
                var changed = false;

                long[] WriteRow(int index)
                {
                    if (written[index]) return rows[index];
                    written[index] = true;
                    return rows[index] = rows[index] == null ? new long[EconomicObservation.Count] : (long[])rows[index].Clone();
                }

                void Add(string portId, string goodId, int metric, long quantity)
                {
                    if (quantity <= 0) return;
                    var index = history.Index(portId, goodId);
                    if (index < 0) return;
                    var row = WriteRow(index);
                    row[metric] = checked(row[metric] + quantity);
                    changed = true;
                }

                foreach (var entry in Accounting.ObservationEvents)
                {
                    var good = entry.GoodId;
                    var port = entry.PortId;
                    if (good == null || port == null) continue;
                    if (entry.Kind == EconomicEventKind.Purchase)
                    {
                        Add(port, good, EconomicObservation.Purchases, entry.Quantity);
                        if (entry.DestinationStoreId?.StartsWith("ship:", StringComparison.Ordinal) == true)
                            Add(port, good, EconomicObservation.ShipPurchases, entry.Quantity);
                    }
                    if (entry.Kind == EconomicEventKind.Sale)
                    {
                        Add(port, good, EconomicObservation.Sales, entry.Quantity);
                        if (entry.SourceStoreId?.StartsWith("ship:", StringComparison.Ordinal) == true)
                            Add(port, good, EconomicObservation.ShipSales, entry.Quantity);
                        var delivered = entry.Consumed.SelectMany(goods => goods.Lots).Where(lot =>
                            (lot.Origin == InventoryCostOrigin.Purchased && lot.Provenance != port) ||
                            (lot.ProductionFacilityId != null && PrivateFacilities.TryGetValue(lot.ProductionFacilityId, out var site) &&
                                site.PortId != port)).Sum(lot => (long)lot.Quantity);
                        Add(port, good, EconomicObservation.Delivered, delivered);
                    }
                    if (entry.Kind == EconomicEventKind.ProjectContribution || entry.Kind == EconomicEventKind.MintExchange ||
                        entry.Kind == EconomicEventKind.TreasurySale)
                        Add(port, good, EconomicObservation.InstitutionalConsumed, entry.Quantity);
                }

                foreach (var action in Development)
                {
                    if (action.GoodId == null) continue;
                    if (action.Kind == DevelopmentKind.ShipCommission && action.Outcome == DevelopmentOutcome.Started)
                        Add(action.PortId, action.GoodId, EconomicObservation.Shipbuilding, action.Quantity);
                }

                if (!closingDay)
                {
                    if (changed) economicHistory = history.WithPending(rows);
                    return;
                }

                foreach (var need in Consumption)
                {
                    if (need.Kind == ConsumptionKind.Essential || need.Kind == ConsumptionKind.Luxury)
                    {
                        Add(need.PortId, need.GoodId, EconomicObservation.HouseholdRequested, need.RequestedQuantity);
                        Add(need.PortId, need.GoodId, EconomicObservation.HouseholdConsumed, need.ConsumedQuantity);
                        Add(need.PortId, need.GoodId, EconomicObservation.UnfundedHousehold, need.UnmetAffordability);
                    }
                    else Add(need.PortId, need.GoodId, EconomicObservation.InstitutionalConsumed, need.ConsumedQuantity);
                }

                void ObserveBatch(string portId, string recipeId, ScheduledProductionOutcome outcome, IReadOnlyList<InventoryChange> changes, bool isPublic)
                {
                    var recipe = content.GetRecipe(recipeId);
                    if (outcome == ScheduledProductionOutcome.Produced || outcome == ScheduledProductionOutcome.FractionalWork)
                    {
                        foreach (var input in changes.Where(c => c.Delta < 0))
                            Add(portId, input.GoodId, EconomicObservation.IndustrialConsumed, -input.Delta);
                        foreach (var output in recipe.Outputs)
                        {
                            var quantity = changes.Where(c => c.GoodId == output.GoodId).Sum(c => c.Delta);
                            if (quantity == 0) continue;
                            Add(portId, output.GoodId, EconomicObservation.Output, quantity);
                            Add(portId, output.GoodId, EconomicObservation.SuccessfulBatches, 1);
                            if (isPublic) Add(portId, output.GoodId, EconomicObservation.PublicOutput, quantity);
                        }
                    }
                    else if (outcome == ScheduledProductionOutcome.InputShortage)
                    {
                        foreach (var good in recipe.Inputs.Select(i => i.GoodId).Concat(recipe.Outputs.Select(o => o.GoodId)).Distinct())
                            Add(portId, good, EconomicObservation.InputFailures, 1);
                    }
                    else if (outcome == ScheduledProductionOutcome.PayrollShortage || outcome == ScheduledProductionOutcome.OutputLimit ||
                        outcome == ScheduledProductionOutcome.WarehouseCapacity)
                    {
                        foreach (var output in recipe.Outputs)
                            Add(portId, output.GoodId, outcome == ScheduledProductionOutcome.PayrollShortage ?
                                EconomicObservation.PayrollFailures : EconomicObservation.StorageFailures, 1);
                    }
                }

                foreach (var batch in Production) ObserveBatch(batch.PortId, batch.RecipeId, batch.Outcome, batch.Changes, isPublic: true);
                foreach (var batch in PrivateProduction) ObserveBatch(batch.PortId, batch.RecipeId, batch.Outcome, batch.Changes, isPublic: false);

                foreach (var arrival in Movements.Where(m => m.Kind == ShipMovementKind.Arrival))
                    foreach (var good in Ports[arrival.DestinationPortId].Quotes.Keys)
                        Add(arrival.DestinationPortId, good, EconomicObservation.LandedCargo, Ships[arrival.ShipId].Cargo.GetQuantity(good));

                foreach (var port in Ports.Values)
                {
                    foreach (var quote in port.Quotes.Values)
                    {
                        var row = WriteRow(history.Index(port.Configuration.Id, quote.GoodId));
                        var stock = port.Inventory.GetQuantity(quote.GoodId);
                        var price = quote.AtStock(stock);
                        row[EconomicObservation.Bid] = price.Bid ?? 0;
                        row[EconomicObservation.Ask] = price.Ask ?? 0;
                        row[EconomicObservation.Stock] = stock;
                    }
                }
                economicHistory = history.CloseDay(Day, before.RunIdentity!.GenerationConfiguration.Npc.LongObservationDays, rows);
            }
        }
    }
}
