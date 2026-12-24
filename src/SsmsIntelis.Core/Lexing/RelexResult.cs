namespace SsmsIntelis.Core.Lexing
{
    /// <summary>Summary of an incremental relex.</summary>
    public readonly struct RelexResult
    {
        internal RelexResult(int firstChangedIndex, int removedCount, int insertedCount)
        {
            FirstChangedIndex = firstChangedIndex;
            RemovedCount = removedCount;
            InsertedCount = insertedCount;
        }

        /// <summary>Index of the first token that was replaced.</summary>
        public int FirstChangedIndex { get; }

        /// <summary>Old tokens removed.</summary>
        public int RemovedCount { get; }

        /// <summary>New tokens inserted.</summary>
        public int InsertedCount { get; }
    }
}
