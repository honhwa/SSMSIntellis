namespace SsmsIntelis.Core.Lexing
{
    /// <summary>Lexical category of a <see cref="Token"/>.</summary>
    public enum TokenKind : byte
    {
        /// <summary>No token.</summary>
        None,
        /// <summary>Identifier or keyword.</summary>
        Word,
        /// <summary>Bracketed or double-quoted identifier.</summary>
        QuotedIdentifier,
        /// <summary>User variable (@x).</summary>
        Variable,
        /// <summary>System variable (@@x).</summary>
        SystemVariable,
        /// <summary>String literal.</summary>
        String,
        /// <summary>National string literal (N'...').</summary>
        UnicodeString,
        /// <summary>Numeric literal.</summary>
        Number,
        /// <summary>Binary literal (0x...).</summary>
        Binary,
        /// <summary>Operator other than the dedicated kinds.</summary>
        Operator,
        /// <summary>Asterisk.</summary>
        Star,
        /// <summary>Equals sign.</summary>
        Equals,
        /// <summary>Dot.</summary>
        Dot,
        /// <summary>Comma.</summary>
        Comma,
        /// <summary>Semicolon.</summary>
        Semicolon,
        /// <summary>Open parenthesis.</summary>
        OpenParen,
        /// <summary>Close parenthesis.</summary>
        CloseParen,
        /// <summary>Double colon.</summary>
        DoubleColon,
        /// <summary>Line comment.</summary>
        LineComment,
        /// <summary>Block comment.</summary>
        BlockComment,
        /// <summary>GO batch separator.</summary>
        BatchSeparator,
        /// <summary>SQLCMD command line.</summary>
        SqlCmdCommand,
        /// <summary>SQLCMD variable reference.</summary>
        SqlCmdVariable,
        /// <summary>Unrecognized character.</summary>
        Invalid,
    }
}
