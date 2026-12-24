using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;

// VSTHRD010: the shell calls IOleCommandTarget on the UI thread only; no per-command thread assertion on the hot path.
#pragma warning disable VSTHRD010

namespace Spike.Copilot
{
    /// <summary>
    /// Command filter under test (IVsTextView.AddCommandFilter). Hot path: UI thread, no I/O, no locks; log lines are only enqueued.
    /// Unwatched commands: one Guid compare + switch, then forward.
    /// Watched commands: VSStd2K TAB / BACKTAB / RETURN / CANCEL and the editor command set's AcceptSuggestion family
    /// (Edit.AcceptSuggestion is the command that the "Inline Suggestion Active" key binding scope maps Tab to).
    /// Decision at Tab time reads one field (ViewState.GhostVisible) plus the spike flags.
    /// Fake "our popup open" = on: the commit key is taken (not forwarded) and the displayed suggestion is dismissed.
    /// Off: everything is forwarded untouched (P-22).
    /// </summary>
    internal sealed class CopilotFilter : IOleCommandTarget
    {
        private readonly ViewState _st;
        private int _outcomePending;

        public CopilotFilter(ViewState st) { _st = st; }

        public IOleCommandTarget Next { get; set; }

        public int ViewId => _st.Id;

        public int QueryStatus(ref Guid pguidCmdGroup, uint cCmds, OLECMD[] prgCmds, IntPtr pCmdText)
        {
            return Next.QueryStatus(ref pguidCmdGroup, cCmds, prgCmds, pCmdText);
        }

