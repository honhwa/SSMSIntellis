using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Metadata.Loading;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Loading
{
    [Trait("Category", "Sql")]
    [Collection(SsmsIntelis.Metadata.Tests.AwCollection.Name)]
    public class ParameterDefaultSqlTests
    {
        private static void Exec(System.Data.Common.DbConnection c, string sql)
        {
            using (var cmd = c.CreateCommand()) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
        }

        [SqlFact]
        public async Task Tsql_parameter_defaults_are_detected_from_module_header()
        {
            var servers = (Environment.GetEnvironmentVariable("INTELIS_SQL_SERVERS") ?? "localhost").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string server in servers)
            {
                using (var c = SqlConnectionFactory.Create(new ConnectionOptions { Server = server, Database = "IntelisMeta_Aw", TrustServerCertificate = true }))
                {
                    c.Open();
                    Exec(c, "DROP PROCEDURE IF EXISTS dbo.IntelisDefP; DROP FUNCTION IF EXISTS dbo.IntelisDefF");
                    try
                    {
                        Exec(c, "CREATE PROCEDURE dbo.IntelisDefP @Id int, @Active bit = 1, @Note nvarchar(20) = N'a, @x = 1' /* = , */ AS SELECT 1");
                        Exec(c, "CREATE FUNCTION dbo.IntelisDefF(@a int, @b int = 5) RETURNS int AS BEGIN RETURN @a END");
                        var r = await new MetadataLoader().LoadAsync(c, CancellationToken.None);
                        Assert.Equal(LoadStatus.Complete, r.Status);
                        r.Snapshot.TryGetObject("dbo", "IntelisDefP", out var p);
                        var ps = r.Snapshot.GetParameters(p.Id).ToDictionary(x => x.Name, x => x.HasDefault);
                        Assert.False(ps["@Id"]); Assert.True(ps["@Active"]); Assert.True(ps["@Note"]);
                        r.Snapshot.TryGetObject("dbo", "IntelisDefF", out var f);
                        var fs = r.Snapshot.GetParameters(f.Id).ToDictionary(x => x.Name, x => x.HasDefault);
                        Assert.False(fs["@a"]); Assert.True(fs["@b"]);
                    }
                    finally { Exec(c, "DROP PROCEDURE IF EXISTS dbo.IntelisDefP; DROP FUNCTION IF EXISTS dbo.IntelisDefF"); }
                }
            }
        }

        [SqlFact]
        public async Task Last_parameter_is_matched_as_a_whole_name_not_as_a_prefix()
        {
            // @Id is the last parameter; @IdCustomer comes first. A prefix match would cut the text ~400 chars after
            // @IdCustomer and lose "@Id int = 5" behind the long list.
            var filler = string.Join(", ", Enumerable.Range(1, 30).Select(i => "@p" + i + " nvarchar(100) = N'" + new string('x', 20) + "'"));
            string server = (Environment.GetEnvironmentVariable("INTELIS_SQL_SERVERS") ?? "localhost").Split(';')[0];
            using (var c = SqlConnectionFactory.Create(new ConnectionOptions { Server = server, Database = "IntelisMeta_Aw", TrustServerCertificate = true }))
            {
                c.Open();
                Exec(c, "DROP PROCEDURE IF EXISTS dbo.IntelisDefWhole");
                try
                {
                    Exec(c, "CREATE PROCEDURE dbo.IntelisDefWhole @IdCustomer int, " + filler + ", @Id int = 5 AS SELECT 1");
                    var r = await new MetadataLoader().LoadAsync(c, CancellationToken.None);
                    Assert.Equal(LoadStatus.Complete, r.Status);
                    r.Snapshot.TryGetObject("dbo", "IntelisDefWhole", out var p);
                    var ps = r.Snapshot.GetParameters(p.Id).ToDictionary(x => x.Name, x => x.HasDefault);
                    Assert.False(ps["@IdCustomer"]);
                    Assert.True(ps["@p30"]);
                    Assert.True(ps["@Id"]);
                }
                finally { Exec(c, "DROP PROCEDURE IF EXISTS dbo.IntelisDefWhole"); }
            }
        }
    }
}
