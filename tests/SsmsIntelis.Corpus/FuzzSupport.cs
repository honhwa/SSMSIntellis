using System;
using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Corpus
{
    /// <summary>Collects ErrorSink exceptions grouped by type and message, and tells "not implemented yet" apart.</summary>
    internal sealed class ErrorCollector
    {
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
        private readonly Dictionary<string, string> _firstSample = new Dictionary<string, string>();
        public int Total { get; private set; }
        public int NotImplemented { get; private set; }

        public void Add(Exception ex, string where)
        {
            Total++;
            Exception root = ex;
            while (root.InnerException != null) root = root.InnerException;
            if (ex is NotImplementedException || root is NotImplementedException) NotImplemented++;
            string key = root.GetType().Name + ": " + FirstLine(root.Message);
            _counts.TryGetValue(key, out int n);
            _counts[key] = n + 1;
            if (!_firstSample.ContainsKey(key)) _firstSample[key] = where + Environment.NewLine + ex;
        }

        private static string FirstLine(string s)
        {
            int i = s.IndexOfAny(new[] { '\r', '\n' });
            return i < 0 ? s : s.Substring(0, i);
        }

        public string Describe()
        {
            var sb = new StringBuilder();
            if (NotImplemented > 0)
                sb.AppendLine("ENGINE NOT IMPLEMENTED YET: " + NotImplemented + " of " + Total
                    + " reported error(s) are NotImplementedException (expected until CORE-005..007 land).");
            int shown = 0;
            foreach (var kv in _counts)
            {
                if (shown++ >= 8) { sb.AppendLine("... " + (_counts.Count - 8) + " more distinct error(s)"); break; }
                sb.AppendLine(kv.Value + " x " + kv.Key);
                sb.AppendLine("  first at: " + _firstSample[kv.Key].Replace(Environment.NewLine, Environment.NewLine + "  "));
            }
            return sb.ToString();
        }
    }

    /// <summary>Per-call timing collection with percentile reporting.</summary>
    internal sealed class Timings
    {
        private readonly List<double> _ms = new List<double>();
        public int SlowCount { get; private set; }
        public string SlowSample { get; private set; }
        public const double SlowLimitMs = 50.0;

        public void Add(double ms, string where)
        {
            _ms.Add(ms);
            if (ms > SlowLimitMs)
            {
                SlowCount++;
                if (SlowSample == null) SlowSample = ms.ToString("F1") + " ms at " + where;
            }
        }

        public int Count => _ms.Count;
        public double Max { get; private set; }

        public double Percentile(double p)
        {
            if (_ms.Count == 0) return 0;
            var a = _ms.ToArray();
            Array.Sort(a);
            int idx = (int)Math.Ceiling(p * a.Length) - 1;
            if (idx < 0) idx = 0;
            if (idx >= a.Length) idx = a.Length - 1;
            return a[idx];
        }

        public string Summary(string corpus)
        {
            double max = _ms.Count == 0 ? 0 : Percentile(1.0);
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[{0}] GetCompletions calls={1} max={2:F3} ms p99={3:F3} ms p95={4:F3} ms (limit {5} ms; p99 limit 10 ms only with INTELIS_PERF_ASSERT=1)",
                corpus, _ms.Count, max, Percentile(0.99), Percentile(0.95), SlowLimitMs);
        }
    }

    internal static class TokenCompare
    {
        /// <summary>Null when equal; otherwise a description of the first difference.</summary>
        public static string Diff(TokenBuffer actual, string text)
        {
            using (var fresh = new TokenBuffer())
            {
                Lexer.LexAll(new StringTextSource(text), fresh);
                if (fresh.Count != actual.Count) return "token count " + actual.Count + " != fresh LexAll " + fresh.Count;
                for (int i = 0; i < fresh.Count; i++)
                {
                    ref readonly Token a = ref actual[i];
                    ref readonly Token f = ref fresh[i];
                    if (a.Start != f.Start || a.Length != f.Length || a.Kind != f.Kind || a.Flags != f.Flags || a.Keyword != f.Keyword)
                        return "token " + i + " differs: incremental (" + a.Kind + "," + a.Start + "+" + a.Length + "," + a.Flags + "," + a.Keyword
                            + ") vs LexAll (" + f.Kind + "," + f.Start + "+" + f.Length + "," + f.Flags + "," + f.Keyword + ")";
                }
                return null;
            }
        }
    }

    internal static class Seed
    {
        /// <summary>Stable (not string.GetHashCode) seed from a name.</summary>
        public static int From(string name)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in name) h = h * 31 + c;
                return h;
            }
        }
    }
}
