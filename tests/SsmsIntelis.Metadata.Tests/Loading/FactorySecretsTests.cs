using System;
using System.Security;
using System.Threading;
using SsmsIntelis.Metadata.Loading;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Loading
{
    public class FactorySecretsTests
    {
        private const string Secret = "Zq9!SecretPwd#42";

        private static ConnectionOptions Options(string server)
        {
            var pw = new SecureString();
            foreach (char c in Secret) pw.AppendChar(c);
            return new ConnectionOptions { Server = server, Database = "x", UseWindowsAuth = false, UserName = "u1", Password = pw, ConnectTimeoutSeconds = 2 };
        }

        [Fact]
        public void Password_is_in_no_string_the_factory_produces()
        {
            var o = Options("localhost,1");
            Assert.DoesNotContain(Secret, o.ToString());
            Assert.DoesNotContain(Secret, SqlConnectionFactory.BuildConnectionString(o));
            using (var c = SqlConnectionFactory.Create(o))
            {
                Assert.DoesNotContain(Secret, c.ConnectionString);
                Assert.DoesNotContain(Secret, c.ToString() ?? "");
            }
        }

        [Fact]
        public void Application_name_and_intent()
        {
            string cs = SqlConnectionFactory.BuildConnectionString(new ConnectionOptions { Server = "s", Database = "d" });
            Assert.Contains("SSMSIntellis", cs);
            Assert.DoesNotContain("ReadOnly", cs);
        }

        [Fact]
        public void Strict_encryption_is_kept_and_ignores_trust()
        {
            var b = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(SqlConnectionFactory.BuildConnectionString(
                new ConnectionOptions { Server = "s", Database = "d", StrictEncrypt = true, TrustServerCertificate = true, HostNameInCertificate = "sql.corp.local" }));
            Assert.Equal(Microsoft.Data.SqlClient.SqlConnectionEncryptOption.Strict, b.Encrypt);
            Assert.False(b.TrustServerCertificate);
            Assert.Equal("sql.corp.local", b.HostNameInCertificate);
        }

        [Fact]
        public void Mandatory_and_optional_encryption_follow_the_window()
        {
            var m = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(SqlConnectionFactory.BuildConnectionString(
                new ConnectionOptions { Server = "s", Database = "d", Encrypt = true, TrustServerCertificate = true }));
            Assert.Equal(Microsoft.Data.SqlClient.SqlConnectionEncryptOption.Mandatory, m.Encrypt);
            Assert.True(m.TrustServerCertificate);
            var o = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(SqlConnectionFactory.BuildConnectionString(
                new ConnectionOptions { Server = "s", Database = "d", Encrypt = false }));
            Assert.Equal(Microsoft.Data.SqlClient.SqlConnectionEncryptOption.Optional, o.Encrypt);
            Assert.True(string.IsNullOrEmpty(o.HostNameInCertificate));
        }

        [Fact]
        public void Missing_password_error_has_no_secret()
        {
            var o = Options("s"); o.Password = null;
            var e = Assert.Throws<ArgumentException>(() => SqlConnectionFactory.Create(o));
            Assert.DoesNotContain(Secret, e.Message);
        }

        [Fact]
        public async System.Threading.Tasks.Task Failed_load_error_has_no_secret()
        {
            using (var c = SqlConnectionFactory.Create(Options("localhost,1")))
            {
                var r = await new MetadataLoader().LoadAsync(c, CancellationToken.None);
                Assert.Equal(LoadStatus.Failed, r.Status);
                Assert.Null(r.Snapshot);
                Assert.DoesNotContain(Secret, r.ErrorOrNull ?? "");
            }
        }
    }
}
