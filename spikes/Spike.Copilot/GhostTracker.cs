using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using Microsoft.VisualStudio.Language.Proposals;
using Microsoft.VisualStudio.Language.Suggestions;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;

namespace Spike.Copilot
{
    internal enum GhostKind
    {
        None = 0,
        InlineAtCaret = 1, // single edit that touches the caret: classic ghost text completion
        Remote = 2,        // edit(s) away from the caret or multi-edit: next edit suggestion (NES) shape
        Unknown = 3,
    }

    /// <summary>
    /// Ghost text / NES detection. Channel D1 (design under test): public VS SDK type SuggestionServiceBase
    /// (Microsoft.VisualStudio.Language, present in SDK 17.14 and in SSMS 22.9 as 18.0.0.0), MEF-exported by the editor
    /// (Microsoft.VisualStudio.Editor.Implementation.SuggestionService.SuggestionService). Its events are global, raised once per
    /// suggestion display/accept/dismiss, never per keystroke. Each handler does one ConditionalWeakTable lookup and a few
    /// Volatile writes; the command filter reads ViewState.GhostVisible at Tab time (one field read).
    /// Channel D2 (cross-check): per-view editor options changed by the editor's suggestion service
    /// ("IntelliCodeGrayTextDisplayedOption", "IntelliCodeSuggestionServiceSuggestionDisplayedOpt"; string ids from 22.9 metadata,
    /// read through the public IEditorOptions API, OptionChanged event).
    /// Channel D3 (validation only, diagnostics): SuggestionServiceBase.GetDisplayedProposal(view) at command time.
    /// Nothing Copilot-specific is referenced; Copilot proposal types are only named via GetType() for the log.
    /// Privacy: no proposal/buffer text is logged, only counts, lengths, positions deltas and flags.
    /// </summary>
    internal static class GhostTracker
    {
        public const string OptGrayTextDisplayed = "IntelliCodeGrayTextDisplayedOption";
        public const string OptSuggestionDisplayed = "IntelliCodeSuggestionServiceSuggestionDisplayedOpt";

        // UIContexts from 22.9 metadata/pkgdef: GitHub sign-in (CopilotPreemptingCommandFilter), Copilot completions activation rule.
        private static readonly Guid UiCtxGitHubSignedIn = new Guid("2352AFAA-C01B-4293-A775-722D982DB9E2");
        private static readonly Guid UiCtxCopilotActivation = new Guid("a8984974-3a2f-4e50-810a-4cc51f6c1a04");
        private static readonly Guid UiCtxCopilotCompletionsRule = new Guid("a7f179b8-a8e8-4729-86e1-414bb0a103c8");

        private static SuggestionServiceBase _service;
        private static int _initialized;
        private static long _untrackedDisplayed;

        public static bool ServiceAvailable => Volatile.Read(ref _service) != null;

        /// <summary>Called on the UI thread from the first view listener callback. Idempotent.</summary>
        public static void EnsureInit(SuggestionServiceBase service)
        {
            if (Interlocked.CompareExchange(ref _initialized, 1, 0) != 0) return;
            try
            {
                if (service == null)
                {
                    SpikeLog.Write("suggestion-service", "available=0\tnote=MEF import SuggestionServiceBase returned null");
                    return;
                }

                service.ProposalDisplayed += OnProposalDisplayed;
                service.SuggestionAccepted += OnSuggestionAccepted;
                service.SuggestionDismissed += OnSuggestionDismissed;
                service.ProposalRejected += OnProposalRejected;
                Volatile.Write(ref _service, service);

                var t = service.GetType();
                SpikeLog.Write("suggestion-service",
                    "available=1\timplType=" + t.FullName + "\timplAsm=" + t.Assembly.GetName().Name + "/" + t.Assembly.GetName().Version +
                    "\tbaseAsm=" + typeof(SuggestionServiceBase).Assembly.GetName().Name + "/" + typeof(SuggestionServiceBase).Assembly.GetName().Version +
                    "\tsubscribed=ProposalDisplayed,SuggestionAccepted,SuggestionDismissed,ProposalRejected");
            }
            catch (Exception ex)
            {
                Guard.Report("GhostTracker.EnsureInit", ex);
            }
        }

