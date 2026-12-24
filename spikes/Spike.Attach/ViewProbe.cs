using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

namespace Spike.Attach
{
    /// <summary>In-memory probes of a view. UI thread only, no I/O.</summary>
    internal static class ViewProbe
    {
        // IVsUserData key for the buffer moniker (VSConstants.VsTextBufferUserDataGuid.VsBufferMoniker_guid).
        private static readonly Guid VsBufferMonikerGuid = new Guid("978A8E17-4DF8-432A-9623-D530A26452BC");

        public static string ContentTypeChain(IContentType ct)
        {
            if (ct == null) return "<null>";
            var sb = new StringBuilder();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<IContentType>();
            foreach (var b in ct.BaseTypes) queue.Enqueue(b);
            while (queue.Count > 0)
            {
                var t = queue.Dequeue();
                if (!seen.Add(t.TypeName)) continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(t.TypeName);
                foreach (var b in t.BaseTypes) queue.Enqueue(b);
            }
            return sb.ToString();
        }

        public static string Roles(ITextView view)
        {
            if (view == null) return "<null>";
            return string.Join(",", view.Roles);
        }

        public static IVsTextLines GetLines(IVsTextView adapter)
        {
            if (adapter == null) return null;
            return adapter.GetBuffer(out IVsTextLines lines) == VSConstants.S_OK ? lines : null;
        }

        public static string LanguageServiceId(IVsTextLines lines, out bool isSql)
        {
            isSql = false;
            if (lines == null) return "<no-buffer>";
            int hr = ((IVsTextBuffer)lines).GetLanguageServiceID(out Guid g);
            if (hr != VSConstants.S_OK) return "hr=0x" + hr.ToString("X8");
            isSql = g == ViewRegistry.SqlLanguageServiceGuid;
            return g.ToString("B");
        }

        public static string BufferMoniker(IVsTextLines lines)
        {
            try
            {
                if (lines is IVsUserData ud)
                {
                    Guid key = VsBufferMonikerGuid;
                    if (ud.GetData(ref key, out object v) == VSConstants.S_OK && v != null) return v.ToString();
                }
            }
            catch (Exception ex)
            {
                return "<err " + ex.GetType().Name + ">";
            }
            return "<none>";
        }

        public static string DocumentFilePath(ITextDocumentFactoryService docs, ITextBuffer buffer)
        {
            if (docs == null || buffer == null) return "<n/a>";
            return docs.TryGetTextDocument(buffer, out ITextDocument d) ? d.FilePath : "<none>";
        }

        /// <summary>Full description used by every view event line.</summary>
        public static string Describe(IVsTextView adapter, IWpfTextView view, ITextDocumentFactoryService docs)
        {
            var sb = new StringBuilder(512);
            var ct = view?.TextBuffer?.ContentType;
            var docBuffer = view?.TextDataModel?.DocumentBuffer;
            var docCt = docBuffer?.ContentType;
            var lines = GetLines(adapter);
            string ls = LanguageServiceId(lines, out bool lsIsSql);

            sb.Append("ct=").Append(ct?.TypeName ?? "<null>");
            sb.Append("\tbase=").Append(ContentTypeChain(ct));
            if (docCt != null && !ReferenceEquals(docCt, ct))
            {
                sb.Append("\tdocCt=").Append(docCt.TypeName);
                sb.Append("\tdocBase=").Append(ContentTypeChain(docCt));
            }
            sb.Append("\troles=").Append(Roles(view));
            sb.Append("\tls=").Append(ls);
            sb.Append("\tlsIsSql=").Append(lsIsSql ? "1" : "0");
            // Candidate predicates, logged so the recommendation can be read straight off the log.
            sb.Append("\tctIsOfSQL=").Append(ct != null && ct.IsOfType("SQL") ? "1" : "0");
            sb.Append("\tctNameEqSQL=").Append(ct != null && string.Equals(ct.TypeName, "SQL", StringComparison.Ordinal) ? "1" : "0");
            sb.Append("\thasPrimaryDocRole=").Append(view != null && view.Roles.Contains(PredefinedTextViewRoles.PrimaryDocument) ? "1" : "0");
            sb.Append("\tmoniker=").Append(BufferMoniker(lines));
            sb.Append("\ttextDoc=").Append(DocumentFilePath(docs, docBuffer));
            return sb.ToString();
        }

