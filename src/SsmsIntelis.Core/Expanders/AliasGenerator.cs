using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>E1: table alias from an object name (phase4.md section 4). Culture-free (P-13); one string allocation per item.</summary>
    internal static class AliasGenerator
    {
        private const int AliasStack = 128;
        private const int TextStack = 256;
        private const int Spare = 16;

        /// <summary>Builds the alias for <paramref name="name"/>, made unique against the reserved words and <paramref name="used"/>.</summary>
        /// <param name="schema">Schema of the object, or null (for the Custom map key "schema.name").</param>
        /// <param name="name">Object name.</param>
        /// <param name="options">Alias options.</param>
        /// <param name="used">Exposed names already in the statement.</param>
        public static string Generate(string? schema, string name, AliasOptions options, List<string>? used)
        {
            string? custom = LookupCustom(schema, name, options);
            int cap = (custom != null ? custom.Length : name.Length) + Spare;
            Span<char> alias = cap <= AliasStack ? stackalloc char[AliasStack] : new char[cap];
            int n = Fill(alias, custom, schema, name, options);
            n = DropKeywordPrefix(alias, n, custom == null && options.SchemaPrefix && SchemaInitial(schema) != '\0');
            n = MakeUnique(alias, n, used);
            return alias.Slice(0, n).ToString();
        }

        /// <summary>Returns <paramref name="insert"/> followed by " alias" (or " AS alias"), built with a single allocation.</summary>
        /// <param name="insert">The plain insert text.</param>
        /// <param name="schema">Schema of the object, or null.</param>
        /// <param name="name">Object name.</param>
        /// <param name="options">Alias options.</param>
        /// <param name="used">Exposed names already in the statement.</param>
        public static unsafe string Compose(string insert, string? schema, string name, AliasOptions options, List<string>? used)
        {
            string? custom = LookupCustom(schema, name, options);
            int cap = (custom != null ? custom.Length : name.Length) + Spare;
            Span<char> alias = cap <= AliasStack ? stackalloc char[AliasStack] : new char[cap];
            int n = Fill(alias, custom, schema, name, options);
            n = DropKeywordPrefix(alias, n, custom == null && options.SchemaPrefix && SchemaInitial(schema) != '\0');
            n = MakeUnique(alias, n, used);

            string sep = options.IncludeAs ? " AS " : " ";
            int total = insert.Length + sep.Length + n;
            Span<char> text = total <= TextStack ? stackalloc char[TextStack] : new char[total];
            insert.AsSpan().CopyTo(text);
            sep.AsSpan().CopyTo(text.Slice(insert.Length));
            alias.Slice(0, n).CopyTo(text.Slice(insert.Length + sep.Length));
            fixed (char* p = text)
            {
                return new string(p, 0, total);
            }
        }

        /// <summary>The algorithm without the Custom map and without uniqueness.</summary>
        /// <param name="name">Object name.</param>
        /// <param name="prefixes">Ignored prefixes.</param>
        public static string Derive(ReadOnlySpan<char> name, IReadOnlyList<string>? prefixes)
        {
            Span<char> buf = name.Length + 1 <= AliasStack ? stackalloc char[AliasStack] : new char[name.Length + 1];
            int n = DeriveInto(buf, name, prefixes);
            return buf.Slice(0, n).ToString();
        }

        private static int Fill(Span<char> alias, string? custom, string? schema, string name, AliasOptions options)
        {
            if (custom != null)
            {
                custom.AsSpan().CopyTo(alias);
                return custom.Length;
            }

            // Schema prefix: Approved.[PaymentGroup.Item] → apgi, MiddleLayer.[PaymentGroup.Item] → mpgi. Capacity: name.Length + Spare.
            int p = 0;
            char initial = options.SchemaPrefix ? SchemaInitial(schema) : '\0';
            if (initial != '\0') alias[p++] = initial;
            int n = p + DeriveInto(alias.Slice(p), name.AsSpan(), options.IgnorePrefixes);
            if (options.Case == AliasCase.Upper)
            {
                for (int i = 0; i < n; i++) alias[i] = char.ToUpperInvariant(alias[i]);
            }

            return n;
        }

        // Approved.State gives "as", a reserved word: use the alias without the schema initial ("s") before numbering.
        private static int DropKeywordPrefix(Span<char> alias, int n, bool prefixed)
        {
            if (!prefixed || n < 2 || !IsReserved(alias.Slice(0, n)) || IsReserved(alias.Slice(1, n - 1))) return n;
            alias.Slice(1, n - 1).CopyTo(alias);
            return n - 1;
        }

        private static bool IsReserved(ReadOnlySpan<char> alias) => KeywordTable.TryGet(alias, out Keyword kw) && KeywordTable.IsReserved(kw);

        // First letter of the schema, lower case; '\0' for no schema, dbo, or a schema without letters.
        private static char SchemaInitial(string? schema)
        {
            if (string.IsNullOrEmpty(schema) || string.Equals(schema, "dbo", StringComparison.OrdinalIgnoreCase)) return '\0';
            for (int i = 0; i < schema!.Length; i++)
            {
                if (char.IsLetter(schema[i])) return char.ToLowerInvariant(schema[i]);
            }

            return '\0';
        }

        private static string? LookupCustom(string? schema, string name, AliasOptions options)
        {
            IReadOnlyDictionary<string, string> map = options.Custom;
            if (map == null || map.Count == 0) return null;
            if (!string.IsNullOrEmpty(schema) && map.TryGetValue(schema + "." + name, out string? v) && !string.IsNullOrEmpty(v)) return v;
            if (map.TryGetValue(name, out v) && !string.IsNullOrEmpty(v)) return v;
            return null;
        }

        // Writes at most name.Length characters (at least 1) into dest and returns the count.
        private static int DeriveInto(Span<char> dest, ReadOnlySpan<char> name, IReadOnlyList<string>? prefixes)
        {
            int i = 0;
            while (i < name.Length && (name[i] == '#' || name[i] == '@')) i++;
            ReadOnlySpan<char> s = name.Slice(i);
            if (prefixes != null)
            {
                for (int p = 0; p < prefixes.Count; p++)
                {
                    string prefix = prefixes[p];
                    if (string.IsNullOrEmpty(prefix) || prefix.Length >= s.Length) continue;
                    if (s.Slice(0, prefix.Length).Equals(prefix.AsSpan(), StringComparison.OrdinalIgnoreCase))
                    {
                        s = s.Slice(prefix.Length);
                        break;
                    }
                }
            }

            int lead = 0;
            while (lead < s.Length && (s[lead] == '_' || s[lead] == '-')) lead++;
            s = s.Slice(lead);

            int n = 0;
            bool wordStart = true;
            for (int k = 0; k < s.Length; k++)
            {
                char c = s[k];
                if (c == '_' || c == '-' || c == '.' || c == ' ')
                {
                    wordStart = true;
                    continue;
                }

                if (!wordStart && k > 0 && char.IsUpper(c))
                {
                    char prev = s[k - 1];
                    if (!char.IsUpper(prev))
                    {
                        wordStart = true;
                    }
                    else if (k + 1 < s.Length && char.IsLower(s[k + 1]))
                    {
                        wordStart = true;
                    }
                }

                if (wordStart)
                {
                    wordStart = false;
                    if (char.IsLetter(c)) dest[n++] = char.ToLowerInvariant(c);
                }
            }

            if (n == 0)
            {
                dest[0] = 't';
                n = 1;
            }

            return n;
        }

        // buf has at least Spare free characters after n.
        private static int MakeUnique(Span<char> buf, int n, List<string>? used)
        {
            if (!Conflicts(buf.Slice(0, n), used)) return n;
            for (int i = 1; i < 10000; i++)
            {
                int len = n;
                int digits = i < 10 ? 1 : i < 100 ? 2 : i < 1000 ? 3 : 4;
                int v = i;
                for (int d = digits - 1; d >= 0; d--)
                {
                    buf[n + d] = (char)('0' + (v % 10));
                    v /= 10;
                }

                len = n + digits;
                if (!Conflicts(buf.Slice(0, len), used)) return len;
            }

            return n;
        }

        private static bool Conflicts(ReadOnlySpan<char> alias, List<string>? used)
        {
            if (IsReserved(alias)) return true;
            if (used == null) return false;
            for (int i = 0; i < used.Count; i++)
            {
                if (alias.Equals(used[i].AsSpan(), StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }
    }
}
