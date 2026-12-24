using System;

namespace SsmsIntelis.Core.Lexing
{
    /// <summary>Case-insensitive, culture-independent keyword lookup (lexer.md section 4).</summary>
    public static class KeywordTable
    {
        private const int MaxWordLength = 32;
        private const string ReservedWords = "ADD ALL ALTER AND ANY AS ASC AUTHORIZATION BACKUP BEGIN BETWEEN BREAK BROWSE BULK BY CASCADE CASE CHECK CHECKPOINT CLOSE CLUSTERED COALESCE COLLATE COLUMN COMMIT COMPUTE CONSTRAINT CONTAINS CONTAINSTABLE CONTINUE CONVERT CREATE CROSS CURRENT CURRENT_DATE CURRENT_TIME CURRENT_TIMESTAMP CURRENT_USER CURSOR DATABASE DBCC DEALLOCATE DECLARE DEFAULT DELETE DENY DESC DISK DISTINCT DISTRIBUTED DOUBLE DROP DUMP ELSE END ERRLVL ESCAPE EXCEPT EXEC EXECUTE EXISTS EXIT EXTERNAL FETCH FILE FILLFACTOR FOR FOREIGN FREETEXT FREETEXTTABLE FROM FULL FUNCTION GOTO GRANT GROUP HAVING HOLDLOCK IDENTITY IDENTITY_INSERT IDENTITYCOL IF IN INDEX INNER INSERT INTERSECT INTO IS JOIN KEY KILL LEFT LIKE LINENO LOAD MERGE NATIONAL NOCHECK NONCLUSTERED NOT NULL NULLIF OF OFF OFFSETS ON OPEN OPENDATASOURCE OPENQUERY OPENROWSET OPENXML OPTION OR ORDER OUTER OVER PERCENT PIVOT PLAN PRECISION PRIMARY PRINT PROC PROCEDURE PUBLIC RAISERROR READ READTEXT RECONFIGURE REFERENCES REPLICATION RESTORE RESTRICT RETURN REVERT REVOKE RIGHT ROLLBACK ROWCOUNT ROWGUIDCOL RULE SAVE SCHEMA SECURITYAUDIT SELECT SEMANTICKEYPHRASETABLE SEMANTICSIMILARITYDETAILSTABLE SEMANTICSIMILARITYTABLE SESSION_USER SET SETUSER SHUTDOWN SOME STATISTICS SYSTEM_USER TABLE TABLESAMPLE TEXTSIZE THEN TO TOP TRAN TRANSACTION TRIGGER TRUNCATE TRY_CONVERT TSEQUAL UNION UNIQUE UNPIVOT UPDATE UPDATETEXT USE USER VALUES VARYING VIEW WAITFOR WHEN WHERE WHILE WITH WITHIN WRITETEXT";

        private static readonly ushort[] Slots;
        private static readonly string[] Texts;
        private static readonly bool[] Reserved;
        private static readonly int Mask;

        static KeywordTable()
        {
            string[] names = Enum.GetNames(typeof(Keyword));
            Array values = Enum.GetValues(typeof(Keyword));
            int count = names.Length;

            Texts = new string[count];
            Texts[0] = string.Empty;
            Reserved = new bool[count];

            int size = 1;
            while (size < (count - 1) * 4) size <<= 1;
            Mask = size - 1;
            Slots = new ushort[size];

            for (int i = 0; i < count; i++)
            {
                var kw = (Keyword)values.GetValue(i)!;
                if (kw == Keyword.None) continue;
                int id = (int)kw;
                string name = names[i];
                Texts[id] = name;

                uint hash = 2166136261;
                for (int j = 0; j < name.Length; j++)
                {
                    hash = (hash ^ name[j]) * 16777619;
                }

                int slot = (int)(hash & (uint)Mask);
                while (Slots[slot] != 0) slot = (slot + 1) & Mask;
                Slots[slot] = (ushort)id;
            }

            foreach (string word in ReservedWords.Split(' '))
            {
                if (!Enum.TryParse(word, out Keyword kw) || kw == Keyword.None)
                {
                    throw new InvalidOperationException("Reserved word is not in the Keyword enum: " + word);
                }

                Reserved[(int)kw] = true;
            }
        }

        /// <summary>Looks up a word (ASCII letters, digits and '_' only; at most 32 characters). Never allocates.</summary>
        /// <param name="word">The word, any casing.</param>
        /// <param name="keyword">The keyword when found.</param>
        /// <returns>True when <paramref name="word"/> is a known keyword.</returns>
        public static bool TryGet(ReadOnlySpan<char> word, out Keyword keyword)
        {
            keyword = Keyword.None;
            int len = word.Length;
            if (len == 0 || len > MaxWordLength) return false;

            uint hash = 2166136261;
            for (int i = 0; i < len; i++)
            {
                char c = word[i];
                if (c >= 'a' && c <= 'z') c = (char)(c - 32);
                else if (c >= 128) return false;
                hash = (hash ^ c) * 16777619;
            }

            int slot = (int)(hash & (uint)Mask);
            while (true)
            {
                int id = Slots[slot];
                if (id == 0) return false;
                string text = Texts[id];
                if (text.Length == len)
                {
                    int j = 0;
                    for (; j < len; j++)
                    {
                        char c = word[j];
                        if (c >= 'a' && c <= 'z') c = (char)(c - 32);
                        if (c != text[j]) break;
                    }

                    if (j == len)
                    {
                        keyword = (Keyword)id;
                        return true;
                    }
                }

                slot = (slot + 1) & Mask;
            }
        }

        /// <summary>True for reserved keywords.</summary>
        /// <param name="keyword">The keyword.</param>
        public static bool IsReserved(Keyword keyword)
        {
            int id = (int)keyword;
            return id > 0 && id < Reserved.Length && Reserved[id];
        }

        /// <summary>Upper-case text of the keyword (cached; empty for None).</summary>
        /// <param name="keyword">The keyword.</param>
        public static string GetText(Keyword keyword)
        {
            int id = (int)keyword;
            return id >= 0 && id < Texts.Length ? Texts[id] : string.Empty;
        }
    }
}
