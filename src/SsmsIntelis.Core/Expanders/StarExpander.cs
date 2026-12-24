using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>E4: text of the "*" expansion (phase4.md section 4).</summary>
    internal static class StarExpander
    {
        /// <summary>Joins the columns of the sources, in the given order.</summary>
        /// <param name="exposed">Exposed name per source (null or empty when the source has none).</param>
        /// <param name="columns">Column names per source.</param>
        /// <param name="qualify">Prefix every column with its source's exposed name (several sources, or "x.*").</param>
        /// <param name="count">Total number of columns.</param>
        /// <param name="detail">The exposed names joined with ", ".</param>
        public static string Compose(List<string?> exposed, List<List<string>> columns, bool qualify, out int count, out string detail)
        {
            var sb = new StringBuilder();
            var det = new StringBuilder();
            count = 0;
            for (int s = 0; s < columns.Count; s++)
            {
                string? ex = exposed[s];
                bool hasEx = !string.IsNullOrEmpty(ex);
                if (hasEx)
                {
                    if (det.Length > 0) det.Append(", ");
                    det.Append(ex);
                }

                string? prefix = qualify && hasEx ? NameQuoting.Quote(ex!, false) + "." : null;
                List<string> cols = columns[s];
                for (int c = 0; c < cols.Count; c++)
                {
                    if (count > 0) sb.Append(", ");
                    if (prefix != null) sb.Append(prefix);
                    sb.Append(NameQuoting.Quote(cols[c], false));
                    count++;
                }
            }

            detail = det.ToString();
            return sb.ToString();
        }
    }
}
