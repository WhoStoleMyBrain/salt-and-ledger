using System;
using System.Linq;
using System.Numerics;
using Newtonsoft.Json;

namespace SaltAndLedger.Simulation
{
    /// <summary>Cumulative actual sources and sinks at one port. The Mint is recorded separately.</summary>
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class SettlementFlows
    {
        internal static readonly SettlementFlows Zero = new SettlementFlows();
        public long Shortfalls { get; }
        public long MarketPayouts { get; }
        public long PublicWages { get; }
        [JsonProperty(Required = Required.Default)]
        public long LocalIncome { get; }
        public bool ShouldSerializeLocalIncome() => LocalIncome != 0;
        public long FirmPurchases { get; }
        public long Retail { get; }
        public long OvershootUnits { get; }
        public long OvershootCost { get; }
        public long OvershootCount { get; }
        internal BigInteger Net => (BigInteger)Shortfalls + MarketPayouts + PublicWages + LocalIncome - FirmPurchases - Retail;
        internal bool Empty => LocalIncome == 0 && Shortfalls == 0 && MarketPayouts == 0 && PublicWages == 0 && FirmPurchases == 0 && Retail == 0;

        [JsonConstructor]
        internal SettlementFlows(long shortfalls = 0, long marketPayouts = 0, long publicWages = 0,
            long firmPurchases = 0, long retail = 0, long overshootUnits = 0, long overshootCost = 0, long overshootCount = 0,
            long localIncome = 0)
        {
            Shortfalls = shortfalls;
            MarketPayouts = marketPayouts;
            PublicWages = publicWages;
            LocalIncome = localIncome;
            FirmPurchases = firmPurchases;
            Retail = retail;
            OvershootUnits = overshootUnits;
            OvershootCost = overshootCost;
            OvershootCount = overshootCount;
        }

        internal bool ValidFor(SettlementModel model) =>
            LocalIncome >= 0 && (model == SettlementModel.C || LocalIncome == 0) &&
            Shortfalls >= 0 && MarketPayouts >= 0 && PublicWages >= 0 && FirmPurchases >= 0 && Retail >= 0 &&
            OvershootCount >= 0 && OvershootUnits >= OvershootCount && OvershootUnits <= (BigInteger)9999 * OvershootCount &&
            OvershootCost >= OvershootUnits && OvershootCost <= MarketPayouts && (OvershootCount == 0) == (OvershootCost == 0) &&
            (model == SettlementModel.C ? Shortfalls == 0 :
                model == SettlementModel.B && MarketPayouts == 0 && PublicWages == 0 && FirmPurchases == 0 && Retail == 0);

        internal SettlementFlows Add(long shortfall = 0, long payout = 0, long wages = 0, long purchase = 0,
            long retail = 0, int excess = 0, long cost = 0, long localIncome = 0)
        {
            checked
            {
                return new SettlementFlows(Shortfalls + shortfall, MarketPayouts + payout, PublicWages + wages,
                    FirmPurchases + purchase, Retail + retail, OvershootUnits + excess, OvershootCost + cost,
                    OvershootCount + (excess > 0 ? 1 : 0), LocalIncome + localIncome);
            }
        }
    }

    public sealed partial class RegionalWorldSnapshot
    {
        [JsonIgnore] public SettlementModel Model => RunIdentity?.Model ?? SettlementModel.A;
        // Reconstruct from the independent ownership, production, fiscal and capital records.
        // Called on restore as well as commits so stale or forged offsets cannot cancel out.
        internal bool SettlementReconciles()
        {
            if (Model == SettlementModel.A) return true;
            if (Economy == null || Circulation == null || DailyContent == null) return false;
            var purchases = BigInteger.Zero;
            foreach (var port in Ports.Values)
            {
                var flows = port.Flows;
                if (!flows.ValidFor(Model)) return false;
                var gross = Circulation.Commercial.Values.Where(c => c.PortId == port.Id)
                    .Aggregate(BigInteger.Zero, (sum, c) => sum + c.GrossLocalSales);
                if (Model == SettlementModel.B)
                {
                    if (flows.Shortfalls > gross) return false;
                    continue;
                }
                var residentDays = Towns.TryGetValue(port.Id, out var daily) ? daily.IncomeResidentDays : 0;
                if (residentDays < 0 || flows.LocalIncome != (BigInteger)residentDays * RunIdentity!.LocalIncomeRate)
                    return false;
                var wages = port.Facilities.Aggregate(BigInteger.Zero, (sum, f) =>
                    sum + (Sites.TryGetValue(f.Configuration.Instance.Id, out var site) ? site.TotalWage : 0));
                var town = Circulation.Towns[port.Id];
                var civic = (BigInteger)port.Configuration.Market.InitialMarketCash +
                    Circulation.MarketFeesReceived(port.Id) - town.TotalRelief;
                foreach (var bill in Investments.Values.Where(b => b.Port == port.Id))
                {
                    civic += bill.Cash;
                    if (bill.Kit.EndsWith("_ship", StringComparison.Ordinal)) civic -= Economy.Configuration.ShipLaborPayment;
                }
                if (Opportunities != null)
                    foreach (var entry in Opportunities.Entries)
                        if (entry.IsProject && entry.PortId == port.Id) civic += entry.ContributedCash;
                if (flows.MarketPayouts != gross || flows.Retail != port.City!.TotalRetailSpend ||
                    flows.PublicWages != wages || civic != port.MarketCash || town.TotalLevy != 0) return false;
                purchases += flows.FirmPurchases;
            }
            return Model == SettlementModel.B || purchases ==
                Accounting.Companies.Values.Aggregate(BigInteger.Zero, (sum, c) => sum + c.InventoryPurchases) +
                Investments.Values.Aggregate(BigInteger.Zero, (sum, b) => sum + (b.Payment - b.Cash));
        }

        [JsonIgnore] public BigInteger NetIssuance => Model == SettlementModel.A ? BigInteger.Zero :
            Ports.Values.Aggregate(BigInteger.Zero, (sum, p) => sum + p.Flows.Net);
    }

    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            private long CivicReceipt(WorkingPort port, BuildBill? bill, long payment)
            {
                if (before.Model != SettlementModel.C || bill == null) return payment;
                port.Flows = port.Flows.Add(purchase: checked(payment - bill.Cash));
                return bill.Cash;
            }

            // Called exactly once, before the stock update, on the same staged view as pricing.
            private void Settle(WorkingPort port, TradeAttempt trade, int residual)
            {
                if (trade.Outcome != TradeOutcome.Traded) return;
                var gross = trade.ExecutedAmount;
                if (before.Model == SettlementModel.B && trade.Direction == TradeDirection.Sell && gross > port.Cash)
                    port.Flows = port.Flows.Add(shortfall: gross - port.Cash);
                if (before.Model != SettlementModel.C) return;
                if (trade.Direction == TradeDirection.Buy)
                {
                    port.Flows = port.Flows.Add(purchase: gross);
                    return;
                }
                var excess = Math.Max(0, trade.Quantity - residual);
                var cost = excess == 0 ? 0 : gross - port.Quotes[trade.GoodId].Price(
                    new TradeCommand(TradeDirection.Sell, trade.GoodId, residual), trade.MarketInventoryChange.Before).TotalAmount;
                port.Flows = port.Flows.Add(payout: gross, excess: excess, cost: cost);
            }
        }
    }
}
