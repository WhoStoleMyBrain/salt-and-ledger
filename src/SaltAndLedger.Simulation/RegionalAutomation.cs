using System;

namespace SaltAndLedger.Simulation
{
    public sealed class RegionalDecision
    {
        public RegionalWorldSnapshot Before { get; }
        public string ShipId { get; }
        public AutomationStage Stage { get; }
        public AutomationAction Action { get; }
        public string Reason { get; }
        public AutomationDecision? Detail { get; }
        public IndustrialRouteDecision? IndustrialDetail { get; }
        public CargoItineraryDecision? ItineraryDetail { get; }
        public bool ShouldSerializeItineraryDetail() => ItineraryDetail != null;
        public int SelectedQuantity => ItineraryDetail?.SelectedQuantity ?? IndustrialDetail?.SelectedQuantity ?? Detail?.SelectedQuantity ?? 0;
        public TradeAttempt? Preview => ItineraryDetail?.Preview ?? IndustrialDetail?.Preview ?? Detail?.Preview;
        internal RegionalDecision(RegionalWorldSnapshot before, string shipId, AutomationStage stage,
            AutomationAction action, string reason, AutomationDecision? detail = null)
        { Before = before; ShipId = shipId; Stage = stage; Action = action; Reason = reason; Detail = detail; }

        internal RegionalDecision(IndustrialRouteDecision detail)
        {
            Before = detail.Before; ShipId = detail.ShipId; IndustrialDetail = detail; Reason = detail.Reason;
            Stage = detail.Action == IndustrialRouteAction.ContinueSailing ? AutomationStage.InTransit :
                detail.Stage == IndustrialRouteStage.AcquireOutbound ? AutomationStage.OutboundLoading :
                detail.Stage == IndustrialRouteStage.DeliverOutbound ? AutomationStage.OutboundSale :
                detail.Stage == IndustrialRouteStage.AcquireReturn ? AutomationStage.ReturnLoading : AutomationStage.ReturnSale;
            Action = detail.Action == IndustrialRouteAction.LoadAndDepart ? AutomationAction.LoadAndDepart :
                detail.Action == IndustrialRouteAction.Unload ? AutomationAction.Unload :
                detail.Action == IndustrialRouteAction.AdvanceStage ? AutomationAction.AdvanceStage :
                detail.Action == IndustrialRouteAction.BuyAndDepart ? AutomationAction.BuyAndDepart :
                detail.Action == IndustrialRouteAction.Sell ? AutomationAction.Sell :
                detail.Action == IndustrialRouteAction.Depart ? AutomationAction.Depart :
                detail.Action == IndustrialRouteAction.ContinueSailing ? AutomationAction.ContinueSailing :
                detail.Action == IndustrialRouteAction.Wait ? AutomationAction.Wait : AutomationAction.Pause;
        }
        internal RegionalDecision(CargoItineraryDecision detail)
        {
            Before = detail.Before; ShipId = detail.ShipId; ItineraryDetail = detail; Reason = detail.Reason;
            Stage = detail.Kind == CargoItineraryDecisionKind.ContinueSailing ? AutomationStage.InTransit : AutomationStage.OutboundLoading;
            Action = detail.Kind == CargoItineraryDecisionKind.Execute ? AutomationAction.ExecuteItinerary :
                detail.Kind == CargoItineraryDecisionKind.Skip ? AutomationAction.AdvanceStage :
                detail.Kind == CargoItineraryDecisionKind.Depart ? AutomationAction.Depart :
                detail.Kind == CargoItineraryDecisionKind.ContinueSailing ? AutomationAction.ContinueSailing :
                detail.Kind == CargoItineraryDecisionKind.Wait ? AutomationAction.Wait : AutomationAction.Pause;
        }
    }

