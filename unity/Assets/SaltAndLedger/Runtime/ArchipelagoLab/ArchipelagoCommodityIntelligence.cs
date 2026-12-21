using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;
using UnityEngine.UIElements;

namespace SaltAndLedger.UnityHost
{
    public sealed partial class ArchipelagoLabController
    {
        private RegionalWorldSnapshot flowSnapshot;
        private readonly Dictionary<(string, string, string), CommodityFlowSignal> commodityFlows =
            new Dictionary<(string, string, string), CommodityFlowSignal>();

        private CommodityFlowSignal HarborFlow(string portId, string goodId)
        {
            if (!ReferenceEquals(flowSnapshot, tradeSnapshot))
            {
                commodityFlows.Clear();
                flowSnapshot = tradeSnapshot;
            }
            var owner = Element<DropdownField>("harborFlowScope").index == 1 ? Session.Player.OwnerId : null;
            var key = (portId, goodId, owner);
            if (!commodityFlows.TryGetValue(key, out var signal))
            {
                signal = EconomicSignals.CommodityFlow(tradeSnapshot, Session.Content, portId, goodId, owner);
                commodityFlows.Add(key, signal);
            }
            return signal;
        }

        private string SignedQuantity(long quantity) => (quantity > 0 ? "+" : quantity < 0 ? "−" : "") + Q(Math.Abs(quantity));

        private static string FlowRole(CommodityFlowSignal flow) => flow.Produces && flow.Uses ? "Makes + uses" :
            flow.Produces ? "Produces" : flow.Uses ? "Uses" : "Trade only";

        private static string FlowState(CommodityFlowSignal flow)
        {
            if (!flow.HasStore) return "No warehouse";
            var statuses = new List<string>();
            if (flow.Production.Any(p => p.IsActive && !p.Opportunity.ReadyFromCurrentState)) statuses.Add("Blocked");
            if (flow.Production.Any(p => p.Opportunity.UnderConstruction)) statuses.Add("Building");
            if (flow.Production.Any(p => !p.Opportunity.Enabled)) statuses.Add("Disabled");
            if (flow.UsageQuantity > flow.CurrentStock) statuses.Add("Stock < need");
            return string.Join(" · ", statuses);
        }

        private string FlowSummary(CommodityFlowSignal flow) => "Days " + flow.FirstDay + "–" + flow.LastDay +
            ": enabled output " + Q(flow.EnabledProductionQuantity) + "; inputs " + Q(flow.InputUsageQuantity) +
            "; reference consumption need " + Q(flow.ConsumptionNeedQuantity) + ". Estimates assume production and purchases can be funded.";

