using System;

namespace SaltAndLedger.Simulation
{
    /// <summary>Market side of a sale, given a transferable quantity. No assignment or reservation.</summary>
    public sealed class SaleQuote
    {
        public int Requested { get; }
        public int Accepted { get; }
        public string Reason { get; }
        public PurchaseDemand? Demand { get; }
        public TradePrice? Price { get; }
        public long Gross => Price?.TotalAmount ?? 0;
        public long Fee { get; }
        public long Net => Gross - Fee;
        public long Shortfall { get; }
        public long CivicFee { get; }
        public long HouseholdFee => Fee - CivicFee;

        internal SaleQuote(int requested, PurchaseDemand? demand, string reason, TradeAttempt? sale, long shortfall)
        {
            Requested = requested;
            Accepted = sale?.ExecutedQuantity ?? 0;
            Reason = reason;
            Demand = demand;
            Price = sale?.Price;
            Fee = sale?.ServiceFee ?? 0;
            CivicFee = sale?.MarketServiceFee ?? 0;
            Shortfall = shortfall;
        }
    }

    public sealed partial class RegionalWorldSnapshot
    {
        internal int SaleLimit(string port, string good, TradeDirection direction, bool whole)
        {
            if (Model != SettlementModel.C || direction != TradeDirection.Sell) return int.MaxValue;
            var demand = PurchaseDemandAt(port, good);
            return whole ? demand.WholeLimit : demand.Remaining;
        }

        public SaleQuote QuoteSale(string ownerId, string portId, string goodId, int quantity, bool whole,
            SettlementModel? model = null, long minimumBid = 0, int minimumQuantity = 1)
        {
            var policy = model ?? Model;
            if (quantity < 0 || minimumQuantity < 1 || minimumBid < 0 || !Enum.IsDefined(typeof(SettlementModel), policy))
                throw new ArgumentOutOfRangeException(nameof(quantity));
            var port = Ports[portId];
            var company = Companies[ownerId];
            var quote = port.Quotes[goodId];
            var stock = port.Inventory[goodId];
            var demand = policy == SettlementModel.C ? PurchaseDemandAt(portId, goodId) : (PurchaseDemand?)null;
            var limit = (whole ? demand?.WholeLimit : demand?.Remaining) ?? int.MaxValue;
            var step = whole ? QuantityScale : 1;
            var accepted = TradeQuantityCalculator.Maximum(quote, TradeDirection.Sell, stock, quantity,
                port.MarketCash, company.Cash, 0, quantity, minimumBid, model: policy, saleLimit: limit);
            accepted -= accepted % step;
            var reason = accepted == quantity ? "Full quantity" :
                quantity - accepted < step ? "Only whole cargo can be delivered." :
                int.MaxValue - stock - accepted < step ? "No more storage space." :
                limit - accepted < step ? demand!.Value.Reason :
                minimumBid > 0 && !TradeQuantityCalculator.MeetsPrice(quote, TradeDirection.Sell, stock, accepted + step, minimumBid)
                    ? "The next bid falls below the requested price." :
                policy == SettlementModel.A ? "Insufficient market funds." : "Company cash account full.";
            if (accepted < minimumQuantity)
                return new SaleQuote(quantity, demand, accepted > 0 ? "Below minimum. " + reason : reason, null, 0);
            var gross = TradeCalculator.Preview(quote, new TradeCommand(TradeDirection.Sell, goodId, accepted),
                stock, quantity, port.MarketCash, company.Cash, null, policy, limit);
            var sale = Circulation?.Preview(ownerId, portId, port.City!.HouseholdCash, gross,
                Opportunities?.HasCommercialPrivilege(ownerId, portId, Day) == true) ?? gross;
            return new SaleQuote(quantity, demand, reason, sale,
                policy == SettlementModel.B ? Math.Max(0, sale.ExecutedAmount - port.MarketCash) : 0);
        }
    }
}
