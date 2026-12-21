using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SaltAndLedger.Simulation;

internal static partial class Economy35
{
    private sealed record Quote(string Source, string Target, string Good, int Quantity, int Days, long Cost, long Gross, long Net)
    {
        public decimal PerDay => (Net - Cost) / (2m * Days);
    }

    private static void Scout(ContentCatalog catalog, string root, int seed)
    {
        var world = RunScenario.Create(catalog, new RunIdentity(null, RunScenario.MerchantCharter, seed: seed, model: SettlementModel.A));
        var trace = new List<object>();
        var sales = new List<object>();
        var initial = SaveHash(world);
        Quote? best = null;
        string? saved = null, hull = null;
        for (int d = 0; d < 720; d++)
        {
            var s = world.Snapshot();
            string? before = null;
            if (s.Ships.Values.Any(a => !a.IsPlayer && a.DockedPortId != null && a.CargoUnits == 0) &&
                (d < 220 && d % 7 == 0 || d >= 640 && d <= 680)) before = WorldSaveCodec.Save(world);
            var step = world.AdvanceDay();
            var w = step.After;
            foreach (var t in step.Trades.Where(t => t.Trade.ExecutedAmount > 0))
                sales.Add(new { d, t.OwnerId, t.ShipId, t.PortId, t.Trade.GoodId, t.Trade.Direction, t.Trade.Quantity, t.Trade.ExecutedAmount, t.Trade.ServiceFee });
            foreach (var a in s.Ships.Values.Where(a => !a.IsPlayer))
            {
                var npc = w.Companies[a.OwnerId].Npc!;
                bool review = npc.LastReviewDay != s.Companies[a.OwnerId].Npc!.LastReviewDay;
                if (!(d < 220 && (d % 7 == 0 || review) || d >= 640 && d <= 680 || review)) continue;
                var quotes = new List<Quote>();
                int cash = 0, stock = 0, loading = 0, loss = 0;
                var dock = a.DockedPortId;
                if (dock != null)
                foreach (var g in catalog.Goods)
                {
                    var max = s.MaximumTradeQuantity(a.Id, dock, TradeDirection.Buy, g.Id);
                    if (max == 0)
                    {
                        if (s.Ports[dock].Inventory[g.Id] < U) stock++; else loading++;
                        continue;
                    }
                    foreach (var p in s.Ports.Values.Where(p => p.Id != dock))
                    {
                        var days = s.GetPath(dock, p.Id, a.Configuration.Speed).DurationDays;
                        for (int q = U; q <= Math.Min(max,10*U); q += U)
                        {
                            var gross = Gross(p, g.Id, q);
                            if (gross > p.MarketCash) { cash++; break; }
                            var buy = s.PreviewTrade(a.Id, dock, new TradeCommand(TradeDirection.Buy, g.Id, q));
                            var net = AfterFee(s, a.OwnerId, p.Id, gross);
                            if (net <= buy.ExecutedAmount) { loss++; break; }
                            quotes.Add(new Quote(dock, p.Id, g.Id, q, days, buy.ExecutedAmount, gross, net));
                        }
                    }
                }
                var ranked = quotes.OrderByDescending(c => c.PerDay).ThenBy(c => c.Target, StringComparer.Ordinal)
                    .ThenBy(c => c.Good, StringComparer.Ordinal).ToList();
                var actual = w.Ships[a.Id];
                var idle = dock != null && dock == actual.DockedPortId && !step.Trades.Any(t => t.ShipId == a.Id && t.Trade.ExecutedAmount > 0);
                var top = ranked.FirstOrDefault();
                if (before != null && idle && a.CargoUnits == 0 && top != null && (best == null || top.PerDay > best.PerDay))
                {
                    best = top; hull = a.Id; saved = before;
                }
                Quote? mixed = null, via = null;
                if (top != null)
                {
                    bool Fits(Quote b) => b.Good != top.Good && top.Cost + b.Cost <= a.Cash &&
                        top.Quantity + b.Quantity <= a.CargoCapacity - a.CargoUnits;
                    mixed = ranked.FirstOrDefault(b => Fits(b) && b.Target == top.Target && b.Gross + top.Gross <= s.Ports[b.Target].MarketCash);
                    via = ranked.FirstOrDefault(b => Fits(b) && b.Target != top.Target);
                }
                trace.Add(new { d, a.Id, a.OwnerId, a.Cash, dock, a.CargoUnits, a.AutomationEnabled, review, idle,
                    npc.LastReviewDay, npc.NextReviewDay, npc.LastInvestment, npc.ReservationId, npc.ReservationUntilDay,
                    decisions = step.Decisions.Where(x => x.ShipId == a.Id).Select(x => new { x.Action, x.Reason, x.SelectedQuantity }).ToArray(),
                    candidates = review || d == 660 ? npc.Decisions.Select(c => new { c.Id, c.ShipId, c.Score, c.ProfitPerDay, c.CommittedUntilDay, c.Selected, c.Reason }).ToArray() : null,
                    stock, loading, cash, loss, profitable = ranked.Count, top, mixed, via });
            }
        }
        object? fork = null;
        if (saved != null && best != null && hull != null)
        {
            var alternate = WorldSaveCodec.Load(catalog, saved);
            var baseline = WorldSaveCodec.Load(catalog, saved);
            var start = alternate.Snapshot();
            var owner = start.Ships[hull].OwnerId;
            var interventions = new List<object>();
            void Manual()
            {
                if (alternate.Snapshot().Ships[hull].AutomationEnabled) alternate.SetAutomationEnabled(hull, false);
            }
            void Sail(string p)
            {
                Manual();
                alternate.Depart(hull, p);
                for (int i = 0; i < 80 && alternate.Snapshot().Ships[hull].DockedPortId == null; i++) alternate.AdvanceDay();
            }
            Manual();
            var buy = alternate.ExecuteTrade(hull, best.Source, new TradeCommand(TradeDirection.Buy, best.Good, best.Quantity));
            Sail(best.Target);
            var arrival = alternate.Snapshot();
            Manual();
            int amount = alternate.Snapshot().MaximumTradeQuantity(hull,best.Target,TradeDirection.Sell,best.Good);
            if (amount > 0 && arrival.Ships[hull].DockedPortId == best.Target)
            {
                var sale = alternate.ExecuteTrade(hull,best.Target,new TradeCommand(TradeDirection.Sell,best.Good,amount));
                var t = sale.Trades.Single().Trade;
                interventions.Add(new { arrival.Day, amount, t.ExecutedAmount, t.NetProceeds, t.ServiceFee,
                    basis = sale.EconomicEvents.Where(e => e.Kind == EconomicEventKind.Sale).Sum(e => e.AllocatedCost) });
            }
            if (arrival.Ships[hull].DockedPortId == best.Target) Sail(best.Source);
            while (baseline.Snapshot().Day < alternate.Snapshot().Day) baseline.AdvanceDay();
            object Value(RegionalWorldSnapshot x) => new { x.Day, x.Companies[owner].Cash, x.CompanyValue(owner).Total,
                x.Ships[hull].CargoUnits, x.Ships[hull].DockedPortId, x.Accounting.Companies[owner].OperatingSurplusAfterExpenses };
            fork = new { best, owner, hull, initial = Value(start), buy = buy.Trades.Single().Trade.ExecutedAmount,
                arrival = Value(arrival), interventions, actual = Value(baseline.Snapshot()), alternative = Value(alternate.Snapshot()) };
        }
        Write(Path.Combine(root, "scout-" + seed + ".json"), new { seed, initial, final = SaveHash(world), fork, sales, trace });
    }
}