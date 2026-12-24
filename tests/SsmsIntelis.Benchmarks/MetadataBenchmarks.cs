using System;
using System.IO;
using BenchmarkDotNet.Attributes;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Cache;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Benchmarks
{
    /// <summary>Offline metadata benchmarks on the synthetic 100k-column snapshot.</summary>
    [MemoryDiagnoser]
    public class MetadataBenchmarks
    {
        private SnapshotBuilder _feed;
        private SchemaSnapshot _snap;
        private DiskCache _cache;
        private string _root;
        private int _id;

        [GlobalSetup]
        public void Setup()
        {
            _feed = MetadataData.Feed(2000, 50);
            _snap = _feed.Build();
            _root = Path.Combine(Path.GetTempPath(), "intelis-bench-" + Guid.NewGuid().ToString("N"));
            _cache = new DiskCache(_root);
            _cache.Write("s", "d", "p", _snap);
            _snap.TryGetObject("s03", "T0421", out CatalogObject o);
            _id = o.Id;
        }

        [GlobalCleanup]
        public void Cleanup() { try { Directory.Delete(_root, true); } catch (Exception) { } }

        [Benchmark] public SchemaSnapshot Snapshot_Build_100k() => _feed.Build();
        [Benchmark] public bool DiskCache_Write_100k() => _cache.Write("s", "w", "p", _snap);
        [Benchmark] public bool DiskCache_Read_100k() => _cache.TryRead("s", "d", "p", out _);
        [Benchmark] public bool TryGetObject_100k() => _snap.TryGetObject("S03", "t0421", out _);
        [Benchmark] public int GetColumns_100k() => _snap.GetColumns(_id).Count;
    }
}
