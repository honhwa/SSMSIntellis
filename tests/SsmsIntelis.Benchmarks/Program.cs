using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Diagnosers;

namespace SsmsIntelis.Benchmarks
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            if (args.Contains("--gen"))
            {
                // --gen <path> [lines] [seed]
                string path = args.SkipWhile(a => a != "--gen").Skip(1).FirstOrDefault() ?? "Data/script5k.sql";
                File.WriteAllText(path, ScriptGenerator.Generate(5000, 1));
                return 0;
            }

            if (args.Contains("--gen-snippets"))
            {
                // --gen-snippets <path>: the 1,000-snippet file for PERF-004.
                string sp = args.SkipWhile(a => a != "--gen-snippets").Skip(1).FirstOrDefault() ?? "Data/snippets1000.json";
                File.WriteAllText(sp, Phase4.Phase4Data.GenerateSnippets(1000));
                return 0;
            }

            if (args.Contains("--phase4-latency")) { Phase4.Phase4Latency.Run(true); return 0; }
            if (args.Contains("--latency")) { Latency.Run(true); return 0; }
            if (args.Contains("--check")) return Check();
            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, new BenchConfig());
            return 0;
        }

        private static int Check()
        {
            var cfg = ManualConfig.CreateEmpty()
                .AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance))
                .AddDiagnoser(MemoryDiagnoser.Default)
                .AddLogger(BenchmarkDotNet.Loggers.ConsoleLogger.Default)
                .AddColumnProvider(DefaultColumnProviders.Instance);
            var reports = new System.Collections.Generic.List<BenchmarkDotNet.Reports.BenchmarkReport>();
            reports.AddRange(BenchmarkRunner.Run<LexBenchmarks>(cfg).Reports);
            reports.AddRange(BenchmarkRunner.Run<EngineBenchmarks>(cfg).Reports);
            reports.AddRange(BenchmarkRunner.Run<MetadataBenchmarks>(cfg).Reports);
            reports.AddRange(BenchmarkRunner.Run<Phase4.Phase4Benchmarks>(cfg).Reports);
            var latency = Latency.Run(true);
            var extra = MetadataLatency.Run();
            foreach (var kv in Phase4.Phase4Latency.Run(true)) extra[kv.Key] = kv.Value;
            bool net48 = RuntimeInformation_IsNetFramework();
            string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "budgets.json"));
            bool fail = false;
            foreach (Match m in Regex.Matches(json, "\"(\\w+)\"\\s*:\\s*\\{([^}]*)\\}"))
            {
                string name = m.Groups[1].Value;
                var report = reports.FirstOrDefault(r => r.BenchmarkCase.Descriptor.WorkloadMethod.Name == name);
                bool hasLatency = latency.TryGetValue(name, out double p95Ms);
                extra.TryGetValue(name, out var ex);
                if (report?.ResultStatistics == null && !hasLatency && ex == null) { Console.WriteLine("CHECK " + name + ": no result"); fail = true; continue; }
                double meanNs = report?.ResultStatistics?.Mean ?? 0;
                double alloc = report == null ? 0 : (double)(report.GcStats.GetBytesAllocatedPerOperation(report.BenchmarkCase) ?? 0);
                foreach (Match p in Regex.Matches(m.Groups[2].Value, "\"(\\w+)\"\\s*:\\s*([0-9.]+)"))
                {
                    double limit = double.Parse(p.Groups[2].Value, CultureInfo.InvariantCulture);
                    double actual; double allowed;
                    switch (p.Groups[1].Value)
                    {
                        case "meanUs": actual = meanNs / 1e3; allowed = limit * 1.15; break;
                        case "meanMs": actual = meanNs / 1e6; allowed = limit * 1.15; break;
                        case "retainedMb": case "medianMs": case "maxMs": case "deltaP95Ms": case "deltaMeanMs":
                            if (ex == null || !ex.TryGetValue(p.Groups[1].Value, out actual)) { Console.WriteLine("CHECK " + name + " " + p.Groups[1].Value + ": skipped (not measured)"); continue; }
                            allowed = limit * 1.15; break;
                        case "p95Ms": if (ex != null && ex.TryGetValue("p95Ms", out actual)) { allowed = limit * 1.15; break; } if (!hasLatency) continue; actual = p95Ms; allowed = limit * 1.15; break;
                        case "allocatedBytes": actual = alloc; allowed = limit * 1.15; break;
                        default: continue;
                    }

                    bool over = actual > allowed;
                    Console.WriteLine("CHECK {0} {1}: {2:F2} (budget {3}, +15% = {4:F2}) {5}", name, p.Groups[1].Value, actual, limit, allowed, over ? "OVER" : "ok");
                    if (over && net48) fail = true;
                }
            }

            if (!net48) Console.WriteLine("CHECK: not net48 runtime; budgets reported, not enforced.");
            return fail ? 1 : 0;
        }

        private static bool RuntimeInformation_IsNetFramework() =>
            System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription.StartsWith(".NET Framework", StringComparison.Ordinal);
    }
}
