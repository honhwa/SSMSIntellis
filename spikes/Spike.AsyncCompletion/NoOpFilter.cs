using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.OLE.Interop;

// VSTHRD010: the shell calls IOleCommandTarget on the UI thread only.
#pragma warning disable VSTHRD010

namespace Spike.AsyncCompletion
{
    /// <summary>
    /// No-op command filter (ahead of the SQL LS). Forwards every command untouched; it only timestamps and logs.
    /// Single exception, off by default and menu-switched: "Ctrl+Space triggers async session" swallows COMPLETEWORD and
    /// calls IAsyncCompletionBroker.TriggerCompletion + OpenOrUpdate instead (question: can Ctrl+Space open our list when the
    /// LS handles COMPLETEWORD).
    /// Latency start: "key" line, sw = Stopwatch at filter entry for TYPECHAR/BACKSPACE.
    /// </summary>
    internal sealed class NoOpFilter : IOleCommandTarget
    {
        private static long _keySeq;
        private readonly ViewState _st;

        public NoOpFilter(ViewState st) { _st = st; }

        public IOleCommandTarget Next { get; set; }

        public int QueryStatus(ref Guid pguidCmdGroup, uint cCmds, OLECMD[] prgCmds, IntPtr pCmdText)
        {
            return Next.QueryStatus(ref pguidCmdGroup, cCmds, prgCmds, pCmdText);
        }

        public int Exec(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
        {
            long t0 = Stopwatch.GetTimestamp();
            if (pguidCmdGroup != VSConstants.VSStd2K)
                return Next.Exec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);

            var cmd = (VSConstants.VSStd2KCmdID)nCmdID;
            switch (cmd)
            {
                case VSConstants.VSStd2KCmdID.TYPECHAR:
                case VSConstants.VSStd2KCmdID.BACKSPACE:
                    return ExecKey(t0, cmd, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                case VSConstants.VSStd2KCmdID.COMPLETEWORD:
                case VSConstants.VSStd2KCmdID.SHOWMEMBERLIST:
                    return ExecListCmd(t0, cmd, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                case VSConstants.VSStd2KCmdID.TAB:
                case VSConstants.VSStd2KCmdID.RETURN:
                case VSConstants.VSStd2KCmdID.CANCEL:
                    return ExecObserved(t0, cmd, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                default:
                    return Next.Exec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
            }
        }

        private int ExecKey(long t0, VSConstants.VSStd2KCmdID cmd, ref Guid group, uint id, uint opt, IntPtr pin, IntPtr pout)
        {
            // Before-state is one dictionary lookup. The key char and the log line are produced after forwarding; that cost is
            // inside the key -> ItemsUpdated window only if the computation finishes first (microseconds, reported as fwdTicks).
            bool sessBefore = ViewRegistry.AsyncSessionOpen(_st.WpfView);
            int hr = Next.Exec(ref group, id, opt, pin, pout);
            try
            {
                char ch = '\0';
                if (cmd == VSConstants.VSStd2KCmdID.TYPECHAR && pin != IntPtr.Zero)
                    ch = (char)(ushort)Marshal.GetObjectForNativeVariant(pin);
                SpikeLog.Write("key",
                    "view=" + _st.Id + "\tk=" + Interlocked.Increment(ref _keySeq) +
                    "\tch=" + (cmd == VSConstants.VSStd2KCmdID.BACKSPACE ? "<bs>" : SpikeCompletionSource.CharName(ch)) +
                    "\tsessBefore=" + SpikeState.B(sessBefore) + "\tsessAfter=" + SpikeState.B(ViewRegistry.AsyncSessionOpen(_st.WpfView)) +
                    "\tlegacyAfter=" + SpikeState.B(ViewRegistry.LegacyActive(_st.WpfView)) + "\thr=0x" + hr.ToString("X8") +
                    "\tsw=" + t0 + "\tfwdTicks=" + (Stopwatch.GetTimestamp() - t0));
            }
            catch (Exception ex)
            {
                Guard.Report("NoOpFilter.ExecKey", ex);
            }

            return hr;
        }

        private int ExecListCmd(long t0, VSConstants.VSStd2KCmdID cmd, ref Guid group, uint id, uint opt, IntPtr pin, IntPtr pout)
        {
            bool sessBefore = ViewRegistry.AsyncSessionOpen(_st.WpfView);
            bool legacyBefore = ViewRegistry.LegacyActive(_st.WpfView);
            int hr;
            string action;

            if (cmd == VSConstants.VSStd2KCmdID.COMPLETEWORD && SpikeState.CtrlSpaceTrigger && ViewRegistry.AsyncBroker != null && _st.WpfView != null)
            {
                try
                {
                    var view = _st.WpfView;
                    var point = view.Caret.Position.BufferPosition;
                    var trigger = new CompletionTrigger(CompletionTriggerReason.Invoke, view.TextSnapshot);
                    var session = ViewRegistry.AsyncBroker.TriggerCompletion(view, trigger, point, CancellationToken.None);
                    if (session != null)
                    {
                        session.OpenOrUpdate(trigger, point, CancellationToken.None);
                        action = "swallowed+triggered";
                    }
                    else
                    {
                        action = "swallowed+trigger-null";
                    }

                    hr = VSConstants.S_OK;
                }
                catch (Exception ex)
                {
                    Guard.Report("NoOpFilter.TriggerCompletion", ex);
                    hr = Next.Exec(ref group, id, opt, pin, pout);
                    action = "trigger-failed+forwarded";
                }
            }
            else
            {
                hr = Next.Exec(ref group, id, opt, pin, pout);
                action = "forwarded";
            }

            SpikeLog.Write("list-cmd",
                "view=" + _st.Id + "\tcmd=" + cmd + "\taction=" + action + "\thr=0x" + hr.ToString("X8") +
                "\tsessBefore=" + SpikeState.B(sessBefore) + "\tlegacyBefore=" + SpikeState.B(legacyBefore) +
                "\tsessAfter=" + SpikeState.B(ViewRegistry.AsyncSessionOpen(_st.WpfView)) +
                "\tlegacyAfter=" + SpikeState.B(ViewRegistry.LegacyActive(_st.WpfView)) + "\tsw=" + t0);
            return hr;
        }

        private int ExecObserved(long t0, VSConstants.VSStd2KCmdID cmd, ref Guid group, uint id, uint opt, IntPtr pin, IntPtr pout)
        {
            bool sessBefore = ViewRegistry.AsyncSessionOpen(_st.WpfView);
            bool legacyBefore = ViewRegistry.LegacyActive(_st.WpfView);
            int verBefore = _st.WpfView?.TextSnapshot.Version.VersionNumber ?? -1;
            int hr = Next.Exec(ref group, id, opt, pin, pout);
            SpikeLog.Write("observed-cmd",
                "view=" + _st.Id + "\tcmd=" + cmd + "\thr=0x" + hr.ToString("X8") +
                "\tsessBefore=" + SpikeState.B(sessBefore) + "\tlegacyBefore=" + SpikeState.B(legacyBefore) +
                "\tsessAfter=" + SpikeState.B(ViewRegistry.AsyncSessionOpen(_st.WpfView)) +
                "\tlegacyAfter=" + SpikeState.B(ViewRegistry.LegacyActive(_st.WpfView)) +
                "\tbufChanged=" + SpikeState.B((_st.WpfView?.TextSnapshot.Version.VersionNumber ?? -1) != verBefore) + "\tsw=" + t0);
            return hr;
        }
    }
}
