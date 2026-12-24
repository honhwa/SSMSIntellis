using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Spike.Copilot
{
    [Flags]
    internal enum CommitKey
    {
        Tab = 1,
        Enter = 2,
        Both = Tab | Enter,
    }

    /// <summary>
    /// Process-wide spike switches. Read lock-free on the hot path (UI thread), written by menu commands (UI thread).
    /// Starts with the fake "our popup open" flag OFF, so SSMS and Copilot behave natively until the owner toggles it (P-22).
    /// </summary>
    internal static class SpikeState
    {
        private static int _popupOpen;
        private static int _commitKey = (int)CommitKey.Tab;
        private static int _keyRoute = 1;

        public static readonly long SwFrequency = Stopwatch.Frequency;

        /// <summary>The fake "our completion popup is open" flag (stands in for the real popup in this spike).</summary>
        public static bool PopupOpen
        {
            get => Volatile.Read(ref _popupOpen) != 0;
            set => Volatile.Write(ref _popupOpen, value ? 1 : 0);
        }

        public static CommitKey CommitKey
        {
            get => (CommitKey)Volatile.Read(ref _commitKey);
            set => Volatile.Write(ref _commitKey, (int)value);
        }

        /// <summary>
        /// Spike-only diagnostics: raw WM_KEYDOWN observer for Tab/Enter (see KeyRouteProbe) and per-command outcome checks.
        /// Not part of the detection design; production would not install it.
        /// </summary>
        public static bool KeyRouteDiagnostics
        {
            get => Volatile.Read(ref _keyRoute) != 0;
            set => Volatile.Write(ref _keyRoute, value ? 1 : 0);
        }

        public static string Describe() =>
            "popupOpen=" + (PopupOpen ? "1" : "0") + "\tcommitKey=" + CommitKey + "\tkeyRouteDiag=" + (KeyRouteDiagnostics ? "1" : "0");

        public static string InstallationVersionRaw = "<not read>";

        /// <summary>SPIKE-007 recommendation: isolation.ini InstallationVersion, fallback FileVersion. Background thread only.</summary>
        public static string ReadInstallationVersion()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                string ini = Path.Combine(dir, Path.GetFileNameWithoutExtension(exePath) + ".isolation.ini");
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

    /// <summary>
    /// Editor command set used by the VS editor's CommandBindingDefinition exports (Microsoft.VisualStudio.Editor.Implementation, 22.9 metadata):
    /// 99 = AcceptSuggestionCommandArgs (Edit.AcceptSuggestion), 100 = AcceptNextWordInSuggestion, 101 = AcceptNextLineInSuggestion,
    /// 93 = PreviousSuggestion, 94 = NextSuggestion. Not in VSConstants of SDK 17.14, so declared here.
    /// </summary>
    internal static class EditorCmd
    {
        public static readonly Guid Set = new Guid("160961B3-909D-4B28-9353-A1BEF587B4A6");
        public const uint PreviousSuggestion = 93;
        public const uint NextSuggestion = 94;
        public const uint AcceptSuggestion = 99;
        public const uint AcceptNextWord = 100;
        public const uint AcceptNextLine = 101;

        public static string Name(uint id)
        {
            switch (id)
            {
                case PreviousSuggestion: return "PreviousSuggestion";
                case NextSuggestion: return "NextSuggestion";
                case AcceptSuggestion: return "AcceptSuggestion";
                case AcceptNextWord: return "AcceptNextWordInSuggestion";
                case AcceptNextLine: return "AcceptNextLineInSuggestion";
                default: return "EditorCmd" + id;
            }
        }
    }
}
