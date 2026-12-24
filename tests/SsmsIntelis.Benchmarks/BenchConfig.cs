using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Diagnosers;

namespace SsmsIntelis.Benchmarks
{
    /// <summary>Shared config: short job, Mean/P95/Allocated columns.</summary>
    public class BenchConfig : ManualConfig
    {
        public BenchConfig()
        {
            AddJob(Job.Default.WithWarmupCount(3).WithIterationCount(10).WithLaunchCount(1));
            AddDiagnoser(MemoryDiagnoser.Default);
            AddLogger(BenchmarkDotNet.Loggers.ConsoleLogger.Default);
            AddColumnProvider(DefaultColumnProviders.Instance);
            AddColumn(StatisticColumn.Mean, StatisticColumn.P95);
            AddColumn(BenchmarkDotNet.Columns.StatisticColumn.StdDev);
            SummaryStyle = BenchmarkDotNet.Reports.SummaryStyle.Default.WithTimeUnit(Perfolizer.Horology.TimeUnit.Microsecond);
        }
    }
}
