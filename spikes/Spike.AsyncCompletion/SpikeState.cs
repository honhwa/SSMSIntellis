using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Spike.AsyncCompletion
{
    /// <summary>
    /// Process-wide spike switches. Read lock-free on the hot path, written by menu commands (UI thread).
    /// Nothing here is persisted and no SSMS/VS user setting is read or written (P-24).
    /// </summary>
    internal static class SpikeState
    {
        private static int _filterAttached = 1;      // no-op command filter present in every SQL view
        private static int _ctrlSpaceTrigger;        // 0 = forward COMPLETEWORD to the LS; 1 = swallow it and trigger the async session
        private static int _sourceActive = 1;        // 0 = source returns DoesNotParticipateInCompletion (native baseline)
        private static int _disallowedPassKey;       // 0 = CancelCommit for a disallowed Tab/Enter; 1 = end session and let the key through

        public static readonly long SwFrequency = Stopwatch.Frequency;

        public static bool FilterAttached
        {
            get => Volatile.Read(ref _filterAttached) != 0;
            set => Volatile.Write(ref _filterAttached, value ? 1 : 0);
        }

        public static bool CtrlSpaceTrigger
        {
            get => Volatile.Read(ref _ctrlSpaceTrigger) != 0;
            set => Volatile.Write(ref _ctrlSpaceTrigger, value ? 1 : 0);
        }

        public static bool SourceActive
        {
            get => Volatile.Read(ref _sourceActive) != 0;
            set => Volatile.Write(ref _sourceActive, value ? 1 : 0);
        }

        public static bool DisallowedPassKey
        {
            get => Volatile.Read(ref _disallowedPassKey) != 0;
            set => Volatile.Write(ref _disallowedPassKey, value ? 1 : 0);
        }

        public static string Describe() =>
            "filterAttached=" + B(FilterAttached) + "\tctrlSpaceTrigger=" + B(CtrlSpaceTrigger) +
            "\tsourceActive=" + B(SourceActive) + "\tdisallowedKey=" + (DisallowedPassKey ? "pass" : "cancel");

        public static string B(bool b) => b ? "1" : "0";

        /// <summary>SPIKE-007 guard source: &lt;exe&gt;.isolation.ini InstallationVersion, FileVersion fallback. Background thread only.</summary>
        public static string ReadInstallationVersion()
        {
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                string ini = Path.Combine(Path.GetDirectoryName(exePath), Path.GetFileNameWithoutExtension(exePath) + ".isolation.ini");
                if (File.Exists(ini))
                {
                    foreach (var line in File.ReadAllLines(ini))
                    {
                        if (line.StartsWith("InstallationVersion=", StringComparison.Ordinal))
                            return line.Substring("InstallationVersion=".Length).Trim();
                    }
                }

                var fvi = FileVersionInfo.GetVersionInfo(exePath);
                return new Version(fvi.FileMajorPart, fvi.FileMinorPart, fvi.FileBuildPart, fvi.FilePrivatePart) + " (FileVersion fallback)";
            }
            catch (Exception ex)
            {
                return "<err " + ex.GetType().Name + ">";
            }
        }
    }
}
