using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;

namespace Spike.Connection
{
    /// <summary>
    /// Queue-and-drain logger (pattern copied from Spike.Attach). Callers (usually the UI thread) only format a string
    /// and enqueue it. A single dedicated background thread owns the file and does all disk I/O.
    /// Output: %LOCALAPPDATA%\SsmsIntelis\spikes\Spike.Connection.log (UTF-8, no BOM, one event per line).
    /// Line format: ISO-UTC TAB seq TAB tid TAB ui|bg TAB event TAB key=value ...
    /// Never pass a password or token value to this logger (lengths only).
    /// </summary>
    internal static class SpikeLog
    {
        private static readonly BlockingCollection<string> Queue =
            new BlockingCollection<string>(new ConcurrentQueue<string>(), boundedCapacity: 100000);

        private static long _seq;
        private static int _uiThreadId = -1;
        private static int _started;

        public static string FilePath { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SsmsIntelis", "spikes", "Spike.Connection.log");

        /// <summary>Records the managed id of the UI thread so each line can be tagged ui/bg.</summary>
        public static void SetUiThread(int managedThreadId)
        {
            Interlocked.CompareExchange(ref _uiThreadId, managedThreadId, -1);
        }

        public static bool IsUiThread => Thread.CurrentThread.ManagedThreadId == _uiThreadId;

        public static void Write(string evt, string details)
        {
            try
            {
                EnsureStarted();
                int tid = Thread.CurrentThread.ManagedThreadId;
                string line = string.Concat(
                    DateTime.UtcNow.ToString("o"), "\t",
                    Interlocked.Increment(ref _seq).ToString(), "\t",
                    tid.ToString(), "\t",
                    tid == _uiThreadId ? "ui" : "bg", "\t",
                    evt, "\t",
                    Sanitize(details));

                // Never block the caller: drop the line if the queue is full or completed.
                Queue.TryAdd(line);
            }
            catch
            {
                // Logging must never throw into SSMS.
            }
        }

        private static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Replace("\r", "\\r").Replace("\n", "\\n");
        }

        private static void EnsureStarted()
        {
            if (Interlocked.CompareExchange(ref _started, 1, 0) != 0) return;
            var t = new Thread(Drain)
            {
                IsBackground = true,
                Name = "Spike.Connection.Log",
                Priority = ThreadPriority.BelowNormal
            };
            t.Start();
        }

        private static void Drain()
        {
            StreamWriter writer = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var fs = new FileStream(FilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                writer = new StreamWriter(fs, new UTF8Encoding(false)) { AutoFlush = false };

                foreach (var line in Queue.GetConsumingEnumerable())
                {
                    writer.Write(line);
                    writer.Write("\r\n");

                    // Flush at the end of each burst so a crash or process exit loses at most the current burst.
                    if (Queue.Count == 0) writer.Flush();
                }
            }
            catch
            {
                // Swallow: the spike log is diagnostic only.
            }
            finally
            {
                try { writer?.Flush(); writer?.Dispose(); } catch { }
            }
        }
    }

    internal static class Guard
    {
        /// <summary>Unexpected exception at an SSMS entry point: spike log + ActivityLog. Never throws.</summary>
        public static void Report(string where, Exception ex)
        {
            try
            {
                SpikeLog.Write("error", where + "\t" + ex);
                Microsoft.VisualStudio.Shell.ActivityLog.TryLogError("Spike.Connection", where + ": " + ex);
            }
            catch
            {
                // never throw into SSMS
            }
        }
    }
}
