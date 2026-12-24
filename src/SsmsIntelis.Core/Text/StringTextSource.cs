using System;

namespace SsmsIntelis.Core.Text
{
    /// <summary>An <see cref="ITextSource"/> over an immutable string.</summary>
    public sealed class StringTextSource : ITextSource
    {
        /// <summary>Creates a source over <paramref name="text"/>.</summary>
        /// <param name="text">The text.</param>
        public StringTextSource(string text)
        {
            Text = text ?? throw new ArgumentNullException(nameof(text));
        }

        /// <summary>The wrapped string.</summary>
        public string Text { get; }

        /// <inheritdoc/>
        public int Length => Text.Length;

        /// <inheritdoc/>
        public char this[int index] => Text[index];

        /// <inheritdoc/>
        public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count)
        {
            Text.CopyTo(sourceIndex, destination, destinationIndex, count);
        }
    }
}
