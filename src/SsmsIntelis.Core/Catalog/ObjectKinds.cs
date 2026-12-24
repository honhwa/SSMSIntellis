using System;

namespace SsmsIntelis.Core.Catalog
{
    /// <summary>Kinds of catalog objects.</summary>
    [Flags]
    public enum ObjectKinds : ushort
    {
        /// <summary>None.</summary>
        None = 0,
        /// <summary>Table.</summary>
        Table = 1,
        /// <summary>View.</summary>
        View = 2,
        /// <summary>Table-valued function.</summary>
        TableFunction = 4,
        /// <summary>Scalar function.</summary>
        ScalarFunction = 8,
        /// <summary>Stored procedure.</summary>
        Procedure = 16,
        /// <summary>Synonym.</summary>
        Synonym = 32,
        /// <summary>User-defined table type.</summary>
        TableType = 64,
        /// <summary>Sequence.</summary>
        Sequence = 128,
        /// <summary>Aggregate function.</summary>
        AggregateFunction = 256,
        /// <summary>DML trigger (Schema = the parent's schema) or database DDL trigger (Schema = "").</summary>
        Trigger = 512,
    }

    /// <summary>Column attributes.</summary>
    [Flags]
    public enum ColumnFlags : ushort
    {
        /// <summary>None.</summary>
        None = 0,
        /// <summary>Nullable.</summary>
        Nullable = 1,
        /// <summary>Identity column.</summary>
        Identity = 2,
        /// <summary>Computed column.</summary>
        Computed = 4,
        /// <summary>Hidden column.</summary>
        Hidden = 8,
        /// <summary>GENERATED ALWAYS column.</summary>
        GeneratedAlways = 16,
        /// <summary>Part of the primary key.</summary>
        PrimaryKey = 32,
        /// <summary>rowversion / timestamp column.</summary>
        RowVersion = 64,
        /// <summary>Graph internal column.</summary>
        GraphInternal = 128,
    }
}
