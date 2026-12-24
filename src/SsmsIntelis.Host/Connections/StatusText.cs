namespace SsmsIntelis.Host.Connections
{
    /// <summary>Status-bar wording for a frame (SSMS-002). Pure, so the Vsix only displays it.</summary>
    public static class StatusText
    {
        /// <summary>Prefix of every status text.</summary>
        public const string Prefix = "SSMSIntellis: ";

        /// <summary>Text for <paramref name="status"/>; "off" when suggestions are disabled (P-22).</summary>
        public static string For(ConnectionStatus? status, bool enabled)
        {
            if (!enabled) return Prefix + "off";
            if (status == null) return Prefix + "not connected";
            switch (status.Kind)
            {
                case StatusKind.Ready:
                    return Prefix + "ready (" + status.ObjectCount + " objects)";
                case StatusKind.Loading:
                    return Prefix + "loading\u2026";
                case StatusKind.ScriptLocal:
                case StatusKind.Failed:
                    return Prefix + "script-only \u2013 " + (string.IsNullOrEmpty(status.Text) ? "no metadata" : status.Text);
                default:
                    return Prefix + "not connected";
            }
        }
    }
}
