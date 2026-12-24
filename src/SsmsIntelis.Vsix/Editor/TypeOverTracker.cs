using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.Text;
using SsmsIntelis.Host.Editing;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Editor
{
    /// <summary>
    /// Per-view tracking of the ")" our function commits auto-inserted (SSMS-004 decision 2026-12-23). The decision is Host's
    /// <see cref="TypeOverRules"/>; this class only keeps the tracking point/span. Nested commits ("COUNT(ISNULL(|))") keep one entry
    /// each. UI thread only.
    /// </summary>
    internal sealed class TypeOverTracker
    {
        private const int MaxEntries = 8;

        private sealed class Entry
        {
            public ITrackingPoint Inner;
            public ITrackingSpan Close;
        }

        private readonly List<Entry> _entries = new List<Entry>();

        public bool HasEntries => _entries.Count > 0;

        /// <summary>Tracks the ")" at <paramref name="closeStart"/> (the caret sits just before it, after the "(").</summary>
        public void Add(ITextSnapshot snapshot, int closeStart)
        {
            if (closeStart < 0 || closeStart >= snapshot.Length) return;
            if (_entries.Count >= MaxEntries) _entries.RemoveAt(0);
            _entries.Add(new Entry
            {
                // Text typed at the inner point goes after it (Negative); text typed before ")" does not join its span (EdgeExclusive).
                Inner = snapshot.CreateTrackingPoint(closeStart, PointTrackingMode.Negative),
                Close = snapshot.CreateTrackingSpan(closeStart, 1, SpanTrackingMode.EdgeExclusive),
            });
        }

        /// <summary>
        /// Typed <paramref name="ch"/> at <paramref name="caret"/>: when Host says type-over, returns the position after the tracked
        /// ")" (the entry is consumed). Stale entries (")" gone or changed, caret left the parentheses) are dropped.
        /// </summary>
        public int? TryTypeOver(char ch, SnapshotPoint caret)
        {
            try
            {
                ITextSnapshot snap = caret.Snapshot;
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    Entry e = _entries[i];
                    if (e.Close.TextBuffer != snap.TextBuffer) { _entries.RemoveAt(i); continue; }
                    Span close = e.Close.GetSpan(snap).Span;
                    int inner = e.Inner.GetPosition(snap);
                    char closeChar = close.Length > 0 ? snap[close.Start] : '\0';
                    if (TypeOverRules.TypeOver(ch, caret.Position, inner, close.Start, close.Length, closeChar))
                    {
                        _entries.RemoveAt(i);
                        return close.End;
                    }

                    if (!TypeOverRules.KeepTracking(caret.Position, inner, close.Start, close.Length, closeChar)) _entries.RemoveAt(i);
                }
            }
            catch (Exception ex)
            {
                Log.Error("TypeOverTracker.TryTypeOver", ex);
                _entries.Clear();
            }

            return null;
        }

        public void Clear() => _entries.Clear();
    }
}
