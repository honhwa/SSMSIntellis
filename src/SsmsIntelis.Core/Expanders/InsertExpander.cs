using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>E5: "t (c1, c2) VALUES (v1, v2)" (phase4.md section 4).</summary>
    internal static class InsertExpander
    {
        private const int OneLineMax = 4;
        private const ColumnFlags Skipped = ColumnFlags.Computed | ColumnFlags.RowVersion | ColumnFlags.GeneratedAlways | ColumnFlags.Hidden | ColumnFlags.GraphInternal;

        /// <summary>Builds the plan; null when the table has no insertable column.</summary>
        /// <param name="target">The plain insert text of the table (already quoted and qualified).</param>
        /// <param name="columns">The table's columns in ordinal order.</param>
        /// <param name="includeIdentity">Keep identity columns.</param>
        /// <param name="withValues">Append the VALUES list.</param>
        /// <param name="indent">Leading whitespace of the caret's line.</param>
        public static InsertPlan? Build(string target, IReadOnlyList<CatalogColumn> columns, bool includeIdentity, bool withValues, string indent)
        {
            int n = 0;
            for (int i = 0; i < columns.Count; i++)
            {
                if (Insertable(columns[i], includeIdentity)) n++;
            }

            if (n == 0) return null;
            bool multi = n > OneLineMax;
            string nl = "\n" + indent;
            var sb = new StringBuilder(target.Length + n * 16 + 16);
            sb.Append(target);
            sb.Append(multi ? nl + "(" : " (");
            bool first = true;
            for (int i = 0; i < columns.Count; i++)
            {
                if (!Insertable(columns[i], includeIdentity)) continue;
                if (!first) sb.Append(multi ? "," : ", ");
                first = false;
                if (multi) sb.Append(nl).Append('\t');
                sb.Append(NameQuoting.Quote(columns[i].Name, false));
            }

            sb.Append(multi ? nl + ")" : ")");
            if (!withValues) return new InsertPlan(sb.ToString(), null, sb.Length);

            sb.Append(multi ? nl + "VALUES" + nl + "(" : " VALUES (");
            var stops = new List<PlaceholderSpan>(n);
            first = true;
            for (int i = 0; i < columns.Count; i++)
            {
                if (!Insertable(columns[i], includeIdentity)) continue;
                if (!first) sb.Append(multi ? "," : ", ");
                first = false;
                if (multi) sb.Append(nl).Append('\t');
                string value = PlaceholderDefaults.ValueOf(columns[i].TypeName);
                stops.Add(new PlaceholderSpan(sb.Length, value.Length, columns[i].Name));
                sb.Append(value);
            }

            sb.Append(multi ? nl + ")" : ")");
            return new InsertPlan(sb.ToString(), stops, sb.Length);
        }

        private static bool Insertable(in CatalogColumn c, bool includeIdentity)
        {
            if ((c.Flags & Skipped) != 0) return false;
            return includeIdentity || (c.Flags & ColumnFlags.Identity) == 0;
        }
    }
}
