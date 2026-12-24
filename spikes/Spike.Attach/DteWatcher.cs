using System;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.TextManager.Interop;

namespace Spike.Attach
{
    /// <summary>
    /// Fallback attach path under test (§5.2, AxialSqlTools style): DTE WindowActivated -> frame/active view ->
    /// registered-view set. Nothing is hooked; the log records what the fallback *would* do ("would-hook" / "skip").
    /// </summary>
    internal sealed class DteWatcher
    {
        private readonly IServiceProvider _sp;
        private readonly IVsEditorAdaptersFactoryService _adapters;
        private readonly IVsTextManager _textManager;
        private WindowEvents _windowEvents; // must be rooted or the COM event sink is collected

        private DteWatcher(IServiceProvider sp, IVsEditorAdaptersFactoryService adapters, IVsTextManager tm)
        {
            _sp = sp;
            _adapters = adapters;
            _textManager = tm;
        }

        public static DteWatcher Start(IServiceProvider sp, DTE2 dte, IComponentModel mef, IVsTextManager tm)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var w = new DteWatcher(sp, mef?.GetService<IVsEditorAdaptersFactoryService>(), tm);
            w._windowEvents = dte.Events.WindowEvents;
            w._windowEvents.WindowActivated += w.OnWindowActivated;
            SpikeLog.Write("dte-subscribed", "dteVersion=" + SafeDteVersion(dte));
            return w;
        }

        private static string SafeDteVersion(DTE2 dte)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try { return dte.Version; } catch (Exception ex) { return "<err " + ex.GetType().Name + ">"; }
        }

        private void OnWindowActivated(Window gotFocus, Window lostFocus)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                if (gotFocus == null)
                {
                    SpikeLog.Write("dte-activated", "gotFocus=<null>");
                    return;
                }

                string caption = Safe(() => { ThreadHelper.ThrowIfNotOnUIThread(); return gotFocus.Caption; });
                string kind = Safe(() => { ThreadHelper.ThrowIfNotOnUIThread(); return gotFocus.Kind; });
                string objectKind = Safe(() => { ThreadHelper.ThrowIfNotOnUIThread(); return gotFocus.ObjectKind; });
                Document doc = null;
                try { doc = gotFocus.Document; } catch { }
                string docFull = doc != null ? Safe(() => { ThreadHelper.ThrowIfNotOnUIThread(); return doc.FullName; }) : "<none>";
                string docLang = doc != null ? Safe(() => { ThreadHelper.ThrowIfNotOnUIThread(); return doc.Language; }) : "<none>";

                string head = "caption=" + caption + "\tkind=" + kind + "\tobjectKind=" + objectKind +
                              "\tdoc=" + docFull + "\tdocLang=" + docLang;

                // Path A (frame-based): the frame for the document, then its code-window views.
                IVsTextView frameView = null;
                string frameMatch = "<n/a>";
                if (doc != null && !string.IsNullOrEmpty(docFull) && !docFull.StartsWith("<", StringComparison.Ordinal))
                {
                    if (VsShellUtilities.IsDocumentOpen(_sp, docFull, Guid.Empty, out _, out _, out IVsWindowFrame frame) && frame != null)
                    {
                        frameView = VsShellUtilities.GetTextView(frame);
                        frameMatch = frameView != null ? "GetTextView" : "frame-no-textview";
                    }
                    else
                    {
                        frameMatch = "not-open";
                    }
                }

                // Path B (§5.2 wording): IVsTextManager.GetActiveView.
                IVsTextView activeView = null;
                if (_textManager != null && _textManager.GetActiveView(0, null, out IVsTextView av) == VSConstants.S_OK)
                {
                    activeView = av;
                }

                string a = DescribeCandidate("frameView", frameView);
                string b = DescribeCandidate("activeView", activeView);
                string same = frameView != null && activeView != null
                    ? (ReferenceEquals(frameView, activeView) ? "1" : "0")
                    : "<n/a>";

                // Registered-view set decision for the view the fallback would use (frame view first, else active view,
                // but only if the active view belongs to a document window).
                IVsTextView chosen = frameView ?? (doc != null ? activeView : null);
                string decision = Decide(chosen);

                SpikeLog.Write("dte-activated", head + "\tframeMatch=" + frameMatch + "\t" + a + "\t" + b +
                                                "\tsameView=" + same + "\t" + decision);
            }
            catch (Exception ex)
            {
                Guard.Report("WindowActivated", ex);
            }
        }

        private string DescribeCandidate(string label, IVsTextView v)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (v == null) return label + "=<none>";
            string ls = ViewProbe.LanguageServiceId(ViewProbe.GetLines(v), out bool isSql);
            string id = ViewRegistry.TryFind(v, out var rec) ? rec.Id.ToString() : "<unregistered>";
            return label + "=" + id + "\t" + label + "Ls=" + ls + "\t" + label + "LsIsSql=" + (isSql ? "1" : "0");
        }

        private string Decide(IVsTextView v)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (v == null) return "dteDecision=no-view";
            ViewProbe.LanguageServiceId(ViewProbe.GetLines(v), out bool isSql);
            var wpf = _adapters?.GetWpfTextView(v);
            var rec = ViewRegistry.Get(v, wpf?.TextDataModel?.DocumentBuffer, out bool isNew);
            rec.DteSeenCount++;
            string d;
            if (!isSql) d = "not-sql";
            else if (rec.RegisteredBy == null) { rec.RegisteredBy = "dte"; d = "would-hook(dte-only: MEF did not fire first)"; }
            else d = "skip(already-registered-by-" + rec.RegisteredBy + ")";
            return "dteDecision=" + d + "\tview=" + rec.Id + "\tdteSeen=" + rec.DteSeenCount + "\tmefVsCount=" + rec.MefVsCount +
                   "\tnewRecord=" + (isNew ? "1" : "0");
        }

        private static string Safe(Func<string> f)
        {
            try { return f() ?? "<null>"; } catch (Exception ex) { return "<err " + ex.GetType().Name + ">"; }
        }
    }
}
