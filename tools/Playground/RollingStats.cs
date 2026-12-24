using System;
using System.Collections.Generic;

namespace SsmsIntelis.Playground
{
    /// <summary>Last N samples in microseconds with p50/p95.</summary>
    public sealed class RollingStats
    {
        private readonly Queue<double> _samples = new Queue<double>();
        private readonly int _capacity;

        /// <summary>Creates the window.</summary>
        public RollingStats(int capacity = 200) { _capacity = capacity; }

        /// <summary>Last sample or NaN.</summary>
        public double Last { get; private set; } = double.NaN;

        /// <summary>Sample count in the window.</summary>
        public int Count => _samples.Count;

        /// <summary>Adds a sample.</summary>
        public void Add(double micros)
        {
            Last = micros;
            if (_samples.Count >= _capacity) _samples.Dequeue();
            _samples.Enqueue(micros);
        }

        /// <summary>Percentile (0..1) over the window, NaN when empty.</summary>
        public double Percentile(double p)
        {
            if (_samples.Count == 0) return double.NaN;
            var a = _samples.ToArray();
            Array.Sort(a);
            int idx = (int)Math.Ceiling(p * a.Length) - 1;
            if (idx < 0) idx = 0;
            if (idx >= a.Length) idx = a.Length - 1;
            return a[idx];
        }

        /// <summary>One-line summary.</summary>
        public string Describe()
        {
            if (_samples.Count == 0) return "no samples";
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "last {0:F1} us   p50 {1:F1} us   p95 {2:F1} us   (n={3})", Last, Percentile(0.5), Percentile(0.95), Count);
        }
    }
}
