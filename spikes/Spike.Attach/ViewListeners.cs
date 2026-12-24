using System;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

namespace Spike.Attach
{
    /// <summary>
    /// Primary attach path under test (§5.2). Deliberately broad ("any" content type, many roles; roles are OR-ed)
    /// so non-query editors are logged too and can be proven excluded by the predicate.
    /// </summary>
    [Export(typeof(IVsTextViewCreationListener))]
    [ContentType("any")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    [TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]
    [TextViewRole(PredefinedTextViewRoles.Editable)]
    [TextViewRole(PredefinedTextViewRoles.Interactive)]
    [TextViewRole(PredefinedTextViewRoles.Analyzable)]
    [TextViewRole(PredefinedTextViewRoles.Structured)]
    [TextViewRole(PredefinedTextViewRoles.Zoomable)]
    [TextViewRole(PredefinedTextViewRoles.Debuggable)]
    [TextViewRole(PredefinedTextViewRoles.PreviewTextView)]
    [TextViewRole(PredefinedTextViewRoles.EmbeddedPeekTextView)]
    internal sealed class VsViewListener : IVsTextViewCreationListener
    {
        [Import] internal IVsEditorAdaptersFactoryService Adapters = null;
        [Import] internal ITextDocumentFactoryService Docs = null;

        public void VsTextViewCreated(IVsTextView textViewAdapter)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                var view = Adapters?.GetWpfTextView(textViewAdapter);
                var rec = ViewRegistry.Get(textViewAdapter, view?.TextDataModel?.DocumentBuffer, out bool isNew);
                rec.MefVsCount++;

                ViewProbe.LanguageServiceId(ViewProbe.GetLines(textViewAdapter), out bool lsIsSql);
                string registration;
                if (rec.RegisteredBy == null)
                {
                    rec.RegisteredBy = "mef";
                    registration = "registered";
                }
                else
                {
                    registration = "already-registered-by-" + rec.RegisteredBy;
                }

                SpikeLog.Write("mef-vs-created",
                    "view=" + rec.Id + "\tbuf=" + rec.BufferId + "\tmefVsCount=" + rec.MefVsCount +
                    "\tnewRecord=" + (isNew ? "1" : "0") + "\treg=" + registration + "\t" +
                    ViewProbe.Describe(textViewAdapter, view, Docs));

                if (view != null)
                {
                    int id = rec.Id;
                    view.Closed += (s, e) => OnClosed(textViewAdapter, id);
                }

                ScheduleFrameProbe(textViewAdapter, rec.Id);
            }
            catch (Exception ex)
            {
                Guard.Report("VsTextViewCreated", ex);
            }
        }

        private static void OnClosed(IVsTextView adapter, int id)
        {
            try
            {
                if (ViewRegistry.TryFind(adapter, out var rec))
                {
                    rec.Closed = true;
                    SpikeLog.Write("view-closed",
                        "view=" + id + "\tbuf=" + rec.BufferId + "\tmefVsCount=" + rec.MefVsCount +
                        "\tmefWpfCount=" + rec.MefWpfCount + "\tdteSeen=" + rec.DteSeenCount + "\tregBy=" + rec.RegisteredBy);
                }
                else
                {
                    SpikeLog.Write("view-closed", "view=" + id + "\t<no record>");
                }
            }
            catch (Exception ex)
            {
                Guard.Report("ViewClosed", ex);
            }
        }

        /// <summary>The frame usually is not wired up yet at creation time, so caption/moniker are probed a bit later.</summary>
        private static void ScheduleFrameProbe(IVsTextView adapter, int id)
        {
            // Fire-and-forget by design: the body catches everything and only logs.
#pragma warning disable VSSDK007
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await Task.Delay(750).ConfigureAwait(false);
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    ViewRegistry.TryFind(adapter, out var rec);
                    SpikeLog.Write("frame-probe",
                        "view=" + id + "\tclosed=" + (rec != null && rec.Closed ? "1" : "0") + "\t" + ViewProbe.DescribeFrame(adapter));
                }
                catch (Exception ex)
                {
                    Guard.Report("FrameProbe", ex);
                }
            });
#pragma warning restore VSSDK007
        }
    }

    /// <summary>Secondary data: the editor-level listener, to compare against the adapter-level one.</summary>
    [Export(typeof(IWpfTextViewCreationListener))]
    [ContentType("any")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    [TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]
    [TextViewRole(PredefinedTextViewRoles.Editable)]
    [TextViewRole(PredefinedTextViewRoles.Interactive)]
    [TextViewRole(PredefinedTextViewRoles.Analyzable)]
    [TextViewRole(PredefinedTextViewRoles.Structured)]
    [TextViewRole(PredefinedTextViewRoles.Zoomable)]
    [TextViewRole(PredefinedTextViewRoles.Debuggable)]
    [TextViewRole(PredefinedTextViewRoles.PreviewTextView)]
    [TextViewRole(PredefinedTextViewRoles.EmbeddedPeekTextView)]
    internal sealed class WpfViewListener : IWpfTextViewCreationListener
    {
        [Import] internal IVsEditorAdaptersFactoryService Adapters = null;

        public void TextViewCreated(IWpfTextView textView)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                var adapter = Adapters?.GetViewAdapter(textView);
                string detail;
                if (adapter != null)
                {
                    var rec = ViewRegistry.Get(adapter, textView.TextDataModel?.DocumentBuffer, out bool isNew);
                    rec.MefWpfCount++;
                    detail = "view=" + rec.Id + "\tbuf=" + rec.BufferId + "\tmefWpfCount=" + rec.MefWpfCount + "\tnewRecord=" + (isNew ? "1" : "0");
                }
                else
                {
                    detail = "view=<no adapter>\tbuf=" + ViewRegistry.BufferId(textView.TextDataModel?.DocumentBuffer);
                }
                SpikeLog.Write("mef-wpf-created",
                    detail + "\tct=" + (textView.TextBuffer?.ContentType?.TypeName ?? "<null>") + "\troles=" + ViewProbe.Roles(textView));
            }
            catch (Exception ex)
            {
                Guard.Report("TextViewCreated", ex);
            }
        }
    }

    internal static class Guard
    {
        public static void Report(string where, Exception ex)
        {
            try
            {
                SpikeLog.Write("error", where + "\t" + ex);
                ActivityLog.TryLogError("Spike.Attach", where + ": " + ex);
            }
            catch
            {
                // never throw into SSMS
            }
        }
    }
}
