using System;
using System.Linq;
using SaltAndLedger.Simulation;

internal static partial class Economy35cLanes
{
    private sealed partial class Trial
    {
        private void Advance() => Observe(world.AdvanceDay());

        private bool Visit(string id, string to, int limit = 90)
        {
            var h = S.Ships[id];
            if (h.DockedPortId == to) return true;
            if (Day + S.GetPath(h.DockedPortId!, to, h.Configuration.Speed).DurationDays > limit) return false;
            Observe(world.Depart(id, to));
            while (S.Ships[id].DockedPortId == null) Advance();
            return S.Ships[id].DockedPortId == to && !S.Ships[id].AutomationEnabled;
        }

        private int Order(string id, string good, TradeDirection direction, int maximum)
        {
            var h = S.Ships[id];
            var dock = h.DockedPortId!;
            int depth = S.MaximumTradeQuantity(id, dock, direction, good);
            int amount = Math.Min(maximum, depth);
            var view = S;
            long time = Day;
            if (amount > 0)
            {
                var cmd = new TradeCommand(direction, good, amount);
                var preview = view.PreviewTrade(id, dock, cmd);
                var r = world.ExecuteTrade(id, dock, cmd, view);
                var t = r.Trades.Single().Trade;
                if (t.ExecutedQuantity != amount || preview.ExecutedAmount != t.ExecutedAmount ||
                    preview.ServiceFee != t.ServiceFee) throw new InvalidOperationException("Stale order.");
                Observe(r);
            }
            commands.Add(new { time, id, dock, action = direction.ToString(), good, maximum, depth, amount,
                stock = view.Ports[dock].Inventory[good], left = S.Ships[id].Cargo[good],
                demand = view.PurchaseDemandAt(dock, good), cash = S.Ships[id].Cash });
            return amount;
        }

        // One shipment by an unassigned hull. No change to the owner, job rules
        // or planning clock. An NPC is free for normal selection on release.
        private void Supply(string id)
        {
            if (!Visit(id, chain.Source)) return;
            if (id == Hull)
                while (Day < 7 && S.Ports[chain.Source].Inventory[chain.Good] < 4 * U) Advance();
            var ship = S.Ships[id];
            int stock = S.Ports[chain.Source].Inventory[chain.Good];
            var q = S.QuoteSale(ship.OwnerId, chain.Target, chain.Good, Math.Min(stock, ship.CargoCapacity), true);
            int load = Order(id, chain.Good, TradeDirection.Buy, q.Accepted);
            if (chain.Seed == 7 && load > 0)
            {
                var free = ship.CargoCapacity - load;
                var logs = S.QuoteSale(ship.OwnerId, chain.Target, "logs", free, true);
                Order(id, "logs", TradeDirection.Buy, logs.Accepted);
            }
            if (S.Ships[id].CargoUnits > 0 && Visit(id, chain.Target))
            {
                Order(id, chain.Good, TradeDirection.Sell, load);
                if (chain.Seed == 7) Order(id, "logs", TradeDirection.Sell, S.Ships[id].Cargo["logs"]);
            }
            released = Day;
        }

        private void Fish()
        {
            while (Day < 54) Advance();
            // The old first-access test knowingly accepts margin risk. Retry
            // any residual only at the destination, never sell a fictitious lot.
            const int end = 144;
            while (Day < end && Visit(Hull, "town_004", end))
            {
                int units = Order(Hull, "fish", TradeDirection.Buy, 6 * U);
                if (units == 0) { Advance(); continue; }
                if (!Visit(Hull, "town_005", end)) break;
                while (Day < end && S.Ships[Hull].Cargo["fish"] > 0)
                {
                    if (Order(Hull, "fish", TradeDirection.Sell, units) == 0) Advance();
                }
            }
            while (Day < end) Advance();
        }

        private object Bill()
        {
            var h = S.Ships[Hull];
            var plans = from b in S.IndustryBlueprints.Values
                        where b.BuildingId == "lumber_camp"
                        from port in b.EligiblePortIds
                        let bill = S.PreviewBill(Player, port, b.Id)
                        orderby bill.Lines.Sum(l => l.Missing), bill.Payment, port
                        select new { b.Id, port, bill.Lines, bill.Cash, bill.Payment, bill.Available };
            return new { Day, h.Cash, dock = h.DockedPortId, sites = plans.ToArray() };
        }

        private void Industrial()
        {
            var home = S.Ships[Hull].DockedPortId!;
            commands.Add(Bill());
            var orders = new[] { "flour", "logs" }.Select(g => new WarehouseCommodityRule(g, true, U, 0, false, 0, 0))
                .Append(new WarehouseCommodityRule("bread", false, 0, 0, true, 0, 0));
            Observe(world.ConfigureWarehouse(Player, home, new WarehousePolicy(0, orders), S));
            // Follow one actually visible supplier and replenish the company pool directly.
            var source = S.Ports.Values.Where(p => p.Id != home && p.Inventory["flour"] >= U)
                .OrderBy(p => S.GetPath(home, p.Id, S.Ships[Hull].Configuration.Speed).DurationDays)
                .ThenBy(p => p.Id, StringComparer.Ordinal).First();
            if (Visit(Hull, source.Id))
            {
                var bought = Order(Hull, "flour", TradeDirection.Buy, 3 * U);
                if (Visit(Hull, home) && bought > 0)
                {
                    var r = world.TransferGoods(Player, Hull, RunScenario.StarterBakery,
                        TransferDirection.ShipToWarehouse, "flour", bought, S);
                    Observe(r);
                    commands.Add(new { Day, transfer = r.Transfers.Single() });
                }
            }
            while (Day < 90)
            {
                if (Day is 15 or 30 or 60) commands.Add(Bill());
                Advance();
            }
            commands.Add(Bill());
        }
    }
}
