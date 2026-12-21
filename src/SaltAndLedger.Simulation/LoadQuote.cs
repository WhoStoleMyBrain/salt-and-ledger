using System;

namespace SaltAndLedger.Simulation
{
    /// <summary>One instruction, with a private FIFO prefix and a paid market suffix.</summary>
    public sealed class LoadQuote
    {
        public int PrivateQuantity { get; }
        public int MarketQuantity { get; }
        public int Quantity => checked(PrivateQuantity + MarketQuantity);
        public int Unfilled { get; }
        public TradePrice? Price { get; }
        public long Cost => Price?.TotalAmount ?? 0;
        public CargoItineraryBlockReason Reason { get; }

        internal LoadQuote(CargoItineraryCommand order, MarketQuote quote, int owned, int free,
            int stock, long marketCash, long companyCash, SettlementModel model = SettlementModel.A)
        {
            Unfilled = order.MaximumQuantity;
            var target = Math.Min(free, order.MaximumQuantity);
            var usable = Math.Min(target, Math.Max(0, owned - order.WarehouseReserve));
            var spending = Math.Min(order.MaximumExpenditure, Math.Max(0, companyCash - order.CashReserve));
            var paid = TradeQuantityCalculator.Maximum(quote, TradeDirection.Buy, stock, 0, marketCash,
                companyCash, target - usable, target - usable, order.MarginalPriceLimit, companyCash - spending, model);
            var total = (usable + paid) / EconomicUnits.QuantityScale * EconomicUnits.QuantityScale;
            if (total < order.MaximumQuantity)
            {
                var wanted = Math.Max(order.MinimumQuantity, checked(total + EconomicUnits.QuantityScale));
                var gap = wanted - usable;
                Reason = free < wanted ? CargoItineraryBlockReason.CargoFull :
                    gap > stock ? (owned > usable ? CargoItineraryBlockReason.WarehouseReserve : CargoItineraryBlockReason.SourceStock) :
                    order.MarginalPriceLimit > 0 && !TradeQuantityCalculator.MeetsPrice(quote, TradeDirection.Buy,
                        stock, gap, order.MarginalPriceLimit) ? CargoItineraryBlockReason.PriceLimit :
                    model != SettlementModel.C && !quote.FitsBudget(TradeDirection.Buy, stock, gap, long.MaxValue - marketCash) ? CargoItineraryBlockReason.AccountCapacity :
                    spending == order.MaximumExpenditure ? CargoItineraryBlockReason.ExpenditureLimit :
                    order.CashReserve > 0 ? CargoItineraryBlockReason.CashReserve : CargoItineraryBlockReason.CompanyFunds;
            }
            if (total < order.MinimumQuantity) return;
            PrivateQuantity = Math.Min(total, usable);
            MarketQuantity = total - PrivateQuantity;
            Unfilled -= total;
            if (MarketQuantity > 0)
                Price = quote.Price(new TradeCommand(TradeDirection.Buy, order.GoodId, MarketQuantity), stock);
        }
    }
}
