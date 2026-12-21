using System;
using System.Collections.Generic;
using System.Linq;
using SaltAndLedger.Simulation;
using UnityEngine.UIElements;

namespace SaltAndLedger.UnityHost
{
    public sealed partial class ArchipelagoLabController
    {
        private readonly List<string> harborFacilityIds = new List<string>();
        private string harborFacilityId;
        private bool HarborUsesLocalStock => Element<DropdownField>("harborTradeTarget").index == 1;

        private void BindHarbor()
        {
            SetChoices("harborTradeTarget", new List<string> { "Ship cargo", "Company warehouse" });
            Element<DropdownField>("harborTradeTarget").RegisterValueChangedCallback(_ => RefreshHarbor());
            SetChoices("harborFlowScope", new List<string> { "Town market", "Company warehouse" });
            Element<DropdownField>("harborFlowScope").RegisterValueChangedCallback(_ => RefreshHarbor());
            Click("harborUnloadButton", () => HarborTransfer(TransferDirection.ShipToWarehouse));
            Click("harborLoadButton", () => HarborTransfer(TransferDirection.WarehouseToShip));
            Click("harborMaxUnload", () => MaximumHarborTransfer(TransferDirection.ShipToWarehouse));
            Click("harborMaxLoad", () => MaximumHarborTransfer(TransferDirection.WarehouseToShip));
            Click("harborIndustryButton", () => OpenIndustryFromHarbor());
            Click("harborWarehouseButton", () => OpenIndustryFromHarbor(true));
            Click("harborDisableRoute", () => Run(() => Session.SetAutomationEnabled(false)));
            Click("harborRoutePlannerButton", () => OpenRoutePlanner(tradeShipId));
            Click("industryHarborButton", () => { var port = Session.SelectedPortId; CloseModals(); OpenTrade(port); SelectTradingPair(HarborPair.MarketWarehouse); });
        }

        // The market can quote a hypothetical load before it is in the hold. A
        // manual draft still needs its own exact dock, cargo and settlement preview.
        private SaleQuote UnitOffer(RegionalWorldSnapshot snapshot, string portId, string goodId, bool whole = true) =>
            snapshot.QuoteSale(Session.Player.OwnerId, portId, goodId, snapshot.QuantityScale, whole);

        private string NetOffer(SaleQuote sale) => sale.Accepted == 0 ? "—" : Money(sale.Net);

        private string TheoreticalBid(long? bid) =>
            "Theoretical marginal bid " + (bid.HasValue ? Number(bid.Value) : "—") + " before fees.";

        private string OfferText(SaleQuote sale, bool whole, int requested = 0)
        {
            var demand = sale.Demand.Value;
            var limit = whole ? demand.WholeLimit : demand.Remaining;
            var text = "Buys now · " + Q(limit);
            if (sale.Accepted == 0) return text + "\n— " + sale.Reason;
            var prefix = requested == 0 ? "For " : sale.Accepted < requested ? "Try " : "";
            return text + "\n" + prefix + Q(sale.Accepted) + " · net " + NetOffer(sale);
        }

        private string DraftOffer(string portId, string goodId, bool whole, int available, int amount)
        {
            if (available == 0) return OfferText(UnitOffer(tradeSnapshot, portId, goodId, whole), whole);
            var sale = tradeSnapshot.QuoteSale(Session.Player.OwnerId, portId, goodId, available, whole);
            return OfferText(sale, whole, amount);
        }

        private bool HarborShipIsLocal() => tradeShipId != null && Session.Snapshot.Ships.TryGetValue(tradeShipId, out var ship) &&
            ship.DockedPortId == Session.SelectedPortId;

        private void RefreshHarborStorageSelection()
        {
            var snapshot = Session.Snapshot;
            var owned = snapshot.PrivateFacilities.Values.Where(f => f.OwnerId == Session.Player.OwnerId && f.PortId == Session.SelectedPortId)
                .OrderBy(f => f.Id, StringComparer.Ordinal).ToArray();
            harborFacilityIds.Clear(); harborFacilityIds.AddRange(owned.Select(f => f.Id));
            if (harborFacilityIds.Count == 0)
            {
                var depot = snapshot.CompanyStockpiles.Values.FirstOrDefault(pool =>
                    pool.OwnerId == Session.Player.OwnerId && pool.PortId == Session.SelectedPortId);
                if (depot != null) harborFacilityIds.Add(depot.Id);
            }
            if (!harborFacilityIds.Contains(harborFacilityId)) harborFacilityId = harborFacilityIds.FirstOrDefault();
        }

