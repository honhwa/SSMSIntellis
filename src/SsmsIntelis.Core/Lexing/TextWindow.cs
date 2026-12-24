using System;
using System.Runtime.CompilerServices;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Lexing
{
    /// <summary>
    /// Sliding 4096-char window over an <see cref="ITextSource"/> (lexer.md section 1).
    /// One instance per thread is cached and reused, so lexing allocates nothing once warm.
    /// </summary>
    internal sealed class TextWindow
    {
        internal const int Capacity = 4096;

        [ThreadStatic]
        private static TextWindow? s_cached;

        private readonly char[] _buf = new char[Capacity];
        private ITextSource? _text;
        private int _length;
        private int _bufStart;
        private int _bufLen;
        private int _pos;

        private TextWindow()
        {
        }

        /// <summary>Gets a (cached) window positioned at <paramref name="position"/>.</summary>
        internal static TextWindow Acquire(ITextSource text, int position)
        {
            TextWindow w = s_cached ?? new TextWindow();
            s_cached = null;
            w._text = text;
            w._length = text.Length;
            w._bufStart = 0;
            w._bufLen = 0;
            w._pos = position;
            return w;
        }

        /// <summary>Returns the window to the per-thread cache.</summary>
        internal static void Release(TextWindow window)
        {
            window._text = null;
            s_cached = window;
        }

        /// <summary>Current absolute position.</summary>
        internal int Position => _pos;

        /// <summary>True when the position is at or past the end of the text.</summary>
        internal bool AtEnd => _pos >= _length;

        /// <summary>True when <c>Position + delta</c> is at or past the end of the text.</summary>
        internal bool AtEndAt(int delta) => _pos + delta >= _length;

        /// <summary>Moves the position forward.</summary>
        internal void Advance(int n) => _pos += n;

        /// <summary>Character at <c>Position + delta</c> (delta in [0, Capacity)), or NUL past the end.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal char Peek(int delta = 0)
        {
            int i = _pos + delta - _bufStart;
            if ((uint)i < (uint)_bufLen) return _buf[i];
            return PeekSlow(delta);
        }

        private char PeekSlow(int delta)
        {
            int abs = _pos + delta;
            if (abs < 0 || abs >= _length || _pos >= _length) return '\0';
            int n = _length - _pos;
            if (n > Capacity) n = Capacity;
            _text!.CopyTo(_pos, _buf, 0, n);
            _bufStart = _pos;
            _bufLen = n;
            int i = abs - _bufStart;
            return (uint)i < (uint)n ? _buf[i] : '\0';
        }
    }
}
