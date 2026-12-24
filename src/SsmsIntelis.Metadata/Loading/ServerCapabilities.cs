namespace SsmsIntelis.Metadata.Loading
{
    /// <summary>Server and database facts that decide which columns the metadata batch may reference (P-16).</summary>
    public sealed class ServerCapabilities
    {
        /// <summary>Creates capabilities.</summary>
        public ServerCapabilities(int majorVersion, int engineEdition, bool isReadOnly, bool hasIsHidden, bool hasGeneratedAlways, bool hasGraphType)
        {
            MajorVersion = majorVersion;
            EngineEdition = engineEdition;
            IsReadOnly = isReadOnly;
            HasIsHidden = hasIsHidden;
            HasGeneratedAlways = hasGeneratedAlways;
            HasGraphType = hasGraphType;
        }

        /// <summary>Major product version (13 = 2016).</summary>
        public int MajorVersion { get; }

        /// <summary>SERVERPROPERTY('EngineEdition') (5 = Azure SQL DB, 8 = MI).</summary>
        public int EngineEdition { get; }

        /// <summary>True when the current database is READ_ONLY.</summary>
        public bool IsReadOnly { get; }

        /// <summary>sys.columns.is_hidden exists.</summary>
        public bool HasIsHidden { get; }

        /// <summary>sys.columns.generated_always_type exists.</summary>
        public bool HasGeneratedAlways { get; }

        /// <summary>sys.columns.graph_type exists.</summary>
        public bool HasGraphType { get; }
    }
}
