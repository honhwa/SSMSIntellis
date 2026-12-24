using System;

namespace SsmsIntelis.Core.Text
{
    /// <summary>A half-open character range <c>[Start, Start + Length)</c>.</summary>
    public readonly struct TextSpan : IEquatable<TextSpan>
    {
        /// <summary>Creates a span. Throws on negative arguments (construction bug only).</summary>
        /// <param name="start">Start offset.</param>
        /// <param name="length">Length in characters.</param>
        public TextSpan(int start, int length)
        {
            if (start < 0) throw new ArgumentOutOfRangeException(nameof(start));
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            Start = start;
            Length = length;
        }

        /// <summary>Start offset.</summary>
        public int Start { get; }

        /// <summary>Length in characters.</summary>
        public int Length { get; }

        /// <summary>Exclusive end offset.</summary>
        public int End => Start + Length;

        /// <summary>True when <paramref name="position"/> is inside the span (end exclusive).</summary>
        /// <param name="position">Offset to test.</param>
        public bool Contains(int position) => position >= Start && position < End;

        /// <summary>True when <paramref name="position"/> is inside the span or at its end.</summary>
        /// <param name="position">Offset to test.</param>
        public bool ContainsOrTouches(int position) => position >= Start && position <= End;

        /// <inheritdoc/>
        public bool Equals(TextSpan other) => Start == other.Start && Length == other.Length;

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is TextSpan other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => (Start * 397) ^ Length;

        /// <summary>Equality operator.</summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        public static bool operator ==(TextSpan left, TextSpan right) => left.Equals(right);

        /// <summary>Inequality operator.</summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        public static bool operator !=(TextSpan left, TextSpan right) => !left.Equals(right);

        /// <inheritdoc/>
        public override string ToString() => "[" + Start.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", " + End.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
    }
}
