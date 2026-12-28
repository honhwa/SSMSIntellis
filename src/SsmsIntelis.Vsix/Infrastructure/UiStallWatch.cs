using System;
using System.Diagnostics;
using System.Windows.Threading;
using Microsoft.VisualStudio.Shell;

namespace SsmsIntelis.Vsix.Infrastructure
{
    /// <summary>
    /// Freeze diagnosis (owner report 2026-12-28): a 250 ms UI-thread tick; a gap over 1 s means the UI thread was blocked
    /// (by anything in SSMS, not only this extension). Logs the gap and how many full (gen 2) garbage collections ran in it.
    /// The cost is one timer callback per 250 ms.
    /// </summary>
    internal static class UiStallWatch
    {
        private static readonly long StallTicks = Stopwatch.Frequency;
        private static DispatcherTimer _timer;
        private static long _last;
        private static int _gen2;

        public static void Start()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_timer != null) return;
            _last = Stopwatch.GetTimestamp();
            _gen2 = GC.CollectionCount(2);
            _timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += OnTick;
            _timer.Start();
        }

        private static void OnTick(object sender, EventArgs e)
        {
            try
            {
                long now = Stopwatch.GetTimestamp();
                long gap = now - _last;
                _last = now;
                int gen2 = GC.CollectionCount(2);
                int gcs = gen2 - _gen2;
                _gen2 = gen2;
                if (gap > StallTicks)
                    Log.Info("ui-stall\tms=" + (gap * 1000 / Stopwatch.Frequency) + "\tgen2=" + gcs +
                             "\tmemMB=" + (GC.GetTotalMemory(false) / (1024 * 1024)));
            }
            catch (Exception ex)
            {
                Log.Error("UiStallWatch", ex);
            }
        }
    }
}
