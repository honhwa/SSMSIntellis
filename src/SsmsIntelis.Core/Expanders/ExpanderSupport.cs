using System;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>Token tests shared by the expanders (phase4.md section 4, common rules).</summary>
    internal static class ExpanderSupport
    {
        /// <summary>Index of the first significant token (not a comment) that starts at or after <paramref name="offset"/>; -1 when none.</summary>
        /// <param name="tokens">Tokens.</param>
        /// <param name="hint">A token index at or before the offset (may be -1).</param>
        /// <param name="offset">Text offset.</param>
        public static int NextSignificant(TokenBuffer tokens, int hint, int offset)
        {
            int n = tokens.Count;
            int k = hint < 0 ? 0 : hint;
            if (k > n) k = n;
            while (k > 0 && tokens[k - 1].Start >= offset) k--;
            for (; k < n; k++)
            {
                ref readonly Token t = ref tokens[k];
                if (t.Start < offset) continue;
                if (t.Kind == TokenKind.LineComment || t.Kind == TokenKind.BlockComment) continue;
                return k;
            }

            return -1;
        }

        /// <summary>The next-token test: the token is absent, ";", GO, or a statement-start keyword.</summary>
        /// <param name="tokens">Tokens.</param>
        /// <param name="index">Result of <see cref="NextSignificant"/>.</param>
        public static bool IsStatementEnd(TokenBuffer tokens, int index)
        {
            if (index < 0) return true;
            ref readonly Token t = ref tokens[index];
            if (t.Kind == TokenKind.Semicolon || t.Kind == TokenKind.BatchSeparator) return true;
            return t.Kind == TokenKind.Word && IsStatementStart(t.Keyword);
        }

        /// <summary>True for the keywords that start a statement (the statement locator's list).</summary>
        /// <param name="kw">Keyword.</param>
        public static bool IsStatementStart(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.SELECT: case Keyword.INSERT: case Keyword.UPDATE: case Keyword.DELETE: case Keyword.MERGE:
                case Keyword.WITH: case Keyword.DECLARE: case Keyword.SET: case Keyword.IF: case Keyword.ELSE: case Keyword.WHILE:
                case Keyword.BEGIN: case Keyword.END: case Keyword.EXEC: case Keyword.EXECUTE: case Keyword.CREATE: case Keyword.ALTER:
                case Keyword.DROP: case Keyword.TRUNCATE: case Keyword.USE: case Keyword.PRINT: case Keyword.RETURN: case Keyword.THROW:
                case Keyword.RAISERROR: case Keyword.BREAK: case Keyword.CONTINUE: case Keyword.GOTO: case Keyword.WAITFOR:
                case Keyword.GRANT: case Keyword.DENY: case Keyword.REVOKE: case Keyword.OPEN: case Keyword.CLOSE: case Keyword.FETCH:
                case Keyword.DEALLOCATE: case Keyword.DBCC: case Keyword.BACKUP: case Keyword.RESTORE: case Keyword.BULK:
                case Keyword.KILL: case Keyword.CHECKPOINT: case Keyword.RECONFIGURE: case Keyword.SHUTDOWN: case Keyword.COMMIT:
                case Keyword.ROLLBACK: case Keyword.SAVE:
                case Keyword.ENABLE: case Keyword.DISABLE: case Keyword.SETUSER: case Keyword.READTEXT: case Keyword.WRITETEXT:
                case Keyword.UPDATETEXT: case Keyword.SEND: case Keyword.GET: case Keyword.MOVE:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>True for the keywords that continue a FROM item after a table name (an alias fits before them).</summary>
        /// <param name="kw">Keyword.</param>
        public static bool IsClauseKeyword(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.WHERE: case Keyword.JOIN: case Keyword.INNER: case Keyword.LEFT: case Keyword.RIGHT: case Keyword.FULL:
                case Keyword.CROSS: case Keyword.OUTER: case Keyword.ON: case Keyword.GROUP: case Keyword.ORDER: case Keyword.HAVING:
                case Keyword.UNION: case Keyword.EXCEPT: case Keyword.INTERSECT: case Keyword.OPTION: case Keyword.USING:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>True when the next non-blank character on the caret's line, starting at <paramref name="offset"/>, is "(".</summary>
        /// <param name="text">Document text.</param>
        /// <param name="offset">Offset right after the replaced span.</param>
        public static bool NextCharIsOpenParen(ITextSource text, int offset)
        {
            int n = text.Length;
            for (int i = offset; i < n; i++)
            {
                char c = text[i];
                if (c == ' ' || c == '\t') continue;
                return c == '(';
            }

            return false;
        }
    }
}
