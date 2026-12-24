using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Tests.Loading;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Triggers
{
    [Trait("Category", "Sql")]
    [Collection(SsmsIntelis.Metadata.Tests.AwCollection.Name)]
    public class TriggerSqlTests
    {
        private static void Exec(System.Data.Common.DbConnection c, string sql)
        {
            using (var cmd = c.CreateCommand()) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
        }

        [SqlFact]
        public async Task Dml_trigger_is_loaded_with_parent_and_stamp_matches()
        {
            var servers = (Environment.GetEnvironmentVariable("INTELIS_SQL_SERVERS") ?? "localhost").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string server in servers)
            {
                using (var c = SqlConnectionFactory.Create(new ConnectionOptions { Server = server, Database = "IntelisMeta_Aw", TrustServerCertificate = true }))
                {
                    c.Open();
                    Exec(c, "DROP TABLE IF EXISTS dbo.TrgT");
                    try
                    {
                        Exec(c, "CREATE TABLE dbo.TrgT(x int)");
                        Exec(c, "CREATE TRIGGER dbo.trg_T ON dbo.TrgT AFTER INSERT AS RETURN");
                        var r = await new MetadataLoader().LoadAsync(c, CancellationToken.None);
                        Assert.Equal(LoadStatus.Complete, r.Status);
                        var t = r.Snapshot.Objects.Single(o => o.Kind == ObjectKinds.Trigger && o.Name == "trg_T");
                        Assert.Equal("dbo.TrgT", t.ParentName);
                        Assert.Equal("dbo", t.Schema);
                        Assert.False(r.Snapshot.TryGetObject("dbo", "trg_T", out _));
                        Assert.Equal(r.Snapshot.Stamp, r.ServerStamp.Value);
                        Assert.Equal(r.Snapshot.Stamp, await new MetadataLoader().ProbeStampAsync(c, CancellationToken.None, r.Snapshot.Stamp.ColumnCount));
                    }
                    finally { Exec(c, "DROP TABLE IF EXISTS dbo.TrgT"); } // drops the trigger with it
                }
            }
        }
    }
}
