using System;
using System.Globalization;
using System.Linq;

namespace SaltAndLedger.Simulation
{
    /// <summary>Pure bounded proposals. Remote draft previews never grant execution permission.</summary>
    public static class CargoItineraryEvaluator
    {
        // A bill can advance while a ship is sailing or under manual control.
        // An order for a completed line stays valid but never changes cargo type.
        private static bool LineFulfilled(OpportunitySnapshot contract, string good) =>
            contract.Bill?.Materials.Any(m => m.GoodId == good && contract.Delivered(good) >= m.Quantity) == true;

        internal static bool IsFinishedDelivery(CargoItineraryCommand command, OpportunitySnapshot? contract) =>
            command.Kind == CargoItineraryCommandKind.DeliverContract &&
            (contract == null || contract.IsTerminal || LineFulfilled(contract, command.GoodId));

        public static void ValidatePolicy(RegionalWorldSnapshot snapshot, string shipId, CargoItineraryPolicy policy)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (policy == null) throw new ArgumentNullException(nameof(policy));
            var ship = snapshot.Ships[shipId];
            if (snapshot.RunIdentity?.ItineraryVersion != policy.Version || !snapshot.UsesPooledCompanyStorage ||
                snapshot.QuantityScale != EconomicUnits.QuantityScale ||
                (!ship.IsPlayer && snapshot.Companies[ship.OwnerId].Npc == null))
                throw new InvalidOperationException("Cargo itineraries require a player or company-controlled ship in a pooled itinerary run.");
            for (var i = 0; i < policy.Stops.Count; i++)
            {
                var stop = policy.Stops[i];
                var port = snapshot.Ports[stop.PortId];
                snapshot.GetPath(stop.PortId, policy.Stops[(i + 1) % policy.Stops.Count].PortId, ship.Configuration.Speed);
                foreach (var command in stop.Commands)
                {
                    _ = ship.Cargo[command.GoodId];
                    if (IsMarket(command.Kind)) _ = port.Quotes[command.GoodId];
                    if (command.ResalePortId != null && (command.ResalePortId == stop.PortId ||
                        !policy.Stops.Any(s => s.PortId == command.ResalePortId && s.Commands.Any(c =>
                            c.Kind == CargoItineraryCommandKind.SellToMarket && c.GoodId == command.GoodId))))
                        throw new ArgumentException("A paired purchase needs a matching sale order at another stop.", nameof(policy));
                    if (command.Kind == CargoItineraryCommandKind.DeliverContract)
                    {
                        if (!ship.IsPlayer) throw new ArgumentException("Only player ships can accept contract orders.", nameof(policy));
                        var contract = snapshot.Opportunities?.Entries.SingleOrDefault(item => item.Id == command.ContractId);
                        if (contract != null && (contract.IsProject || contract.PortId != stop.PortId ||
                            (contract.GoodId != command.GoodId && !LineFulfilled(contract, command.GoodId))))
                            throw new ArgumentException("A contract delivery must name its issuing town and required good.", nameof(policy));
                    }
                }
            }
        }

