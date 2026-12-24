using System;
using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Lexing;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>A dotted name; parts are unquoted and unescaped, "" for an empty part as in db..obj.</summary>
    public sealed class MultiPartName
    {
        /// <summary>Creates a name from its parts (left to right).</summary>
        /// <param name="parts">Parts.</param>
        public MultiPartName(IReadOnlyList<string> parts)
        {
            Parts = parts ?? throw new ArgumentNullException(nameof(parts));
        }

        /// <summary>Parts left to right.</summary>
        public IReadOnlyList<string> Parts { get; }

        /// <summary>Number of parts.</summary>
        public int Count => Parts.Count;

        /// <summary>The last part, or "" when there are none.</summary>
        public string Last => Parts.Count == 0 ? string.Empty : Parts[Parts.Count - 1];

        /// <summary>Parts joined with '.', bracketed when needed.</summary>
        public override string ToString()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Parts.Count; i++)
            {
                if (i > 0) sb.Append('.');
                AppendQuoted(sb, Parts[i]);
            }

            return sb.ToString();
        }

        private static void AppendQuoted(StringBuilder sb, string part)
        {
            if (part.Length == 0) return;
            if (IsRegularIdentifier(part))
            {
                sb.Append(part);
                return;
            }

            sb.Append('[');
            for (int i = 0; i < part.Length; i++)
            {
                char c = part[i];
                sb.Append(c);
                if (c == ']') sb.Append(']');
            }

            sb.Append(']');
        }

        private static bool IsRegularIdentifier(string s)
        {
            char first = s[0];
            if (!(char.IsLetter(first) || first == '_' || first == '#' || first == '@')) return false;
            for (int i = 1; i < s.Length; i++)
            {
                char c = s[i];
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '@' || c == '#' || c == '$')) return false;
            }

            return !(KeywordTable.TryGet(s.AsSpan(), out Keyword kw) && KeywordTable.IsReserved(kw));
        }
    }
}
