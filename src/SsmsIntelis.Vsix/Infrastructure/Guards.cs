using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;

namespace SsmsIntelis.Vsix.Infrastructure
{
    /// <summary>Start-up guards. All of them run on a background thread (they read files).</summary>
    internal static class Guards
    {
        public static readonly Version MinimumSsms = new Version(22, 3);

        /// <summary>System.Memory 4.6.3 has assembly version 4.0.5.0 (D-019.5).</summary>
        public static readonly Version MinimumSystemMemory = new Version(4, 0, 5, 0);

        /// <summary>InstallationVersion from SSMS.isolation.ini next to the host exe; falls back to the exe file version.</summary>
        public static Version ReadSsmsVersion(out string source)
        {
            source = "none";
            try
            {
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                string ini = Path.Combine(Path.GetDirectoryName(exe), "SSMS.isolation.ini");
                if (File.Exists(ini))
                {
                    foreach (string line in File.ReadLines(ini))
                    {
                        const string key = "InstallationVersion=";
                        if (line.StartsWith(key, StringComparison.OrdinalIgnoreCase) && Version.TryParse(line.Substring(key.Length).Trim(), out Version v))
                        {
                            source = "isolation.ini";
                            return v;
                        }
                    }
                }

                var fv = FileVersionInfo.GetVersionInfo(exe);
                source = "exe";
                return new Version(fv.FileMajorPart, fv.FileMinorPart, fv.FileBuildPart, fv.FilePrivatePart);
            }
            catch (Exception ex)
            {
                Log.Error("Guards.ReadSsmsVersion", ex);
                return null;
            }
        }

        /// <summary>Assembly version of the System.Memory the host loaded (touches only Span, never Core).</summary>
        public static Version LoadedSystemMemory()
        {
            try { return typeof(Memory<byte>).Assembly.GetName().Version; }
            catch (Exception ex) { Log.Error("Guards.LoadedSystemMemory", ex); return null; }
        }

        public static bool IsSqlPrompt(AssemblyName name) =>
            name?.Name != null && name.Name.StartsWith("RedGate.SQLPrompt", StringComparison.OrdinalIgnoreCase);

        private static int _resolverInstalled;

        /// <summary>
        /// SqlClient fallback: when a Microsoft.Data.SqlClient* bind fails (our Metadata compiled against another
        /// assembly version), hand back the copy SSMS already loaded.
        /// </summary>
        public static void InstallSqlClientResolver()
        {
            if (Interlocked.Exchange(ref _resolverInstalled, 1) != 0) return;
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                try
                {
                    var wanted = new AssemblyName(e.Name);
                    if (wanted.Name == null || !wanted.Name.StartsWith("Microsoft.Data.SqlClient", StringComparison.OrdinalIgnoreCase)) return null;
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (string.Equals(asm.GetName().Name, wanted.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            Log.Info("assembly-resolve\t" + wanted.Name + " " + wanted.Version + " -> " + asm.GetName().Version);
                            return asm;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("AssemblyResolve", ex);
                }

                return null;
            };
        }
    }
}
