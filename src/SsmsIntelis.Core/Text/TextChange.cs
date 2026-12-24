namespace SsmsIntelis.Core.Text
{
    /// <summary>A single edit in old-text coordinates.</summary>
    public readonly struct TextChange
    {
        /// <summary>Creates a change.</summary>
        /// <param name="start">Start offset in the old text.</param>
        /// <param name="oldLength">Characters removed.</param>
        /// <param name="newLength">Characters inserted.</param>
        public TextChange(int start, int oldLength, int newLength)
        {
            Start = start;
            OldLength = oldLength;
            NewLength = newLength;
        }

        /// <summary>Start offset in the old text.</summary>
        public int Start { get; }

        /// <summary>Characters removed.</summary>
        public int OldLength { get; }

        /// <summary>Characters inserted.</summary>
        public int NewLength { get; }

        /// <summary>Length difference (new minus old).</summary>
        public int Delta => NewLength - OldLength;
    }
}
