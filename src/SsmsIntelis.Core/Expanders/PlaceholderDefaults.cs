using System;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>Default placeholder value by type name (phase4.md section 4, common rules).</summary>
    internal static class PlaceholderDefaults
    {
        /// <summary>The value text for a type such as "nvarchar(50)" (the name before "(", OrdinalIgnoreCase).</summary>
        /// <param name="typeName">Display type name; may be null.</param>
        public static string ValueOf(string? typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return "NULL";
            ReadOnlySpan<char> t = typeName.AsSpan();
            int p = t.IndexOf('(');
            if (p >= 0) t = t.Slice(0, p);
            t = t.Trim();
            // "[dbo].[MyType]" or "sys.sysname": compare the last part.
            int dot = t.LastIndexOf('.');
            if (dot >= 0) t = t.Slice(dot + 1);
            if (t.Length > 1 && t[0] == '[' && t[t.Length - 1] == ']') t = t.Slice(1, t.Length - 2);
            if (Is(t, "bit") || Is(t, "tinyint") || Is(t, "smallint") || Is(t, "int") || Is(t, "bigint") || Is(t, "decimal")
                || Is(t, "numeric") || Is(t, "money") || Is(t, "smallmoney") || Is(t, "float") || Is(t, "real"))
            {
                return "0";
            }

            if (Is(t, "nchar") || Is(t, "nvarchar") || Is(t, "ntext") || Is(t, "sysname") || Is(t, "xml")) return "N''";
            if (Is(t, "char") || Is(t, "varchar") || Is(t, "text") || Is(t, "date") || Is(t, "time") || Is(t, "datetime")
                || Is(t, "datetime2") || Is(t, "smalldatetime") || Is(t, "datetimeoffset"))
            {
                return "''";
            }

            if (Is(t, "uniqueidentifier")) return "NEWID()";
            if (Is(t, "binary") || Is(t, "varbinary") || Is(t, "image")) return "0x";
            return "NULL";
        }

        private static bool Is(ReadOnlySpan<char> t, string name) => t.Equals(name.AsSpan(), StringComparison.OrdinalIgnoreCase);
    }
}