        // ---------------- D1: SuggestionServiceBase events ----------------

        private static void OnProposalDisplayed(object sender, ProposalDisplayedEventArgs e)
        {
            try
            {
                var st = ViewRegistry.Find(e?.View);
                if (st == null)
                {
                    long n = Interlocked.Increment(ref _untrackedDisplayed);
                    if (n <= 5 || n % 100 == 0) SpikeLog.Write("ghost-displayed-untracked-view", "count=" + n + "\tprovider=" + e?.ProviderName);
                    return;
                }

                string shape = Classify(e.OriginalProposal, e.View, out GhostKind kind);
                st.GhostKind = (int)kind;
                st.GhostProvider = e.ProviderName ?? "<null>";
                Volatile.Write(ref st.GhostVisible, 1);
                long seq = Interlocked.Increment(ref st.DisplayCount);
                st.LastDisplayedTicks = Stopwatch.GetTimestamp();
                SpikeLog.Write("ghost-displayed",
                    "view=" + st.Id + "\tdisplaySeq=" + seq + "\tprovider=" + st.GhostProvider + "\tkind=" + kind + "\t" + shape);
            }
            catch (Exception ex)
            {
                Guard.Report("OnProposalDisplayed", ex);
            }
        }

        private static void OnSuggestionAccepted(object sender, SuggestionAcceptedEventArgs e)
        {
            try
            {
                var st = ViewRegistry.Find(e?.View);
                if (st == null) return;
                Volatile.Write(ref st.GhostVisible, 0);
                long n = Interlocked.Increment(ref st.AcceptCount);
                SpikeLog.Write("ghost-accepted",
                    "view=" + st.Id + "\tacceptSeq=" + n + "\tprovider=" + e.ProviderName + "\treason=" + e.Reason + "(" + (int)e.Reason + ")" +
                    "\tfinalSameAsOriginal=" + B(ReferenceEquals(e.OriginalProposal, e.FinalProposal)) +
                    "\tlastExec=" + st.LastWatchedExec + "\tmsSinceLastExec=" + MsSince(st.LastWatchedExecTicks) +
                    "\tpopupOpen=" + B(SpikeState.PopupOpen));
            }
            catch (Exception ex)
            {
                Guard.Report("OnSuggestionAccepted", ex);
            }
        }

        private static void OnSuggestionDismissed(object sender, SuggestionDismissedEventArgs e)
        {
            try
            {
                var st = ViewRegistry.Find(e?.View);
                if (st == null) return;
                Volatile.Write(ref st.GhostVisible, 0);
                long n = Interlocked.Increment(ref st.DismissCount);
                SpikeLog.Write("ghost-dismissed",
                    "view=" + st.Id + "\tdismissSeq=" + n + "\tprovider=" + e.ProviderName + "\treason=" + e.Reason + "(" + (int)e.Reason + ")" +
                    "\tlastExec=" + st.LastWatchedExec + "\tmsSinceLastExec=" + MsSince(st.LastWatchedExecTicks));
            }
            catch (Exception ex)
            {
                Guard.Report("OnSuggestionDismissed", ex);
            }
        }

        private static void OnProposalRejected(object sender, ProposalRejectedEventArgs e)
        {
            try
            {
                var st = ViewRegistry.Find(e?.View);
                if (st == null) return;
                long n = Interlocked.Increment(ref st.RejectCount);
                // Visibility is not changed here on purpose: the spike records whether a Dismissed event follows.
                SpikeLog.Write("ghost-rejected",
                    "view=" + st.Id + "\trejectSeq=" + n + "\tprovider=" + e.ProviderName + "\treason=" + e.Reason + "(" + (int)e.Reason + ")" +
                    "\tfinalNull=" + B(e.FinalProposal == null) + "\tvisibleByEvents=" + st.GhostVisible);
            }
            catch (Exception ex)
            {
                Guard.Report("OnProposalRejected", ex);
            }
        }

