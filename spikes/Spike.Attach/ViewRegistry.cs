using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.TextManager.Interop;

namespace Spike.Attach
{
    /// <summary>Per-view bookkeeping. All mutation happens on the UI thread.</summary>
    internal sealed class ViewRecord
    {
        public int Id;
        public int BufferId;
        public int MefVsCount;      // IVsTextViewCreationListener.VsTextViewCreated calls for this adapter
        public int MefWpfCount;     // IWpfTextViewCreationListener.TextViewCreated calls for the matching IWpfTextView
        public int DteSeenCount;    // WindowActivated resolved to this adapter
        public string RegisteredBy; // null | "mef" | "dte"  (the simulated "registered-view set")
        public bool Closed;
    }

    /// <summary>
    /// The simulated registered-view set of §5.2. Keys are the adapter objects themselves (reference identity),
    /// held weakly so closed views are collected.
    /// </summary>
    internal static class ViewRegistry
    {
        public const string SqlLanguageServiceGuidString = "c4d96929-a9b0-42cc-b3e0-adac0435d7f2";
        public static readonly Guid SqlLanguageServiceGuid = new Guid(SqlLanguageServiceGuidString);

        private static readonly ConditionalWeakTable<IVsTextView, ViewRecord> Views = new ConditionalWeakTable<IVsTextView, ViewRecord>();
        private static readonly ConditionalWeakTable<ITextBuffer, object> Buffers = new ConditionalWeakTable<ITextBuffer, object>();
        private static int _nextViewId;
        private static int _nextBufferId;

        public static ViewRecord Get(IVsTextView adapter, ITextBuffer documentBuffer, out bool isNew)
        {
            bool created = false;
            var rec = Views.GetValue(adapter, _ =>
            {
                created = true;
                return new ViewRecord { Id = Interlocked.Increment(ref _nextViewId) };
            });
            if (rec.BufferId == 0 && documentBuffer != null)
            {
                rec.BufferId = BufferId(documentBuffer);
            }
            isNew = created;
            return rec;
        }

        public static bool TryFind(IVsTextView adapter, out ViewRecord rec)
        {
            return Views.TryGetValue(adapter, out rec);
        }

        public static int BufferId(ITextBuffer buffer)
        {
            if (buffer == null) return 0;
            return (int)Buffers.GetValue(buffer, _ => Interlocked.Increment(ref _nextBufferId));
        }
    }
}