        private void OpenIndustryFromHarbor(bool warehouse = false)
        {
            if (!warehouse && harborFacilityId != null && Session.Snapshot.PrivateFacilities.ContainsKey(harborFacilityId))
            { OpenApprovedFactory(harborFacilityId); return; }
            if (selectedFacilityId != harborFacilityId) loadedPolicyFacilityId = null;
            selectedFacilityId = harborFacilityId != null && Session.Snapshot.PrivateFacilities.ContainsKey(harborFacilityId) ? harborFacilityId : null;
            SelectIndustryPane(warehouse);
            if (!warehouse) Element<ScrollView>("industryPolicyScroll").scrollOffset = UnityEngine.Vector2.zero;
            ShowModal("industryBackdrop", "closeIndustryButton"); RefreshIndustry();
        }

        private void RefreshHarbor()
        {
            if (Root.Q<DropdownField>("harborTradeTarget") == null) return;
            tradeSnapshot = Session.Snapshot;
            if (tradeShipId == null || !tradeSnapshot.Ships.ContainsKey(tradeShipId)) tradeShipId = Session.Player.Id;
            RefreshHarborStorageSelection();
            var ship = tradeSnapshot.Ships[tradeShipId];
            var port = tradeSnapshot.Ports[Session.SelectedPortId];
            var local = ship.DockedPortId == port.Id;
            var ownedShip = ship.IsPlayer && ship.OwnerId == Session.Player.OwnerId;
            var manual = ownedShip && !ship.AutomationEnabled && !Session.IsChallengeEnded;
            var stock = harborFacilityId == null ? null : tradeSnapshot.GetFacilityStorage(harborFacilityId);
            SetText("tradeTitle", port.Name + " · Harbor");
            SetText("tradeDay", "DAY " + Number(tradeSnapshot.Day));
            SetText("tradeHeader", "Company " + Money(Session.Player.Cash) + (tradeSnapshot.Model == SettlementModel.C ? "" : " · Market buying power " + Money(port.MarketCash)) +
                " · " + ship.Name + (local ? " · Docked · cargo " + Q(ship.CargoUnits) + "/" + Q(ship.CargoCapacity) : " · Cargo remote · estimates can change before arrival") +
                " · Warehouse " + (stock == null ? "none" : Q(stock.StoredUnits) + "/" + Q(stock.Capacity)));
            SetText("tradeAvailabilityLabel", !ownedShip ? "NPC inspection only" :
                Session.IsChallengeEnded ? "Run concluded · stocks frozen" :
                ship.AutomationEnabled ? "Pause ship automation for cargo orders. Warehouse trades remain available." :
                !local ? "Cargo remote · another delivery may fill demand before arrival" :
                tradeSnapshot.Model == SettlementModel.C && TradingPair != HarborPair.WarehouseShip ?
                    "Sell the exact amount · lower your order to the town’s limit" : "Docked · instant orders · no day advance");
            var sail = Element<Button>("tradeSailButton");
            sail.EnableInClassList("hidden", local || !ownedShip);
            sail.SetEnabled(manual && ship.DockedPortId != null && Session.HasRoute(ship.DockedPortId, port.Id));
            sail.text = ship.DockedPortId != null && !local && Session.HasRoute(ship.DockedPortId, port.Id)
                ? "Sail here · " + tradeSnapshot.TravelDays(ship.Id, port.Id) + " days" : "At sea · await arrival";
            Element<Button>("harborDisableRoute").EnableInClassList("hidden", !ownedShip || !ship.AutomationEnabled || Session.IsChallengeEnded);
            Element<Button>("harborRoutePlannerButton").EnableInClassList("hidden", !UsesItineraries);
            Element<Button>("harborRoutePlannerButton").SetEnabled(ownedShip);
            RefreshCommodityIntelligence(ship, port);
            SetText("harborSelectedHoldings", "Ship " + (local ? Q(ship.Cargo[SelectedGoodId()]) : "remote") + " · Warehouse " +
                (stock == null ? "none" : Q(stock.Inventory[SelectedGoodId()])));
            var selected = Session.Content.GetGood(SelectedGoodId());
            var detail = selected.Household == "None" ? selected.Description : selected.Household;
            SetText("tradeGoodDescription", detail + " / reference " + selected.Price + " coins per crate" +
                (stock == null ? "" : " / " + stock.Inventory[selected.Id] / EconomicUnits.QuantityScale + " whole crates in store"));
            Element<Label>("tradeGoodDescription").tooltip = string.Join("\n", Session.Content.Daily.Uses[selected.Id]);
            SetText("harborStockExplanation", stock == null ? "Complete a Trading Depot project or construct an eligible facility to gain finite company storage." :
                "One town stockpile. Facilities and completed depots provide finite capacity; warehouse trading also works without a factory.");
            SetText("harborProductionLabel", string.Join("\n", tradeSnapshot.PrivateFacilities.Values.Where(f => f.OwnerId == Session.Player.OwnerId && f.PortId == port.Id)
                .OrderBy(f => f.Id, StringComparer.Ordinal).Select(f => Session.Content.GetBuilding(f.Blueprint.BuildingId).Name + " [" + f.Id + "] · " +
                    (f.IsOperational ? f.Enabled ? ProductionRemedy(tradeSnapshot.PreviewFacilityProduction(f.Id, Session.Content)) : "Disabled — enable its operating policy." :
                    "Construction — ready day " + f.ConstructionCompletionDay + ", first work day " + f.FirstProductionDay) + " · " + f.BatchesProduced + " production days")));
            var valid = TryIndustryQuantity("quantityField", out var amount);
            var whole = valid && amount % tradeSnapshot.QuantityScale == 0;
            var canTrade = !Session.IsChallengeEnded && (HarborUsesLocalStock ? stock != null : ownedShip && manual && local);
            foreach (var direction in new[] { TradeDirection.Buy, TradeDirection.Sell })
            {
                var prefix = direction == TradeDirection.Buy ? "buy" : "sell";
                TradeAttempt preview = null;
                var text = "Enter a positive exact quantity.";
                try
                {
                    if (valid && (HarborUsesLocalStock || whole))
                    {
                        preview = HarborUsesLocalStock ? stock == null ? null : tradeSnapshot.PreviewWarehouseTrade(Session.Player.OwnerId, harborFacilityId,
                            new TradeCommand(direction, SelectedGoodId(), amount)) : tradeSnapshot.PreviewTrade(ship.Id, port.Id,
                            new TradeCommand(direction, SelectedGoodId(), amount));
                        text = preview == null ? "No company warehouse" :
                            tradeSnapshot.Model == SettlementModel.C && direction == TradeDirection.Sell && preview.Outcome != TradeOutcome.Traded ?
                                DraftOffer(port.Id, SelectedGoodId(), !HarborUsesLocalStock, Math.Min(amount,
                                    HarborUsesLocalStock ? stock.Inventory[SelectedGoodId()] : ship.Cargo[SelectedGoodId()]), amount) +
                                "\n" + TradeRemedy(preview.Outcome, HarborUsesLocalStock) :
                            direction == TradeDirection.Sell && preview.Outcome == TradeOutcome.Traded ?
                                "Net " + Money(preview.TraderCashChange.Delta) + "\nGross " + Money(preview.TotalAmount) +
                                " · Fee " + Money(preview.ServiceFee) :
                            (direction == TradeDirection.Buy ? "Pay " : "Gross ") + Money(preview.TotalAmount) +
                                (preview.Outcome == TradeOutcome.Traded ? "" : "\n" + TradeRemedy(preview.Outcome, HarborUsesLocalStock));
                    }
                    else if (valid) text = "Whole cargo only · use Warehouse for fractional trades.";
                }
                catch (OverflowException) { text = "Numeric limit exceeded. Reduce this order."; }
                SetText(prefix + "PreviewLabel", text);
                SetText(prefix + "Calculation", preview?.Price == null ? "No executable priced order." :
                    "First marginal " + Number(preview.Price.FirstMarginalPrice) + " → last " + Number(preview.Price.LastMarginalPrice) +
                    "; exact total " + Money(preview.TotalAmount) + "; average " + AverageExecutionPrice(preview) + "." + ServiceFeeText(preview));
                Element<Button>(prefix + "Button").text = direction == TradeDirection.Buy ? "Market → " + (HarborUsesLocalStock ? "Warehouse" : "Ship") :
                    (HarborUsesLocalStock ? "Warehouse" : "Ship") + " → Market";
                Element<Button>(prefix + "Button").SetEnabled(TradeIsOpen && canTrade && preview?.Outcome == TradeOutcome.Traded && (HarborUsesLocalStock || whole));
            }
            Element<Button>("quantityMaxBuy").SetEnabled(canTrade);
            Element<Button>("quantityMaxSell").SetEnabled(canTrade);
            RefreshHarborTransfers(ship, local, stock != null, manual, valid, whole, amount);
            RefreshApprovedTradeRows(ship, port, stock, local);
            RefreshModalStatus();
        }