        private void RefreshCommodityIntelligence(RegionalShipSnapshot ship, RegionalPortSnapshot port)
        {
            var goodId = SelectedGoodId();
            var goodName = Session.Content.GetGood(goodId).Name;
            var flow = HarborFlow(port.Id, goodId);
            Element<Foldout>("harborFlowDetails").text = goodName + " · breakdown";
            SetText("selectedFlowProduction", SignedQuantity(flow.EnabledProductionQuantity) + " output");
            SetText("selectedFlowUsage", SignedQuantity(-flow.UsageQuantity) + " need");
            SetText("selectedFlowNet", SignedQuantity(flow.NetQuantity) + " net");
            var details = Element<VisualElement>("harborFlowBreakdown");
            details.Clear();
            if (tradeSnapshot.Model == SettlementModel.C && TradingPair != HarborPair.WarehouseShip)
            {
                var demand = tradeSnapshot.PurchaseDemandAt(port.Id, goodId);
                AddFlowDetail(details, "Buys now · " + Q(demand.WholeLimit) + " by ship / " + Q(demand.Remaining) +
                    " from your store · " + demand.Reason +
                    "\n" + TheoreticalBid(tradeSnapshot.GetMarketQuote(port.Id, goodId).Bid) +
                    "\nCurrent " + tradeSnapshot.RunIdentity.ReplenishmentDays + "-day outlook · households " +
                    Q(demand.Household) + " · industry " + Q(demand.Industry) + " · municipal use " + Q(demand.Municipal) +
                    " · local bills " + Q(demand.Construction) + " · committed deliveries " + Q(demand.Inbound) +
                    " · stock " + Q(demand.Stock) +
                    "\nRival deliveries and substitutes can meet this need first. A ship can supply the last fraction as a whole crate. " +
                    "Surplus counts against later demand. Check again on arrival.");
            }
            AddFlowDetail(details, FlowSummary(flow));
            AddFlowDetail(details, "Installed output " + Q(flow.InstalledProductionQuantity) + " · enabled output " +
                Q(flow.EnabledProductionQuantity) + ". Disabled / building sites excluded from enabled totals. No trade or transport included.");
            foreach (var production in flow.Production)
            {
                var signal = production.Opportunity;
                var state = signal.UnderConstruction ? "Building" : !signal.Enabled ? "Disabled" : !signal.HasNumericHeadroom ? "Numeric capacity blocked" :
                    ProductionRemedy(signal.CurrentReadiness);
                var text = Session.Content.GetBuilding(signal.BuildingId).Name + " · " + state +
                    "\n" + SignedQuantity(production.OutputPerBatch) + " output / " + SignedQuantity(-production.InputPerBatch) +
                    " input per full day · every " + production.IntervalDays + "d · next eligible D" + signal.NextEligibleDay +
                    "\n" + signal.OperatingRate + "% · " + signal.Priority + " priority · " + production.Opportunities + " whole-day equivalents · " + SignedQuantity(production.OutputQuantity) +
                    " / " + SignedQuantity(-production.InputQuantity) + " in window · wages " + Money(signal.WagePerBatch) +
                    (signal.IsPrivate || tradeSnapshot.Model != SettlementModel.C ? " · payer cash " + Money(signal.EmployerCash) :
                        " · public hiring follows local and export needs");
                foreach (var input in signal.Inputs)
                    text += "\n" + Session.Content.GetGood(input.GoodId).Name + ": " + Q(input.CurrentStock) + " held / " +
                        Q(input.Quantity) + " required" + (input.Shortfall == 0 ? "" : " · short " + Q(input.Shortfall));
                if (signal.StorageCapacity.HasValue) text += "\nWarehouse " + Q(signal.StoredUnits) + "/" + Q(signal.StorageCapacity.Value);
                if (signal.OutputStockLimit.HasValue) text += " · output ceiling " + Q(signal.OutputStockLimit.Value);
                text += "\nLast outcome: " + ArchipelagoLabSession.FacilityStatus(signal.LastOutcome) + " · " + signal.FacilityId +
                    LastSiteWork(signal.FacilityId);
                AddFlowDetail(details, text);
            }
            foreach (var need in flow.Consumption)
            {
                var municipal = need.Kind == ConsumptionKind.Municipal;
                var text = need.Kind + " · " + (need.IsEligible ? Q(need.NeedQuantity) + " reference need / 12d" : "Currently ineligible") +
                    "\nEvery " + need.IntervalDays + "d · next D" + need.NextDueDay + ": " + Q(need.NextDesiredQuantity) +
                    " scheduled · reference stock short " + Q(need.NextStockShortfall);
                if (need.PreviewAvailable) text += municipal ? " · available for own-use " + Q(need.NextAffordableQuantity.Value) :
                    " · basket purchasable now " + Q(need.NextAffordableQuantity.Value) + " · funds short " + Q(need.NextAffordabilityShortfall.Value);
                if (need.NumericCapacityBlocked) text += " · monetary numeric limit";
                text += need.HasObservation ? "\nLast actual: " + Q(need.LastConsumedQuantity) + " consumed / " +
                    Q(need.LastDesiredQuantity) + " desired · stock miss " + Q(need.LastUnmetStock) +
                    (municipal ? " · own-use, no payment" : " · paid " + Money(need.LastPayment) + " · funds miss " + Q(need.LastUnmetAffordability)) : "\nNo consumption observation yet";
                text += municipal ? "\nFixed municipal use · no household purchase." :
                    "\nCurrent population / eligibility held fixed; fractional demand carry " + need.DemandRemainder + ".";
                AddFlowDetail(details, text);
            }
            if (flow.Production.Count == 0 && flow.Consumption.Count == 0)
                AddFlowDetail(details, flow.HasStore ? "No installed local production or configured need for this good." : "No company warehouse here.");
            RefreshCommodityComparison(ship, goodId, goodName);
        }

