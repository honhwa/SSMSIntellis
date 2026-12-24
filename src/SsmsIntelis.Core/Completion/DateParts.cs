using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>
    /// The datepart argument of DATEADD, DATEDIFF, DATEDIFF_BIG, DATEPART, DATENAME, DATETRUNC and DATE_BUCKET:
    /// canonical names, their abbreviations (matched while filtering) and the parts each function accepts.
    /// </summary>
    internal static class DateParts
    {
        public const int None = 0;
        public const int DateAdd = 1;
        public const int DateDiff = 2;
        public const int DateDiffBig = 3;
        public const int DatePart = 4;
        public const int DateName = 5;
        public const int DateTrunc = 6;
        public const int DateBucket = 7;

        public static readonly string[] Names =
        {
            "year", "quarter", "month", "dayofyear", "day", "week", "iso_week", "weekday",
            "hour", "minute", "second", "millisecond", "microsecond", "nanosecond", "TZoffset",
        };

        /// <summary>Abbreviations per name (same index as <see cref="Names"/>).</summary>
        public static readonly string[][] Abbreviations =
        {
            new[] { "yy", "yyyy" }, new[] { "qq", "q" }, new[] { "mm", "m" }, new[] { "dy", "y" }, new[] { "dd", "d" },
            new[] { "wk", "ww" }, new[] { "isowk", "isoww" }, new[] { "dw", "w" },
            new[] { "hh" }, new[] { "mi", "n" }, new[] { "ss", "s" }, new[] { "ms" }, new[] { "mcs" }, new[] { "ns" }, new[] { "tz" },
        };

        /// <summary>Display detail per name: the abbreviations.</summary>
        public static readonly string[] Details =
        {
            "yy, yyyy", "qq, q", "mm, m", "dy, y", "dd, d", "wk, ww", "isowk, isoww", "dw, w", "hh", "mi, n", "ss, s", "ms", "mcs", "ns", "tz",
        };

        private const int Tz = 1 << 14;
        private const int Iso = 1 << 6;
        private const int All = (1 << 15) - 1;

        /// <summary>Bit mask over <see cref="Names"/> of the parts the function accepts.</summary>
        public static int Mask(int function)
        {
            switch (function)
            {
                case DateAdd:
                case DateDiff:
                case DateDiffBig:
                    return All & ~Tz & ~Iso;
                case DatePart:
                case DateName:
                    return All;
                case DateTrunc:
                    // no weekday, nanosecond, TZoffset
                    return All & ~(1 << 7) & ~(1 << 13) & ~Tz;
                case DateBucket:
                    // year, quarter, month, day, week, hour .. millisecond (no dayofyear)
                    return 0x37 | (0xF << 8);
                default:
                    return 0;
            }
        }

        /// <summary>The datepart-taking function named by the word token, or <see cref="None"/>.</summary>
        public static int FunctionOf(ITextSource text, in Token t)
        {
            if (t.Kind != TokenKind.Word) return None;
            int s = t.Start;
            switch (t.Length)
            {
                case 7: return Is(text, s, "DATEADD") ? DateAdd : None;
                case 8:
                    if (Is(text, s, "DATEDIFF")) return DateDiff;
                    if (Is(text, s, "DATEPART")) return DatePart;
                    return Is(text, s, "DATENAME") ? DateName : None;
                case 9: return Is(text, s, "DATETRUNC") ? DateTrunc : None;
                case 11: return Is(text, s, "DATE_BUCKET") ? DateBucket : None;
                case 12: return Is(text, s, "DATEDIFF_BIG") ? DateDiffBig : None;
                default: return None;
            }
        }

        private static bool Is(ITextSource text, int start, string upper)
        {
            for (int i = 0; i < upper.Length; i++)
            {
                char c = text[start + i];
                if (c >= 'a' && c <= 'z') c = (char)(c - 32);
                if (c != upper[i]) return false;
            }

            return true;
        }
    }
}
