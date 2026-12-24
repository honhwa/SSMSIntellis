using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.VisualStudio.Shell;

namespace Spike.Copilot
{
    /// <summary>
    /// SPIKE-ONLY routing probe (not part of the detection design; production would not install it).
    /// Question: when Tab/Enter is physically pressed in a tracked SQL view, does a command reach our AddCommandFilter filter
    /// (TAB, RETURN or Edit.AcceptSuggestion), or is the key consumed elsewhere (key processor / pre-translate) first?
    /// Two observers, both filtering to Tab/Enter with O(1) checks and doing nothing else on other keys:
    ///  - "msg": ComponentDispatcher.ThreadPreprocessMessage, raw WM_KEYDOWN before accelerator translation (if VS raises it).
    ///  - "wpf": InputManager.PreProcessInput KeyDown (only keys that reach WPF).
    /// ~400 ms after the key it logs which watched command our filter saw since the key (or none) and the accept/dismiss deltas.
    /// Turned off via Tools > Spike Copilot > Key-route diagnostics.
    /// </summary>
    internal static class KeyRouteProbe
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int VK_TAB = 0x09;
        private const int VK_RETURN = 0x0D;

        private static int _installed;
        private static int _msgSeen, _wpfSeen;
        private static long _lastMsgTicks;

        public static void EnsureInstalled()
        {
            if (Interlocked.CompareExchange(ref _installed, 1, 0) != 0) return;
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                ComponentDispatcher.ThreadPreprocessMessage += OnPreprocessMessage;
                InputManager.Current.PreProcessInput += OnPreProcessInput;
                SpikeLog.Write("keyroute-installed", "observers=msg,wpf\tenabled=" + GhostTracker.B(SpikeState.KeyRouteDiagnostics));
            }
            catch (Exception ex)
            {
                Guard.Report("KeyRouteProbe.EnsureInstalled", ex);
            }
        }

        private static void OnPreprocessMessage(ref MSG msg, ref bool handled)
        {
            if (msg.message != WM_KEYDOWN) return;
            int vk = msg.wParam.ToInt32();
            if (vk != VK_TAB && vk != VK_RETURN) return;
            if (!SpikeState.KeyRouteDiagnostics) return;
            try
            {
                if (Interlocked.Exchange(ref _msgSeen, 1) == 0) SpikeLog.Write("keyroute-first", "observer=msg");
                _lastMsgTicks = Stopwatch.GetTimestamp();
                OnKey(vk == VK_TAB ? "Tab" : "Enter", "msg");
            }
            catch (Exception ex)
            {
                Guard.Report("OnPreprocessMessage", ex);
            }
        }

        private static void OnPreProcessInput(object sender, PreProcessInputEventArgs e)
        {
            var ke = e.StagingItem.Input as KeyEventArgs;
            if (ke == null || ke.RoutedEvent != Keyboard.PreviewKeyDownEvent) return;
            if (ke.Key != Key.Tab && ke.Key != Key.Enter) return;
            if (!SpikeState.KeyRouteDiagnostics) return;
            try
            {
                if (Interlocked.Exchange(ref _wpfSeen, 1) == 0) SpikeLog.Write("keyroute-first", "observer=wpf");
                // If the msg observer saw the same key within 50 ms, only note that WPF also received it.
                bool dup = _lastMsgTicks != 0 && (Stopwatch.GetTimestamp() - _lastMsgTicks) * 1000 / SpikeState.SwFrequency < 50;
                if (dup)
                {
                    var st = ViewRegistry.Focused;
                    if (st != null) SpikeLog.Write("keyroute-wpf-also", "view=" + st.Id + "\tkey=" + ke.Key + "\texecSeenSoFar=" + st.ExecSeenSinceKey);
                    return;
                }
                OnKey(ke.Key == Key.Tab ? "Tab" : "Enter", "wpf");
            }
            catch (Exception ex)
            {
                Guard.Report("OnPreProcessInput", ex);
            }
        }

        private static void OnKey(string key, string observer)
        {
            var st = ViewRegistry.Focused;
            if (st == null || st.Closed) return;

            long now = Stopwatch.GetTimestamp();
            long seq = ++st.KeySeq;
            st.LastKeyName = key;
            st.LastKeyTicks = now;
            st.ExecSeenSinceKey = "<none>";
            st.KeyWindowUntilTicks = now + SpikeState.SwFrequency / 2; // 500 ms discovery window for other commands
            int ghostEvt = Volatile.Read(ref st.GhostVisible);
            long accBefore = Interlocked.Read(ref st.AcceptCount);
            long dismBefore = Interlocked.Read(ref st.DismissCount);

            SpikeLog.Write("key-down",
                "view=" + st.Id + "\tkeySeq=" + seq + "\tkey=" + key + "\tobserver=" + observer + "\tmods=" + Keyboard.Modifiers +
                "\tghostEvt=" + ghostEvt + "\tkind=" + (GhostKind)st.GhostKind + "\t" + SpikeState.Describe());

#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await Task.Delay(400).ConfigureAwait(false);
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    if (st.Closed || st.KeySeq != seq) return; // superseded by a later key
                    st.KeyWindowUntilTicks = 0;
                    string seen = st.ExecSeenSinceKey;
                    long acc = Interlocked.Read(ref st.AcceptCount) - accBefore;
                    string route = seen != "<none>" ? "via-our-filter(" + seen + ")" : (acc > 0 ? "BYPASSED-our-filter(accepted-without-command)" : "no-watched-command");
                    SpikeLog.Write("key-route",
                        "view=" + st.Id + "\tkeySeq=" + seq + "\tkey=" + key + "\tobserver=" + observer + "\troute=" + route +
                        "\tghostBeforeEvt=" + ghostEvt + "\tacceptEvents=" + acc +
                        "\tdismissEvents=" + (Interlocked.Read(ref st.DismissCount) - dismBefore) + "\tghostNowEvt=" + st.GhostVisible);
                }
                catch (Exception ex)
                {
                    Guard.Report("KeyRouteProbe.check", ex);
                }
            });
#pragma warning restore VSSDK007
        }
    }
}
