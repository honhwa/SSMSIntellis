namespace SsmsIntelis.Metadata.Snapshot
{
    /// <summary>Descriptive server facts stored with a snapshot (names and numbers only, never credentials).</summary>
    public sealed class ServerInfo
    {
        /// <summary>Creates server info.</summary>
        public ServerInfo(string serverName, int majorVersion, int engineEdition)
        {
            ServerName = serverName ?? string.Empty;
            MajorVersion = majorVersion;
            EngineEdition = engineEdition;
        }

        /// <summary>Server name as connected.</summary>
        public string ServerName { get; }

        /// <summary>Major product version (15 = 2019).</summary>
        public int MajorVersion { get; }

        /// <summary>SERVERPROPERTY('EngineEdition') value.</summary>
        public int EngineEdition { get; }

        internal static ServerInfo Empty { get; } = new ServerInfo(string.Empty, 0, 0);
    }
}
