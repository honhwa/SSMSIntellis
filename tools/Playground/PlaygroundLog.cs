using System;
using System.Collections.Generic;

namespace SsmsIntelis.Playground
{
    /// <summary>In-memory log shown on the Log tab. UI thread only; never throws.</summary>
    public static class PlaygroundLog
    {
        private const int MaxLines = 500;
        private static readonly List<string> Lines = new List<string>();

        /// <summary>Raised after a line was added (UI thread).</summary>
        public static event Action<string> Added;

        /// <summary>Last error line, for the status bar.</summary>
        public static string LastError { get; private set; } = "";

        /// <summary>All retained lines.</summary>
        public static IReadOnlyList<string> All => Lines;

        /// <summary>Adds an informational line.</summary>
        public static void Info(string message) => Append(message);

        /// <summary>Adds an exception.</summary>
        public static void Error(Exception ex)
        {
            try
            {
                string text = ex == null ? "(null exception)" : ex.GetType().Name + ": " + ex.Message;
                LastError = text;
                Append("ERROR " + text + (ex?.StackTrace == null ? "" : Environment.NewLine + ex.StackTrace));
            }
            catch (Exception)
            {
            }
        }

        private static void Append(string message)
        {
            try
            {
                string line = DateTime.Now.ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture) + " " + message;
                if (Lines.Count >= MaxLines) Lines.RemoveAt(0);
                Lines.Add(line);
                Added?.Invoke(line);
            }
            catch (Exception)
            {
            }
        }
    }
}
