using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Spike.Suppression
{
    internal enum Rung
    {
        R1 = 1, // command-level: swallow COMPLETEWORD/SHOWMEMBERLIST, dismiss native completion right after forwarding TYPECHAR/BACKSPACE
        R2 = 2, // MEF interception: swallow COMPLETEWORD/SHOWMEMBERLIST, async broker CompletionTriggered -> Dismiss, legacy silent presenter
        R3 = 3, // per-language auto-list preference off (version switch, snapshot + restore), swallow COMPLETEWORD/SHOWMEMBERLIST
    }

    internal enum R3Branch
    {
        Auto,
        Classic, // 22.3-22.5: IVsTextManager2 LANGPREFERENCES2.fAutoListMembers
        Unified, // 22.6+: Unified Settings languages.sql.general.showCompletionOnTyping.autoListMembers
    }

    /// <summary>
    /// Process-wide spike mode. Read lock-free on the hot path (UI thread), written by menu commands (UI thread).
    /// Starts in passthrough so SSMS behaves natively until the owner picks a rung from the menu (P-22).
    /// </summary>
    internal static class SpikeState
    {
        private static int _rung = (int)Rung.R1;
        private static int _passthrough = 1;
        private static int _diagnostics = 1;

        public static readonly long SwFrequency = Stopwatch.Frequency;

        public static bool Passthrough
        {
            get => Volatile.Read(ref _passthrough) != 0;
            set => Volatile.Write(ref _passthrough, value ? 1 : 0);
        }

        public static Rung Rung
        {
            get => (Rung)Volatile.Read(ref _rung);
            set => Volatile.Write(ref _rung, (int)value);
        }

        /// <summary>Per-keystroke session/state probes and late checks. Off for the clean latency run.</summary>
        public static bool Diagnostics
        {
            get => Volatile.Read(ref _diagnostics) != 0;
            set => Volatile.Write(ref _diagnostics, value ? 1 : 0);
        }

        /// <summary>0 = passthrough, otherwise the active rung number.</summary>
        public static int Effective => Passthrough ? 0 : Volatile.Read(ref _rung);

        public static string EffectiveName => Passthrough ? "Passthrough" : Rung.ToString();

        // Config switches (read once on a background thread in InitializeAsync).
        public static volatile bool EnableR3;          // default off: R3 menu command stays disabled
        public static volatile bool AutoReattach = true;
        public static R3Branch R3BranchOverride = R3Branch.Auto;
        public static Version InstallationVersion;   // null = unknown
        public static string InstallationVersionRaw = "<not read>";
    }

    /// <summary>
    /// Optional key=value file %LOCALAPPDATA%\SsmsIntelis\spikes\Spike.Suppression.config.
    /// Keys: enableR3=true|false, autoReattach=true|false, diagnostics=true|false, r3Branch=auto|classic|unified.
    /// Background thread only.
    /// </summary>
    internal static class SpikeConfig
    {
        public static string FilePath { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SsmsIntelis", "spikes", "Spike.Suppression.config");

        public static string Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return "<no config file>";
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    bool isTrue = string.Equals(val, "true", StringComparison.OrdinalIgnoreCase);

                    if (string.Equals(key, "enableR3", StringComparison.OrdinalIgnoreCase)) SpikeState.EnableR3 = isTrue;
                    else if (string.Equals(key, "autoReattach", StringComparison.OrdinalIgnoreCase)) SpikeState.AutoReattach = isTrue;
                    else if (string.Equals(key, "diagnostics", StringComparison.OrdinalIgnoreCase)) SpikeState.Diagnostics = isTrue;
                    else if (string.Equals(key, "r3Branch", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(val, "classic", StringComparison.OrdinalIgnoreCase)) SpikeState.R3BranchOverride = R3Branch.Classic;
                        else if (string.Equals(val, "unified", StringComparison.OrdinalIgnoreCase)) SpikeState.R3BranchOverride = R3Branch.Unified;
                        else SpikeState.R3BranchOverride = R3Branch.Auto;
                    }
                }
                return "loaded";
            }
            catch (Exception ex)
            {
                return "<err " + ex.GetType().Name + ">";
            }
        }

        public static string ReadInstallationVersion()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string exe = Path.GetFileNameWithoutExtension(Process.GetCurrentProcess().MainModule.FileName);
                string ini = Path.Combine(dir, exe + ".isolation.ini");
                if (File.Exists(ini))
                {
                    foreach (var line in File.ReadAllLines(ini))
                    {
                        if (line.StartsWith("InstallationVersion=", StringComparison.Ordinal))
                        {
                            string v = line.Substring("InstallationVersion=".Length).Trim();
                            if (Version.TryParse(v, out var parsed)) SpikeState.InstallationVersion = parsed;
                            return v;
                        }
                    }
                }

                // SPIKE-007 fallback: numeric FileVersion parts of the running exe.
                var fvi = FileVersionInfo.GetVersionInfo(Process.GetCurrentProcess().MainModule.FileName);
                var fv = new Version(fvi.FileMajorPart, fvi.FileMinorPart, fvi.FileBuildPart, fvi.FilePrivatePart);
                SpikeState.InstallationVersion = fv;
                return fv + " (FileVersion fallback)";
            }
            catch (Exception ex)
            {
                return "<err " + ex.GetType().Name + ">";
            }
        }
    }
}
