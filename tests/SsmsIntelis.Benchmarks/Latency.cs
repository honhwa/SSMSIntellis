using System;
using System.Collections.Generic;
using System.Diagnostics;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;

namespace SsmsIntelis.Benchmarks
{
    /// <summary>Custom percentile harness: time each caret position separately over many rounds, report p50/p95/max.</summary>
    public static class Latency
    {
        public static Dictionary<string, double> Run(bool print)
        {
            var doc = new DocumentState(new StringTextSource(Workload.LoadScript()));
            int[] carets = Workload.PickCarets(doc, 7);
            var fixture = Fixture.IntelisTest;
            var large = Fixture.Large(10000, 10, 1);
            var result = new Dictionary<string, double>();
            Measure("Analyze_5k", c => CompletionEngine.Analyze(doc, c, null), doc, carets, result, print);
            Measure("Complete_5k_Fixture", c => CompletionEngine.GetCompletions(doc, c, fixture, null), doc, carets, result, print);
            Measure("Complete_5k_Large", c => CompletionEngine.GetCompletions(doc, c, large, null), doc, carets, result, print);
            doc.Dispose();
            return result;
        }

        private static void Measure(string name, Action<int> op, DocumentState doc, int[] carets, Dictionary<string, double> result, bool print)
        {
            const int Warm = 5, Rounds = 30;
            for (int r = 0; r < Warm; r++) foreach (int c in carets) op(c);
            var samples = new double[Rounds * carets.Length];
            int k = 0;
            double tickMs = 1000.0 / Stopwatch.Frequency;
            for (int r = 0; r < Rounds; r++)
                foreach (int c in carets)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    op(c);
                    samples[k++] = (Stopwatch.GetTimestamp() - t0) * tickMs;
                }

            Array.Sort(samples);
            double p50 = samples[samples.Length / 2];
            double p95 = samples[(int)(samples.Length * 0.95)];
            double p99 = samples[(int)(samples.Length * 0.99)];
            double max = samples[samples.Length - 1];
            double sum = 0; foreach (double s in samples) sum += s;
            result[name] = p95;
            if (print)
                Console.WriteLine("LATENCY {0}: n={1} mean={2:F3} ms p50={3:F3} p95={4:F3} p99={5:F3} max={6:F3}", name, samples.Length, sum / samples.Length, p50, p95, p99, max);
        }
    }
}
