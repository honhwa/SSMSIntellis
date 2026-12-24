using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SsmsIntelis.CatalogGen
{
    /// <summary>Writes BuiltinCatalog.txt deterministically (builtin-catalog.md section 1).</summary>
    internal static class CatalogWriter
    {
        private static int Cmp(string a, string b)
        {
            int c = string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            return c != 0 ? c : string.CompareOrdinal(a, b);
        }

        private static string Since(int major) => major <= 0 ? "?" : major.ToString(CultureInfo.InvariantCulture);

        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);

        public static string Write(CatalogData data)
        {
            var sb = new StringBuilder(1 << 20);
            sb.Append("@format\t1\n");
            sb.Append("@servers\t").Append(string.Join(";", data.Servers)).Append('\n');

            sb.Append("[functions]\n");
            var fns = new List<FunctionRow>(data.Functions);
            fns.Sort((a, b) => Cmp(a.Name, b.Name));
            foreach (FunctionRow f in fns)
            {
                var flags = new List<string>(3);
                if (f.NoParens) { flags.Add("noparens"); }
                if (f.Probe102) { flags.Add("probe102"); }
                if (f.Absent) { flags.Add("absent"); }
                sb.Append(f.Name).Append('\t').Append(f.Category).Append('\t').Append(Since(f.Since)).Append('\t').Append(string.Join(",", flags)).Append('\n');
            }

            sb.Append("[types]\n");
            var types = new List<TypeRow>(data.Types);
            types.Sort((a, b) => Cmp(a.Name, b.Name));
            foreach (TypeRow t in types)
            {
                sb.Append(t.Name).Append('\t').Append(Since(t.Since)).Append('\t').Append(t.Flags).Append('\n');
            }

            sb.Append("[sysvars]\n");
            var vars = new List<string>(data.SysVars);
            vars.Sort(Cmp);
            foreach (string v in vars)
            {
                sb.Append(v).Append('\n');
            }

            sb.Append("[sysobjects]\n");
            var objs = new List<ObjectRow>(data.Objects);
            objs.Sort((a, b) =>
            {
                int c = Cmp(a.Schema, b.Schema);
                return c != 0 ? c : Cmp(a.Name, b.Name);
            });
            foreach (ObjectRow o in objs)
            {
                sb.Append(o.Schema).Append('\t').Append(o.Name).Append('\t').Append(o.Type).Append('\t').Append(Since(o.Since)).Append('\n');
            }

            sb.Append("[syscolumns]\n");
            var cols = new List<SysColumn>(data.Columns);
            cols.Sort((a, b) =>
            {
                int c = Cmp(a.Schema, b.Schema);
                if (c != 0) { return c; }
                c = Cmp(a.Object, b.Object);
                if (c != 0) { return c; }
                c = a.Ordinal.CompareTo(b.Ordinal);
                return c != 0 ? c : Cmp(a.Name, b.Name);
            });
            foreach (SysColumn c in cols)
            {
                sb.Append(c.Schema).Append('\t').Append(c.Object).Append('\t').Append(N(c.Ordinal))
                  .Append('\t').Append(c.Name).Append('\t').Append(c.Type).Append('\n');
            }

            sb.Append("[sysparams]\n");
            var ps = new List<SysParam>(data.Parameters);
            ps.Sort((a, b) =>
            {
                int c = Cmp(a.Schema, b.Schema);
                if (c != 0) { return c; }
                c = Cmp(a.Object, b.Object);
                if (c != 0) { return c; }
                c = a.Ordinal.CompareTo(b.Ordinal);
                return c != 0 ? c : Cmp(a.Name, b.Name);
            });
            foreach (SysParam p in ps)
            {
                sb.Append(p.Schema).Append('\t').Append(p.Object).Append('\t').Append(N(p.Ordinal))
                  .Append('\t').Append(p.Name).Append('\t').Append(p.Type).Append('\t').Append(p.Output ? '1' : '0').Append('\n');
            }

            return sb.ToString();
        }

        /// <summary>Report text (builtin-catalog.md section 4).</summary>
        public static string WriteReport(CatalogData data)
        {
            var sb = new StringBuilder();
            sb.Append("Servers: ").Append(string.Join("; ", data.Servers)).Append('\n');
            sb.Append("functions: ").Append(N(data.Functions.Count)).Append('\n');
            sb.Append("types: ").Append(N(data.Types.Count)).Append('\n');
            sb.Append("sysvars: ").Append(N(data.SysVars.Count)).Append('\n');
            sb.Append("sysobjects: ").Append(N(data.Objects.Count)).Append('\n');
            sb.Append("syscolumns: ").Append(N(data.Columns.Count)).Append('\n');
            sb.Append("sysparams: ").Append(N(data.Parameters.Count)).Append('\n');

            AppendList(sb, "absent functions", data.Functions, f => f.Absent);
            AppendList(sb, "probe102 functions (owner review)", data.Functions, f => f.Probe102);

            int highest = data.HighestMajor;
            var only = new List<string>();
            foreach (ObjectRow o in data.Objects)
            {
                if (o.Since == highest && data.Servers.Count > 1)
                {
                    only.Add(o.Schema + "." + o.Name);
                }
            }

            only.Sort(Cmp);
            sb.Append("objects present only on ").Append(N(highest)).Append(" (").Append(N(only.Count)).Append("):\n");
            foreach (string s in only)
            {
                sb.Append("  ").Append(s).Append('\n');
            }

            return sb.ToString();
        }

        private static void AppendList(StringBuilder sb, string title, List<FunctionRow> rows, Func<FunctionRow, bool> pick)
        {
            var names = new List<string>();
            foreach (FunctionRow r in rows)
            {
                if (pick(r))
                {
                    names.Add(r.Name);
                }
            }

            names.Sort(Cmp);
            sb.Append(title).Append(" (").Append(N(names.Count)).Append("):\n");
            foreach (string n in names)
            {
                sb.Append("  ").Append(n).Append('\n');
            }
        }
    }
}
