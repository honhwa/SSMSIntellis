using System;
using System.Collections.Generic;
using System.Text;

namespace SsmsIntelis.Metadata.Loading
{
    /// <summary>Builds the single read-only metadata batch. Optional sys.columns columns are replaced by literals when the server lacks them.</summary>
    public static class MetadataQueryBuilder
    {
        /// <summary>Result set names in batch order.</summary>
        public static readonly string[] SetNames = { "schemas", "objects", "primaryKeys", "columns", "parameters", "foreignKeys", "databases", "triggers", "stamp" };

        /// <summary>Sets whose failure fails the whole load.</summary>
        public static bool IsRequired(string setName) => setName == "schemas" || setName == "objects" || setName == "columns";

        private const string Prefix = "SET NOCOUNT ON; SET LOCK_TIMEOUT 2000; SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;\n";
        private const string ObjectTypes = "'U','V','P','PC','FN','FS','IF','TF','FT','SN','SO','AF','TT'";
        private const string ColumnTypes = "'U','V','IF','TF','FT','TT'";
        // sys.objects flags user table types as ms_shipped, so they are admitted through sys.table_types.
        private const string UserObject = "((o.type <> 'TT' AND o.is_ms_shipped = 0) OR (o.type = 'TT' AND tt.is_user_defined = 1))";
        private const string TtJoin = " LEFT JOIN sys.table_types tt ON tt.type_table_object_id = o.object_id ";
        // Characters kept after the last parameter's name: its type, default and a comment (a longer default is cut; the parser is tolerant).
        private const int TailChars = 400;

        // Whole-name match: the name followed by a character that ends a parameter name, so @Id does not match @IdCustomer.
        // A class of terminators (not "not an identifier char") because names may contain non-ASCII letters (č, ž, ...).
        // Wildcards in the name are escaped: [ _ % are literal in parameter names but special in PATINDEX.
        private const string LastParamPattern =
            "N'%' + REPLACE(REPLACE(REPLACE(lp.name, N'[', N'[[]'), N'_', N'[_]'), N'%', N'[%]') + " +
            "N'[ ,=();/' + NCHAR(9) + NCHAR(10) + NCHAR(13) + N'-]%'";
        private const string ParamTypes = "'P','PC','FN','FS','IF','TF','FT','AF'";

