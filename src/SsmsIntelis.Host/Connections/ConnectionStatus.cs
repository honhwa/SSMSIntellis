namespace SsmsIntelis.Host.Connections
{
    /// <summary>Kinds of per-frame status.</summary>
    public enum StatusKind
    {
        /// <summary>NotConnected.</summary>
        NotConnected,
        /// <summary>ScriptLocal.</summary>
        ScriptLocal,
        /// <summary>Loading.</summary>
        Loading,
        /// <summary>Ready.</summary>
        Ready,
        /// <summary>Failed.</summary>
        Failed,
    }

    /// <summary>Immutable per-frame status for the status bar.</summary>
    public sealed class ConnectionStatus
    {
        private ConnectionStatus(StatusKind kind, string text, int count) { Kind = kind; Text = text; ObjectCount = count; }

        /// <summary>Status kind.</summary>
        public StatusKind Kind { get; }
        /// <summary>Human readable text (reason for ScriptLocal/Failed).</summary>
        public string Text { get; }
        /// <summary>Object count when Ready.</summary>
        public int ObjectCount { get; }

        /// <summary>Not connected.</summary>
        public static readonly ConnectionStatus NotConnected = new ConnectionStatus(StatusKind.NotConnected, "Not connected", 0);
        /// <summary>Loading.</summary>
        public static readonly ConnectionStatus Loading = new ConnectionStatus(StatusKind.Loading, "Loading metadata", 0);
        /// <summary>Script-local completion only.</summary>
        public static ConnectionStatus ScriptLocal(string reason) => new ConnectionStatus(StatusKind.ScriptLocal, reason, 0);
        /// <summary>Ready.</summary>
        public static ConnectionStatus Ready(int objects) => new ConnectionStatus(StatusKind.Ready, objects + " objects", objects);
        /// <summary>Failed.</summary>
        public static ConnectionStatus Failed(string reason) => new ConnectionStatus(StatusKind.Failed, reason, 0);

        /// <inheritdoc />
        public override string ToString() => Kind + ": " + Text;
    }
}
