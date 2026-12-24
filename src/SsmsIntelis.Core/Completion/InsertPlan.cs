using System;
using System.Collections.Generic;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>A tab stop inside an <see cref="InsertPlan"/>.</summary>
    public readonly struct PlaceholderSpan
    {
        /// <summary>Creates a placeholder.</summary>
        /// <param name="start">Offset relative to the plan text.</param>
        /// <param name="length">Length of the placeholder text.</param>
        /// <param name="name">Placeholder name (empty when unnamed).</param>
        public PlaceholderSpan(int start, int length, string name)
        {
            Start = start;
            Length = length;
            Name = name ?? string.Empty;
        }

        /// <summary>Offset relative to the plan text.</summary>
        public int Start { get; }

        /// <summary>Length of the placeholder text.</summary>
        public int Length { get; }

        /// <summary>Placeholder name.</summary>
        public string Name { get; }

        /// <summary>End offset (exclusive).</summary>
        public int End => Start + Length;
    }

    /// <summary>Multi-line insertion with tab stops. Immutable.</summary>
    public sealed class InsertPlan
    {
        private static readonly PlaceholderSpan[] NoPlaceholders = new PlaceholderSpan[0];

        private InsertPlan(string text, PlaceholderSpan[] placeholders, int caretOffset, bool trusted)
        {
            Text = text;
            Placeholders = placeholders;
            CaretOffset = caretOffset;
        }

        /// <summary>Creates a plan; the text uses '\n' line breaks only.</summary>
        /// <param name="text">Text that replaces the item's replace span.</param>
        /// <param name="placeholders">Tab stops in order (ascending, non-overlapping, inside the text); null for none.</param>
        /// <param name="caretOffset">Final caret, 0..text length.</param>
        /// <exception cref="ArgumentException">A value is out of range, overlapping, or the text contains '\r'.</exception>
        public InsertPlan(string text, IReadOnlyList<PlaceholderSpan>? placeholders, int caretOffset)
        {
            if (text == null) throw new ArgumentException("Text is null.", nameof(text));
            if (text.IndexOf('\r') >= 0) throw new ArgumentException("Text must use '\\n' line breaks only.", nameof(text));
            if (caretOffset < 0 || caretOffset > text.Length) throw new ArgumentException("Caret offset is outside the text.", nameof(caretOffset));
            PlaceholderSpan[] copy = NoPlaceholders;
            if (placeholders != null && placeholders.Count > 0)
            {
                copy = new PlaceholderSpan[placeholders.Count];
                int prevEnd = 0;
                for (int i = 0; i < copy.Length; i++)
                {
                    PlaceholderSpan p = placeholders[i];
                    if (p.Start < 0 || p.Length < 0 || p.Start > text.Length - p.Length)
                    {
                        throw new ArgumentException("Placeholder " + i + " is outside the text.", nameof(placeholders));
                    }

                    if (p.Start < prevEnd) throw new ArgumentException("Placeholder " + i + " overlaps or precedes the previous one.", nameof(placeholders));
                    prevEnd = p.Start + p.Length;
                    copy[i] = p;
                }
            }

            Text = text;
            Placeholders = copy;
            CaretOffset = caretOffset;
        }

        /// <summary>Text that replaces the item's replace span; '\n' line breaks only.</summary>
        public string Text { get; }

        /// <summary>Tab stops in order; offsets relative to <see cref="Text"/>; ascending and non-overlapping.</summary>
        public IReadOnlyList<PlaceholderSpan> Placeholders { get; }

        /// <summary>Final caret, 0..Text.Length.</summary>
        public int CaretOffset { get; }

        /// <summary>Replaces every "\n" with <paramref name="newline"/> and shifts the offsets; returns this when it is "\n".</summary>
        /// <param name="newline">Line break of the target document.</param>
        public InsertPlan NormalizeNewlines(string newline)
        {
            if (string.IsNullOrEmpty(newline)) throw new ArgumentException("Newline is empty.", nameof(newline));
            if (newline.Length == 1 && newline[0] == '\n') return this;
            string text = Text;
            if (text.IndexOf('\n') < 0) return this;
            int extra = newline.Length - 1;
            var sb = new System.Text.StringBuilder(text.Length + 8);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\n') sb.Append(newline);
                else sb.Append(c);
            }

            var spans = new PlaceholderSpan[Placeholders.Count];
            for (int i = 0; i < spans.Length; i++)
            {
                PlaceholderSpan p = Placeholders[i];
                int start = p.Start + extra * CountNewlines(text, p.Start);
                int end = p.End + extra * CountNewlines(text, p.End);
                spans[i] = new PlaceholderSpan(start, end - start, p.Name);
            }

            int caret = CaretOffset + extra * CountNewlines(text, CaretOffset);
            return new InsertPlan(sb.ToString(), spans, caret, true);
        }

        private static int CountNewlines(string text, int upTo)
        {
            int n = 0;
            for (int i = 0; i < upTo; i++)
            {
                if (text[i] == '\n') n++;
            }

            return n;
        }
    }
}