        /// <summary>Builds the full batch. <paramref name="faultSets"/> is a test hook: those sets raise a runtime error instead of querying.</summary>
        /// <param name="caps">Server capabilities (column availability).</param>
        /// <param name="faultSets">Test hook: sets that raise a runtime error instead of querying.</param>
        /// <param name="parameterText">
        /// False skips the procedure header text (column 10 is NULL): a quick first pass when nothing is cached, because on a slow
        /// link the text of thousands of modules takes seconds to transfer (owner server: 2,330 modules, 17.8 s vs 0.3 s on the server).
        /// </param>
        public static string Build(ServerCapabilities caps, ISet<string>? faultSets = null, bool parameterText = true)
        {
            if (caps == null) throw new ArgumentNullException(nameof(caps));
            string hidden = caps.HasIsHidden ? "CASE WHEN c.is_hidden = 1 THEN 8 ELSE 0 END" : "0";
            string gen = caps.HasGeneratedAlways ? "CASE WHEN c.generated_always_type IN (1, 2) THEN 16 ELSE 0 END" : "0";
            string graph = caps.HasGraphType ? "CASE WHEN c.graph_type IS NOT NULL THEN 128 ELSE 0 END" : "0";

            var sql = new StringBuilder(4096).Append(Prefix);
            void Set(string name, string select)
            {
                sql.Append(faultSets != null && faultSets.Contains(name) ? "SELECT 1 / 0 AS fault" : select).Append(";\n");
            }

            Set("schemas",
                "SELECT s.name, SCHEMA_NAME() FROM sys.schemas s WHERE s.schema_id NOT IN (2, 3, 4) AND s.schema_id < 16384");
            Set("objects",
                "SELECT o.object_id, SCHEMA_NAME(COALESCE(tt.schema_id, o.schema_id)), COALESCE(tt.name, o.name), RTRIM(o.type), o.modify_date, " +
                "CASE WHEN sy.object_id IS NULL THEN -1 " +
                "WHEN PARSENAME(sy.base_object_name, 4) IS NULL AND (PARSENAME(sy.base_object_name, 3) IS NULL OR PARSENAME(sy.base_object_name, 3) = DB_NAME()) " +
                "THEN ISNULL(OBJECT_ID(sy.base_object_name), -1) ELSE -1 END " +
                "FROM sys.objects o" + TtJoin +
                "LEFT JOIN sys.synonyms sy ON sy.object_id = o.object_id " +
                "WHERE " + UserObject + " AND o.type IN (" + ObjectTypes + ")");
            Set("primaryKeys",
                "SELECT ic.object_id, ic.column_id FROM sys.indexes i " +
                "JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id " +
                "JOIN sys.objects o ON o.object_id = i.object_id " +
                "WHERE i.is_primary_key = 1 AND ic.is_included_column = 0 AND (o.is_ms_shipped = 0 OR o.type = 'TT')");
            Set("columns",
                "SELECT c.object_id, c.column_id, c.name, t.name, CONVERT(int, c.max_length), CONVERT(int, c.precision), CONVERT(int, c.scale), " +
                "CONVERT(int, c.is_nullable) + CONVERT(int, c.is_identity) * 2 + CONVERT(int, c.is_computed) * 4 + " + hidden + " + " + gen +
                " + CASE WHEN c.system_type_id = 189 THEN 64 ELSE 0 END + " + graph + " " +
                "FROM sys.columns c JOIN sys.types t ON t.user_type_id = c.user_type_id " +
                "JOIN sys.objects o ON o.object_id = c.object_id" + TtJoin +
                "WHERE " + UserObject + " AND o.type IN (" + ColumnTypes + ")");
            Set("parameters",
                "SELECT p.object_id, p.name, t.name, CONVERT(int, p.max_length), CONVERT(int, p.precision), CONVERT(int, p.scale), p.parameter_id, " +
                "CONVERT(int, p.is_output), CONVERT(int, p.has_default_value), " +
                // has_default_value is always 0 for T-SQL modules, so the header is shipped once per module (first parameter row) and parsed client-side. CLR/encrypted modules have no definition.
                // nvarchar(n), not MAX: a MAX value is streamed as a LOB, much slower to transfer than an ordinary column.
                // The text is cut right after the first mention of the module's last parameter (+ TailChars for its type and default):
                // usually a few hundred characters instead of HeaderChars (owner server: 7.5 s for 2,330 modules at 4,000 chars).
                (parameterText
                    ? "CASE WHEN p.parameter_id = 1 THEN CAST(LEFT(m.definition, CASE WHEN hc.pos > 0 AND hc.pos < " +
                      (ParameterHeaderParser.HeaderChars - TailChars) + " THEN hc.pos + " + TailChars + " ELSE " + ParameterHeaderParser.HeaderChars +
                      " END) AS nvarchar(" + ParameterHeaderParser.HeaderChars + ")) END "
                    : "CAST(NULL AS nvarchar(" + ParameterHeaderParser.HeaderChars + ")) ") +
                "FROM sys.parameters p JOIN sys.types t ON t.user_type_id = p.user_type_id " +
                "JOIN sys.objects o ON o.object_id = p.object_id " +
                (parameterText
                    ? "LEFT JOIN sys.sql_modules m ON m.object_id = p.object_id AND p.parameter_id = 1 " +
                      "OUTER APPLY (SELECT TOP (1) PATINDEX(" + LastParamPattern + ", m.definition) AS pos FROM sys.parameters lp " +
                      "WHERE m.object_id IS NOT NULL AND lp.object_id = p.object_id ORDER BY lp.parameter_id DESC) hc "
                    : "") +
                "WHERE p.parameter_id > 0 AND o.is_ms_shipped = 0 AND o.type IN (" + ParamTypes + ")");
            Set("foreignKeys",
                "SELECT fk.object_id, fk.name, fk.parent_object_id, fk.referenced_object_id, pc.name, rc.name " +
                "FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id " +
                "JOIN sys.columns pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id " +
                "JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id " +
                "WHERE fk.is_ms_shipped = 0 ORDER BY fk.object_id, fkc.constraint_column_id");
            Set("databases",
                "SELECT name, state_desc, CONVERT(int, HAS_DBACCESS(name)) FROM sys.databases");
            Set("triggers", TriggerSelect);
            Set("stamp", StampSelect);
            return sql.ToString();
        }

        // Column count is deliberately not part of the probe: counting sys.columns costs ~190 ms on 100k columns. Any column change bumps the owner's modify_date.
        private const string StampSelect =
            "SELECT MAX(m), COUNT_BIG(*) FROM (" +
            "SELECT o.modify_date AS m FROM sys.objects o" + TtJoin + "WHERE " + UserObject + " AND o.type IN (" + ObjectTypes + ") " +
            "UNION ALL SELECT t.modify_date FROM sys.triggers t WHERE t.is_ms_shipped = 0 AND t.parent_class IN (0, 1)) x";

        // DML triggers (parent_class 1) and database DDL triggers (parent_class 0, empty schema). The 5th column feeds the change stamp.
        private const string TriggerSelect =
            "SELECT t.object_id, ISNULL(SCHEMA_NAME(o.schema_id), N''), t.name, " +
            "CASE WHEN t.parent_class = 0 THEN N'DATABASE' ELSE SCHEMA_NAME(o.schema_id) + N'.' + o.name END, t.modify_date " +
            "FROM sys.triggers t LEFT JOIN sys.objects o ON o.object_id = t.parent_id " +
            "WHERE t.is_ms_shipped = 0 AND t.parent_class IN (0, 1)";

        /// <summary>The cheap change-detector batch alone.</summary>
        public static string BuildStampQuery() => Prefix + StampSelect + ";";
    }
}
