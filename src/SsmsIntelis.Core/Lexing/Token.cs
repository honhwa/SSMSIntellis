using System.Runtime.InteropServices;

namespace SsmsIntelis.Core.Lexing
{
    /// <summary>A lexical token (12 bytes).</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public readonly struct Token
    {
        private readonly int _start;
        private readonly int _length;
        private readonly TokenKind _kind;
        private readonly TokenFlags _flags;
        private readonly Keyword _keyword;

        internal Token(int start, int length, TokenKind kind, TokenFlags flags, Keyword keyword)
        {
            _start = start;
            _length = length;
            _kind = kind;
            _flags = flags;
            _keyword = keyword;
        }

        /// <summary>Start offset in the text.</summary>
        public int Start => _start;

        /// <summary>Length in characters.</summary>
        public int Length => _length;

        /// <summary>Exclusive end offset.</summary>
        public int End => _start + _length;

        /// <summary>Token kind.</summary>
        public TokenKind Kind => _kind;

        /// <summary>Token flags.</summary>
        public TokenFlags Flags => _flags;

        /// <summary>Recognized keyword, or <see cref="Keyword.None"/>.</summary>
        public Keyword Keyword => _keyword;

        internal Token Shifted(int delta) => new Token(_start + delta, _length, _kind, _flags, _keyword);

        internal bool SameAs(in Token other) =>
            _start == other._start && _length == other._length && _kind == other._kind && _flags == other._flags && _keyword == other._keyword;
    }
}