        private void RefreshHarborTransfers(RegionalShipSnapshot ship, bool local, bool hasStore, bool manual, bool valid, bool whole, int amount)
        {
            var reasons = new List<string>();
            foreach (var direction in new[] { TransferDirection.ShipToWarehouse, TransferDirection.WarehouseToShip })
            {
                var unloading = direction == TransferDirection.ShipToWarehouse;
                var executable = false;
                var reason = !hasStore ? "Complete a depot project or construct local industry for storage." : !local ? "Dock at this town to move cargo." :
                    !manual ? ship.AutomationEnabled ? "Pause ship automation for manual loading." : "This ship/run is read-only." :
                    !valid || !whole ? "Enter a positive whole cargo quantity." : null;
                if (reason == null)
                {
                    try
                    {
                        var preview = tradeSnapshot.PreviewTransferGoods(Session.Player.OwnerId, ship.Id, harborFacilityId, direction, SelectedGoodId(), amount);
                        executable = preview.Outcome == TransferOutcome.Transferred;
                        reason = executable ? "Ready · no cash" : preview.Outcome == TransferOutcome.InsufficientInventory ? "Source stock short" :
                            "Destination full";
                    }
                    catch (InvalidOperationException exception) { reason = exception.Message; }
                    catch (ArgumentException exception) { reason = exception.Message; }
                }
                Element<Button>(unloading ? "harborUnloadButton" : "harborLoadButton").SetEnabled(executable && TradeIsOpen);
                Element<Button>(unloading ? "harborMaxUnload" : "harborMaxLoad").SetEnabled(hasStore && local && manual);
                reasons.Add((unloading ? "Unload: " : "Load: ") + reason);
            }
            SetText("harborTransferPreview", string.Join("\n", reasons));
        }

