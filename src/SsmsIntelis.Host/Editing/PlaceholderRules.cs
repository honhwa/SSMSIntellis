using System;
using System.Collections.Generic;

namespace SsmsIntelis.Host.Editing
{
    /// <summary>A half-open text range [Start, End) in document offsets.</summary>
    public readonly struct TextRange
    {
        /// <summary>Creates a range; a negative length is clamped to 0.</summary>
        public TextRange(int start, int end)
        {
            Start = start;
            End = end < start ? start : end;
        }

        /// <summary>First offset.</summary>
        public int Start { get; }
        /// <summary>Offset after the last character.</summary>
        public int End { get; }
        /// <summary>Length.</summary>
        public int Length => End - Start;
    }

    /// <summary>
    /// Pure rules the Vsix placeholder/commit adapters execute (phase4 §6, D-029.3, GATE-004 C9: no decisions in the Vsix).
    /// </summary>
    public static class PlaceholderRules
    {
        /// <summary>
        /// The text a committed item replaces. Items with an insert plan and Tab-only items (snippets, <c>*</c> expansion) were built
        /// against the engine's ReplaceSpan, which may start before the host's applicable (word) span (the <c>*</c> or <c>x.*</c> is
        /// not a word): use the union of both. Every other item keeps the applicable span (Phase 3 behaviour).
        /// </summary>
        /// <param name="applicable">The host session's applicable span (identifier characters typed so far).</param>
        /// <param name="engine">The engine ReplaceSpan mapped to the current text, or null when unknown.</param>
        /// <param name="hasPlan">The item has an insert plan.</param>
        /// <param name="commitTabOnly">The item is Tab-only.</param>
        public static TextRange CommitRange(TextRange applicable, TextRange? engine, bool hasPlan, bool commitTabOnly)
        {
            if (!(hasPlan || commitTabOnly) || !engine.HasValue) return applicable;
            TextRange e = engine.Value;
            // A stale engine span that no longer touches the typed word is ignored.
            if (e.End < applicable.Start || e.Start > applicable.End) return applicable;
            return new TextRange(Math.Min(e.Start, applicable.Start), Math.Max(e.End, applicable.End));
        }

        /// <summary>
        /// Whether the placeholder adapter takes a key. Only while a placeholder session is active and our list is closed (the
        /// list gets keys first, D-012 extended by D-029.3). Tab is never taken while a Copilot ghost-text suggestion is visible
        /// (Tab accepts it). Disabled (P-22) never takes anything.
        /// </summary>
        public static bool TakesKey(SessionKey key, bool enabled, bool sessionActive, bool listOpen, bool ghostTextVisible)
        {
            if (!enabled || !sessionActive || listOpen) return false;
            if (key == SessionKey.Tab && ghostTextVisible) return false;
            return true;
        }

        /// <summary>
        /// Whether the caret is still inside the session: inside or at an edge of any stop, or at the final caret point. When false
        /// the host calls <see cref="PlaceholderSession.CaretLeft"/>.
        /// </summary>
        /// <param name="caret">Caret offset.</param>
        /// <param name="stops">Current stop ranges (tracked, edge-inclusive).</param>
        /// <param name="finalCaret">Current final caret offset.</param>
        public static bool CaretInside(int caret, IReadOnlyList<TextRange> stops, int finalCaret)
        {
            if (caret == finalCaret) return true;
            if (stops == null) return false;
            for (int i = 0; i < stops.Count; i++)
                if (caret >= stops[i].Start && caret <= stops[i].End) return true;
            return false;
        }

        /// <summary>
        /// Line break for expansion text: the break of the line at the insertion point, else of the line above, else CRLF (SSMS
        /// default). Only "\r\n", "\n" and "\r" are accepted; anything else (e.g. U+2028) falls back.
        /// </summary>
        public static string LineBreak(string? currentLineBreak, string? previousLineBreak)
        {
            if (IsBreak(currentLineBreak)) return currentLineBreak!;
            if (IsBreak(previousLineBreak)) return previousLineBreak!;
            return "\r\n";
        }

        private static bool IsBreak(string? s) => s == "\r\n" || s == "\n" || s == "\r";
    }
}