        /// <summary>Shape of a proposal without any text: edit count, lengths, distance to the caret, flags, runtime type.</summary>
        private static string Classify(ProposalBase p, ITextView view, out GhostKind kind)
        {
            kind = GhostKind.Unknown;
            if (p == null) return "proposal=<null>";
            try
            {
                var edits = p.Edits;
                int n = edits?.Count ?? 0;
                long replLen = 0, spanLen = 0;
                int lineSpan = 0;
                string caretInfo = "caret=<none>";
                int firstStartDelta = int.MinValue, lineDelta = int.MinValue;
                bool touchesCaret = false;

                SnapshotPoint caret = p.Caret.Position;
                ITextSnapshot snap = caret.Snapshot;
                if (snap != null)
                {
                    caretInfo = "caretVirtual=" + p.Caret.VirtualSpaces;
                }

                for (int i = 0; i < n; i++)
                {
                    var ed = edits[i];
                    replLen += ed.ReplacementText?.Length ?? 0;
                    spanLen += ed.Span.Length;
                    if (i == 0 && snap != null && ed.Span.Snapshot != null)
                    {
                        SnapshotSpan s = ed.Span.Snapshot == snap ? ed.Span : ed.Span.TranslateTo(snap, SpanTrackingMode.EdgeInclusive);
                        firstStartDelta = s.Start.Position - caret.Position;
                        lineDelta = snap.GetLineNumberFromPosition(s.Start.Position) - snap.GetLineNumberFromPosition(caret.Position);
                        lineSpan = snap.GetLineNumberFromPosition(s.End.Position) - snap.GetLineNumberFromPosition(s.Start.Position);
                        touchesCaret = s.Start.Position <= caret.Position && caret.Position <= s.End.Position;
                    }
                }

                if (n == 1 && touchesCaret) kind = GhostKind.InlineAtCaret;
                else if (n >= 1) kind = GhostKind.Remote;

                // View caret only when we are on the UI thread (ITextView is UI-affine).
                string viewCaret = "viewCaretDelta=<bg>";
                if (ThreadHelper.CheckAccess() && view != null && snap != null && !view.IsClosed)
                {
                    var vc = view.Caret.Position.BufferPosition;
                    viewCaret = "viewCaretDelta=" + (vc.Snapshot == snap ? (vc.Position - caret.Position).ToString() : "<other snapshot>");
                }

                var t = p.GetType();
                return "edits=" + n + "\treplLenTotal=" + replLen + "\tspanLenTotal=" + spanLen +
                       "\tfirstStartDelta=" + (firstStartDelta == int.MinValue ? "?" : firstStartDelta.ToString()) +
                       "\tlineDelta=" + (lineDelta == int.MinValue ? "?" : lineDelta.ToString()) + "\tfirstEditLineSpan=" + lineSpan +
                       "\ttouchesCaret=" + B(touchesCaret) + "\t" + caretInfo + "\t" + viewCaret +
                       "\tflags=" + p.Flags + "(" + (int)p.Flags + ")" +
                       "\thasScope=" + B(p.Scope != null && p.Scope.Count > 0) +
                       "\tacceptTextLen=" + (p.AcceptText?.Length ?? 0) + "\tnextTextLen=" + (p.NextText?.Length ?? 0) +
                       "\tproposalType=" + t.FullName + "\tproposalAsm=" + t.Assembly.GetName().Name + "/" + t.Assembly.GetName().Version;
            }
            catch (Exception ex)
            {
                return "classifyErr=" + ex.GetType().Name;
            }
        }

        // ---------------- D3: API query (validation only) ----------------

        /// <summary>UI thread. Returns 1/0, or -1 when the service is missing or the call failed. ticks = Stopwatch ticks spent.</summary>
        public static int QueryDisplayed(ITextView view, out long ticks)
        {
            ticks = 0;
            var svc = Volatile.Read(ref _service);
            if (svc == null || view == null) return -1;
            long t0 = Stopwatch.GetTimestamp();
            try
            {
                return svc.GetDisplayedProposal(view) != null ? 1 : 0;
            }
            catch (Exception ex)
            {
                Guard.Report("QueryDisplayed", ex);
                return -1;
            }
            finally
            {
                ticks = Stopwatch.GetTimestamp() - t0;
            }
        }

