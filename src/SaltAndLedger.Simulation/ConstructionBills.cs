using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SaltAndLedger.Simulation
{
    public sealed class BuildLine
    {
        public string Good { get; }
        public int Owned { get; }
        public int Bought { get; }
        public int Missing { get; }
        public long Cost { get; }
        [JsonConstructor] internal BuildLine(string good, int owned, int bought, int missing, long cost)
        { Good = good; Owned = owned; Bought = bought; Missing = missing; Cost = cost; }
    }

    public sealed class BuildBill
    {
        public string Owner { get; }
        public string Port { get; }
        public string Kit { get; }
        public long Cash { get; }
        public IReadOnlyList<BuildLine> Lines { get; }
        [JsonIgnore] public long Payment => checked(Cash + Lines.Sum(l => l.Cost));
        [JsonIgnore] public bool Available => Lines.All(l => l.Missing == 0);
        [JsonConstructor] internal BuildBill(string owner, string port, string kit, long cash, IEnumerable<BuildLine> lines)
        {
            Owner = owner; Port = port; Kit = kit; Cash = cash;
            Lines = Array.AsReadOnly(lines.ToArray());
        }
        internal static BuildBill Calculate(string owner, string port, MaterialBill kit, long cash,
            Func<string, int> owned, Func<string, int> market, IReadOnlyDictionary<string, MarketQuote> quotes)
        {
            return new BuildBill(owner, port, kit.Id, cash, kit.Materials.Select(m =>
            {
                var id = m.GoodId;
                var held = Math.Min(owned(id), m.Quantity);
                var stock = market(id);
                var purchase = Math.Min(stock, m.Quantity - held);
                var cost = purchase == 0 ? 0 : quotes[id].Price(new TradeCommand(TradeDirection.Buy, id, purchase), stock).TotalAmount;
                return new BuildLine(id, held, purchase, m.Quantity - held - purchase, cost);
            }));
        }
    }

    public sealed partial class RegionalWorldSnapshot
    {
        public IReadOnlyDictionary<string, BuildBill> Investments { get; }
        public BuildBill PreviewBill(string owner, string port, string asset)
        {
            var catalog = DailyContent ?? throw new InvalidOperationException("Daily construction requires an active profile.");
            IndustryBlueprints.TryGetValue(asset, out var blueprint);
            if (blueprint != null && !blueprint.EligiblePortIds.Contains(port)) throw new InvalidOperationException("Ineligible town.");
            var kit = blueprint != null ? catalog.GetBuilding(blueprint.BuildingId).Kit! : catalog.Daily!.Bills[asset];
            if (blueprint == null && (!asset.EndsWith("_ship", StringComparison.Ordinal) || port != Economy!.Configuration.ShipwrightPortId))
                throw new InvalidOperationException("Invalid ship or yard.");
            CompanyStockpiles.TryGetValue(CompanyStockpileSnapshot.StoreId(owner, port), out var store);
            var p = Ports[port];
            return BuildBill.Calculate(owner, port, kit, blueprint?.ConstructionCost ?? kit.Cash,
                g => store?.Inventory[g] ?? 0, g => p.Inventory[g], p.Quotes);
        }
    }

    public sealed partial class RegionalWorldState
    {
        private sealed partial class WorkingWorld
        {
            internal readonly Dictionary<string, BuildBill> Investments = new Dictionary<string, BuildBill>();
            private void ConsumeBill(string asset, BuildBill bill)
            {
                var port = Ports[bill.Port];
                foreach (var line in bill.Lines)
                {
                    if (line.Owned > 0)
                    {
                        var store = CompanyStockpiles[CompanyStockpileSnapshot.StoreId(bill.Owner, bill.Port)];
                        store.Inventory.Commit(new Dictionary<string, int> { [line.Good] = checked(store.Inventory.GetQuantity(line.Good) - line.Owned) });
                        store.StoredUnits -= line.Owned;
                        Accounting.ProjectContribution(bill.Owner, store.Id, bill.Port, asset, line.Good, line.Owned, 0);
                    }
                    if (line.Bought > 0)
                    {
                        port.Inventory.Commit(new Dictionary<string, int> { [line.Good] = checked(port.Inventory.GetQuantity(line.Good) - line.Bought) });
                        if (bill.Owner == Challenge?.Configuration.OwnerId) Commission?.BuyMaterial(bill.Port, line.Good, line.Bought);
                    }
                }
                Investments.Add(asset, bill);
            }
        }
    }
}
