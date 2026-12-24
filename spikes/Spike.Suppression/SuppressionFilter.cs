using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;

// VSTHRD010: the shell calls IOleCommandTarget on the UI thread only; no per-command thread assertion on the hot path.
#pragma warning disable VSTHRD010

namespace Spike.Suppression
{
    /// <summary>
    /// Command filter under test. Hot path: UI thread, no I/O, no locks; log lines are only enqueued.
    /// Passthrough (P-22): every command is forwarded untouched; only timestamps are taken.
    /// Latency line "tc-lat" (Stopwatch ticks): pre = entry..forward, fwd = downstream chain, post = after forward..exit,
    /// diag = the part of pre+post spent in spike diagnostics. Filter overhead = pre + post - diag.
    /// </summary>
    internal sealed class SuppressionFilter : IOleCommandTarget
    {
        private readonly ViewState _st;
        private int _lateCheckPending;
        private long _lastKeyTicks;

        public SuppressionFilter(ViewState st) { _st = st; }

        public IOleCommandTarget Next { get; set; }

        public int ViewId => _st.Id;

        public int QueryStatus(ref Guid pguidCmdGroup, uint cCmds, OLECMD[] prgCmds, IntPtr pCmdText)
        {
            try
            {
                if (SpikeState.Effective != 0 && pguidCmdGroup == VSConstants.VSStd2K && cCmds == 1 && prgCmds != null)
                {
                    var id = (VSConstants.VSStd2KCmdID)prgCmds[0].cmdID;
                    if (id == VSConstants.VSStd2KCmdID.COMPLETEWORD || id == VSConstants.VSStd2KCmdID.SHOWMEMBERLIST)
                    {
                        prgCmds[0].cmdf = (uint)(OLECMDF.OLECMDF_SUPPORTED | OLECMDF.OLECMDF_ENABLED);
                        return VSConstants.S_OK;
                    }
                }
            }
            catch (Exception ex)
            {
                Guard.Report("QueryStatus", ex);
            }

            return Next.QueryStatus(ref pguidCmdGroup, cCmds, prgCmds, pCmdText);
        }

