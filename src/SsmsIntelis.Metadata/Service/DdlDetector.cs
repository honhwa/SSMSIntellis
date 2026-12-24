using System;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Metadata.Service
{
    /// <summary>Decides from batch text whether a batch probably changed the schema (comments and strings are ignored by the lexer).</summary>
    public static class DdlDetector
    {
        /// <summary>True when the batch has CREATE/ALTER/DROP (not of a #temp table), EXEC sp_rename, or SELECT ... INTO a non-temp table.</summary>
        public static bool ChangesSchema(string? batchText)
        {
            if (string.IsNullOrEmpty(batchText)) return false;
            var src = new StringTextSource(batchText!);
            using (var buf = new TokenBuffer())
            {
                Lexer.LexAll(src, buf);
                bool sawSelect = false;
                string prev = string.Empty;
                for (int i = 0; i < buf.Count; i++)
                {
                    ref readonly Token t = ref buf[i];
                    if (t.Kind == TokenKind.LineComment || t.Kind == TokenKind.BlockComment) continue;
                    if (t.Kind == TokenKind.Semicolon || t.Kind == TokenKind.BatchSeparator) { sawSelect = false; prev = string.Empty; continue; }
                    if (t.Kind != TokenKind.Word) { prev = string.Empty; continue; }
                    string w = TokenText.GetString(src, t);
                    if (Eq(w, "CREATE") || Eq(w, "ALTER") || Eq(w, "DROP"))
                    {
                        if (!IsTempTarget(buf, src, i)) return true;
                    }
                    else if (Eq(w, "EXEC") || Eq(w, "EXECUTE"))
                    {
                        for (int k = i + 1; k < buf.Count && k <= i + 4; k++)
                        {
                            if (buf[k].Kind != TokenKind.Word) continue;
                            string n = TokenText.GetString(src, buf[k]);
                            if (Eq(n, "sp_rename")) return true;
                        }
                    }
                    else if (Eq(w, "SELECT")) sawSelect = true;
                    else if (Eq(w, "INTO") && sawSelect && !Eq(prev, "INSERT") && !Eq(prev, "MERGE"))
                    {
                        int n = i + 1;
                        while (n < buf.Count && (buf[n].Kind == TokenKind.LineComment || buf[n].Kind == TokenKind.BlockComment)) n++;
                        if (n < buf.Count && buf[n].Kind != TokenKind.Variable)
                        {
                            string target = TokenText.GetString(src, buf[n]);
                            if (!target.StartsWith("#", StringComparison.Ordinal) && !target.StartsWith("[#", StringComparison.Ordinal)) return true;
                        }
                    }
                    prev = w;
                }
            }
            return false;
        }

        // CREATE/DROP/ALTER TABLE #x
        private static bool IsTempTarget(TokenBuffer buf, ITextSource src, int i)
        {
            int n = i + 1;
            if (n >= buf.Count || buf[n].Kind != TokenKind.Word || !Eq(TokenText.GetString(src, buf[n]), "TABLE")) return false;
            n++;
            if (n >= buf.Count) return false;
            string target = TokenText.GetString(src, buf[n]);
            return target.StartsWith("#", StringComparison.Ordinal) || target.StartsWith("[#", StringComparison.Ordinal);
        }

        private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
