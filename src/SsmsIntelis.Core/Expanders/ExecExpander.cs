using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>E6: "name @p1 = v1, @p2 = v2" (phase4.md section 4, D-029.4).</summary>
    internal static class ExecExpander
    {
        private const int OneLineMax = 4;

        /// <summary>Builds the plan; null when the procedure has no parameters.</summary>
        /// <param name="target">The plain insert text of the procedure.</param>
        /// <param name="parameters">Parameters in ordinal order.</param>
        /// <param name="indent">Leading whitespace of the caret's line.</param>
        public static InsertPlan? Build(string target, IReadOnlyList<CatalogParameter> parameters, string indent)
        {
            int n = parameters.Count;
            if (n == 0) return null;
            bool multi = n > OneLineMax;
            string nl = "\n" + indent;
            var sb = new StringBuilder(target.Length + n * 20);
            var stops = new List<PlaceholderSpan>(n);
            sb.Append(target);
            for (int i = 0; i < n; i++)
            {
                CatalogParameter p = parameters[i];
                if (multi) sb.Append(i == 0 ? nl + "\t" : "," + nl + "\t");
                else sb.Append(i == 0 ? " " : ", ");
                sb.Append(p.Name).Append(" = ");
                string value = p.IsOutput ? p.Name : p.HasDefault ? "DEFAULT" : PlaceholderDefaults.ValueOf(p.TypeName);
                stops.Add(new PlaceholderSpan(sb.Length, value.Length, p.Name));
                sb.Append(value);
                if (p.IsOutput) sb.Append(" OUTPUT");
            }

            return new InsertPlan(sb.ToString(), stops, sb.Length);
        }
    }
}
