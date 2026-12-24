namespace SsmsIntelis.Core.Text
{
    /// <summary>Read-only text abstraction (VS adapter wraps ITextSnapshot; Playground wraps an editor snapshot).</summary>
    public interface ITextSource
    {
        /// <summary>Number of characters.</summary>
        int Length { get; }

        /// <summary>Character at <paramref name="index"/>.</summary>
        /// <param name="index">Zero-based offset.</param>
        char this[int index] { get; }

        /// <summary>Copies a range of characters into an array.</summary>
        /// <param name="sourceIndex">First source offset.</param>
        /// <param name="destination">Target array.</param>
        /// <param name="destinationIndex">First target index.</param>
        /// <param name="count">Number of characters.</param>
        void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count);
    }
}
