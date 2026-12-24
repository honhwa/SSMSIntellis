using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Metadata.Cache;
using SsmsIntelis.Metadata.Snapshot;
using SsmsIntelis.Metadata.Tests.Snapshot;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Cache
{
    public sealed class DiskCacheTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "intelis-cache-" + Guid.NewGuid().ToString("N"));
        private readonly DiskCache _cache;

        public DiskCacheTests() { _cache = new DiskCache(_root); }

        public void Dispose() { try { Directory.Delete(_root, true); } catch (Exception) { } }

        private static SchemaSnapshot Sample() => CatalogCopy.ToSnapshot(Fixture.IntelisTest);

        [Fact]
        public void Round_trip_is_deep_equal()
        {
            var s = Sample();
            Assert.True(_cache.Write("srv", "db", "me", s));
            Assert.True(_cache.TryRead("SRV", "DB", "ME", out var back)); // key is case-insensitive
            CatalogCopy.AssertEqual(s, back);
            Assert.Equal(s.Stamp, back.Stamp);
            Assert.Equal(s.Server.ServerName, back.Server.ServerName);
            Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
        }

        [Fact]
        public void Round_trip_synthetic_and_empty()
        {
            var big = SyntheticCatalog.Build(50, 20);
            _cache.Write("s", "big", "p", big);
            Assert.True(_cache.TryRead("s", "big", "p", out var back));
            CatalogCopy.AssertEqual(big, back);
            var empty = new SnapshotBuilder("E").Build();
            _cache.Write("s", "e", "p", empty);
            Assert.True(_cache.TryRead("s", "e", "p", out back));
            Assert.Empty(back.Objects);
        }

        [Fact]
        public void Path_is_hex_sha256_and_contains_no_names_in_clear()
        {
            string p = _cache.GetPath("srv", "db", "me");
            string name = Path.GetFileNameWithoutExtension(p);
            Assert.Equal(64, name.Length);
            Assert.Equal(name.ToUpperInvariant(), name);
            Assert.Equal(p, _cache.GetPath("SRV", "Db", "ME"));
            Assert.NotEqual(p, _cache.GetPath("srv", "db", "other"));
        }

        [Fact]
        public void Missing_file_is_false_and_nothing_throws()
        {
            Assert.False(_cache.TryRead("a", "b", "c", out var s));
            Assert.Null(s);
        }

        private string Prepare(out byte[] bytes)
        {
            _cache.Write("s", "d", "p", Sample());
            string path = _cache.GetPath("s", "d", "p");
            bytes = File.ReadAllBytes(path);
            return path;
        }

        [Fact]
        public void Wrong_magic_deletes_file()
        {
            string path = Prepare(out var bytes);
            bytes[0] = (byte)'X';
            File.WriteAllBytes(path, bytes);
            Assert.False(_cache.TryRead("s", "d", "p", out _));
            Assert.False(File.Exists(path));
        }

        [Fact]
        public void Newer_version_deletes_file()
        {
            string path = Prepare(out var bytes);
            bytes[DiskCache.VersionOffset] = (byte)(bytes[DiskCache.VersionOffset] + 1);
            File.WriteAllBytes(path, bytes);
            Assert.False(_cache.TryRead("s", "d", "p", out _));
            Assert.False(File.Exists(path));
        }

        [Fact]
        public void Zero_length_deletes_file()
        {
            string path = Prepare(out _);
            File.WriteAllBytes(path, new byte[0]);
            Assert.False(_cache.TryRead("s", "d", "p", out _));
            Assert.False(File.Exists(path));
        }

        [Fact]
        public void Truncation_at_random_offsets_deletes_file()
        {
            var rnd = new Random(1234);
            for (int i = 0; i < 10; i++)
            {
                string path = Prepare(out var bytes);
                int cut = rnd.Next(1, bytes.Length - 1);
                File.WriteAllBytes(path, bytes.AsSpanCopy(cut));
                Assert.False(_cache.TryRead("s", "d", "p", out _), "cut at " + cut);
                Assert.False(File.Exists(path));
            }
        }

        [Fact]
        public void Garbage_indices_are_rejected_without_throwing()
        {
            string path = Prepare(out var bytes);
            var rnd = new Random(7);
            for (int i = 0; i < 50; i++)
            {
                var copy = (byte[])bytes.Clone();
                copy[rnd.Next(8, copy.Length)] = (byte)rnd.Next(256);
                File.WriteAllBytes(path, copy);
                _cache.TryRead("s", "d", "p", out _); // either a valid-looking snapshot or false; must not throw
            }
        }

        [Fact]
        public async Task Concurrent_read_during_write_never_sees_partial_file()
        {
            var s = SyntheticCatalog.Build(200, 20);
            Assert.True(_cache.Write("s", "d", "p", s));
            using (var stop = new CancellationTokenSource())
            {
                int bad = 0, good = 0;
                var reader = Task.Run(() =>
                {
                    while (!stop.IsCancellationRequested)
                    {
                        if (_cache.TryRead("s", "d", "p", out var r))
                        {
                            if (r.Objects.Count != 200 || r.Stamp.ColumnCount != 4000) Interlocked.Increment(ref bad);
                            else Interlocked.Increment(ref good);
                        }
                    }
                });
                for (int i = 0; i < 40; i++) Assert.True(_cache.Write("s", "d", "p", s));
                stop.Cancel();
                await reader;
                Assert.Equal(0, bad);
                Assert.True(good > 0);
                Assert.True(_cache.TryRead("s", "d", "p", out _));
            }
        }
    }

    internal static class ByteExt
    {
        public static byte[] AsSpanCopy(this byte[] src, int length)
        {
            var r = new byte[length];
            Array.Copy(src, r, length);
            return r;
        }
    }
}
