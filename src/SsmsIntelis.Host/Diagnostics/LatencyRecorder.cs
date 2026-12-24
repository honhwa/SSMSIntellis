using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;

namespace SsmsIntelis.Host.Diagnostics
{
    /// <summary>What was measured.</summary>
    public enum LatencyKind
    {
        /// <summary>Keystroke to engine result.</summary>
        Compute,
        /// <summary>Refilter of an open list.</summary>
        Refilter,
        /// <summary>Keystroke to popup shown.</summary>
        Show,
        /// <summary>Commit of an item.</summary>
        Commit,
    }

    /// <summary>Statistics for one kind. Values are in milliseconds.</summary>
    public readonly struct LatencyStats
    {
        /// <summary>Creates stats.</summary>
        public LatencyStats(LatencyKind kind, int count, double medianMs, double p95Ms, double maxMs)
        {
            Kind = kind; Count = count; MedianMs = medianMs; P95Ms = p95Ms; MaxMs = maxMs;
        }
        /// <summary>The kind.</summary>
        public LatencyKind Kind { get; }
        /// <summary>Sample count.</summary>
        public int Count { get; }
        /// <summary>Median, nearest rank.</summary>
        public double MedianMs { get; }
        /// <summary>95th percentile, nearest rank.</summary>
        public double P95Ms { get; }
        /// <summary>Maximum.</summary>
        public double MaxMs { get; }
    }

    /// <summary>Lock-free ring buffer of 4,096 samples; <see cref="Record"/> does not allocate.</summary>
    public sealed class LatencyRecorder
    {
        /// <summary>Ring capacity.</summary>
        public const int Capacity = 4096;
        private const int KindCount = 4;

        private readonly long[] _start = new long[Capacity];
        private readonly long[] _end = new long[Capacity];
        private readonly int[] _kind = new int[Capacity]; // kind + 1; 0 = empty
        private int _next = -1;

        /// <summary>Process-wide instance.</summary>
        public static LatencyRecorder Shared { get; } = new LatencyRecorder();

        /// <summary>Records one sample in <see cref="Stopwatch.GetTimestamp"/> ticks.</summary>
        public void Record(long startTicks, long endTicks, LatencyKind kind)
        {
            int i = Interlocked.Increment(ref _next) & (Capacity - 1);
            Volatile.Write(ref _kind[i], 0);
            _start[i] = startTicks;
            _end[i] = endTicks;
            Volatile.Write(ref _kind[i], (int)kind + 1);
        }

        /// <summary>Statistics per kind that has samples.</summary>
        public LatencyStats[] Snapshot()
        {
            var lists = new double[KindCount][];
            var counts = new int[KindCount];
            for (int k = 0; k < KindCount; k++) lists[k] = new double[Capacity];
            double toMs = 1000.0 / Stopwatch.Frequency;
            for (int i = 0; i < Capacity; i++)
            {
                int k = Volatile.Read(ref _kind[i]) - 1;
                if (k < 0 || k >= KindCount) continue;
                long d = _end[i] - _start[i];
                if (d < 0) continue;
                lists[k][counts[k]++] = d * toMs;
            }
            var res = new System.Collections.Generic.List<LatencyStats>();
            for (int k = 0; k < KindCount; k++)
            {
                int n = counts[k];
                if (n == 0) continue;
                Array.Sort(lists[k], 0, n);
                res.Add(new LatencyStats((LatencyKind)k, n, Rank(lists[k], n, 0.5), Rank(lists[k], n, 0.95), lists[k][n - 1]));
            }
            return res.ToArray();
        }

        private static double Rank(double[] sorted, int n, double p)
        {
            int rank = (int)Math.Ceiling(p * n);
            if (rank < 1) rank = 1;
            if (rank > n) rank = n;
            return sorted[rank - 1];
        }

        /// <summary>Text for the SSMS-002 dump command.</summary>
        public string Format()
        {
            var sb = new StringBuilder();
            sb.AppendLine("SSMSIntellis latency (ms)");
            LatencyStats[] stats = Snapshot();
            if (stats.Length == 0) sb.AppendLine("no samples");
            foreach (LatencyStats s in stats)
            {
                sb.Append(s.Kind.ToString()).Append(": n=").Append(s.Count.ToString(CultureInfo.InvariantCulture))
                  .Append(" median=").Append(s.MedianMs.ToString("F2", CultureInfo.InvariantCulture))
                  .Append(" p95=").Append(s.P95Ms.ToString("F2", CultureInfo.InvariantCulture))
                  .Append(" max=").Append(s.MaxMs.ToString("F2", CultureInfo.InvariantCulture))
                  .AppendLine();
            }
            return sb.ToString();
        }
    }
}
