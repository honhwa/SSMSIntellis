using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.Shell;

namespace SsmsIntelis.Vsix.Infrastructure
{
    /// <summary>
    /// Background log: %LOCALAPPDATA%\SsmsIntelis\logs\intelis.log, plus ActivityLog for errors.
    /// Callers only enqueue (no I/O on the calling thread). Never logs passwords or query text.
    /// </summary>
    internal static class Log
    {
        private static readonly ConcurrentQueue<string> Queue = new ConcurrentQueue<string>();
        private static readonly ConcurrentDictionary<string, byte> Once = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
        private static int _draining;

        public static string Directory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SsmsIntelis", "logs");

        public static string FilePath => Path.Combine(Directory, "intelis.log");

        public static void Info(string message) => Enqueue("INFO", message);

        private static int _traceLeft = 400;

        /// <summary>Typed-start trace (G1): INFO, at most 400 lines per process. Callers pass kinds/counts/one char, never text.</summary>
        public static void Trace(string message)
        {
            if (Interlocked.Decrement(ref _traceLeft) >= 0) Enqueue("INFO", message);
        }

        /// <summary>Logs the first error per <paramref name="where"/>; later ones only bump the counter.</summary>
        public static void Error(string where, Exception ex)
        {
            Interlocked.Increment(ref _errors);
            if (!Once.TryAdd(where, 0)) return;
            string text = where + ": " + (ex == null ? "<null>" : ex.GetType().FullName + ": " + ex.Message + "\r\n" + ex.StackTrace);
            Enqueue("ERROR", text);
            try { ActivityLog.TryLogError("SsmsIntelis", text); } catch { }
        }

        /// <summary>Engine/host error sink (message only, once per distinct message).</summary>
        public static void EngineError(string message)
        {
            Interlocked.Increment(ref _errors);
            if (message == null || !Once.TryAdd("engine|" + message, 0)) return;
            Enqueue("ERROR", "engine: " + message);
        }

        private static int _errors;
        public static int ErrorCount => Volatile.Read(ref _errors);

        private static void Enqueue(string level, string message)
        {
            try
            {
                Queue.Enqueue(DateTime.UtcNow.ToString("o") + "\t" + level + "\t" + message);
                if (Interlocked.CompareExchange(ref _draining, 1, 0) == 0)
                    ThreadPool.QueueUserWorkItem(_ => Drain());
            }
            catch { }
        }

        /// <summary>Largest log size before it is moved to <c>.old</c> (one old copy is kept, so at most ~2 MB on disk).</summary>
        internal const long MaxLogBytes = 1024 * 1024;

        /// <summary>Moves <paramref name="path"/> to <c>path.old</c> (replacing the previous one) when it is over <see cref="MaxLogBytes"/>.</summary>
        internal static void RollIfLarge(string path)
        {
            try
            {
                var fi = new FileInfo(path);
                if (!fi.Exists || fi.Length < MaxLogBytes) return;
                string old = path + ".old";
                if (File.Exists(old)) File.Delete(old);
                File.Move(path, old);
            }
            catch { } // another SSMS instance may have rolled it already
        }

        private static void Drain()
        {
            try
            {
                var sb = new StringBuilder();
                while (Queue.TryDequeue(out string line)) sb.Append(line).Append("\r\n");
                if (sb.Length > 0)
                {
                    System.IO.Directory.CreateDirectory(Directory);
                    RollIfLarge(FilePath);
                    File.AppendAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
                }
            }
            catch { }
            finally
            {
                Volatile.Write(ref _draining, 0);
                if (!Queue.IsEmpty && Interlocked.CompareExchange(ref _draining, 1, 0) == 0)
                    ThreadPool.QueueUserWorkItem(_ => Drain());
            }
        }
    }
}
