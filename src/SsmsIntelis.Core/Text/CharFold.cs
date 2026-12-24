using System.Runtime.CompilerServices;

namespace SsmsIntelis.Core.Text
{
    /// <summary>Culture-independent character folding (P-13).</summary>
    public static class CharFold
    {
        /// <summary>Upper-cases ASCII letters; other characters use <see cref="char.ToUpperInvariant(char)"/>.</summary>
        /// <param name="c">Character to fold.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static char ToUpperAscii(char c)
        {
            if (c < 128)
            {
                return (c >= 'a' && c <= 'z') ? (char)(c - 32) : c;
            }

            return char.ToUpperInvariant(c);
        }

        /// <summary>Compares two characters ignoring case, culture-independently.</summary>
        /// <param name="a">First character.</param>
        /// <param name="b">Second character.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool EqualsIgnoreCase(char a, char b)
        {
            return a == b || ToUpperAscii(a) == ToUpperAscii(b);
        }
    }
}
