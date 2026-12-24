using System;
using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Snippets
{
    /// <summary>Turns a snippet body into an <see cref="InsertPlan"/> (phase4.md section 5).</summary>
    public static class SnippetExpander
    {
        /// <summary>
        /// Builds the plan. Body placeholders: <c>$CURSOR$</c> (final caret, first occurrence), <c>$SELECTEDTEXT$</c> (empty),
        /// <c>$DATE$ $TIME$ $USER$ $MACHINE$ $DBNAME$</c> (from <paramref name="variables"/>, empty when null),
        /// <c>$name$</c> / <c>$name:default$</c> (tab stop; a later same-name one repeats the first default, no stop),
        /// <c>$$</c> is a dollar sign, any other dollar is literal. Line breaks become "\n" and every line after the first
        /// starts with <paramref name="lineIndent"/>.
        /// </summary>
        /// <param name="snippet">The snippet.</param>
        /// <param name="lineIndent">Leading whitespace of the caret's line (may be empty or null).</param>
        /// <param name="variables">Resolves DATE, TIME, USER, MACHINE, DBNAME; null gives "".</param>
        public static InsertPlan Build(Snippet snippet, string? lineIndent, Func<string, string>? variables)
        {
            string body = snippet.Body;
            string indent = lineIndent ?? string.Empty;
            var sb = new StringBuilder(body.Length + 16);
            List<PlaceholderSpan>? stops = null;
            List<string>? seenNames = null;
            List<string>? seenDefaults = null;
            int caret = -1;
            int i = 0;
            while (i < body.Length)
            {
                char c = body[i];
                if (c == '\r')
                {
                    i++;
                    if (i < body.Length && body[i] == '\n') i++;
                    AppendNewline(sb, indent);
                    continue;
                }

                if (c == '\n')
                {
                    i++;
                    AppendNewline(sb, indent);
                    continue;
                }

                if (c != '$')
                {
                    sb.Append(c);
                    i++;
                    continue;
                }

                if (i + 1 < body.Length && body[i + 1] == '$')
                {
                    sb.Append('$');
                    i += 2;
                    continue;
                }

                // Try a token: $name$ or $name:default$.
                int p = i + 1;
                if (p < body.Length && IsIdentStart(body[p]))
                {
                    int nameStart = p;
                    p++;
                    while (p < body.Length && IsIdentPart(body[p])) p++;
                    int nameEnd = p;
                    if (p < body.Length && body[p] == '$')
                    {
                        string name = body.Substring(nameStart, nameEnd - nameStart);
                        i = p + 1;
                        if (IsReserved(name))
                        {
                            AppendReserved(sb, name, indent, variables, ref caret);
                            continue;
                        }

                        AppendCustom(sb, name, string.Empty, false, indent, ref stops, ref seenNames, ref seenDefaults);
                        continue;
                    }

                    if (p < body.Length && body[p] == ':')
                    {
                        int defStart = p + 1;
                        int q = defStart;
                        while (q < body.Length && body[q] != '$') q++;
                        if (q < body.Length)
                        {
                            string name = body.Substring(nameStart, nameEnd - nameStart);
                            string def = body.Substring(defStart, q - defStart);
                            i = q + 1;
                            AppendCustom(sb, name, def, true, indent, ref stops, ref seenNames, ref seenDefaults);
                            continue;
                        }
                    }
                }

                sb.Append('$');
                i++;
            }

            string text = sb.ToString();
            if (caret < 0 || caret > text.Length) caret = text.Length;
            return new InsertPlan(text, stops, caret);
        }

        private static void AppendNewline(StringBuilder sb, string indent)
        {
            sb.Append('\n');
            sb.Append(indent);
        }

        /// <summary>Appends text, normalizing line breaks and indenting lines after the first.</summary>
        private static void AppendText(StringBuilder sb, string text, string indent)
        {
            for (int k = 0; k < text.Length; k++)
            {
                char c = text[k];
                if (c == '\r')
                {
                    if (k + 1 < text.Length && text[k + 1] == '\n') k++;
                    AppendNewline(sb, indent);
                }
                else if (c == '\n')
                {
                    AppendNewline(sb, indent);
                }
                else
                {
                    sb.Append(c);
                }
            }
        }

        private static bool IsIdentStart(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_';

        private static bool IsIdentPart(char c) => IsIdentStart(c) || (c >= '0' && c <= '9');

        private static bool IsReserved(string name)
        {
            return string.Equals(name, "CURSOR", StringComparison.Ordinal)
                || string.Equals(name, "SELECTEDTEXT", StringComparison.Ordinal)
                || string.Equals(name, "DATE", StringComparison.Ordinal)
                || string.Equals(name, "TIME", StringComparison.Ordinal)
                || string.Equals(name, "USER", StringComparison.Ordinal)
                || string.Equals(name, "MACHINE", StringComparison.Ordinal)
                || string.Equals(name, "DBNAME", StringComparison.Ordinal);
        }

        private static void AppendReserved(StringBuilder sb, string name, string indent, Func<string, string>? variables, ref int caret)
        {
            if (string.Equals(name, "CURSOR", StringComparison.Ordinal))
            {
                if (caret < 0) caret = sb.Length;
                return;
            }

            if (string.Equals(name, "SELECTEDTEXT", StringComparison.Ordinal) || variables == null) return;
            string? value = null;
            try
            {
                value = variables(name);
            }
            catch (Exception)
            {
                // A faulty variable provider yields "".
            }

            if (!string.IsNullOrEmpty(value)) AppendText(sb, value!, indent);
        }

        private static void AppendCustom(
            StringBuilder sb,
            string name,
            string def,
            bool hasDefault,
            string indent,
            ref List<PlaceholderSpan>? stops,
            ref List<string>? seenNames,
            ref List<string>? seenDefaults)
        {
            if (seenNames != null)
            {
                for (int k = 0; k < seenNames.Count; k++)
                {
                    if (string.Equals(seenNames[k], name, StringComparison.OrdinalIgnoreCase))
                    {
                        AppendText(sb, seenDefaults![k], indent);
                        return;
                    }
                }
            }

            int start = sb.Length;
            AppendText(sb, hasDefault ? def : string.Empty, indent);
            int length = sb.Length - start;
            if (stops == null)
            {
                stops = new List<PlaceholderSpan>();
                seenNames = new List<string>();
                seenDefaults = new List<string>();
            }

            stops.Add(new PlaceholderSpan(start, length, name));
            seenNames!.Add(name);
            seenDefaults!.Add(hasDefault ? def : string.Empty);
        }
    }
}