        public int Exec(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
        {
            if (pguidCmdGroup == VSConstants.VSStd2K)
            {
                switch ((VSConstants.VSStd2KCmdID)nCmdID)
                {
                    case VSConstants.VSStd2KCmdID.TAB:
                        return ExecWatched("TAB", WatchKind.Tab, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                    case VSConstants.VSStd2KCmdID.RETURN:
                        return ExecWatched("RETURN", WatchKind.Enter, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                    case VSConstants.VSStd2KCmdID.BACKTAB:
                        return ExecWatched("BACKTAB", WatchKind.ObserveOnly, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                    case VSConstants.VSStd2KCmdID.CANCEL:
                        return ExecWatched("CANCEL", WatchKind.ObserveOnly, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                    case VSConstants.VSStd2KCmdID.TYPECHAR:
                        // Per-keystroke path: forward only. No detection work here (event-driven design).
                        return Next.Exec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                }
            }
            else if (pguidCmdGroup == EditorCmd.Set)
            {
                switch (nCmdID)
                {
                    case EditorCmd.AcceptSuggestion:
                        return ExecWatched("AcceptSuggestion", WatchKind.AcceptSuggestion, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                    case EditorCmd.AcceptNextWord:
                    case EditorCmd.AcceptNextLine:
                    case EditorCmd.NextSuggestion:
                    case EditorCmd.PreviousSuggestion:
                        return ExecWatched(EditorCmd.Name(nCmdID), WatchKind.ObserveOnly, ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                }
            }

            // Discovery for the key-route probe: any other command arriving shortly after a physical Tab/Enter key-down.
            long until = _st.KeyWindowUntilTicks;
            if (until != 0 && Stopwatch.GetTimestamp() < until)
            {
                NoteInKeyWindow(pguidCmdGroup, nCmdID);
            }

            return Next.Exec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
        }

        private enum WatchKind { Tab, Enter, AcceptSuggestion, ObserveOnly }

        private int ExecWatched(string name, WatchKind kind, ref Guid group, uint id, uint opt, IntPtr pin, IntPtr pout)
        {
            long t0 = Stopwatch.GetTimestamp();
            bool take = false;
            int ghostEvt = 0;
            bool tabDown = false;
            long tDecision = 0;
            int ghostApi = -2;
            long apiTicks = 0;
            int verBefore = -1;
            long accBefore = 0, dismBefore = 0;
            try
            {
                // ---- Decision: O(1) reads only ----
                ghostEvt = Volatile.Read(ref _st.GhostVisible);
                bool popup = SpikeState.PopupOpen;
                CommitKey ck = SpikeState.CommitKey;
                if (popup)
                {
                    switch (kind)
                    {
                        case WatchKind.Tab:
                            take = (ck & CommitKey.Tab) != 0;
                            break;
                        case WatchKind.AcceptSuggestion:
                            // Only when this accept came from the Tab key (a rebound accept shortcut is not our commit key).
                            tabDown = Keyboard.IsKeyDown(Key.Tab);
                            take = (ck & CommitKey.Tab) != 0 && tabDown;
                            break;
                        case WatchKind.Enter:
                            take = (ck & CommitKey.Enter) != 0;
                            break;
                    }
                }
                tDecision = Stopwatch.GetTimestamp() - t0;

                // ---- Spike evidence (not part of the decision) ----
                if (SpikeState.KeyRouteDiagnostics) ghostApi = GhostTracker.QueryDisplayed(_st.WpfView, out apiTicks);
                tabDown = Keyboard.IsKeyDown(Key.Tab);
                verBefore = BufferVersion();
                accBefore = Interlocked.Read(ref _st.AcceptCount);
                dismBefore = Interlocked.Read(ref _st.DismissCount);
                _st.ExecSeenSinceKey = name;
                _st.LastWatchedExec = name;
                _st.LastWatchedExecTicks = t0;
            }
            catch (Exception ex)
            {
                Guard.Report("ExecWatched.pre " + name, ex);
                take = false; // on any failure behave natively
            }

            int hr;
            string decision;
            if (take)
            {
                hr = VSConstants.S_OK;
                decision = "ours";
                Interlocked.Increment(ref _st.OurCommitCount);
                GhostTracker.Dismiss(_st, "our-commit-" + name);
            }
            else
            {
                hr = Next.Exec(ref group, id, opt, pin, pout);
                decision = "forwarded";
            }

            try
            {
                LogAfter(name, kind, decision, hr, ghostEvt, ghostApi, apiTicks, tabDown, tDecision, verBefore, accBefore, dismBefore);
            }
            catch (Exception ex)
            {
                Guard.Report("ExecWatched.post " + name, ex);
            }

            return hr;
        }

        private void LogAfter(string name, WatchKind kind, string decision, int hr, int ghostEvt, int ghostApi, long apiTicks, bool tabDown,
                              long tDecision, int verBefore, long accBefore, long dismBefore)
        {
            int verAfter = BufferVersion();
            SpikeLog.Write("key-cmd",
                "view=" + _st.Id + "\tcmd=" + name + "\tdecision=" + decision + "\thr=0x" + hr.ToString("X8") +
                "\tghostEvt=" + ghostEvt + "\tghostApi=" + ghostApi + "\tapiTicks=" + apiTicks +
                "\tkind=" + (GhostKind)_st.GhostKind + "\tprovider=" + _st.GhostProvider +
                "\t" + SpikeState.Describe() + "\ttabKeyDown=" + GhostTracker.B(tabDown) +
                "\tmods=" + Keyboard.Modifiers + "\tdecisionTicks=" + tDecision +
                "\tbufChangedSync=" + GhostTracker.B(verAfter != verBefore) +
                "\tacceptedSync=" + (Interlocked.Read(ref _st.AcceptCount) - accBefore) +
                "\tdismissedSync=" + (Interlocked.Read(ref _st.DismissCount) - dismBefore) +
                "\tswFreq=" + SpikeState.SwFrequency);

            if (kind != WatchKind.ObserveOnly || ghostEvt != 0)
            {
                ScheduleOutcome(name, decision, ghostEvt, ghostApi, verBefore, accBefore, dismBefore);
            }
        }

        /// <summary>~400 ms later: did Copilot accept, was the ghost dismissed, did the buffer change? One pending check per view.</summary>
        private void ScheduleOutcome(string name, string decision, int ghostEvt, int ghostApi, int verBefore, long accBefore, long dismBefore)
        {
            if (Interlocked.Exchange(ref _outcomePending, 1) != 0)
            {
                SpikeLog.Write("outcome-coalesced", "view=" + _st.Id + "\tcmd=" + name);
                return;
            }

#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await Task.Delay(400).ConfigureAwait(false);
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    Volatile.Write(ref _outcomePending, 0);
                    if (_st.Closed) return;

                    long acc = Interlocked.Read(ref _st.AcceptCount) - accBefore;
                    long dism = Interlocked.Read(ref _st.DismissCount) - dismBefore;
                    bool bufChanged = BufferVersion() != verBefore;
                    int apiNow = GhostTracker.QueryDisplayed(_st.WpfView, out _);
                    int evtNow = Volatile.Read(ref _st.GhostVisible);

                    string wentTo;
                    if (decision == "ours") wentTo = "ours";
                    else if (acc > 0) wentTo = "copilot-accepted";
                    else if (bufChanged) wentTo = "editor(buffer-changed,no-accept-event)";
                    else wentTo = "editor(no-buffer-change,no-accept-event)";

                    string dismissed = (ghostEvt == 1 || ghostApi == 1) ? ((evtNow == 0 && apiNow != 1) ? "yes" : "no") : "n/a(no-ghost-before)";

                    SpikeLog.Write("key-outcome",
                        "view=" + _st.Id + "\tcmd=" + name + "\tdecision=" + decision + "\ttabWentTo=" + wentTo +
                        "\tghostBeforeEvt=" + ghostEvt + "\tghostBeforeApi=" + ghostApi +
                        "\tghostNowEvt=" + evtNow + "\tghostNowApi=" + apiNow + "\tdismissed=" + dismissed +
                        "\tacceptEvents=" + acc + "\tdismissEvents=" + dism + "\tbufChanged=" + GhostTracker.B(bufChanged) +
                        "\toptGrayText=" + _st.OptGrayText);
                }
                catch (Exception ex)
                {
                    Volatile.Write(ref _outcomePending, 0);
                    Guard.Report("ScheduleOutcome", ex);
                }
            });
#pragma warning restore VSSDK007
        }

        private void NoteInKeyWindow(Guid group, uint id)
        {
            try
            {
                SpikeLog.Write("cmd-in-key-window",
                    "view=" + _st.Id + "\tgroup=" + group.ToString("B") + "\tid=" + id + "\tafterKey=" + _st.LastKeyName +
                    "\tmsAfterKey=" + GhostTracker.MsSince(_st.LastKeyTicks));
            }
            catch
            {
            }
        }

        private int BufferVersion()
        {
            try { return _st.WpfView?.TextBuffer.CurrentSnapshot.Version.VersionNumber ?? -1; }
            catch { return -1; }
        }
    }
}
