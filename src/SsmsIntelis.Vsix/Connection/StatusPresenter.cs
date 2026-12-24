using System;
using System.Diagnostics;
using System.Windows.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using SsmsIntelis.Host.Connections;
using SsmsIntelis.Vsix.Infrastructure;

// VSTHRD010: the DispatcherTimer and UpdateNow run on the UI thread only (asserted in Start/UpdateNow).
#pragma warning disable VSTHRD010

namespace SsmsIntelis.Vsix.Connection
{
    /// <summary>
    /// Status-bar text for the focused query window (Host <see cref="StatusText"/>). UI thread, a cheap 500 ms tick
    /// plus focus/event nudges, written only when the text changes and at most 4 times per second.
    /// </summary>
    internal sealed class StatusPresenter
    {
        private static readonly long MinIntervalTicks = Stopwatch.Frequency / 4;
        private static StatusPresenter _instance;

        private readonly IVsStatusbar _bar;
        private readonly DispatcherTimer _timer;
        private string _last;
        private long _lastWrite;

        private StatusPresenter(IVsStatusbar bar)
        {
            _bar = bar;
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
            _timer.Tick += (s, e) => Update(force: false);
            _timer.Start();
        }

        public static StatusPresenter Instance => _instance;

        public static void Start()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_instance != null) return;
            if (Package.GetGlobalService(typeof(SVsStatusbar)) is IVsStatusbar bar) _instance = new StatusPresenter(bar);
        }

        /// <summary>UI thread: re-evaluate now (focus change, connection event, command).</summary>
        public void UpdateNow()
        {
            if (!ThreadHelper.CheckAccess()) return;
            Update(force: true);
        }

        private void Update(bool force)
        {
            try
            {
                var s = ConnectionBridge.Instance?.Active;
                if (s == null || s.View.IsClosed || !s.View.HasAggregateFocus) return;
                var tracker = IntelisRuntime.Tracker;
                string text = StatusText.For(tracker?.StatusFor(s.FrameId), IntelisRuntime.Enabled);
                if (!force && string.Equals(text, _last, StringComparison.Ordinal)) return;
                long now = Stopwatch.GetTimestamp();
                if (now - _lastWrite < MinIntervalTicks) return; // the next tick picks it up
                if (_bar.IsFrozen(out int frozen) == 0 && frozen != 0) return;
                _bar.SetText(text);
                _last = text;
                _lastWrite = now;
            }
            catch (Exception ex)
            {
                Log.Error("StatusPresenter.Update", ex);
            }
        }
    }
}
