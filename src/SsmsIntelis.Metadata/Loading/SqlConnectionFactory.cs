using System;
using System.Data.Common;
using System.Security;
using Microsoft.Data.SqlClient;

namespace SsmsIntelis.Metadata.Loading
{
    /// <summary>Connection settings. The password is only ever held as a <see cref="SecureString"/> and is never printed.</summary>
    public sealed class ConnectionOptions
    {
        /// <summary>Server name or address.</summary>
        public string Server { get; set; } = string.Empty;

        /// <summary>Initial database.</summary>
        public string Database { get; set; } = "master";

        /// <summary>True for integrated security.</summary>
        public bool UseWindowsAuth { get; set; } = true;

        /// <summary>SQL login (SQL auth only).</summary>
        public string? UserName { get; set; }

        /// <summary>SQL password (SQL auth only).</summary>
        public SecureString? Password { get; set; }

        /// <summary>Encrypt flag.</summary>
        public bool Encrypt { get; set; } = true;

        /// <summary>TrustServerCertificate flag.</summary>
        public bool TrustServerCertificate { get; set; }

        /// <summary>Encrypt = Strict, as chosen in SSMS: wins over <see cref="Encrypt"/> and <see cref="TrustServerCertificate"/>.</summary>
        public bool StrictEncrypt { get; set; }

        /// <summary>Host name expected in the server certificate; null or empty = the server name.</summary>
        public string? HostNameInCertificate { get; set; }

        /// <summary>Login timeout in seconds.</summary>
        public int ConnectTimeoutSeconds { get; set; } = 15;

        /// <inheritdoc />
        public override string ToString() =>
            Server + "/" + Database + " (" + (UseWindowsAuth ? "windows" : "sql:" + UserName) + ")";
    }

    /// <summary>Creates unopened connections. No ApplicationIntent=ReadOnly, so the loader sees the replica the query window uses.</summary>
    public static class SqlConnectionFactory
    {
        /// <summary>Connection string without any secret.</summary>
        public static string BuildConnectionString(ConnectionOptions o)
        {
            if (o == null) throw new ArgumentNullException(nameof(o));
            var b = new SqlConnectionStringBuilder
            {
                DataSource = o.Server,
                InitialCatalog = o.Database,
                ApplicationName = "SSMSIntellis",
                Pooling = true,
                // Same security as the query window: Strict stays Strict (always validates the certificate).
                Encrypt = o.StrictEncrypt ? SqlConnectionEncryptOption.Strict : o.Encrypt ? SqlConnectionEncryptOption.Mandatory : SqlConnectionEncryptOption.Optional,
                TrustServerCertificate = !o.StrictEncrypt && o.TrustServerCertificate,
                ConnectTimeout = o.ConnectTimeoutSeconds,
            };
            if (!string.IsNullOrEmpty(o.HostNameInCertificate)) b.HostNameInCertificate = o.HostNameInCertificate;
            if (o.UseWindowsAuth) b.IntegratedSecurity = true;
            return b.ConnectionString;
        }

        /// <summary>Creates an unopened connection.</summary>
        public static DbConnection Create(ConnectionOptions o)
        {
            string cs = BuildConnectionString(o);
            if (o.UseWindowsAuth) return new SqlConnection(cs);
            if (string.IsNullOrEmpty(o.UserName) || o.Password == null || o.Password.Length == 0)
                throw new ArgumentException("SQL authentication needs a user name and a password.");
            var pwd = o.Password.Copy();
            pwd.MakeReadOnly();
            return new SqlConnection(cs, new SqlCredential(o.UserName, pwd));
        }
    }
}