        /// <summary>Dismiss whatever inline suggestion is displayed in the view (our item was committed). Fire-and-forget, logs the result.</summary>
        public static void Dismiss(ViewState st, string why)
        {
            var svc = Volatile.Read(ref _service);
            if (svc == null || st?.WpfView == null)
            {
                SpikeLog.Write("dismiss-skip", "view=" + (st?.Id ?? 0) + "\twhy=" + why + "\tserviceAvailable=" + B(svc != null));
                return;
            }

#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                long t0 = Stopwatch.GetTimestamp();
                try
                {
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    if (st.Closed) return;
                    int apiBefore = QueryDisplayed(st.WpfView, out _);
                    int evtBefore = st.GhostVisible;
                    await svc.DismissProposalAsync(st.WpfView, ReasonForDismiss.DismissedAfterCompletionItemCommitted, CancellationToken.None);
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    int apiAfter = QueryDisplayed(st.WpfView, out _);
                    SpikeLog.Write("dismiss",
                        "view=" + st.Id + "\twhy=" + why + "\tapiBefore=" + apiBefore + "\tevtBefore=" + evtBefore +
                        "\tapiAfter=" + apiAfter + "\tevtAfter=" + st.GhostVisible + "\tms=" + MsSince(t0));
                }
                catch (Exception ex)
                {
                    Guard.Report("Dismiss(" + why + ")", ex);
                }
            });
#pragma warning restore VSSDK007
        }

        // ---------------- D2: editor options (per view) ----------------

        public static void AttachOptionChannel(ViewState st)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var opts = st.WpfView?.Options;
            if (opts == null) return;
            st.OptGrayText = ReadBoolOption(opts, OptGrayTextDisplayed);
            SpikeLog.Write("opt-initial",
                "view=" + st.Id + "\t" + OptGrayTextDisplayed + "=" + st.OptGrayText +
                "\t" + OptSuggestionDisplayed + "=" + DescribeStringOption(opts, OptSuggestionDisplayed) +
                "\tSingleTabAcceptOption=" + DescribeAnyOption(opts, "SingleTabAcceptOption") +
                "\tCodeCompletionsInvocationOption=" + DescribeAnyOption(opts, "CodeCompletionsInvocationOption") +
                "\tIntelliCodeGrayTextEnabledOption=" + DescribeAnyOption(opts, "IntelliCodeGrayTextEnabledOption"));

            opts.OptionChanged += (s, e) =>
            {
                try
                {
                    string id = e.OptionId;
                    if (id == null) return;
                    if (string.Equals(id, OptGrayTextDisplayed, StringComparison.Ordinal))
                    {
                        st.OptGrayText = ReadBoolOption(opts, id);
                        SpikeLog.Write("opt-changed", "view=" + st.Id + "\topt=" + id + "\tvalue=" + st.OptGrayText + "\tvisibleByEvents=" + st.GhostVisible);
                    }
                    else if (string.Equals(id, OptSuggestionDisplayed, StringComparison.Ordinal))
                    {
                        SpikeLog.Write("opt-changed", "view=" + st.Id + "\topt=" + id + "\tvalue=" + DescribeStringOption(opts, id) + "\tvisibleByEvents=" + st.GhostVisible);
                    }
                    else if (id.IndexOf("Suggestion", StringComparison.Ordinal) >= 0 || id.IndexOf("GrayText", StringComparison.Ordinal) >= 0 ||
                             id.IndexOf("Inline", StringComparison.Ordinal) >= 0 || id.IndexOf("Completion", StringComparison.Ordinal) >= 0)
                    {
                        // Discovery: option ids only (names are product strings, not user content). Values summarized.
                        SpikeLog.Write("opt-changed-other", "view=" + st.Id + "\topt=" + id + "\tvalue=" + DescribeAnyOption(opts, id));
                    }
                }
                catch (Exception ex)
                {
                    Guard.Report("OptionChanged", ex);
                }
            };
        }

        private static int ReadBoolOption(IEditorOptions opts, string id)
        {
            try
            {
                if (!opts.IsOptionDefined(id, false)) return -1;
                return opts.GetOptionValue(id) is bool b ? (b ? 1 : 0) : -2;
            }
            catch { return -3; }
        }

        private static string DescribeStringOption(IEditorOptions opts, string id)
        {
            try
            {
                if (!opts.IsOptionDefined(id, false)) return "<undefined>";
                var v = opts.GetOptionValue(id);
                if (v == null) return "<null>";
                var s = v as string;
                return s == null ? "<" + v.GetType().Name + ">" : "len" + s.Length; // never the text itself
            }
            catch (Exception ex) { return "<err " + ex.GetType().Name + ">"; }
        }

        private static string DescribeAnyOption(IEditorOptions opts, string id)
        {
            try
            {
                if (!opts.IsOptionDefined(id, false)) return "<undefined>";
                var v = opts.GetOptionValue(id);
                if (v == null) return "<null>";
                if (v is bool || v is int || v is Enum || v is double) return v.ToString();
                if (v is string s) return "len" + s.Length;
                return "<" + v.GetType().Name + ">";
            }
            catch (Exception ex) { return "<err " + ex.GetType().Name + ">"; }
        }

        // ---------------- Copilot presence: UIContexts and assembly identity ----------------

        /// <summary>UI thread. Event-driven: logs initial state and every change.</summary>
        public static void InitContexts()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            Watch("GitHubSignedIn", UiCtxGitHubSignedIn);
            Watch("CopilotActivation", UiCtxCopilotActivation);
            Watch("CopilotCompletionsRule", UiCtxCopilotCompletionsRule);
        }

        private static void Watch(string name, Guid g)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                var ctx = UIContext.FromUIContextGuid(g);
                SpikeLog.Write("uicontext", "name=" + name + "\tguid=" + g.ToString("B") + "\tactive=" + B(ctx.IsActive) + "\tphase=initial");
                ctx.UIContextChanged += (s, e) =>
                {
                    try { SpikeLog.Write("uicontext", "name=" + name + "\tguid=" + g.ToString("B") + "\tactive=" + B(e.Activated) + "\tphase=changed"); }
                    catch (Exception ex) { Guard.Report("UIContextChanged " + name, ex); }
                };
            }
            catch (Exception ex)
            {
                Guard.Report("Watch " + name, ex);
            }
        }

        /// <summary>Background thread at init: logs Copilot-related assemblies already loaded, then every later load (name check only).</summary>
        public static void InitAssemblyWatch()
        {
            try
            {
                AppDomain.CurrentDomain.AssemblyLoad += (s, e) =>
                {
                    try { if (IsCopilotRelated(e.LoadedAssembly)) LogAssembly("asm-loaded", e.LoadedAssembly); }
                    catch { }
                };

                int count = 0;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (!IsCopilotRelated(a)) continue;
                    LogAssembly("asm-present-at-init", a);
                    count++;
                }
                SpikeLog.Write("asm-scan", "copilotRelatedAtInit=" + count);
            }
            catch (Exception ex)
            {
                Guard.Report("InitAssemblyWatch", ex);
            }
        }

        private static bool IsCopilotRelated(Assembly a)
        {
            string n = a?.GetName().Name;
            if (n == null) return false;
            return n.StartsWith("Microsoft.VisualStudio.Completions", StringComparison.Ordinal) ||
                   n.StartsWith("Microsoft.VisualStudio.Copilot", StringComparison.Ordinal) ||
                   n.StartsWith("GitHub.Copilot", StringComparison.Ordinal) ||
                   n.StartsWith("Microsoft.SqlServer.Management.Copilot", StringComparison.Ordinal);
        }

        private static void LogAssembly(string evt, Assembly a)
        {
            string loc;
            try { loc = a.IsDynamic ? "<dynamic>" : System.IO.Path.GetDirectoryName(a.Location); } catch { loc = "<err>"; }
            SpikeLog.Write(evt, "name=" + a.GetName().Name + "\tversion=" + a.GetName().Version + "\tdir=" + loc);
        }

        public static string B(bool b) => b ? "1" : "0";

        public static long MsSince(long ticks) => ticks == 0 ? -1 : (Stopwatch.GetTimestamp() - ticks) * 1000 / SpikeState.SwFrequency;

        public static string DumpService() =>
            "serviceAvailable=" + B(ServiceAvailable) + "\tuntrackedDisplayed=" + Interlocked.Read(ref _untrackedDisplayed);
    }
}