        public static CargoItineraryDecision Evaluate(RegionalWorldSnapshot snapshot, string shipId)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            var ship = snapshot.Ships[shipId];
            var policy = ship.Itinerary;
            var progress = ship.ItineraryProgress;
            if (policy == null || progress == null)
                return Status(snapshot, shipId, 0, 0, CargoItineraryDecisionKind.Paused,
                    CargoItineraryBlockReason.Disabled, "No cargo itinerary is applied.");
            var stop = policy.Stops[progress.StopIndex];
            if (!ship.AutomationEnabled)
                return Status(snapshot, shipId, progress.StopIndex, progress.ActionIndex, CargoItineraryDecisionKind.Paused,
                    CargoItineraryBlockReason.Disabled, "Manual control is enabled; itinerary progress and cargo are retained.");
            if (ship.DockedPortId == null)
            {
                var previous = policy.Stops[(progress.StopIndex + policy.Stops.Count - 1) % policy.Stops.Count].PortId;
                var matches = ship.DestinationPortId == stop.PortId && ship.OriginPortId == previous && progress.ActionIndex == 0;
                return Status(snapshot, shipId, progress.StopIndex, progress.ActionIndex,
                    matches ? CargoItineraryDecisionKind.ContinueSailing : CargoItineraryDecisionKind.Paused,
                    matches ? CargoItineraryBlockReason.Sailing : CargoItineraryBlockReason.WrongPort,
                    matches ? "Sailing to " + snapshot.Ports[stop.PortId].Name + "; next instruction starts after actual arrival." :
                        "This manual voyage is outside the itinerary's next stop. Pause and return to that stop.");
            }
            if (ship.DockedPortId != stop.PortId)
                return Status(snapshot, shipId, progress.StopIndex, progress.ActionIndex, CargoItineraryDecisionKind.Paused,
                    CargoItineraryBlockReason.WrongPort, "Dock at " + snapshot.Ports[stop.PortId].Name + " to resume this exact instruction.");
            if (progress.OperationsDay == snapshot.Day && progress.OperationsUsed >= CargoItineraryPolicy.MaximumDailyOperations)
                return Status(snapshot, shipId, progress.StopIndex, progress.ActionIndex, CargoItineraryDecisionKind.Wait,
                    CargoItineraryBlockReason.DailyLimit, "Eight itinerary operations used today; advance a day to resume the next instruction.");
            if (progress.ActionIndex == stop.Commands.Count)
                return new CargoItineraryDecision(snapshot, shipId, CargoItineraryDecisionKind.Depart, CargoItineraryBlockReason.None,
                    "This stop's orders are finished; sail to " + snapshot.Ports[policy.Stops[(progress.StopIndex + 1) % policy.Stops.Count].PortId].Name + ".",
                    progress.StopIndex, progress.ActionIndex,
                    departure: new SailCommand(policy.Stops[(progress.StopIndex + 1) % policy.Stops.Count].PortId));
            return PreviewValidatedCommand(snapshot, shipId, policy, progress.StopIndex, progress.ActionIndex);
        }

        public static CargoItineraryDecision PreviewCommand(RegionalWorldSnapshot snapshot, string shipId,
            CargoItineraryPolicy policy, int stopIndex, int actionIndex)
        {
            ValidatePolicy(snapshot, shipId, policy);
            return PreviewValidatedCommand(snapshot, shipId, policy, stopIndex, actionIndex);
        }

        private static CargoItineraryDecision PreviewValidatedCommand(RegionalWorldSnapshot snapshot, string shipId,
            CargoItineraryPolicy policy, int stopIndex, int actionIndex)
        {
            if (stopIndex < 0 || stopIndex >= policy.Stops.Count || actionIndex < 0 || actionIndex >= policy.Stops[stopIndex].Commands.Count)
                throw new ArgumentOutOfRangeException(nameof(actionIndex));
            var command = policy.Stops[stopIndex].Commands[actionIndex];
            var ship = snapshot.Ships[shipId];
            var port = snapshot.Ports[policy.Stops[stopIndex].PortId];
            var topUp = command.Kind == CargoItineraryCommandKind.LoadWithMarketTopUp;
            var loading = topUp || command.Kind == CargoItineraryCommandKind.LoadFromCompanyTownStock;
            var buying = command.Kind == CargoItineraryCommandKind.BuyFromMarket;
            var acquiring = buying || loading;
            var cargo = ship.Cargo[command.GoodId];
            var free = ship.CargoCapacity - ship.CargoUnits;
            var minimum = command.MinimumQuantity;
            CargoItineraryDecision Block(CargoItineraryBlockReason reason, string text) =>
                new CargoItineraryDecision(snapshot, shipId,
                    command.ShortagePolicy == CargoItineraryShortagePolicy.Skip ? CargoItineraryDecisionKind.Skip : CargoItineraryDecisionKind.Wait,
                    reason, (command.ShortagePolicy == CargoItineraryShortagePolicy.Skip ? "Skip this visit: " : "Waiting at " + port.Name + ": ") + text,
                    stopIndex, actionIndex, command);
            if (acquiring && !ship.IsPlayer && snapshot.Companies[ship.OwnerId].Npc!.Businesses.Any(b => b.AssetId == shipId &&
                (b.Status == NpcBusinessStatus.Draining ||
                 (b.ReplacementRoute != null && b.Route?.Identity != b.ReplacementRoute.Identity &&
                  b.ReplacementRoute.Legs.All(l =>
                      (l.SourceFacilityId == null || snapshot.PrivateFacilities[l.SourceFacilityId].IsOperational) &&
                      (l.DestinationFacilityId == null || snapshot.PrivateFacilities[l.DestinationFacilityId].IsOperational))))))
                return Block(CargoItineraryBlockReason.AssignmentTransition, "Complete deliveries with the remaining cargo before taking on a new assignment.");
            if (acquiring && free < minimum)
                return Block(CargoItineraryBlockReason.CargoFull, "Hold has " + Quantity(free) + " free; free space for " + Quantity(minimum) + " " + command.GoodId + ".");
            var contract = command.Kind == CargoItineraryCommandKind.DeliverContract
                ? snapshot.Opportunities?.Entries.SingleOrDefault(item => item.Id == command.ContractId) : null;
            if (IsFinishedDelivery(command, contract))
                return new CargoItineraryDecision(snapshot, shipId, CargoItineraryDecisionKind.Skip,
                    CargoItineraryBlockReason.ContractUnavailable,
                    "This delivery is complete or the contract has ended. Keep the cargo and skip this order. Edit it to deliver another good.",
                    stopIndex, actionIndex, command);
            if (contract != null && contract.GoodId != command.GoodId)
                return Block(CargoItineraryBlockReason.ContractUnavailable, "The contract currently requires another good.");
            if (!acquiring && cargo < minimum)
                return Block(CargoItineraryBlockReason.SourceStock, "Ship carries " + Quantity(cargo) + " " + command.GoodId + "; need at least " + Quantity(minimum) + ".");
            if (command.Kind == CargoItineraryCommandKind.DeliverContract)
            {
                if (ship.DockedPortId != port.Id)
                    return Block(CargoItineraryBlockReason.WrongPort, "Delivery requires actual arrival at " + port.Name + ". Current cargo is not reserved.");
                var quantity = Whole(Math.Min(command.MaximumQuantity, snapshot.MaximumContractDelivery(shipId, contract!.Id)));
                if (quantity < minimum)
                {
                    var blocked = snapshot.PreviewContractDelivery(shipId, contract.Id, minimum);
                    return Block(CargoItineraryBlockReason.ContractUnavailable, blocked.Reason);
                }
                var delivery = snapshot.PreviewContractDelivery(shipId, contract.Id, quantity);
                if (!delivery.Success) return Block(CargoItineraryBlockReason.ContractUnavailable, delivery.Reason);
                return new CargoItineraryDecision(snapshot, shipId, CargoItineraryDecisionKind.Execute, CargoItineraryBlockReason.None,
                    "Deliver " + Quantity(quantity) + " " + command.GoodId + " under " + contract.Id + " for " + Money(delivery.Payment) +
                    " coins from its funded contract account; then advance.", stopIndex, actionIndex, command,
                    contractId: contract.Id, contractQuantity: quantity);
            }
            if (!IsMarket(command.Kind))
            {
                if (!snapshot.CompanyStockpiles.TryGetValue(CompanyStockpileSnapshot.StoreId(ship.OwnerId, port.Id), out var store))
                    return Block(CargoItineraryBlockReason.MissingCompanyStock, "Build owned industry or complete a Trading Depot here to create company town stock.");
                var operatingReserve = !ship.IsPlayer && loading
                    ? store.Policy.Rules.FirstOrDefault(r => r.GoodId == command.GoodId && r.BuyEnabled)?.BuyTarget ?? 0 : 0;
                if (topUp)
                {
                    if (ship.DockedPortId != port.Id)
                        return Block(CargoItineraryBlockReason.WrongPort, "A combined load requires the actual dock.");
                    var load = new LoadQuote(command, port.Quotes[command.GoodId],
                        Math.Max(0, store.Inventory[command.GoodId] - Math.Max(0, operatingReserve - command.WarehouseReserve)),
                        free, port.Inventory[command.GoodId], port.MarketCash, ship.Cash, snapshot.Model);
                    if (load.Quantity == 0)
                        return Block(load.Reason, "Cannot complete the minimum load (" + load.Reason + "). No purchase.");
                    return new CargoItineraryDecision(snapshot, shipId, CargoItineraryDecisionKind.Execute, CargoItineraryBlockReason.None,
                        "Load " + Quantity(load.Quantity) + " " + command.GoodId + " from " + Quantity(load.PrivateQuantity) +
                        " owned and " + Quantity(load.MarketQuantity) + " bought for " + Money(load.Cost) + " coins." +
                        (load.Unfilled == 0 ? "" : " Short " + Quantity(load.Unfilled) + " (" + load.Reason + ")."),
                        stopIndex, actionIndex, command, load: load);
                }
                var source = loading ? Math.Max(0, store.Inventory[command.GoodId] - Math.Max(operatingReserve, command.WarehouseReserve)) : cargo;
                var space = loading ? free : store.Capacity - store.StoredUnits;
                var quantity = Whole(Math.Min(command.MaximumQuantity, Math.Min(source, space)));
                if (quantity < minimum)
                {
                    if (source < minimum)
                        return Block(command.WarehouseReserve > 0 ? CargoItineraryBlockReason.WarehouseReserve : CargoItineraryBlockReason.SourceStock,
                            "Need " + Quantity(minimum) + " " + command.GoodId + " in company stock after its " + Quantity(command.WarehouseReserve) + " reserve; " + Quantity(source) + " available.");
                    return Block(CargoItineraryBlockReason.WarehouseFull, "Company stock has " + Quantity(space) + " space; sell or use stock before unloading.");
                }
                // The real town pool is also the transfer owner for a standalone Trading Depot.
                return new CargoItineraryDecision(snapshot, shipId, CargoItineraryDecisionKind.Execute, CargoItineraryBlockReason.None,
                    (loading ? "Load " : "Unload ") + Quantity(quantity) + " " + command.GoodId + "; no cash changes. Then advance to the next instruction.",
                    stopIndex, actionIndex, command, transfer: new IndustrialTransferCommand(store.Id,
                        loading ? TransferDirection.WarehouseToShip : TransferDirection.ShipToWarehouse, command.GoodId, quantity));
            }
            var stock = port.Inventory[command.GoodId];
            var direction = buying ? TradeDirection.Buy : TradeDirection.Sell;
            var quote = port.Quotes[command.GoodId];
            if (buying && stock < minimum)
                return Block(CargoItineraryBlockReason.SourceStock, "Market has " + Quantity(stock) + " " + command.GoodId + "; need at least " + Quantity(minimum) + ".");
            if (!buying && int.MaxValue - stock < minimum)
                return Block(CargoItineraryBlockReason.MarketCapacity, "The market has no room for this minimum cargo order.");
            var budget = buying ? Math.Min(Math.Max(0, ship.Cash - command.CashReserve), command.MaximumExpenditure) : 0;
            var saleLimit = snapshot.SaleLimit(port.Id, command.GoodId, direction, true);
            if (saleLimit < minimum)
                return Block(CargoItineraryBlockReason.Demand, snapshot.PurchaseDemandAt(port.Id, command.GoodId).Reason);
            var selected = Whole(TradeQuantityCalculator.Maximum(quote, direction, stock, cargo, port.MarketCash, ship.Cash,
                free, command.MaximumQuantity, command.MarginalPriceLimit, buying ? ship.Cash - budget : 0, snapshot.Model, saleLimit));
            if (selected < minimum)
            {
                if (command.MarginalPriceLimit != 0 && !TradeQuantityCalculator.MeetsPrice(quote, direction, stock, minimum, command.MarginalPriceLimit))
                    return Block(CargoItineraryBlockReason.PriceLimit, "The worst marginal " + (buying ? "ask exceeds the ceiling" : "bid is below the floor") + "; change the draft limit or wait for quotes to change.");
                if (buying && !quote.FitsBudget(direction, stock, minimum, ship.Cash))
                    return Block(CargoItineraryBlockReason.CompanyFunds, "Company cash " + Money(ship.Cash) + " cannot fund " + Quantity(minimum) + " " + command.GoodId + ".");
                if (buying && !quote.FitsBudget(direction, stock, minimum, Math.Max(0, ship.Cash - command.CashReserve)))
                    return Block(CargoItineraryBlockReason.CashReserve, "Preserving " + Money(command.CashReserve) + " company coins prevents this minimum purchase.");
                if (buying && !quote.FitsBudget(direction, stock, minimum, command.MaximumExpenditure))
                    return Block(CargoItineraryBlockReason.ExpenditureLimit, "The per-order spending cap prevents this minimum purchase.");
                if (snapshot.Model == SettlementModel.A && !buying && !quote.FitsBudget(direction, stock, minimum, port.MarketCash))
                    return Block(CargoItineraryBlockReason.MarketFunds, "Market has " + Money(port.MarketCash) + " coins; can afford " + Quantity(selected) + " " + command.GoodId + " under this order. Retain cargo or skip.");
                return Block(CargoItineraryBlockReason.AccountCapacity, "The receiving cash account has insufficient numeric headroom.");
            }
            if (command.ResalePortId != null)
            {
                var destination = snapshot.Ports[command.ResalePortId];
                var destinationStock = destination.Inventory[command.GoodId];
                var feeDenominator = snapshot.Circulation?.Configuration.FeesEnabled == true ? CirculationConfiguration.FeeDenominator : 0;
                var maximum = Math.Min(Math.Max(0, selected - cargo), Math.Max(0, int.MaxValue - destinationStock - cargo));
                var payingCash = destination.MarketCash;
                if (snapshot.Model == SettlementModel.C)
                {
                    var room = snapshot.PurchaseDemandAt(destination.Id, command.GoodId).WholeLimit;
                    maximum = Math.Min(maximum, Math.Max(0, room - cargo));
                    if (maximum < minimum) return Block(CargoItineraryBlockReason.Demand, "This destination already has enough for the planned delivery.");
                }
                if (snapshot.Model == SettlementModel.A && cargo > 0 && cargo <= int.MaxValue - destinationStock &&
                    destination.Quotes[command.GoodId].FitsBudget(TradeDirection.Sell, destinationStock, cargo, payingCash))
                    payingCash -= destination.Quotes[command.GoodId].Price(new TradeCommand(TradeDirection.Sell, command.GoodId, cargo), destinationStock).TotalAmount;
                else if (cargo > 0) payingCash = 0;
                selected = RegionalWorldState.LargestAvailableShipment(quote, destination.Quotes[command.GoodId], stock,
                    destinationStock + Math.Min(cargo, int.MaxValue - destinationStock), snapshot.QuantityScale,
                    maximum / snapshot.QuantityScale, budget, payingCash, feeDenominator, snapshot.Model) * snapshot.QuantityScale;
                if (selected < minimum)
                    return Block(CargoItineraryBlockReason.PriceLimit, "Current destination quantities and prices do not clear a profitable new purchase.");
            }
            if (command.ProtectCostBasis)
            {
                var costs = snapshot.Accounting.Stores["ship:" + shipId];
                selected = LargestCoveredSale(snapshot, shipId, port.Id, command.GoodId, quote, stock, selected, minimum, costs);
                if (selected == 0)
                    return Block(CargoItineraryBlockReason.PriceLimit, "Net proceeds do not recover this cargo's FIFO acquisition cost.");
            }
            var trade = new PortTradeCommand(port.Id, direction, command.GoodId, selected);
            var preview = snapshot.PreviewTrade(shipId, port.Id, trade.Trade);
            return new CargoItineraryDecision(snapshot, shipId, CargoItineraryDecisionKind.Execute, CargoItineraryBlockReason.None,
                (buying ? "Buy " : "Sell ") + Quantity(selected) + " " + command.GoodId + " for exactly " + Money(preview.ExecutedAmount) + " coins at current quotes; then advance.",
                stopIndex, actionIndex, command, trade: trade, preview: preview);
        }

        internal static int LargestCoveredSale(RegionalWorldSnapshot snapshot, string ship, string port, string good,
            MarketQuote quote, int stock, int maximum, int minimum, InventoryCostSnapshot costs)
        {
            bool Covered(int quantity) => quantity > 0 && snapshot.PreviewTrade(ship, port,
                new TradeCommand(TradeDirection.Sell, good, quantity)).NetProceeds >= costs.GetFifoCost(good, quantity);
            if (Covered(maximum)) return maximum;

            // FIFO lot boundaries change the acquisition cost slope. Within each lot, marginal
            // bids decline. Look for a profitable prefix on either side of that lot's margin peak.
            var best = 0;
            var offset = 0L;
            var step = EconomicUnits.QuantityScale;
            var fee = snapshot.Circulation?.Configuration.FeesEnabled == true ? CirculationConfiguration.FeeDenominator : 0;
            foreach (var lot in costs.Goods[good].Lots)
            {
                var lower = (int)Math.Max(minimum / step, (offset + step - 1) / step);
                offset += lot.Quantity;
                var upper = (int)Math.Min(maximum / step, offset / step);
                if (lower > upper) { if (offset >= maximum) break; continue; }
                if (Covered(upper * step)) best = upper * step;
                else
                {
                    var peakLow = lower;
                    var peakHigh = upper;
                    while (peakLow < peakHigh)
                    {
                        var middle = (peakLow + peakHigh + 1) / 2;
                        var bid = quote.Pricing?.PriceAtEdge(TradeDirection.Sell, stock + middle * step) ?? quote.Bid;
                        var net = fee == 0 ? bid : bid * (fee - 1m) / fee;
                        if (net * lot.OriginalQuantity >= lot.OriginalCost) peakLow = middle;
                        else peakHigh = middle - 1;
                    }
                    for (var probe = Math.Min(upper, peakLow + 1); probe >= Math.Max(lower, peakLow - 1); probe--)
                    {
                        if (!Covered(probe * step)) continue;
                        var lo = probe;
                        var hi = upper;
                        while (lo < hi)
                        {
                            var middle = (lo + hi + 1) / 2;
                            if (Covered(middle * step)) lo = middle;
                            else hi = middle - 1;
                        }
                        best = Math.Max(best, lo * step);
                        break;
                    }
                }
                if (offset >= maximum) break;
            }
            return best;
        }

        private static bool IsMarket(CargoItineraryCommandKind kind) => kind == CargoItineraryCommandKind.BuyFromMarket || kind == CargoItineraryCommandKind.SellToMarket;
        private static int Whole(int quantity) => quantity - quantity % EconomicUnits.QuantityScale;
        private static string Quantity(int value) => ((decimal)value / EconomicUnits.QuantityScale).ToString("0.####", CultureInfo.InvariantCulture);
        private static string Money(long value) => ((decimal)value / EconomicUnits.MoneyScale).ToString("0.####", CultureInfo.InvariantCulture);
        private static CargoItineraryDecision Status(RegionalWorldSnapshot snapshot, string shipId, int stop, int action,
            CargoItineraryDecisionKind kind, CargoItineraryBlockReason reason, string text) =>
            new CargoItineraryDecision(snapshot, shipId, kind, reason, text, stop, action);
    }
}
