using System;
using System.Collections.Specialized;
using System.Security;
using System.Threading;
using SsmsIntelis.Host.Connections;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Connection
{
    /// <summary>
    /// UIConnectionInfo (RegSvrEnum; identity differs between 22.x builds) → <see cref="ConnectionFacts"/> by
    /// reflection. Facts only: the F2–F4 decisions live in Host's ConnectionTracker. Never logs values or the password.
    /// </summary>
    internal static class UiConnectionFacts
    {
        private static int _keysLogged;

        /// <param name="frameId">Our frame id.</param>
        /// <param name="ui">UIConnectionInfo or null.</param>
        /// <param name="isConnected">The window's explicit connected state (ISqlToolsWindowWithConnectionState.IsConnected), null when unknown.</param>
        /// <param name="source">What triggered the read.</param>
        /// <param name="disconnectEvent">The read was triggered by a disconnect event.</param>
        public static ConnectionFacts Build(string frameId, object ui, bool? isConnected, FactSource source, bool disconnectEvent)
        {
            var f = new ConnectionFacts
            {
                FrameId = frameId,
                SourceFrameId = frameId,
                Source = source,
                IsDisconnectEvent = disconnectEvent,
            };

            string server = ui == null ? null : Reflect.Get(ui, "ServerName") as string;
            if (string.IsNullOrEmpty(server) || isConnected == false)
            {
                // F2 (SPIKE-003): after a disconnect or a cancelled connect the server name is still set; the explicit
                // state wins. The server is still reported so the tracker can log/compare, but IsConnected is false.
                f.Server = server;
                f.IsConnected = false;
                return f;
            }

            f.IsConnected = isConnected ?? true;
            f.Server = server;
            f.UserName = Reflect.Get(ui, "UserName") as string;
            int auth = Reflect.Get(ui, "AuthenticationType") is int a ? a : -1;
            f.AuthKind = auth == 0 ? AuthKind.Windows : auth == 1 ? AuthKind.Sql : auth > 1 ? AuthKind.Entra : AuthKind.Unknown;
            if (f.AuthKind == AuthKind.Sql && Reflect.Get(ui, "InMemoryPassword") is SecureString pwd) f.Password = pwd.Copy();

            if (Reflect.Get(ui, "AdvancedOptions") is NameValueCollection adv)
            {
                if (Interlocked.Exchange(ref _keysLogged, 1) == 0)
                    Log.Info("ui-connection-advanced-keys\t" + string.Join(",", adv.AllKeys)); // key names only, never values
                foreach (string key in adv.AllKeys)
                {
                    if (key == null) continue;
                    string v = adv[key];
                    if (key.Equals("DATABASE", StringComparison.OrdinalIgnoreCase)) f.Database = v;
                    else if (key.IndexOf("TRUST", StringComparison.OrdinalIgnoreCase) >= 0) f.TrustServerCertificate = IsTrue(v);
                    else if (key.IndexOf("HOST", StringComparison.OrdinalIgnoreCase) >= 0 && key.IndexOf("CERT", StringComparison.OrdinalIgnoreCase) >= 0)
                        f.HostNameInCertificate = string.IsNullOrWhiteSpace(v) ? null : v.Trim();
                    else if (key.IndexOf("ENCRYPT", StringComparison.OrdinalIgnoreCase) >= 0 && key.IndexOf("COLUMN", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        f.StrictEncrypt = string.Equals(v, "Strict", StringComparison.OrdinalIgnoreCase);
                        f.Encrypt = !(string.Equals(v, "False", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "Optional", StringComparison.OrdinalIgnoreCase));
                        if (Interlocked.Exchange(ref _encryptLogged, 1) == 0)
                            Log.Info("ui-connection-encrypt\t" + (f.StrictEncrypt ? "strict" : f.Encrypt ? "mandatory" : "optional")); // mode only
                    }
                }
            }

            return f;
        }

        private static int _encryptLogged;

        private static bool IsTrue(string v) => string.Equals(v, "True", StringComparison.OrdinalIgnoreCase) || v == "1";
    }
}