    /// <summary>Projects one actor's route into the proven evaluator; never owns economic state.</summary>
    public static class RegionalAutomation
    {
        public static RegionalDecision Evaluate(RegionalWorldSnapshot snapshot, string shipId)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            var ship = snapshot.Ships[shipId];
            if (ship.Itinerary != null)
                return new RegionalDecision(CargoItineraryEvaluator.Evaluate(snapshot, shipId));
            if (ship.IndustrialPolicy != null)
                return new RegionalDecision(IndustrialRouteEvaluator.Evaluate(snapshot, shipId));
            if (!ship.AutomationEnabled || ship.Policy == null)
                return new RegionalDecision(snapshot, shipId, AutomationStage.Suspended, AutomationAction.Pause,
                    "Automation is paused; enable it to execute the configured route.");
            var policy = ship.Policy;
            ValidatePolicy(snapshot, shipId, policy);
            if (ship.DockedPortId != null && ship.DockedPortId != policy.OriginPortId &&
                ship.DockedPortId != policy.DestinationPortId)
                return new RegionalDecision(snapshot, shipId, AutomationStage.Suspended, AutomationAction.Pause,
                    "The ship is outside this route. Pause and sail to a route port, or apply a different route.");
            var projected = Project(snapshot, shipId, policy);
            var detail = RoutePolicyEvaluator.Evaluate(projected, policy, true,
                ship.Configuration.MinimumOriginStock, ship.Configuration.MinimumReturnStock, snapshot.QuantityScale);
            if (snapshot.Circulation != null && detail.Trade != null)
                detail = new AutomationDecision(detail.Before, detail.Stage, detail.Action, detail.Reason,
                    detail.Trade, detail.Departure, snapshot.PreviewTrade(shipId, detail.Trade.PortId, detail.Trade.Trade));
            if (detail.Reason == AutomationReason.SourceStockThreshold)
            {
                var threshold = detail.Stage == AutomationStage.OutboundLoading
                    ? ship.Configuration.MinimumOriginStock : ship.Configuration.MinimumReturnStock;
                return new RegionalDecision(snapshot, shipId, detail.Stage, AutomationAction.Wait,
                    "Waiting for source stock to reach " + threshold + " units before loading.", detail);
            }
            return new RegionalDecision(snapshot, shipId, detail.Stage, detail.Action, Explain(detail.Reason), detail);
        }

        internal static void ValidatePolicy(RegionalWorldSnapshot snapshot, string shipId, TradeRoutePolicy policy)
        {
            snapshot.GetPath(policy.OriginPortId, policy.DestinationPortId, snapshot.Ships[shipId].Configuration.Speed);
            // Disabled evaluation still validates canonical commodities and quotes.
            RoutePolicyEvaluator.Evaluate(Project(snapshot, shipId, policy), policy, false,
                quantityStep: snapshot.QuantityScale);
        }

        private static MaritimeWorldSnapshot Project(RegionalWorldSnapshot snapshot, string shipId, TradeRoutePolicy policy)
        {
            var ship = snapshot.Ships[shipId];
            return new MaritimeWorldSnapshot(snapshot.Day,
                new[] { snapshot.Ports[policy.OriginPortId].Market, snapshot.Ports[policy.DestinationPortId].Market },
                ship.OwnerId, ship.Cash, ship.Ship,
                snapshot.GetPath(policy.OriginPortId, policy.DestinationPortId, ship.Configuration.Speed).DurationDays,
                snapshot.Model == SettlementModel.A ? null : snapshot);
        }

        public static string Explain(AutomationReason reason)
        {
            switch (reason)
            {
                case AutomationReason.PurchaseReady: return "Buy the largest qualifying shipment within stock, cargo, marginal price, cash reserve and expenditure limits; then depart.";
                case AutomationReason.Demand: return "Current demand is covered. Retain the cargo until stock leaves.";
                case AutomationReason.SaleReady: return "Sell eligible cargo at the current bids for the accepted quantity.";
                case AutomationReason.ShipmentReady: return "Carried cargo already meets the departure minimum.";
                case AutomationReason.Sailing: return "Sailing; arrival requires the remaining economic days.";
                case AutomationReason.EmptyReturnAllowed: return "The configured route permits an empty return.";
                case AutomationReason.Disabled: return "Automation is paused.";
                case AutomationReason.UnexpectedCargo: return "Cargo is outside the configured commodities; pause and intervene manually.";
                case AutomationReason.MixedCargo: return "Mixed directional cargo requires manual intervention.";
                case AutomationReason.MinimumExceedsCapacity: return "The minimum shipment exceeds ship capacity.";
                case AutomationReason.InsufficientInventory: return "Source stock cannot supply the minimum shipment; inspect its production schedule.";
                case AutomationReason.BuyPriceLimit: return "The worst marginal purchase price exceeds the buying limit before the minimum shipment is reached.";
                case AutomationReason.SellPriceLimit: return "Current marginal bids are below the minimum selling price; cargo is retained.";
                case AutomationReason.InsufficientTraderFunds: return "Trader cash cannot fund a qualifying shipment.";
                case AutomationReason.CashReserve: return "The cash reserve prevents a qualifying purchase.";
                case AutomationReason.InsufficientMarketFunds: return "Destination market cash cannot fund eligible cargo; goods stay aboard.";
                case AutomationReason.MarketInventoryFull: return "The receiving market has no stock space.";
                case AutomationReason.PurchaseExpenditureLimit: return "The total purchase expenditure cap prevents the minimum shipment.";
                case AutomationReason.SourceStockThreshold: return "Waiting for the configured source stock threshold before loading.";
                default: throw new ArgumentOutOfRangeException(nameof(reason));
            }
        }
    }
}
