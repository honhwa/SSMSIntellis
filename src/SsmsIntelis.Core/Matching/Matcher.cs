using System;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Matching
{
    /// <summary>Allocation-free, culture-independent filter matcher (E3, E4, P-13).</summary>
    public static class Matcher
    {
        private const int MaxHumpCandidate = 128;
        private const int MaxHumpFilter = 64;
        private const int MaxWords = 128;
        private const int StepBudget = 4000;

        /// <summary>Classifies how <paramref name="filter"/> matches <paramref name="candidate"/>.</summary>
        /// <param name="candidate">Candidate name.</param>
        /// <param name="filter">Typed filter text; empty matches everything.</param>
        public static MatchKind Match(ReadOnlySpan<char> candidate, ReadOnlySpan<char> filter)
        {
            return Classify(candidate, filter, out _);
        }

        /// <summary>Shortest filter for which a plain substring match is offered in a list (SSMS-002 F3/F4).</summary>
        public const int MinSubstringFilter = 3;

        /// <summary>
        /// List score: <see cref="Score"/>, except that a plain substring match of a filter shorter than
        /// <see cref="MinSubstringFilter"/> counts as no match ("Pe" must not offer EdgeTypes or OPENXML, "1" not LOG10).
        /// Used by the engine's ranker and by every host-side refilter, so both stay identical.
        /// </summary>
        public static int RankScore(ReadOnlySpan<char> candidate, ReadOnlySpan<char> filter, out MatchKind kind)
        {
            int score = Score(candidate, filter, out kind);
            if (kind == MatchKind.Substring && filter.Length < MinSubstringFilter)
            {
                kind = MatchKind.None;
                return 0;
            }

            return score;
        }

        /// <summary>Scores a match; the kind dominates, shorter candidates win within a kind. 0 when there is no match.</summary>
        /// <param name="candidate">Candidate name.</param>
        /// <param name="filter">Typed filter text.</param>
        /// <param name="kind">The match kind.</param>
        public static int Score(ReadOnlySpan<char> candidate, ReadOnlySpan<char> filter, out MatchKind kind)
        {
            kind = Classify(candidate, filter, out int wordStartIndex);
            if (kind == MatchKind.None)
            {
                return 0;
            }

            int extra = candidate.Length - filter.Length;
            if (extra > 200)
            {
                extra = 200;
            }

            int score = ((int)kind * 1000) - extra;
            if (kind == MatchKind.WordStart)
            {
                score -= wordStartIndex * 2;
            }

            return score;
        }

        private static MatchKind Classify(ReadOnlySpan<char> candidate, ReadOnlySpan<char> filter, out int wordStartIndex)
        {
            wordStartIndex = 0;
            int flen = filter.Length;
            if (flen == 0)
            {
                return MatchKind.PrefixIgnoreCase;
            }

            if (flen > candidate.Length)
            {
                return MatchKind.None;
            }

            bool sameLength = flen == candidate.Length;
            int pre = PreCheck(candidate, filter);
            if (pre == 0)
            {
                return sameLength ? MatchKind.Exact : MatchKind.Prefix;
            }

            if (pre == 1)
            {
                return sameLength ? MatchKind.ExactIgnoreCase : MatchKind.PrefixIgnoreCase;
            }

            // Every remaining kind (hump, word start, substring) needs the filter as an ordered, case-insensitive
            // subsequence of the candidate. This O(n) check rejects most candidates before the stackalloc/hump work.
            if (pre == 3)
            {
                return MatchKind.None;
            }

            if (candidate.Length <= MaxHumpCandidate && flen <= MaxHumpFilter)
            {
                Span<int> words = stackalloc int[MaxWords];
                int count = FindWordStarts(candidate, words);

                if (count > 1)
                {
                    int steps = 0;
                    if (Hump(candidate, filter, words, count, 0, 0, ref steps))
                    {
                        return MatchKind.CamelHump;
                    }
                }

                for (int w = 1; w < count; w++)
                {
                    int pos = words[w];
                    if (candidate.Length - pos >= flen && StartsIgnoreCase(candidate.Slice(pos), filter))
                    {
                        wordStartIndex = pos;
                        return MatchKind.WordStart;
                    }
                }
            }
            else
            {
                // Long inputs: word starts only (no hump backtracking).
                for (int i = 1; i + flen <= candidate.Length; i++)
                {
                    if (IsWordStart(candidate, i) && StartsIgnoreCase(candidate.Slice(i), filter))
                    {
                        wordStartIndex = i;
                        return MatchKind.WordStart;
                    }
                }
            }

            for (int i = 1; i + flen <= candidate.Length; i++)
            {
                if (StartsIgnoreCase(candidate.Slice(i), filter))
                {
                    return MatchKind.Substring;
                }
            }

            return MatchKind.None;
        }

        // Segments must stay inside their word's extent; words strictly increase; the first segment is at word 0.
        private static bool Hump(ReadOnlySpan<char> text, ReadOnlySpan<char> filter, ReadOnlySpan<int> words, int wordCount, int fi, int wi, ref int steps)
        {
            if (fi == filter.Length)
            {
                return true;
            }

            if (++steps > StepBudget)
            {
                return false;
            }

            int lastWord = fi == 0 ? 0 : wordCount - 1;
            for (int w = wi; w <= lastWord; w++)
            {
                int start = words[w];
                int end = w + 1 < wordCount ? words[w + 1] : text.Length;
                int max = end - start;
                int remaining = filter.Length - fi;
                if (max > remaining)
                {
                    max = remaining;
                }

                int len = 0;
                while (len < max && CharFold.EqualsIgnoreCase(text[start + len], filter[fi + len]))
                {
                    len++;
                }

                for (int l = len; l >= 1; l--)
                {
                    if (Hump(text, filter, words, wordCount, fi + l, w + 1, ref steps))
                    {
                        return true;
                    }

                    if (steps > StepBudget)
                    {
                        return false;
                    }
                }
            }

            return false;
        }

        private static int FindWordStarts(ReadOnlySpan<char> s, Span<int> words)
        {
            int n = 0;
            for (int i = 0; i < s.Length && n < words.Length; i++)
            {
                if (IsWordStart(s, i))
                {
                    words[n++] = i;
                }
            }

            return n;
        }

        private static bool IsWordStart(ReadOnlySpan<char> s, int i)
        {
            if (i == 0)
            {
                return true;
            }

            char c = s[i];
            char p = s[i - 1];
            if (IsSeparator(c))
            {
                return false;
            }

            if (IsSeparator(p))
            {
                return char.IsLetterOrDigit(c);
            }

            if (char.IsUpper(c))
            {
                if (char.IsLower(p) || char.IsDigit(p))
                {
                    return true;
                }

                return char.IsUpper(p) && i + 1 < s.Length && char.IsLower(s[i + 1]);
            }

            return char.IsDigit(c) && char.IsLetter(p);
        }

        private static bool IsSeparator(char c)
        {
            return c == '_' || c == '-' || c == '.' || c == ' ' || c == '$';
        }

        // One pinned pass for the cheap tests. 0 = ordinal prefix, 1 = ignore-case prefix, 2 = subsequence only, 3 = no match.
        private static unsafe int PreCheck(ReadOnlySpan<char> text, ReadOnlySpan<char> filter)
        {
            int tl = text.Length, fl = filter.Length;
            if (fl > tl)
            {
                return 3; // the prefix loops below index t[i] for i < fl; never read past the text
            }

            fixed (char* t = text)
            fixed (char* f = filter)
            {
                int i = 0;
                while (i < fl && t[i] == f[i])
                {
                    i++;
                }

                if (i == fl)
                {
                    return 0;
                }

                int j = i;
                while (j < fl && CharFold.EqualsIgnoreCase(t[j], f[j]))
                {
                    j++;
                }

                if (j == fl)
                {
                    return 1;
                }

                int ti = 0;
                for (int fi = 0; fi < fl; fi++)
                {
                    char fc = f[fi];
                    char fu = CharFold.ToUpperAscii(fc);
                    while (ti < tl && t[ti] != fc && CharFold.ToUpperAscii(t[ti]) != fu)
                    {
                        ti++;
                    }

                    if (ti == tl)
                    {
                        return 3;
                    }

                    ti++;
                }
            }

            return 2;
        }

        // Leaf helpers use pointer indexing: the net48 Span indexer is not a JIT intrinsic and dominated the 10k-name scan.
        private static unsafe bool StartsIgnoreCase(ReadOnlySpan<char> text, ReadOnlySpan<char> prefix)
        {
            int n = prefix.Length;
            if (n > text.Length)
            {
                return false;
            }

            fixed (char* t = text)
            fixed (char* p = prefix)
            {
                for (int i = 0; i < n; i++)
                {
                    if (!CharFold.EqualsIgnoreCase(t[i], p[i]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
