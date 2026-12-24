namespace SsmsIntelis.Core.Statements
{
    /// <summary>A statement as a token range.</summary>
    public readonly struct StatementInfo
    {
        /// <summary>Creates a statement description.</summary>
        /// <param name="firstToken">First token index (leading comments included).</param>
        /// <param name="lastToken">Last token index, inclusive.</param>
        /// <param name="kind">Statement kind.</param>
        /// <param name="batchIndex">Zero-based batch number.</param>
        public StatementInfo(int firstToken, int lastToken, StatementKind kind, int batchIndex)
        {
            FirstToken = firstToken;
            LastToken = lastToken;
            Kind = kind;
            BatchIndex = batchIndex;
        }

        /// <summary>First token index.</summary>
        public int FirstToken { get; }

        /// <summary>Last token index, inclusive. Less than <see cref="FirstToken"/> when the statement has no tokens.</summary>
        public int LastToken { get; }

        /// <summary>Statement kind.</summary>
        public StatementKind Kind { get; }

        /// <summary>Zero-based batch number (batches are separated by GO).</summary>
        public int BatchIndex { get; }

        /// <summary>True for <see cref="StatementKind.Empty"/> or a statement without tokens.</summary>
        public bool IsEmpty => Kind == StatementKind.Empty || FirstToken > LastToken;
    }
}
