using SsmsIntelis.Metadata.Loading;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Loading
{
    [Collection(SsmsIntelis.Metadata.Tests.AwCollection.Name)]
    public class ConnectionFilterTests
    {
        [Theory]
        [InlineData("prod*", "PROD01", true)]
        [InlineData("prod*", "dev01", false)]
        [InlineData("*", "anything", true)]
        [InlineData("*-dr", "sql01-DR", true)]
        [InlineData("*-dr", "sql01-dr2", false)]
        [InlineData("a*b*c", "aXXbYYc", true)]
        [InlineData("a*b*c", "aXXbYY", false)]
        [InlineData("exact", "EXACT", true)]
        [InlineData("exact", "exactly", false)]
        [InlineData("Kunde_\u00C4", "kunde_\u00E4", true)]
        public void Wildcard_matching(string pattern, string text, bool expected) =>
            Assert.Equal(expected, ConnectionFilter.Matches(pattern, text));

        [Fact] public void Empty_filter_allows_all() => Assert.True(new ConnectionFilter().IsAllowed("s", "d"));

        [Fact]
        public void Include_servers_restricts()
        {
            var f = new ConnectionFilter(includeServers: new[] { "prod*" });
            Assert.True(f.IsAllowed("prod1", "x"));
            Assert.False(f.IsAllowed("dev1", "x"));
        }

        [Fact]
        public void Exclude_wins_over_include()
        {
            var f = new ConnectionFilter(includeDatabases: new[] { "*" }, excludeDatabases: new[] { "tempdb", "Intelis*" });
            Assert.True(f.IsAllowed("s", "Sales"));
            Assert.False(f.IsAllowed("s", "TEMPDB"));
            Assert.False(f.IsAllowed("s", "IntelisMeta_Aw"));
        }

        [Fact]
        public void Exclude_server_blocks_every_database()
        {
            var f = new ConnectionFilter(excludeServers: new[] { "legacy*" });
            Assert.False(f.IsAllowed("legacy01", "any"));
            Assert.True(f.IsAllowed("new01", "any"));
        }

        [Fact]
        public void Include_databases_restricts() =>
            Assert.False(new ConnectionFilter(includeDatabases: new[] { "A", "B" }).IsAllowed("s", "C"));

        [Fact]
        public void Blank_entries_are_ignored() =>
            Assert.True(new ConnectionFilter(includeServers: new[] { "", "  " }).IsAllowed("s", "d"));

        [Theory]
        [InlineData("ONLINE", true, true)]
        [InlineData("online", true, true)]
        [InlineData("OFFLINE", true, false)]
        [InlineData("RESTORING", true, false)]
        [InlineData("ONLINE", false, false)]
        public void Usable_requires_online_and_access(string state, bool access, bool expected) =>
            Assert.Equal(expected, ConnectionFilter.IsUsable(state, access));
    }
}
