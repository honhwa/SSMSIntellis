using System;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Threading;
using Microsoft.VisualStudio.Language.Intellisense;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

#pragma warning disable CS0618 // legacy ICompletionBroker / IIntellisensePresenterProvider are what a legacy LS shim would use

namespace Spike.Suppression
{
    /// <summary>
    /// Detect and dismiss native completion for a view. Covers both editor completion stacks because the SQL LS
    /// registers EnableAsyncCompletion=1 (RadLangSvc.pkgdef) and which stack actually shows its list is unknown:
    /// legacy IVsCompletionSet (UpdateCompletionStatus), legacy MEF ICompletionBroker, and IAsyncCompletionBroker.
    /// </summary>
    internal static class NativeCompletion
    {
        private static ICompletionBroker _legacy;
        private static IAsyncCompletionBroker _async;
        private static int _initialized;

        public static void Init(ICompletionBroker legacy, IAsyncCompletionBroker asyncBroker)
        {
            if (Interlocked.CompareExchange(ref _initialized, 1, 0) != 0) return;
            _legacy = legacy;
            _async = asyncBroker;
            try
            {
                if (asyncBroker != null) asyncBroker.CompletionTriggered += R2AsyncHook.OnCompletionTriggered;
                SpikeLog.Write("native-init", "legacyBroker=" + (legacy != null ? "1" : "0") + "\tasyncBroker=" + (asyncBroker != null ? "1" : "0"));
            }
            catch (Exception ex)
            {
                Guard.Report("NativeCompletion.Init", ex);
            }
        }

        public static bool LegacyActive(ITextView v)
        {
            try { return v != null && _legacy != null && _legacy.IsCompletionActive(v); } catch { return false; }
        }

        public static bool AsyncActive(ITextView v)
        {
            try { return v != null && _async != null && _async.IsCompletionActive(v); } catch { return false; }
        }

        /// <summary>R1 dismissal, called synchronously right after forwarding. Returns a compact "what was dismissed" string.</summary>
        public static string DismissAll(IVsTextView vsView, ITextView view)
        {
            string done = "";
            try
            {
                // Legacy language-service completion set. Passing null dismisses the active set; harmless when none.
                vsView?.UpdateCompletionStatus(null, 0);
                done += "vs";
            }
            catch (Exception ex)
            {
                done += "vs!" + ex.GetType().Name;
            }

            try
            {
                if (view != null && _legacy != null && _legacy.IsCompletionActive(view))
                {
                    _legacy.DismissAllSessions(view);
                    done += ",legacy";
                }
            }
            catch (Exception ex)
            {
                done += ",legacy!" + ex.GetType().Name;
            }

            try
            {
                var s = view != null ? _async?.GetSession(view) : null;
                if (s != null && !s.IsDismissed)
                {
                    s.Dismiss();
                    done += ",async";
                }
            }
            catch (Exception ex)
            {
                done += ",async!" + ex.GetType().Name;
            }

            return done;
        }
    }

    /// <summary>R2 (async stack): dismiss the session the moment it is triggered, before items are computed or UI opens.</summary>
    internal static class R2AsyncHook
    {
        public static void OnCompletionTriggered(object sender, CompletionTriggeredEventArgs e)
        {
            try
            {
                var st = ViewRegistry.Find(e?.TextView);
                if (st == null) return;
                long t0 = Stopwatch.GetTimestamp();
                var session = e.CompletionSession;
                int mode = SpikeState.Effective;

                if (SpikeState.Diagnostics && session != null)
                {
                    int id = st.Id;
                    int firstItems = 0;
                    session.ItemsUpdated += (s, a) =>
                    {
                        if (Interlocked.Exchange(ref firstItems, 1) == 0)
                            SpikeLog.Write("async-items-first", "view=" + id + "\tsw=" + Stopwatch.GetTimestamp() + "\tcount=" + (a?.Items.Items != null ? System.Linq.Enumerable.Count(a.Items.Items) : -1));
                    };
                    session.Dismissed += (s, a) => SpikeLog.Write("async-dismissed", "view=" + id + "\tsw=" + Stopwatch.GetTimestamp());
                }

                string action = "observe";
                if (mode == (int)Rung.R2 && session != null)
                {
                    session.Dismiss();
                    action = "r2-dismissed";
                }

                SpikeLog.Write("async-triggered",
                    "view=" + st.Id + "\tmode=" + SpikeState.EffectiveName + "\taction=" + action + "\tsw=" + t0 +
                    "\tsender=" + (sender?.GetType().FullName ?? "<null>"));
            }
            catch (Exception ex)
            {
                Guard.Report("R2AsyncHook", ex);
            }
        }
    }

    /// <summary>
    /// R2 (legacy MEF stack): presenter interception. Ordered ahead of the default completion presenter. Returns null
    /// (= default presenter shows the list) unless R2 is active on a tracked SQL view; then returns a presenter with no UI
    /// and dismisses the session on the next dispatcher turn. Only ICompletionSession is touched (quick info and
    /// signature help sessions pass, S3).
    /// </summary>
    [Export(typeof(IIntellisensePresenterProvider))]
    [Name("SsmsIntelis.Spike.Suppression.SilentCompletionPresenter")]
    [Order(Before = "Default Completion Presenter")]
    [ContentType("any")]
    internal sealed class R2LegacyPresenterProvider : IIntellisensePresenterProvider
    {
        public IIntellisensePresenter TryCreateIntellisensePresenter(IIntellisenseSession session)
        {
            try
            {
                if (!(session is ICompletionSession completion)) return null;
                var st = ViewRegistry.Find(session.TextView);
                if (st == null) return null;

                bool act = SpikeState.Effective == (int)Rung.R2;
                SpikeLog.Write("legacy-presenter-request",
                    "view=" + st.Id + "\tmode=" + SpikeState.EffectiveName + "\taction=" + (act ? "r2-silent" : "observe") +
                    "\tsets=" + completion.CompletionSets.Count + "\tsw=" + Stopwatch.GetTimestamp());
                if (!act) return null;

                // Dismiss on the next UI-thread turn: not re-entrantly while the session is still starting its presenter.
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
                _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
                {
                    try
                    {
                        await System.Threading.Tasks.Task.Yield();
                        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                        if (!completion.IsDismissed) completion.Dismiss();
                        SpikeLog.Write("legacy-r2-dismissed", "view=" + st.Id + "\tsw=" + Stopwatch.GetTimestamp());
                    }
                    catch (Exception ex)
                    {
                        Guard.Report("R2LegacyDismiss", ex);
                    }
                });
#pragma warning restore VSSDK007
                return new SilentPresenter(session);
            }
            catch (Exception ex)
            {
                Guard.Report("R2LegacyPresenterProvider", ex);
                return null;
            }
        }

        private sealed class SilentPresenter : IIntellisensePresenter
        {
            public SilentPresenter(IIntellisenseSession session) { Session = session; }
            public IIntellisenseSession Session { get; }
        }
    }
}
