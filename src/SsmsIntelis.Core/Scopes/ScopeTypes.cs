using System.Collections.Generic;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Scopes
{
    /// <summary>Kind of a source in a FROM / DML target (scopes-symbols.md section 1).</summary>
    internal enum SourceKind : byte
    {
        /// <summary>Table, view, synonym, or unknown name; resolved through the catalog later.</summary>
        CatalogObject,
        /// <summary>User-defined table-valued function.</summary>
        TableFunction,
        /// <summary>Built-in rowset function (STRING_SPLIT, OPENROWSET, ...).</summary>
        RowsetFunction,
        /// <summary>Derived table <c>(SELECT ...) alias</c>.</summary>
        Derived,
        /// <summary>Table value constructor <c>(VALUES ...) alias (c1, c2)</c>.</summary>
        Values,
        /// <summary>Common table expression.</summary>
        Cte,
        /// <summary>Temp table (#t, ##t).</summary>
        TempTable,
        /// <summary>Table variable (@t).</summary>
        TableVariable,
        /// <summary>OPENJSON rowset.</summary>
        OpenJson,
        /// <summary>PIVOT output.</summary>
        Pivot,
        /// <summary>UNPIVOT output.</summary>
        Unpivot,
        /// <summary>OUTPUT pseudo table <c>inserted</c>.</summary>
        Inserted,
        /// <summary>OUTPUT pseudo table <c>deleted</c>.</summary>
        Deleted,
    }

    /// <summary>A column known from the script (not from the catalog).</summary>
    internal sealed class ColumnSymbol
    {
        /// <summary>Creates a column.</summary>
        /// <param name="name">Column name.</param>
        /// <param name="typeName">Normalized type name, or null when unknown.</param>
        public ColumnSymbol(string name, string? typeName = null)
        {
            Name = name;
            TypeName = typeName;
        }

        /// <summary>Column name.</summary>
        public string Name { get; set; }

        /// <summary>Type name in catalog format (scopes-symbols.md section 4); null = unknown.</summary>
        public string? TypeName { get; set; }

        /// <summary>SELECT INTO / derived column copied from a catalog column: the table (resolved at completion time).</summary>
        public MultiPartName? DeferredTable { get; set; }

        /// <summary>SELECT INTO / derived column copied from a catalog column: the column name.</summary>
        public string? DeferredColumn { get; set; }
    }

    /// <summary>One source of a query block.</summary>
    internal sealed class SourceRef
    {
        /// <summary>Alias, or null.</summary>
        public string? Alias { get; set; }

        /// <summary>Object name; null for Derived/Values.</summary>
        public MultiPartName? Name { get; set; }

        /// <summary>Source kind.</summary>
        public SourceKind Kind { get; set; }

        /// <summary>Explicit columns (derived, values, CTE, OPENJSON WITH, PIVOT); null = resolve through the catalog or the script symbols.</summary>
        public IReadOnlyList<ColumnSymbol>? Columns { get; set; }

        /// <summary>Derived-table (or CTE) body, for '*' expansion (P-07).</summary>
        public QueryBlock? Inner { get; set; }

        /// <summary>PIVOT/UNPIVOT/rowset: no FK join suggestions (P-07).</summary>
        public bool Opaque { get; set; }

        /// <summary>First token index.</summary>
        public int FirstToken { get; set; }

        /// <summary>Last token index.</summary>
        public int LastToken { get; set; }

        /// <summary>The qualifier users type: the alias, else the last name part.</summary>
        public string? ExposedName => Alias ?? Name?.Last;

        /// <summary>Token index of the ON keyword that follows this source, or -1.</summary>
        internal int OnToken { get; set; } = -1;
    }

    /// <summary>One item of a select list.</summary>
    internal sealed class SelectItem
    {
        /// <summary>Alias or last name part; null if unknown expression.</summary>
        public string? Name { get; set; }

        /// <summary>Plain column reference, else null.</summary>
        public MultiPartName? ColumnRef { get; set; }

        /// <summary>True for <c>*</c> and <c>x.*</c>.</summary>
        public bool IsStar { get; set; }

        /// <summary>Qualifier of <c>x.*</c>, else null.</summary>
        public MultiPartName? StarQualifier { get; set; }

        /// <summary>Type inferred from the expression (section 4); null = unknown or deferred.</summary>
        public string? InferredType { get; set; }

        /// <summary>First token of the expression (after <c>alias =</c>).</summary>
        public int FirstToken { get; set; }

        /// <summary>Last token of the expression, before AS/alias.</summary>
        public int LastToken { get; set; }
    }

    /// <summary>A SELECT (or DML) block with its sources.</summary>
    internal sealed class QueryBlock
    {
        /// <summary>Enclosing block (correlated references, P-04); null for statement-level blocks.</summary>
        public QueryBlock? Parent { get; set; }

        /// <summary>First token index.</summary>
        public int FirstToken { get; set; }

        /// <summary>Last token index.</summary>
        public int LastToken { get; set; }

        /// <summary>Sources in textual order.</summary>
        public List<SourceRef> Sources { get; } = new List<SourceRef>();

        /// <summary>Select items (empty for DML blocks).</summary>
        public List<SelectItem> SelectItems { get; } = new List<SelectItem>();

        /// <summary>Target of SELECT ... INTO, else null.</summary>
        public MultiPartName? IntoTarget { get; set; }

        /// <summary>Token index of the OUTPUT keyword of a DML block, or -1.</summary>
        internal int OutputToken { get; set; } = -1;

        /// <summary>Index into <see cref="Sources"/> of the last source visible from an ON clause at <paramref name="caretToken"/>.</summary>
        /// <param name="caretToken">Caret token index.</param>
        /// <returns>The index; the last source when no ON clause precedes the caret; -1 when there are no sources.</returns>
        public int OnClauseLimit(int caretToken)
        {
            int best = -1;
            for (int i = 0; i < Sources.Count; i++)
            {
                int on = Sources[i].OnToken;
                if (on >= 0 && on <= caretToken) best = i;
            }

            return best >= 0 ? best : Sources.Count - 1;
        }
    }

    /// <summary>A common table expression.</summary>
    internal sealed class CteDefinition
    {
        /// <summary>Creates a definition.</summary>
        /// <param name="name">CTE name.</param>
        public CteDefinition(string name)
        {
            Name = name;
        }

        /// <summary>CTE name.</summary>
        public string Name { get; }

        /// <summary>Explicit column list, else the anchor's select items.</summary>
        public IReadOnlyList<ColumnSymbol> Columns { get; set; } = new ColumnSymbol[0];

        /// <summary>Body block (the anchor of a recursive CTE); null when the body is missing.</summary>
        public QueryBlock? Body { get; set; }
    }
}
