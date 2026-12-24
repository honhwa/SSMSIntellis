using System;
using System.Text;
using SsmsIntelis.Core.Lexing;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>Insert-text quoting rules (matcher-ranker.md section 7).</summary>
    internal static class NameQuoting
    {
        /// <summary>True for names that need no brackets: they start with a letter, '_', '@' or '#', continue with letters, digits or "_@#$", and are not reserved keywords.</summary>
        /// <param name="name">Name.</param>
        public static bool IsRegular(string name)
        {
            if (name.Length == 0) return false;
            char first = name[0];
            if (!(char.IsLetter(first) || first == '_' || first == '@' || first == '#')) return false;
            for (int i = 1; i < name.Length; i++)
            {
                char c = name[i];
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '@' || c == '#' || c == '$')) return false;
            }

            return !(KeywordTable.TryGet(name.AsSpan(), out Keyword kw) && KeywordTable.IsReserved(kw));
        }

        /// <summary>Returns the name, in brackets (with ']' doubled) when it is not regular or when <paramref name="force"/> is set.</summary>
        /// <param name="name">Name.</param>
        /// <param name="force">Always bracket.</param>
        public static string Quote(string name, bool force)
        {
            if (!force && IsRegular(name)) return name;
            var sb = new StringBuilder(name.Length + 4);
            sb.Append('[');
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                sb.Append(c);
                if (c == ']') sb.Append(']');
            }

            sb.Append(']');
            return sb.ToString();
        }
    }
}
