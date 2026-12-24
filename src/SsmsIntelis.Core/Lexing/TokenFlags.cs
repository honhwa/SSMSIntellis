using System;

namespace SsmsIntelis.Core.Lexing
{
    /// <summary>Extra lexical facts about a token.</summary>
    [Flags]
    public enum TokenFlags : byte
    {
        /// <summary>No flags.</summary>
        None = 0,
        /// <summary>The token ran into the end of the text without a terminator.</summary>
        Unterminated = 1,
        /// <summary>A line break precedes the token.</summary>
        PrecededByNewline = 2,
        /// <summary>Local temp table name (#t).</summary>
        TempTable = 4,
        /// <summary>Global temp table name (##t).</summary>
        GlobalTempTable = 8,
        /// <summary>Reserved keyword.</summary>
        Reserved = 16,
        /// <summary>Double-quoted identifier.</summary>
        DoubleQuoted = 32,
        /// <summary>String with N prefix.</summary>
        NationalPrefix = 64,
    }
}