        public int Exec(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
        {
            long t0 = Stopwatch.GetTimestamp();
            if (pguidCmdGroup != VSConstants.VSStd2K)
            {
                return Next.Exec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
            }

            var cmd = (VSConstants.VSStd2KCmdID)nCmdID;
            switch (cmd)
            {
                case VSConstants.VSStd2KCmdID.TYPECHAR:
                case VSConstants.VSStd2KCmdID.BACKSPACE:
                    return ExecEditing(t0, cmd, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);

                case VSConstants.VSStd2KCmdID.COMPLETEWORD:
                case VSConstants.VSStd2KCmdID.SHOWMEMBERLIST:
                    return ExecListCommand(cmd, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);

                case VSConstants.VSStd2KCmdID.RETURN:
                case VSConstants.VSStd2KCmdID.TAB:
                case VSConstants.VSStd2KCmdID.PARAMINFO:
                case VSConstants.VSStd2KCmdID.QUICKINFO:
                    return ExecObserved(cmd, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);

                default:
                    return Next.Exec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
            }
        }

        private int ExecEditing(long t0, VSConstants.VSStd2KCmdID cmd, ref Guid group, uint id, uint opt, IntPtr pin, IntPtr pout)
        {
            int mode = SpikeState.Effective;
            bool diag = SpikeState.Diagnostics;
            long diagTicks = 0;
            bool legB = false, asyB = false;
            int verB = -1;
            char ch = '\0';

            if (diag)
            {
                long d0 = Stopwatch.GetTimestamp();
                try
                {
                    var v = _st.WpfView;
                    legB = NativeCompletion.LegacyActive(v);
                    asyB = NativeCompletion.AsyncActive(v);
                    verB = v?.TextBuffer.CurrentSnapshot.Version.VersionNumber ?? -1;
                    if (cmd == VSConstants.VSStd2KCmdID.TYPECHAR && pin != IntPtr.Zero)
                        ch = (char)(ushort)Marshal.GetObjectForNativeVariant(pin);
                }
                catch (Exception ex)
                {
                    Guard.Report("ExecEditing.prediag", ex);
                }
                diagTicks += Stopwatch.GetTimestamp() - d0;
            }

            long t1 = Stopwatch.GetTimestamp();
            int hr = Next.Exec(ref group, id, opt, pin, pout);
            long t2 = Stopwatch.GetTimestamp();

            string dismissed = "-";
            if (mode == (int)Rung.R1)
            {
                try
                {
                    dismissed = NativeCompletion.DismissAll(_st.VsView, _st.WpfView);
                }
                catch (Exception ex)
                {
                    Guard.Report("ExecEditing.R1", ex);
                }
            }

            if (diag)
            {
                long d0 = Stopwatch.GetTimestamp();
                try
                {
                    var v = _st.WpfView;
                    bool legA = NativeCompletion.LegacyActive(v);
                    bool asyA = NativeCompletion.AsyncActive(v);
                    int verA = v?.TextBuffer.CurrentSnapshot.Version.VersionNumber ?? -1;
                    SpikeLog.Write(cmd == VSConstants.VSStd2KCmdID.TYPECHAR ? "typechar" : "backspace",
                        "view=" + _st.Id + "\tmode=" + SpikeState.EffectiveName + "\tch=" + CharName(ch) + "\thr=0x" + hr.ToString("X8") +
                        "\tbufChangedByFwd=" + (verA != verB ? "1" : "0") +
                        "\tlegacyBefore=" + B(legB) + "\tasyncBefore=" + B(asyB) +
                        "\tdismissed=" + dismissed + "\tlegacyAfter=" + B(legA) + "\tasyncAfter=" + B(asyA) + "\tsw=" + t2);
                    ScheduleLateCheck();
                }
                catch (Exception ex)
                {
                    Guard.Report("ExecEditing.postdiag", ex);
                }
                diagTicks += Stopwatch.GetTimestamp() - d0;
            }

            long t3 = Stopwatch.GetTimestamp();
            if (cmd == VSConstants.VSStd2KCmdID.TYPECHAR)
            {
                // Formatting happens after t3, outside the measured window.
                SpikeLog.Write("tc-lat",
                    "mode=" + ModeName(mode) + "\tdiag=" + B(diag) + "\tpre=" + (t1 - t0) + "\tfwd=" + (t2 - t1) +
                    "\tpost=" + (t3 - t2) + "\tdiagTicks=" + diagTicks + "\tview=" + _st.Id);
            }

            return hr;
        }

        private int ExecListCommand(VSConstants.VSStd2KCmdID cmd, ref Guid group, uint id, uint opt, IntPtr pin, IntPtr pout)
        {
            int mode = SpikeState.Effective;
            bool legB = NativeCompletion.LegacyActive(_st.WpfView);
            bool asyB = NativeCompletion.AsyncActive(_st.WpfView);
            int hr;
            string action;
            if (mode == 0)
            {
                hr = Next.Exec(ref group, id, opt, pin, pout);
                action = "forwarded";
            }
            else
            {
                // R1/R2/R3: handled by us (future popup) and not forwarded, so the LS never sees it if we are ahead.
                hr = VSConstants.S_OK;
                action = "swallowed";
            }

            SpikeLog.Write("list-cmd",
                "view=" + _st.Id + "\tcmd=" + cmd + "\tmode=" + ModeName(mode) + "\taction=" + action + "\thr=0x" + hr.ToString("X8") +
                "\tlegacyBefore=" + B(legB) + "\tasyncBefore=" + B(asyB) +
                "\tlegacyAfter=" + B(NativeCompletion.LegacyActive(_st.WpfView)) + "\tasyncAfter=" + B(NativeCompletion.AsyncActive(_st.WpfView)) +
                "\tsw=" + Stopwatch.GetTimestamp());
            if (SpikeState.Diagnostics) ScheduleLateCheck();
            return hr;
        }

        private int ExecObserved(VSConstants.VSStd2KCmdID cmd, ref Guid group, uint id, uint opt, IntPtr pin, IntPtr pout)
        {
            bool legB = NativeCompletion.LegacyActive(_st.WpfView);
            bool asyB = NativeCompletion.AsyncActive(_st.WpfView);
            int hr = Next.Exec(ref group, id, opt, pin, pout);
            SpikeLog.Write("observed-cmd",
                "view=" + _st.Id + "\tcmd=" + cmd + "\tmode=" + SpikeState.EffectiveName + "\thr=0x" + hr.ToString("X8") +
                "\tlegacyBefore=" + B(legB) + "\tasyncBefore=" + B(asyB) +
                "\tlegacyAfter=" + B(NativeCompletion.LegacyActive(_st.WpfView)) + "\tasyncAfter=" + B(NativeCompletion.AsyncActive(_st.WpfView)));
            return hr;
        }

        /// <summary>
        /// Coalesced check ~700 ms after the last keystroke (SQL LS CodeSenseDelay is 500 ms): does a native list appear
        /// asynchronously, i.e. after R1's synchronous dismissal already ran? Observation only, never dismisses.
        /// </summary>
        private void ScheduleLateCheck()
        {
            Volatile.Write(ref _lastKeyTicks, Stopwatch.GetTimestamp());
            if (Interlocked.Exchange(ref _lateCheckPending, 1) != 0) return;

#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    while (true)
                    {
                        await Task.Delay(700).ConfigureAwait(false);
                        long sinceMs = (Stopwatch.GetTimestamp() - Volatile.Read(ref _lastKeyTicks)) * 1000 / SpikeState.SwFrequency;
                        if (sinceMs >= 650) break;
                    }

                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    Volatile.Write(ref _lateCheckPending, 0);
                    if (_st.Closed) return;
                    SpikeLog.Write("late-check",
                        "view=" + _st.Id + "\tmode=" + SpikeState.EffectiveName +
                        "\tlegacyActive=" + B(NativeCompletion.LegacyActive(_st.WpfView)) +
                        "\tasyncActive=" + B(NativeCompletion.AsyncActive(_st.WpfView)) + "\tsw=" + Stopwatch.GetTimestamp());
                }
                catch (Exception ex)
                {
                    Volatile.Write(ref _lateCheckPending, 0);
                    Guard.Report("LateCheck", ex);
                }
            });
#pragma warning restore VSSDK007
        }

        private static string B(bool b) => b ? "1" : "0";

        private static string ModeName(int mode) => mode == 0 ? "Passthrough" : ((Rung)mode).ToString();

        private static string CharName(char c)
        {
            if (c == '\0') return "<none>";
            if (c == ' ') return "<sp>";
            if (c == '\t') return "<tab>";
            return c.ToString();
        }
    }
}
