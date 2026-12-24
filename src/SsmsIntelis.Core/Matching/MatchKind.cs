namespace SsmsIntelis.Core.Matching
{
    /// <summary>Quality of a filter match against a candidate; a higher value is a better match.</summary>
    public enum MatchKind : byte
    {
        /// <summary>No match.</summary>
        None = 0,
        /// <summary>The candidate contains the filter, ignoring case.</summary>
        Substring = 1,
        /// <summary>The filter matches the text starting at a word start other than the first.</summary>
        WordStart = 2,
        /// <summary>The filter is split into segments, each a prefix of an increasing word.</summary>
        CamelHump = 3,
        /// <summary>The candidate starts with the filter, ignoring case.</summary>
        PrefixIgnoreCase = 4,
        /// <summary>The candidate starts with the filter (ordinal).</summary>
        Prefix = 5,
        /// <summary>The candidate equals the filter, ignoring case.</summary>
        ExactIgnoreCase = 6,
        /// <summary>The candidate equals the filter (ordinal).</summary>
        Exact = 7,
    }
}
