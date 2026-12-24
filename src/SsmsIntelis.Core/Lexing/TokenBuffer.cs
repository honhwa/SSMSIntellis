using System;
using System.Buffers;

namespace SsmsIntelis.Core.Lexing
{
    /// <summary>
    /// Pooled token storage. Internally a gap buffer with lazily shifted Start offsets: tokens live in
    /// 64-slot blocks, each with a pending Start delta that is folded in when a token of the block is read.
    /// A one-token edit therefore costs O(changed tokens + tail blocks) instead of O(tail tokens).
    /// Reading is not thread-safe (reads may fold a pending delta); a reference returned by the indexer stays valid until the next mutation.
    /// </summary>
    public sealed class TokenBuffer : IDisposable
    {
        private const int InitialCapacity = 1024;
        private const int BlockShift = 6;
        private const int BlockSize = 1 << BlockShift;
        private static readonly Token[] EmptyArray = new Token[0];
        private static readonly int[] EmptyDeltas = new int[0];

        private Token[] _items;
        private int[] _deltas;    // pending Start delta per block of physical slots; stored Start + delta = real Start
        private int _count;
        private int _gapStart;    // logical tokens [0, _gapStart) live at physical [0, _gapStart)
        private int _gapEnd;      // logical tokens [_gapStart, _count) live at physical [_gapEnd, _items.Length)

        /// <summary>Creates an empty buffer.</summary>
        public TokenBuffer()
        {
            _items = ArrayPool<Token>.Shared.Rent(InitialCapacity);
            _deltas = RentDeltas(_items.Length);
            _gapEnd = _items.Length;
        }

        /// <summary>Number of tokens.</summary>
        public int Count => _count;

