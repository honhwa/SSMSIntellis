using System;
using System.Collections.Generic;
using SsmsIntelis.Metadata.Loading;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Loading
{
    public class QueryBuilderTests
    {
        public static IEnumerable<object[]> Combos() => new[]
        {
            new object[] { 13, 3, false, false, false, false },   // 2016, no graph, no is_hidden
            new object[] { 13, 3, false, true, true, false },      // 2016 SP with temporal hidden
            new object[] { 16, 3, false, true, true, true },       // 2022
            new object[] { 17, 3, true, true, true, true },        // 2025 read-only db
            new object[] { 12, 5, false, true, true, false },      // Azure SQL DB
            new object[] { 12, 8, false, true, true, true },       // MI
        };

        private static readonly string[] Banned = { "sysservers", "sys.dm_", "INSERT", "UPDATE", "DELETE", "CREATE", "ALTER", "DROP", "#" };

        [Theory, MemberData(nameof(Combos))]
        public void Batch_has_no_missing_columns_and_no_banned_tokens(int major, int edition, bool ro, bool hidden, bool gen, bool graph)
        {
            string sql = MetadataQueryBuilder.Build(new ServerCapabilities(major, edition, ro, hidden, gen, graph));
            Assert.Equal(hidden, sql.Contains("is_hidden"));
            Assert.Equal(gen, sql.Contains("generated_always_type"));
            Assert.Equal(graph, sql.Contains("graph_type"));
            foreach (string b in Banned) Assert.False(sql.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0, "banned token " + b);
            Assert.StartsWith("SET NOCOUNT ON; SET LOCK_TIMEOUT 2000; SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;", sql);
            Assert.Contains("is_ms_shipped = 0", sql);
        }

        [Fact]
        public void Stamp_query_is_read_only_and_cheap_shaped()
        {
            string sql = MetadataQueryBuilder.BuildStampQuery();
            foreach (string b in Banned) Assert.False(sql.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0, "banned token " + b);
            Assert.Contains("MAX(m)", sql);
        }

        [Fact]
        public void Fault_hook_replaces_only_the_named_set()
        {
            string sql = MetadataQueryBuilder.Build(new ServerCapabilities(16, 3, false, true, true, true), new HashSet<string> { "parameters" });
            Assert.Contains("1 / 0", sql);
            Assert.DoesNotContain("sys.parameters", sql);
            Assert.Contains("sys.foreign_keys", sql);
        }
    }
}
