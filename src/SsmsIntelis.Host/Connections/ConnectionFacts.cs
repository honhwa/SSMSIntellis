using System;
using System.Security;

namespace SsmsIntelis.Host.Connections
{
    /// <summary>Authentication kind reported by the bridge.</summary>
    public enum AuthKind
    {
        /// <summary>Windows.</summary>
        Windows,
        /// <summary>Sql.</summary>
        Sql,
        /// <summary>Entra.</summary>
        Entra,
        /// <summary>Unknown.</summary>
        Unknown,
    }

    /// <summary>Where a fact came from (F3: editor events beat polls).</summary>
    public enum FactSource
    {
        /// <summary>EditorEvent.</summary>
        EditorEvent,
        /// <summary>ServiceEvent.</summary>
        ServiceEvent,
        /// <summary>FocusPoll.</summary>
        FocusPoll,
        /// <summary>ExecutePoll.</summary>
        ExecutePoll,
    }

    /// <summary>Plain connection data from the Vsix bridge. Never prints the password.</summary>
    public sealed class ConnectionFacts
    {
        /// <summary>Opaque id of the document frame.</summary>
        public string FrameId { get; set; } = string.Empty;
        /// <summary>Server name.</summary>
        public string? Server { get; set; }
        /// <summary>Database name; empty while pending (F4).</summary>
        public string? Database { get; set; }
        /// <summary>Authentication kind.</summary>
        public AuthKind AuthKind { get; set; } = AuthKind.Unknown;
        /// <summary>Login name (SQL auth) or DOMAIN\user (Windows).</summary>
        public string? UserName { get; set; }
        /// <summary>SQL auth password; never logged, never part of a key.</summary>
        public SecureString? Password { get; set; }
        /// <summary>Encrypt flag.</summary>
        public bool Encrypt { get; set; } = true;
        /// <summary>TrustServerCertificate flag.</summary>
        public bool TrustServerCertificate { get; set; }
        /// <summary>Encrypt = Strict (TDS 8): the certificate is always validated, TrustServerCertificate is ignored.</summary>
        public bool StrictEncrypt { get; set; }
        /// <summary>Host name expected in the server certificate; null = the server name.</summary>
        public string? HostNameInCertificate { get; set; }
        /// <summary>Explicit connected state; null = unknown.</summary>
        public bool? IsConnected { get; set; }
        /// <summary>True when the fact is a disconnect event.</summary>
        public bool IsDisconnectEvent { get; set; }
        /// <summary>Origin of the fact.</summary>
        public FactSource Source { get; set; }
        /// <summary>Frame the polled data was read from (F3).</summary>
        public string? SourceFrameId { get; set; }

        /// <inheritdoc />
        public override string ToString() =>
            "Facts[" + FrameId + " " + Server + "/" + Database + " " + AuthKind + " user=" + UserName + " " + Source + "]";
    }
}
