using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

// VSTHRD010: every COM call below is behind ThreadHelper.CheckAccess().
#pragma warning disable VSTHRD010

namespace Spike.AsyncCompletion
{
    /// <summary>
    /// PROVISIONAL predicate (SPIKE-001 / G-2 not accepted; authorized by the main session).
    /// MEF parts are registered for [ContentType("any")] because the SQL content type name is unknown. The only thing that
    /// decides "this is a T-SQL buffer" is <see cref="IsSqlBuffer"/>: the legacy LS GUID of the buffer adapter equals
    /// {c4d96929-a9b0-42cc-b3e0-adac0435d7f2} (Guid value equality = ordinal). Swap in the SPIKE-001 result here only.
    /// </summary>
    internal static class SqlBufferPredicate
    {
        /// <summary>RadLangSvc.pkgdef: Languages\Language Services\SQL.</summary>
        public static readonly Guid SqlLanguageServiceGuid = new Guid("c4d96929-a9b0-42cc-b3e0-adac0435d7f2");

        public const string Name = "provisional-ls-guid-c4d96929+ct-any";

        private static readonly object PositiveKey = new object();
        private static readonly ConcurrentDictionary<string, byte> RejectedContentTypes = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
        private static int _firstSqlLogged;

        /// <summary>
        /// True only for buffers whose legacy language service is the SQL LS. Positive results are cached on the buffer
        /// (the LS GUID of a buffer does not change back). Negative results are not cached: the LS can be assigned after
        /// view creation. Off the UI thread only the cached positive answer is used (no COM call).
        /// </summary>
        public static bool IsSqlBuffer(IVsEditorAdaptersFactoryService adapters, ITextBuffer buffer, string caller)
        {
            if (buffer == null) return false;
            if (buffer.Properties.ContainsProperty(PositiveKey)) return true;
            if (adapters == null || !ThreadHelper.CheckAccess())
            {
                Reject(buffer, caller, adapters == null ? "no-adapters" : "not-ui-thread");
                return false;
            }

            var vsBuffer = adapters.GetBufferAdapter(buffer);
            if (vsBuffer == null)
            {
                Reject(buffer, caller, "no-buffer-adapter");
                return false;
            }

            int hr = vsBuffer.GetLanguageServiceID(out Guid ls);
            if (hr != VSConstants.S_OK || ls != SqlLanguageServiceGuid)
            {
                Reject(buffer, caller, hr == VSConstants.S_OK ? ls.ToString("B") : "hr=0x" + hr.ToString("X8"));
                return false;
            }

            buffer.Properties[PositiveKey] = true;
            if (Interlocked.CompareExchange(ref _firstSqlLogged, 1, 0) == 0)
            {
                SpikeLog.Write("first-sql-buffer",
                    "caller=" + caller + "\tpred=" + Name + "\tls=" + ls.ToString("B") +
                    "\tct=" + buffer.ContentType.TypeName + "\tbaseChain=" + DescribeBases(buffer.ContentType));
            }

            return true;
        }

        /// <summary>Convenience for view-based providers: checks the view's top buffer.</summary>
        public static bool IsSqlView(IVsEditorAdaptersFactoryService adapters, ITextView view, string caller)
            => view != null && IsSqlBuffer(adapters, view.TextBuffer, caller);

        private static void Reject(ITextBuffer buffer, string caller, string why)
        {
            string ct = buffer.ContentType?.TypeName ?? "<null>";
            if (RejectedContentTypes.TryAdd(caller + "|" + ct + "|" + why, 0))
                SpikeLog.Write("not-sql-first", "caller=" + caller + "\tct=" + ct + "\twhy=" + why);
        }

        /// <summary>Content type and all base types, breadth first, e.g. "SQL&lt;code&lt;text&lt;any".</summary>
        public static string DescribeBases(IContentType ct)
        {
            if (ct == null) return "<null>";
            var sb = new StringBuilder();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<IContentType>();
            queue.Enqueue(ct);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (!seen.Add(c.TypeName)) continue;
                if (sb.Length > 0) sb.Append('<');
                sb.Append(c.TypeName);
                foreach (var b in c.BaseTypes) queue.Enqueue(b);
            }

            return sb.ToString();
        }
    }
}