        private void HarborTransfer(TransferDirection direction) => Run(() =>
        {
            if (tradeShipId != Session.Player.Id) throw new InvalidOperationException("Select an owned ship to move cargo.");
            Session.Transfer(harborFacilityId, direction, SelectedGoodId(), ReadIndustryQuantity("quantityField", "Cargo quantity", false), tradeSnapshot);
        });

        private void MaximumHarborTransfer(TransferDirection direction) => Run(() =>
        {
            var amount = Session.Snapshot.MaximumTransferQuantity(Session.Player.OwnerId, tradeShipId, harborFacilityId, direction, SelectedGoodId());
            Element<TextField>("quantityField").SetValueWithoutNotify(Q(amount));
        }, false);

        private static string TradeRemedy(TradeOutcome outcome, bool localStock)
        {
            switch (outcome)
            {
                case TradeOutcome.InsufficientMarketInventory: return "Market stock is short. Lower the quantity or deliver/produce this good.";
                case TradeOutcome.InsufficientTraderInventory: return (localStock ? "Local company stock" : "Ship cargo") + " is short. Buy, load or produce this good first.";
                case TradeOutcome.InsufficientTraderFunds: return "Company cash is too low. Reduce the order or earn cash from a funded sale.";
                case TradeOutcome.InsufficientDemand: return "Order exceeds local demand. Try Max sell or compare towns.";
                case TradeOutcome.InsufficientMarketFunds: return "Market does not have enough cash. Reduce the sale or choose another funded customer.";
                case TradeOutcome.InsufficientCargoCapacity: return "Storage is full. Sell/unload goods or add real storage capacity.";
                default: return EconomicText.Outcome(outcome) + ". Adjust the good or order quantity.";
            }
        }

        private static string ProductionRemedy(ScheduledProductionOutcome outcome)
        {
            switch (outcome)
            {
                case ScheduledProductionOutcome.Produced: return "Ready with current stock and payroll";
                case ScheduledProductionOutcome.InputShortage: return "Inputs short — buy or unload recipe inputs";
                case ScheduledProductionOutcome.NoDemand: return "No current use for more output. Check regional demand.";
                case ScheduledProductionOutcome.PayrollShortage: return "Wages unfunded — earn company cash before the next work day";
                case ScheduledProductionOutcome.OutputLimit: return "Output ceiling — sell or ship output";
                case ScheduledProductionOutcome.WarehouseCapacity: return "Storage full — move goods or build capacity";
                case ScheduledProductionOutcome.Disabled: return "Disabled — enable the operating policy";
                default: return ArchipelagoLabSession.FacilityStatus(outcome);
            }
        }
    }
}