        /// <summary>Token at <paramref name="index"/>.</summary>
        /// <param name="index">Zero-based token index.</param>
        public ref readonly Token this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
                int p = index < _gapStart ? index : index + (_items.Length - _count);
                if (_deltas[p >> BlockShift] != 0) ResolveBlock(p >> BlockShift);
                return ref _items[p];
            }
        }

        /// <summary>Binary search: last token with <c>Start &lt;= position</c>, or -1.</summary>
        /// <param name="position">Text offset.</param>
        public int FindIndexAtOrBefore(int position)
        {
            int lo = 0;
            int hi = _count - 1;
            int result = -1;
            Token[] items = _items;
            int[] deltas = _deltas;
            int gapSize = items.Length - _count;
            int gapStart = _gapStart;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int p = mid < gapStart ? mid : mid + gapSize;
                if (items[p].Start + deltas[p >> BlockShift] <= position)
                {
                    result = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            return result;
        }

        /// <summary>Returns the pooled arrays. The buffer is empty afterwards.</summary>
        public void Dispose()
        {
            Token[] items = _items;
            int[] deltas = _deltas;
            _items = EmptyArray;
            _deltas = EmptyDeltas;
            _count = 0;
            _gapStart = 0;
            _gapEnd = 0;
            if (items.Length != 0) ArrayPool<Token>.Shared.Return(items);
            if (deltas.Length != 0) ArrayPool<int>.Shared.Return(deltas);
        }

        internal void Clear()
        {
            _count = 0;
            _gapStart = 0;
            _gapEnd = _items.Length;
            Array.Clear(_deltas, 0, BlockCount(_items.Length));
        }

        internal void Add(in Token token)
        {
            if (_gapStart != _count) MoveGap(_count);
            if (_gapStart == _gapEnd) Grow(_count + 1);
            Write(_gapStart++, token);
            _count++;
        }

        /// <summary>Replaces <c>[index, index + removeCount)</c> with <paramref name="insert"/> and shifts the Start of the remaining tail by <paramref name="shiftDelta"/>.</summary>
        internal void Splice(int index, int removeCount, ReadOnlySpan<Token> insert, int shiftDelta)
        {
            if (index < 0 || removeCount < 0 || index + removeCount > _count) throw new ArgumentOutOfRangeException(nameof(index));

            MoveGap(index);
            _gapEnd += removeCount;
            _count -= removeCount;
            if (_gapEnd - _gapStart < insert.Length) Grow(_count + insert.Length);
            if (shiftDelta != 0 && _gapEnd < _items.Length) ShiftTail(shiftDelta);

            for (int i = 0; i < insert.Length; i++)
            {
                Write(_gapStart++, insert[i]);
            }

            _count += insert.Length;
        }

        private static int BlockCount(int length) => (length + BlockSize - 1) >> BlockShift;

        private static int[] RentDeltas(int itemLength)
        {
            int n = BlockCount(itemLength);
            int[] d = ArrayPool<int>.Shared.Rent(n);
            Array.Clear(d, 0, n);
            return d;
        }

        /// <summary>Stores a token with a real Start at physical slot <paramref name="p"/>.</summary>
        private void Write(int p, in Token token)
        {
            int d = _deltas[p >> BlockShift];
            _items[p] = d == 0 ? token : token.Shifted(-d);
        }

        /// <summary>Folds the pending delta of a block into its tokens (gap garbage included).</summary>
        private void ResolveBlock(int block)
        {
            int d = _deltas[block];
            if (d == 0) return;
            Token[] items = _items;
            int lo = block << BlockShift;
            int hi = Math.Min(lo + BlockSize, items.Length);
            for (int q = lo; q < hi; q++)
            {
                items[q] = items[q].Shifted(d);
            }

            _deltas[block] = 0;
        }

        private void ResolveAll()
        {
            int nb = BlockCount(_items.Length);
            for (int b = 0; b < nb; b++)
            {
                if (_deltas[b] != 0) ResolveBlock(b);
            }
        }

        /// <summary>Adds <paramref name="delta"/> to the Start of every token at or after the gap end.</summary>
        private void ShiftTail(int delta)
        {
            Token[] items = _items;
            int len = items.Length;
            int b0 = _gapEnd >> BlockShift;
            ResolveBlock(b0);
            int end = Math.Min(len, (b0 + 1) << BlockShift);
            for (int q = _gapEnd; q < end; q++)
            {
                items[q] = items[q].Shifted(delta);
            }

            int nb = BlockCount(len);
            int[] deltas = _deltas;
            for (int b = b0 + 1; b < nb; b++)
            {
                deltas[b] += delta;
            }
        }

        /// <summary>Moves the gap so that it starts at logical index <paramref name="target"/>.</summary>
        private void MoveGap(int target)
        {
            if (target == _gapStart) return;
            Token[] items = _items;
            int[] deltas = _deltas;
            int gapSize = _gapEnd - _gapStart;
            if (target < _gapStart)
            {
                for (int s = _gapStart - 1; s >= target; s--)
                {
                    int q = s + gapSize;
                    int shift = deltas[s >> BlockShift] - deltas[q >> BlockShift];
                    Token t = items[s];
                    items[q] = shift == 0 ? t : t.Shifted(shift);
                }
            }
            else
            {
                int moveEnd = _gapEnd + (target - _gapStart);
                for (int s = _gapEnd; s < moveEnd; s++)
                {
                    int q = s - gapSize;
                    int shift = deltas[s >> BlockShift] - deltas[q >> BlockShift];
                    Token t = items[s];
                    items[q] = shift == 0 ? t : t.Shifted(shift);
                }
            }

            _gapStart = target;
            _gapEnd = target + gapSize;
        }

        private void Grow(int minCapacity)
        {
            ResolveAll();
            int cap = _items.Length == 0 ? InitialCapacity : _items.Length * 2;
            while (cap < minCapacity) cap *= 2;
            Token[] bigger = ArrayPool<Token>.Shared.Rent(cap);
            int tailLen = _items.Length - _gapEnd;
            Array.Copy(_items, 0, bigger, 0, _gapStart);
            Array.Copy(_items, _gapEnd, bigger, bigger.Length - tailLen, tailLen);
            int[] newDeltas = RentDeltas(bigger.Length);
            if (_items.Length != 0) ArrayPool<Token>.Shared.Return(_items);
            if (_deltas.Length != 0) ArrayPool<int>.Shared.Return(_deltas);
            _items = bigger;
            _deltas = newDeltas;
            _gapEnd = bigger.Length - tailLen;
        }
    }
}
