namespace SsmsIntelis.Core.Catalog
{
    /// <summary>A named database object.</summary>
    public readonly struct CatalogObject
    {
        /// <summary>Creates an object entry.</summary>
        /// <param name="id">Object id (negative for system objects).</param>
        /// <param name="schema">Schema name.</param>
        /// <param name="name">Object name.</param>
        /// <param name="kind">Object kind.</param>
        /// <param name="synonymTargetId">Target object id for synonyms; -1 for none.</param>
        public CatalogObject(int id, string schema, string name, ObjectKinds kind, int synonymTargetId = -1)
        {
            Id = id;
            Schema = schema;
            Name = name;
            Kind = kind;
            SynonymTargetId = synonymTargetId;
            ParentName = null;
        }

        /// <summary>Creates an object entry with a parent (triggers).</summary>
        /// <param name="id">Object id.</param>
        /// <param name="schema">Schema name.</param>
        /// <param name="name">Object name.</param>
        /// <param name="kind">Object kind.</param>
        /// <param name="synonymTargetId">Target object id for synonyms; -1 for none.</param>
        /// <param name="parentName">Trigger: "schema.table" of the parent, or "DATABASE" for DDL triggers; else null.</param>
        public CatalogObject(int id, string schema, string name, ObjectKinds kind, int synonymTargetId, string? parentName)
        {
            Id = id;
            Schema = schema;
            Name = name;
            Kind = kind;
            SynonymTargetId = synonymTargetId;
            ParentName = parentName;
        }

        /// <summary>Trigger parent ("schema.table" or "DATABASE"); null for other kinds.</summary>
        public string? ParentName { get; }

        /// <summary>Object id.</summary>
        public int Id { get; }

        /// <summary>Schema name.</summary>
        public string Schema { get; }

        /// <summary>Object name.</summary>
        public string Name { get; }

        /// <summary>Object kind.</summary>
        public ObjectKinds Kind { get; }

        /// <summary>Synonym target id, -1 when none.</summary>
        public int SynonymTargetId { get; }
    }

    /// <summary>A column of a table-like object.</summary>
    public readonly struct CatalogColumn
    {
        /// <summary>Creates a column entry.</summary>
        /// <param name="name">Column name.</param>
        /// <param name="typeName">Display type name.</param>
        /// <param name="ordinal">Position in the object.</param>
        /// <param name="flags">Column flags.</param>
        public CatalogColumn(string name, string typeName, int ordinal, ColumnFlags flags)
        {
            Name = name;
            TypeName = typeName;
            Ordinal = ordinal;
            Flags = flags;
        }

        /// <summary>Column name.</summary>
        public string Name { get; }

        /// <summary>Display type name.</summary>
        public string TypeName { get; }

        /// <summary>Position in the object.</summary>
        public int Ordinal { get; }

        /// <summary>Column flags.</summary>
        public ColumnFlags Flags { get; }
    }

    /// <summary>A parameter of a procedure or function.</summary>
    public readonly struct CatalogParameter
    {
        /// <summary>Creates a parameter entry.</summary>
        /// <param name="name">Parameter name including '@'.</param>
        /// <param name="typeName">Display type name.</param>
        /// <param name="ordinal">Position.</param>
        /// <param name="isOutput">True for OUTPUT parameters.</param>
        /// <param name="hasDefault">True when a default exists.</param>
        public CatalogParameter(string name, string typeName, int ordinal, bool isOutput, bool hasDefault)
        {
            Name = name;
            TypeName = typeName;
            Ordinal = ordinal;
            IsOutput = isOutput;
            HasDefault = hasDefault;
        }

        /// <summary>Parameter name.</summary>
        public string Name { get; }

        /// <summary>Display type name.</summary>
        public string TypeName { get; }

        /// <summary>Position.</summary>
        public int Ordinal { get; }

        /// <summary>True for OUTPUT parameters.</summary>
        public bool IsOutput { get; }

        /// <summary>True when a default exists.</summary>
        public bool HasDefault { get; }
    }
}
