using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>E2: "alias.column" for unqualified column items (phase4.md section 4).</summary>
    internal static class ColumnQualifier
    {
        /// <summary>True when the clause takes qualified columns (Select, Where, On, GroupBy, Having, OrderBy, and the right side of SET).</summary>
        /// <param name="clause">Clause.</param>
        public static bool AppliesTo(ClauseKind clause)
        {
            switch (clause)
            {
                case ClauseKind.Select:
                case ClauseKind.Where:
                case ClauseKind.On:
                case ClauseKind.GroupBy:
                case ClauseKind.Having:
                case ClauseKind.OrderBy:
                case ClauseKind.Set:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>True when the column of this candidate gets a qualifier.</summary>
        /// <param name="mode">Option value.</param>
        /// <param name="collapsed">The name exists in more than one visible source.</param>
        public static bool Wanted(ColumnQualification mode, bool collapsed)
        {
            return mode == ColumnQualification.Always || (mode == ColumnQualification.WhenAmbiguous && collapsed);
        }

        /// <summary>Builds "exposed.column".</summary>
        /// <param name="exposedName">Exposed name of the source.</param>
        /// <param name="insert">The plain (quoted) column text.</param>
        /// <param name="bracketAlways">Bracket the qualifier (the typed word was bracketed).</param>
        public static string Qualify(string exposedName, string insert, bool bracketAlways)
        {
            return NameQuoting.Quote(exposedName, bracketAlways) + "." + insert;
        }
    }
}