        /// <summary>
        /// Locates the window frame hosting this adapter by matching the frame's DocData buffer (or its code window views).
        /// Returns a description of the frame, or "frame=<not found>".
        /// </summary>
        public static string DescribeFrame(IVsTextView adapter)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var lines = GetLines(adapter);
            var shell = Package.GetGlobalService(typeof(SVsUIShell)) as IVsUIShell;
            if (shell == null) return "frame=<no IVsUIShell>";

            string r = SearchFrames(shell, adapter, lines, tool: false);
            if (r != null) return r;
            r = SearchFrames(shell, adapter, lines, tool: true);
            return r ?? "frame=<not found>";
        }

        private static string SearchFrames(IVsUIShell shell, IVsTextView adapter, IVsTextLines lines, bool tool)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            IEnumWindowFrames en;
            int hr = tool ? shell.GetToolWindowEnum(out en) : shell.GetDocumentWindowEnum(out en);
            if (hr != VSConstants.S_OK || en == null) return null;

            var frames = new IVsWindowFrame[1];
            while (en.Next(1, frames, out uint fetched) == VSConstants.S_OK && fetched == 1)
            {
                var frame = frames[0];
                if (frame == null) continue;

                string match = MatchFrame(frame, adapter, lines);
                if (match == null) continue;

                var sb = new StringBuilder();
                sb.Append("frameKind=").Append(tool ? "tool" : "document");
                sb.Append("\tmatch=").Append(match);
                sb.Append("\tcaption=").Append(Prop(frame, (int)__VSFPROPID.VSFPROPID_Caption));
                sb.Append("\teditorCaption=").Append(Prop(frame, (int)__VSFPROPID.VSFPROPID_EditorCaption));
                sb.Append("\tmkDocument=").Append(Prop(frame, (int)__VSFPROPID.VSFPROPID_pszMkDocument));
                sb.Append("\tframeMode=").Append(Prop(frame, (int)__VSFPROPID.VSFPROPID_FrameMode));
                sb.Append("\tdocViewType=").Append(TypeName(frame, (int)__VSFPROPID.VSFPROPID_DocView));
                sb.Append("\tdocDataType=").Append(TypeName(frame, (int)__VSFPROPID.VSFPROPID_DocData));
                return sb.ToString();
            }
            return null;
        }

        /// <summary>Returns how the frame matched (codewindow-primary/secondary, docdata-buffer), or null.</summary>
        public static string MatchFrame(IVsWindowFrame frame, IVsTextView adapter, IVsTextLines lines)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (frame.GetProperty((int)__VSFPROPID.VSFPROPID_DocView, out object docView) == VSConstants.S_OK)
            {
                if (ReferenceEquals(docView, adapter)) return "docview-is-view";
                if (docView is IVsCodeWindow cw)
                {
                    if (cw.GetPrimaryView(out IVsTextView p) == VSConstants.S_OK && ReferenceEquals(p, adapter)) return "codewindow-primary";
                    if (cw.GetSecondaryView(out IVsTextView s) == VSConstants.S_OK && ReferenceEquals(s, adapter)) return "codewindow-secondary";
                }
            }
            if (lines != null && frame.GetProperty((int)__VSFPROPID.VSFPROPID_DocData, out object docData) == VSConstants.S_OK)
            {
                if (ReferenceEquals(docData, lines)) return "docdata-buffer";
                if (docData is IVsTextBufferProvider bp && bp.GetTextBuffer(out IVsTextLines l2) == VSConstants.S_OK && ReferenceEquals(l2, lines))
                    return "docdata-bufferprovider";
            }
            return null;
        }

        private static string Prop(IVsWindowFrame frame, int id)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                return frame.GetProperty(id, out object v) == VSConstants.S_OK ? (v?.ToString() ?? "<null>") : "<n/a>";
            }
            catch (Exception ex)
            {
                return "<err " + ex.GetType().Name + ">";
            }
        }

        private static string TypeName(IVsWindowFrame frame, int id)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                return frame.GetProperty(id, out object v) == VSConstants.S_OK ? (v?.GetType().FullName ?? "<null>") : "<n/a>";
            }
            catch (Exception ex)
            {
                return "<err " + ex.GetType().Name + ">";
            }
        }
    }
}
