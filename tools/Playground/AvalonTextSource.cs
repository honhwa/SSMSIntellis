using System;
using AvalonDoc = ICSharpCode.AvalonEdit.Document;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Playground
{
    /// <summary>Core <see cref="ITextSource"/> over an immutable AvalonEdit snapshot.</summary>
    public sealed class AvalonTextSource : ITextSource
    {
        private readonly AvalonDoc.ITextSource _snapshot;

        /// <summary>Wraps a snapshot (from <c>TextDocument.CreateSnapshot()</c>).</summary>
        public AvalonTextSource(AvalonDoc.ITextSource snapshot)
        {
            _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        }

        /// <inheritdoc />
        public int Length => _snapshot.TextLength;

        /// <inheritdoc />
        public char this[int index] => _snapshot.GetCharAt(index);

        /// <inheritdoc />
        public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count)
        {
            if (count <= 0) return;
            _snapshot.GetText(sourceIndex, count).CopyTo(0, destination, destinationIndex, count); // allocates; fine for a dev tool
        }

        /// <summary>Text of a range (display only).</summary>
        public string GetText(int start, int length) => _snapshot.GetText(start, length);
    }
}
