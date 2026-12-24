using System;
using System.Buffers;
using System.Collections.Generic;

namespace SsmsIntelis.Core.Matching
{
    /// <summary>Keeps the K best (score, payload) pairs using a min-heap over a pooled array.</summary>
    /// <typeparam name="T">Payload type.</typeparam>
    public struct TopK<T> : IDisposable
        where T : struct
    {
        private (int Score, T Payload)[]? _heap;
        private readonly int _capacity;
        private readonly IComparer<T>? _tieBreak;
        private int _count;
        private bool _overflowed;

        /// <summary>Creates a collector for the best <paramref name="capacity"/> entries.</summary>
        /// <param name="capacity">K; values below 1 keep nothing.</param>
        /// <param name="tieBreak">Optional comparer (negative = first) deciding which equal-score entry survives, so results do not depend on offer order.</param>
        public TopK(int capacity, IComparer<T>? tieBreak = null)
        {
            _capacity = capacity < 0 ? 0 : capacity;
            _tieBreak = tieBreak;
            _count = 0;
            _heap = _capacity == 0 ? Array.Empty<(int, T)>() : ArrayPool<(int Score, T Payload)>.Shared.Rent(_capacity);
        }

        /// <summary>Number of entries currently held.</summary>
        public int Count => _count;

        /// <summary>True once an entry was offered while full (dropped or displaced): the kept set is not everything offered.</summary>
        public bool Overflowed => _overflowed;

        /// <summary>Offers an entry; O(log K), no allocation.</summary>
        /// <param name="score">Score; higher is better.</param>
        /// <param name="payload">Payload.</param>
        public void Offer(int score, in T payload)
        {
            if (_capacity == 0 || _heap == null)
            {
                return;
            }

            if (_count < _capacity)
            {
                int i = _count++;
                _heap![i] = (score, payload);
                SiftUp(i);
                return;
            }

            _overflowed = true;
            // Root is the worst kept entry.
            if (Worse(score, payload, _heap![0].Score, _heap![0].Payload) || !Better(score, payload, _heap![0].Score, _heap![0].Payload))
            {
                return;
            }

            _heap![0] = (score, payload);
            SiftDown(0);
        }

        /// <summary>Copies the entries to <paramref name="destination"/> ordered by descending score, then <paramref name="tieBreak"/>.</summary>
        /// <param name="destination">At least <see cref="Count"/> long.</param>
        /// <param name="tieBreak">Order for equal scores.</param>
        public void DrainSorted(Span<(int Score, T Payload)> destination, IComparer<T>? tieBreak)
        {
            if (destination.Length < _count)
            {
                throw new ArgumentException("Destination is smaller than Count.", nameof(destination));
            }

            for (int i = 0; i < _count; i++)
            {
                destination[i] = _heap![i];
            }

            for (int i = 1; i < _count; i++)
            {
                var item = destination[i];
                int j = i - 1;
                while (j >= 0 && Compare(item, destination[j], tieBreak) < 0)
                {
                    destination[j + 1] = destination[j];
                    j--;
                }

                destination[j + 1] = item;
            }
        }

        /// <summary>Returns the pooled array.</summary>
        public void Dispose()
        {
            var h = _heap;
            _heap = null;
            _count = 0;
            _overflowed = false;
            if (h != null && h.Length > 0)
            {
                ArrayPool<(int Score, T Payload)>.Shared.Return(h, clearArray: true);
            }
        }

        private static int Compare((int Score, T Payload) a, (int Score, T Payload) b, IComparer<T>? tieBreak)
        {
            if (a.Score != b.Score)
            {
                return a.Score > b.Score ? -1 : 1;
            }

            return tieBreak == null ? 0 : tieBreak.Compare(a.Payload, b.Payload);
        }

        // a strictly better than b
        private bool Better(int sa, in T pa, int sb, in T pb)
        {
            if (sa != sb)
            {
                return sa > sb;
            }

            return _tieBreak != null && _tieBreak.Compare(pa, pb) < 0;
        }

        private bool Worse(int sa, in T pa, int sb, in T pb)
        {
            if (sa != sb)
            {
                return sa < sb;
            }

            return _tieBreak != null && _tieBreak.Compare(pa, pb) > 0;
        }

        // Heap order: parent is worse-or-equal than children.
        private bool HeapLess(int i, int j)
        {
            return Worse(_heap![i].Score, _heap![i].Payload, _heap![j].Score, _heap![j].Payload);
        }

        private void SiftUp(int i)
        {
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (!HeapLess(i, p))
                {
                    break;
                }

                (_heap![i], _heap![p]) = (_heap![p], _heap![i]);
                i = p;
            }
        }

        private void SiftDown(int i)
        {
            while (true)
            {
                int l = (2 * i) + 1;
                if (l >= _count)
                {
                    break;
                }

                int m = l;
                int r = l + 1;
                if (r < _count && HeapLess(r, l))
                {
                    m = r;
                }

                if (!HeapLess(m, i))
                {
                    break;
                }

                (_heap![i], _heap![m]) = (_heap![m], _heap![i]);
                i = m;
            }
        }
    }
}
