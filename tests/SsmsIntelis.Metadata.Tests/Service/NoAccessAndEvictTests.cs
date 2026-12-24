using System;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Service;
using Xunit;
using static SsmsIntelis.Metadata.Tests.Service.Harness;

namespace SsmsIntelis.Metadata.Tests.Service
{
    public class NoAccessAndEvictTests
    {
        private sealed class NumberedException : DbException
        {
            public NumberedException(int n) : base("err " + n) { Number = n; }
            public int Number { get; }
        }

        private static Func<CancellationToken, Task<DbConnection>> Throwing(int n, int[] calls) =>
            ct => { Interlocked.Increment(ref calls[0]); throw new NumberedException(n); };

        [Theory]
        [InlineData(916)]
        [InlineData(4060)]
        [InlineData(942)]
        [InlineData(952)]
        public async Task NoAccess_publishes_failed_once_and_is_not_retried(int number)
        {
            using (var h = new Harness())
            {
                var k = Key("noaccess");
                var calls = new int[1];
                h.Svc.Activate(k, Throwing(number, calls));
                await Until(() => h.Events.Count >= 1);
                Assert.Equal(LoadStatus.Failed, h.Events.First().Item2);
                for (int i = 0; i < 3; i++)
                {
                    h.Clock.Advance(TimeSpan.FromMinutes(2));
                    h.Svc.Activate(k, Throwing(number, calls));
                }
                await Task.Delay(100);
                Assert.Equal(1, calls[0]);
                Assert.Single(h.Events);
            }
        }

        [Fact]
        public async Task NoAccess_key_loads_again_after_forced_refresh()
        {
            using (var h = new Harness())
            {
                var k = Key("noaccess");
                var calls = new int[1];
                h.Svc.Activate(k, Throwing(4060, calls));
                await Until(() => h.Events.Count >= 1);
                h.Svc.Refresh(k, true);
                await Until(() => calls[0] >= 2);
                await Until(() => h.Events.Count >= 2);
                Assert.Equal(2, calls[0]);
            }
        }

        [Fact]
        public async Task NoAccess_flag_is_cleared_by_success_after_refresh()
        {
            using (var h = new Harness())
            {
                var k = Key("noaccess");
                var calls = new int[1];
                h.Svc.Activate(k, Throwing(4060, calls));
                await Until(() => h.Events.Count >= 1);
                h.Svc.Activate(k, Factory); // new factory, still no auto retry
                await Task.Delay(50);
                Assert.Null(h.Svc.TryGetCatalog(k));
                h.Svc.Refresh(k, true);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
            }
        }

        [Fact]
        public async Task Other_errors_are_retried_after_the_debounce()
        {
            using (var h = new Harness())
            {
                var k = Key("flaky");
                var calls = new int[1];
                h.Svc.Activate(k, Throwing(1205, calls));
                await Until(() => h.Events.Count >= 1);
                h.Clock.Advance(TimeSpan.FromMinutes(2));
                h.Svc.Activate(k, Throwing(1205, calls));
                await Until(() => calls[0] >= 2);
            }
        }

        [Fact]
        public void IsNoAccess_checks_inner_exceptions_and_ignores_plain_ones()
        {
            Assert.True(MetadataService.IsNoAccess(new InvalidOperationException("x", new NumberedException(952))));
            Assert.False(MetadataService.IsNoAccess(new NumberedException(18456)));
            Assert.False(MetadataService.IsNoAccess(new Exception("x")));
            Assert.False(MetadataService.IsNoAccess(null));
        }

        [Fact]
        public async Task Evict_drops_the_snapshot_and_a_new_activate_reloads()
        {
            using (var h = new Harness())
            {
                var k = Key();
                h.Svc.Activate(k, Factory);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
                h.Svc.Evict(k);
                Assert.Null(h.Svc.TryGetCatalog(k));
                h.Svc.Evict(k); // idempotent
                h.Svc.Evict(null);
                h.Svc.Activate(k, Factory);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
            }
        }

        [Fact]
        public async Task Evict_cancels_a_running_load_and_publishes_nothing()
        {
            using (var h = new Harness())
            {
                var k = Key();
                h.Source.Gate = new TaskCompletionSource<bool>();
                h.Svc.Activate(k, Factory);
                await Until(() => h.Source.Started >= 1);
                h.Svc.Evict(k);
                await Task.Delay(100);
                Assert.Null(h.Svc.TryGetCatalog(k));
                Assert.Empty(h.Events);
            }
        }
    }
}
