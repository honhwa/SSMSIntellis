using System;
using System.Collections;
using System.Collections.Generic;

namespace SsmsIntelis.Metadata.Snapshot
{
    /// <summary>Read-only list over an array that cannot be cast back to the array.</summary>
    internal sealed class ArrayView<T> : IReadOnlyList<T>
    {
        private readonly T[] _items;

        internal ArrayView(T[] items) { _items = items; }

        public T this[int index] => _items[index];

        public int Count => _items.Length;

        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();

        internal static readonly IReadOnlyList<T> Empty = new ArrayView<T>(new T[0]);
    }
}