        private static void AddFlowDetail(VisualElement parent, string text)
        {
            var label = new Label(text); label.AddToClassList("help"); label.AddToClassList("flow-detail"); parent.Add(label);
        }

        private void RefreshCommodityComparison(RegionalShipSnapshot ship, string goodId, string goodName)
        {
            Element<Foldout>("harborComparison").text = goodName + " · compare towns";
            var rows = Element<VisualElement>("harborComparisonRows");
            // A new world may have a different town set, even with the same count.
            if (rows.childCount != tradeSnapshot.Ports.Count ||
                tradeSnapshot.Ports.Keys.Any(id => rows.Q<Button>("compareTown_" + id) == null))
                rows.Clear();
            if (rows.childCount == 0)
                foreach (var port in tradeSnapshot.Ports.Values.OrderBy(p => p.Id, StringComparer.Ordinal))
                {
                    var captured = port.Id;
                    var row = new Button(() => OpenTrade(captured)) { name = "compareTown_" + port.Id };
                    row.AddToClassList("commodity-comparison");
                    var title = new Label { name = "townName", pickingMode = PickingMode.Ignore };
                    title.AddToClassList("comparison-town"); row.Add(title);
                    var values = new VisualElement(); values.AddToClassList("comparison-values");
                    foreach (var field in new[] { "cash", "bid", "stock", "ask" })
                    {
                        var group = new VisualElement(); group.AddToClassList("comparison-group");
                        group.Add(new Label(field == "stock" ? "STOCK" : field.ToUpperInvariant()) { name = field + "Title", pickingMode = PickingMode.Ignore });
                        group.Add(new Label { name = field, pickingMode = PickingMode.Ignore }); values.Add(group);
                    }
                    row.Add(values);
                    Text(row, "offerReason", "", "comparison-town").pickingMode = PickingMode.Ignore;
                    rows.Add(row);
                }
            foreach (var port in tradeSnapshot.Ports.Values)
            {
                var row = rows.Q<Button>("compareTown_" + port.Id);
                var quote = tradeSnapshot.GetMarketQuote(port.Id, goodId);
                var travel = ship.DockedPortId == port.Id ? " · Docked" : ship.DockedPortId != null && Session.HasRoute(ship.DockedPortId, port.Id) ?
                    " · " + tradeSnapshot.TravelDays(ship.Id, port.Id) + "d from ship" : " · Cargo remote";
                row.Q<Label>("townName").text = port.Name + travel;
                row.Q<Label>("stock").text = Q(port.Inventory[goodId]);
                row.Q<Label>("ask").text = quote.Ask.HasValue ? Number(quote.Ask.Value) : "—";
                var sale = tradeSnapshot.Model == SettlementModel.C ? UnitOffer(tradeSnapshot, port.Id, goodId) : null;
                row.Q<Label>("cashTitle").text = sale != null ? "BUYS NOW" : "BUYING POWER";
                row.Q<Label>("cash").text = sale != null ? Q(sale.Demand.Value.WholeLimit) : Money(port.MarketCash);
                row.Q<Label>("bidTitle").text = sale != null ? "NET FOR 1" : "BID";
                row.Q<Label>("bid").text = sale != null ? NetOffer(sale) : quote.Bid.HasValue ? Number(quote.Bid.Value) : "—";
                var reason = row.Q<Label>("offerReason");
                reason.text = sale?.Accepted == 0 ? sale.Reason : "";
                reason.EnableInClassList("hidden", reason.text.Length == 0);
                row.tooltip = (sale == null ? "" : TheoreticalBid(quote.Bid) + "\n") +
                    "Inspect " + goodName + " at " + port.Name + ". Remote estimate only. Recheck whole-crate sales at the dock.";
                row.EnableInClassList("selected-good", port.Id == Session.SelectedPortId);
            }
        }
    }
}
