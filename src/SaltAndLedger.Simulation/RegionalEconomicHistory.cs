using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SaltAndLedger.Simulation
{
    /// <summary>Completed-day observations reduced to one regional row per market and four-day bucket.</summary>
    public sealed class RegionalEconomicHistory
    {
        internal const int BucketDays = 4;

        private readonly IReadOnlyDictionary<(string Port, string Good), int> markets;
        private readonly EconomicObservationBucket[] buckets;
        private readonly long[][]? pending;
        public long ThroughDay { get; }
        public int BucketCount => buckets.Length;
        public long? FirstObservedDay => buckets.Length == 0 ? (long?)null : buckets[0].FirstDay;

        private RegionalEconomicHistory(IReadOnlyDictionary<(string Port, string Good), int> markets,
            EconomicObservationBucket[] buckets, long throughDay, long[][]? pending = null)
        {
            this.markets = markets;
            this.buckets = buckets;
            this.pending = pending;
            ThroughDay = throughDay;
        }

        internal static RegionalEconomicHistory Start(IEnumerable<RegionalPortSnapshot> ports, long day)
        {
            var markets = ports.OrderBy(p => p.Id, StringComparer.Ordinal)
                .SelectMany(p => p.Quotes.Keys.OrderBy(g => g, StringComparer.Ordinal).Select(g => (p.Id, g)))
                .Select((market, index) => (market, index)).ToDictionary(x => x.market, x => x.index);
            return new RegionalEconomicHistory(markets, Array.Empty<EconomicObservationBucket>(), day);
        }

        internal int Index(string portId, string goodId) => markets.TryGetValue((portId, goodId), out var index) ? index : -1;
        internal long[][] NewRows() => new long[markets.Count][];
        internal long[][]? PendingRows() => pending == null ? null : (long[][])pending.Clone();
        internal RegionalEconomicHistory WithPending(long[][] rows) => new RegionalEconomicHistory(markets, buckets, ThroughDay, rows);

        internal RegionalEconomicHistory CloseDay(long day, int retentionDays, long[][] rows)
        {
            var boundary = day - (day - 1) % BucketDays;
            var latest = buckets.Length == 0 ? null : buckets[buckets.Length - 1];
            var extending = latest != null && latest.LastDay >= boundary;
            var first = extending ? latest!.FirstDay : Math.Max(boundary, ThroughDay + 1);
            var previous = extending ? latest!.Rows : null;
            if (previous != null)
            {
                for (var market = 0; market < rows.Length; market++)
                    for (var metric = EconomicObservation.Stock + 1; metric < EconomicObservation.Count; metric++)
                        rows[market][metric] = checked(rows[market][metric] + previous[market][metric]);
            }
            var retained = buckets.Take(buckets.Length - (extending ? 1 : 0))
                .Where(b => b.LastDay > day - retentionDays);
            var current = new EconomicObservationBucket(first, day, rows);
            return new RegionalEconomicHistory(markets, retained.Append(current).ToArray(), day);
        }

        internal EconomicObservationWindow Measure(string portId, string goodId, int days)
        {
            var index = Index(portId, goodId);
            if (index < 0 || buckets.Length == 0) return EconomicObservationWindow.Empty;
            var firstDay = ThroughDay - days + 1;
            var totals = new decimal[EconomicObservation.Count];
            var samples = 0;
            var bidSamples = 0;
            var askSamples = 0;
            foreach (var bucket in buckets)
            {
                if (bucket.LastDay < firstDay) continue;
                var observed = (int)(bucket.LastDay - bucket.FirstDay + 1);
                var included = (int)(bucket.LastDay - Math.Max(firstDay, bucket.FirstDay) + 1);
                var row = bucket.Rows[index];
                samples += included;
                if (row[EconomicObservation.Bid] > 0) bidSamples += included;
                if (row[EconomicObservation.Ask] > 0) askSamples += included;
                for (var metric = 0; metric <= EconomicObservation.Stock; metric++)
                    totals[metric] += (decimal)row[metric] * included;
                if (included == observed)
                {
                    for (var metric = EconomicObservation.Stock + 1; metric < totals.Length; metric++)
                        totals[metric] += row[metric];
                }
                else
                {
                    for (var metric = EconomicObservation.Stock + 1; metric < totals.Length; metric++)
                        totals[metric] += (decimal)row[metric] * included / observed;
                }
            }
            return new EconomicObservationWindow(samples, bidSamples, askSamples, totals);
        }

        internal RegionalSaveEconomicHistory Capture() => new RegionalSaveEconomicHistory
        {
            Buckets = buckets.Select(b => new RegionalSaveEconomicBucket
            {
                FirstDay = b.FirstDay, LastDay = b.LastDay, Rows = b.Rows.Select(EncodeRow).ToArray()
            }).ToArray(),
            Pending = pending?.Select(EncodeRow).ToArray()
        };

        internal RegionalEconomicHistory Restore(RegionalSaveEconomicHistory? saved, long day, int retentionDays)
        {
            if (saved?.Buckets == null || saved.Buckets.Length > retentionDays / BucketDays + 2)
                throw new WorldSaveException("Economic history has an invalid bucket count.");
            var expectedFirst = day <= retentionDays ? 1 : day - retentionDays + 1;
            expectedFirst -= (expectedFirst - 1) % BucketDays;
            var restored = new List<EconomicObservationBucket>(saved.Buckets.Length);
            foreach (var bucket in saved.Buckets)
            {
                if (bucket == null || bucket.FirstDay != expectedFirst || bucket.FirstDay > day ||
                    bucket.LastDay != bucket.FirstDay + Math.Min(BucketDays - 1, day - bucket.FirstDay))
                    throw new WorldSaveException("Economic history days disagree with the saved day and observation window.");
                restored.Add(new EconomicObservationBucket(bucket.FirstDay, bucket.LastDay,
                    DecodeRows(bucket.Rows, completed: true)));
                expectedFirst = checked(bucket.LastDay + 1);
            }
            if (expectedFirst <= day)
                throw new WorldSaveException("Completed days are missing from economic history.");
            var pendingRows = saved.Pending == null ? null : DecodeRows(saved.Pending, completed: false);
            return new RegionalEconomicHistory(markets, restored.ToArray(), day, pendingRows);
        }

        // Save rows use unsigned variable-length integers in the explicit EconomicObservation column
        // order. One bounded string per market keeps the normal save tree limits available for FIFO.
        private static string? EncodeRow(long[]? row)
        {
            if (row == null) return null;
            Span<byte> bytes = stackalloc byte[EconomicObservation.Count * 9];
            var length = 0;
            foreach (var value in row)
            {
                var remaining = value;
                while (remaining >= 128)
                {
                    bytes[length++] = (byte)((remaining & 127) | 128);
                    remaining >>= 7;
                }
                bytes[length++] = (byte)remaining;
            }
            return Convert.ToBase64String(bytes.Slice(0, length));
        }

        private long[][] DecodeRows(string?[]? rows, bool completed)
        {
            if (rows == null || rows.Length != markets.Count)
                throw new WorldSaveException("Economic observation markets differ from configured markets.");
            var decoded = new long[rows.Length][];
            for (var market = 0; market < rows.Length; market++)
            {
                var packed = rows[market];
                if (!completed && packed == null) continue;
                if (packed == null || packed.Length > EconomicObservation.Count * 12)
                    throw new WorldSaveException("Economic history observation row exceeds its encoding bound.");
                var bytes = Convert.FromBase64String(packed);
                var row = new long[EconomicObservation.Count];
                var offset = 0;
                for (var metric = 0; metric < row.Length; metric++)
                {
                    for (var shift = 0;; shift += 7)
                    {
                        if (shift == 63 || offset == bytes.Length)
                            throw new WorldSaveException("Economic history observation has an invalid integer encoding.");
                        var value = bytes[offset++];
                        row[metric] |= (long)(value & 127) << shift;
                        if (value < 128) break;
                    }
                }
                if (offset != bytes.Length || EncodeRow(row) != packed ||
                    row[EconomicObservation.Stock] > int.MaxValue ||
                    (completed && (row[EconomicObservation.Ask] == 0) != (row[EconomicObservation.Stock] == 0)) ||
                    (completed && (row[EconomicObservation.Bid] == 0) != (row[EconomicObservation.Stock] == int.MaxValue)) ||
                    (!completed && (row[EconomicObservation.Bid] != 0 || row[EconomicObservation.Ask] != 0 || row[EconomicObservation.Stock] != 0)) ||
                    row[EconomicObservation.HouseholdConsumed] > row[EconomicObservation.HouseholdRequested] ||
                    row[EconomicObservation.UnfundedHousehold] >
                        row[EconomicObservation.HouseholdRequested] - row[EconomicObservation.HouseholdConsumed] ||
                    row[EconomicObservation.PublicOutput] > row[EconomicObservation.Output] ||
                    row[EconomicObservation.ShipSales] > row[EconomicObservation.Sales] ||
                    row[EconomicObservation.Delivered] > row[EconomicObservation.Sales] ||
                    row[EconomicObservation.ShipPurchases] > row[EconomicObservation.Purchases])
                    throw new WorldSaveException("Economic history has an invalid observation.");
                decoded[market] = row;
            }
            return decoded;
        }
    }

    internal static class EconomicObservation
    {
        internal const int Bid = 0, Ask = 1, Stock = 2,
            HouseholdRequested = 3, HouseholdConsumed = 4, UnfundedHousehold = 5,
            IndustrialConsumed = 6, InstitutionalConsumed = 7, Output = 8, PublicOutput = 9,
            Purchases = 10, Sales = 11, ShipSales = 12, ShipPurchases = 13, LandedCargo = 14,
            InputFailures = 15, PayrollFailures = 16, StorageFailures = 17,
            SuccessfulBatches = 18, Shipbuilding = 19, Delivered = 20, Count = 21;
    }

    internal sealed class EconomicObservationBucket
    {
        internal long FirstDay { get; }
        internal long LastDay { get; }
        internal long[][] Rows { get; }

        internal EconomicObservationBucket(long firstDay, long lastDay, long[][] rows)
        { FirstDay = firstDay; LastDay = lastDay; Rows = rows; }
    }

    /// <summary>Closing quote samples and measured gross flows. A partial bucket is prorated by its overlap.</summary>
    public sealed class EconomicObservationWindow
    {
        internal static EconomicObservationWindow Empty { get; } =
            new EconomicObservationWindow(0, 0, 0, new decimal[EconomicObservation.Count]);
        private readonly decimal[] totals;

        public int Days { get; }
        public decimal? AverageBid { get; }
        public decimal? AverageAsk { get; }
        public decimal AverageStock => Daily(EconomicObservation.Stock);
        public decimal HouseholdDemandPerDay => Daily(EconomicObservation.HouseholdRequested);
        public decimal HouseholdConsumptionPerDay => Daily(EconomicObservation.HouseholdConsumed);
        public decimal HouseholdAffordabilityShortfallPerDay => Daily(EconomicObservation.UnfundedHousehold);
        public decimal IndustrialConsumptionPerDay => Daily(EconomicObservation.IndustrialConsumed);
        public decimal InstitutionalConsumptionPerDay => Daily(EconomicObservation.InstitutionalConsumed) + ShipbuildingPerDay;
        public decimal ConsumptionPerDay => HouseholdConsumptionPerDay + IndustrialConsumptionPerDay + InstitutionalConsumptionPerDay;
        public decimal ProductionPerDay => Daily(EconomicObservation.Output);
        public decimal PublicProductionPerDay => Daily(EconomicObservation.PublicOutput);
        public decimal PurchasesPerDay => Daily(EconomicObservation.Purchases);
        public decimal SalesPerDay => Daily(EconomicObservation.Sales);
        public decimal DeliveredPerDay => Daily(EconomicObservation.Delivered);
        public decimal ShipSalesPerDay => Daily(EconomicObservation.ShipSales);
        public decimal ShipPurchasesPerDay => Daily(EconomicObservation.ShipPurchases);
        public decimal LandedCargoPerDay => Daily(EconomicObservation.LandedCargo);
        public decimal ShipbuildingPerDay => Daily(EconomicObservation.Shipbuilding);
        public decimal InputFailures => totals[EconomicObservation.InputFailures];
        public decimal PayrollFailures => totals[EconomicObservation.PayrollFailures];
        public decimal StorageFailures => totals[EconomicObservation.StorageFailures];
        public decimal SuccessfulBatches => totals[EconomicObservation.SuccessfulBatches];

        internal EconomicObservationWindow(int days, int bidSamples, int askSamples, decimal[] totals)
        {
            Days = days;
            this.totals = totals;
            AverageBid = bidSamples == 0 ? (decimal?)null : totals[EconomicObservation.Bid] / bidSamples;
            AverageAsk = askSamples == 0 ? (decimal?)null : totals[EconomicObservation.Ask] / askSamples;
        }

        private decimal Daily(int metric) => Days == 0 ? 0 : totals[metric] / Days;
    }

    [JsonObject(ItemRequired = Required.AllowNull)]
    internal sealed class RegionalSaveEconomicHistory
    {
        public RegionalSaveEconomicBucket[] Buckets { get; set; } = null!;
        public string?[]? Pending { get; set; }
    }

    [JsonObject(ItemRequired = Required.AllowNull)]
    internal sealed class RegionalSaveEconomicBucket
    {
        public long FirstDay { get; set; }
        public long LastDay { get; set; }
        public string?[] Rows { get; set; } = null!;
    }
}
