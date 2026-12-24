using System;
using System.Collections.Generic;

namespace SsmsIntelis.Metadata.Loading
{
    /// <summary>
    /// Tolerant scanner for the header of a T-SQL procedure or function definition. It reports which declared parameters carry
    /// a <c>= default</c>, because sys.parameters.has_default_value is always 0 for T-SQL modules. Never throws.
    /// </summary>
    public static class ParameterHeaderParser
    {
        /// <summary>Maximum definition prefix the loader fetches; parameters declared beyond it fall back to has_default_value.</summary>
        public const int HeaderChars = 8000;

        /// <summary>Parameter name (with @, case-insensitive) to "declares a default". Null when the header cannot be parsed.</summary>
        public static Dictionary<string, bool>? Parse(string? header)
        {
            try { return ParseCore(header); }
            catch (Exception) { return null; }
        }

        private static Dictionary<string, bool>? ParseCore(string? s)
        {
            if (s == null || s.Length == 0) return null;
            var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            int i = 0, depth = 0, baseDepth = -1;
            bool expectName = true;
            string? cur = null;
            bool prevWasParamName = false;
            while (true)
            {
                if (!Next(s, ref i, out char kind, out string word)) break; // EOF
                if (kind == 'x') return null; // unterminated literal, comment or identifier: header was cut or malformed
                bool afterName = prevWasParamName;
                prevWasParamName = false;
                if (afterName && kind == 'w' && Is(word, "AS")) continue; // optional AS in "@p AS int"
                if (kind == '(') { depth++; continue; }
                if (kind == ')')
                {
                    depth--;
                    if (baseDepth >= 0 && depth < baseDepth) return result; // function parameter list closed
                    if (depth < 0) return null;
                    continue;
                }
                if (kind == 'w' && depth == 0 && (Is(word, "AS") || Is(word, "WITH") || Is(word, "RETURNS")) && (baseDepth <= 0))
                    return result; // procedure parameter list ended (or there were none)
                if (kind == 'w' && depth == 0 && baseDepth == 1 && Is(word, "RETURNS")) return result;
                if (kind == '@')
                {
                    if (baseDepth < 0)
                    {
                        baseDepth = depth;
                        if (depth > 1) return null;
                    }
                    if (depth == baseDepth && expectName)
                    {
                        cur = word;
                        result[cur] = false;
                        expectName = false;
                        prevWasParamName = true;
                    }
                    continue;
                }
                if (baseDepth < 0 || depth != baseDepth) continue;
                if (kind == ',') expectName = true;
                else if (kind == '=' && cur != null) result[cur] = true;
            }
            // Ran out of text before the list ended: the last parameter may have been cut before its default.
            if (cur != null) result.Remove(cur);
            return baseDepth < 0 ? null : result;
        }

        private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static bool WordChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '#' || c == '$';

        // kind: 'w' word, '@' parameter (word = "@name"), '(' ')' ',' '=' punctuation, 'o' other (literal, identifier, operator), 'x' unterminated.
        private static bool Next(string s, ref int i, out char kind, out string word)
        {
            word = string.Empty; kind = 'o';
            int n = s.Length;
            while (true)
            {
                while (i < n && char.IsWhiteSpace(s[i])) i++;
                if (i >= n) return false;
                char c = s[i];
                if (c == '-' && i + 1 < n && s[i + 1] == '-')
                {
                    while (i < n && s[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < n && s[i + 1] == '*')
                {
                    int nest = 1; i += 2;
                    while (i < n && nest > 0)
                    {
                        if (s[i] == '/' && i + 1 < n && s[i + 1] == '*') { nest++; i += 2; }
                        else if (s[i] == '*' && i + 1 < n && s[i + 1] == '/') { nest--; i += 2; }
                        else i++;
                    }
                    if (nest > 0) { kind = 'x'; return true; }
                    continue;
                }
                if (c == '\'' || c == '"' || c == '[')
                {
                    char close = c == '[' ? ']' : c;
                    i++;
                    while (true)
                    {
                        if (i >= n) { kind = 'x'; return true; }
                        if (s[i] == close)
                        {
                            if (i + 1 < n && s[i + 1] == close) { i += 2; continue; }
                            i++; break;
                        }
                        i++;
                    }
                    return true;
                }
                if (c == '@')
                {
                    int st = i; i++;
                    while (i < n && (WordChar(s[i]) || s[i] == '@')) i++;
                    if (i - st == 1 || (i - st > 1 && s[st + 1] == '@')) { kind = 'o'; return true; } // bare @ or @@system_variable
                    kind = '@'; word = s.Substring(st, i - st); return true;
                }
                if (WordChar(c))
                {
                    int st = i;
                    while (i < n && WordChar(s[i])) i++;
                    kind = 'w'; word = s.Substring(st, i - st); return true;
                }
                i++;
                kind = c == '(' || c == ')' || c == ',' || c == '=' ? c : 'o';
                return true;
            }
        }
    }
}


