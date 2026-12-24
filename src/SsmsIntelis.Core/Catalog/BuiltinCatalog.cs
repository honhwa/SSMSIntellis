using System;
using System.Collections.Generic;
using System.IO;

namespace SsmsIntelis.Core.Catalog
{
    /// <summary>Category of a built-in function.</summary>
    public enum FunctionCategory : byte
    {
        /// <summary>Scalar function.</summary>
        Scalar,
        /// <summary>Aggregate function.</summary>
        Aggregate,
        /// <summary>Window function.</summary>
        Window,
        /// <summary>Rowset function.</summary>
        Rowset,
    }

    /// <summary>Syntax flags of a built-in data type.</summary>
    [Flags]
    public enum BuiltinTypeFlags : byte
    {
        /// <summary>No arguments.</summary>
        None = 0,
        /// <summary>Takes a length.</summary>
        Length = 1,
        /// <summary>Accepts MAX.</summary>
        Max = 2,
        /// <summary>Takes a precision.</summary>
        Precision = 4,
        /// <summary>Takes a scale.</summary>
        Scale = 8,
    }

    /// <summary>A built-in function.</summary>
    public readonly struct BuiltinFunction
    {
        /// <summary>Creates an entry.</summary>
        /// <param name="name">Function name.</param>
        /// <param name="category">Category.</param>
        /// <param name="sinceMajor">First SQL Server major version.</param>
        /// <param name="noParentheses">True when called without parentheses.</param>
        public BuiltinFunction(string name, FunctionCategory category, byte sinceMajor, bool noParentheses)
        {
            Name = name;
            Category = category;
            SinceMajor = sinceMajor;
            NoParentheses = noParentheses;
        }

        /// <summary>Function name.</summary>
        public string Name { get; }

        /// <summary>Category.</summary>
        public FunctionCategory Category { get; }

        /// <summary>First SQL Server major version.</summary>
        public byte SinceMajor { get; }

        /// <summary>True when called without parentheses.</summary>
        public bool NoParentheses { get; }

        /// <summary>True for aggregate functions.</summary>
        public bool IsAggregate => Category == FunctionCategory.Aggregate;
    }

    /// <summary>A built-in data type.</summary>
    public readonly struct BuiltinType
    {
        /// <summary>Creates an entry.</summary>
        /// <param name="name">Type name.</param>
        /// <param name="sinceMajor">First SQL Server major version.</param>
        /// <param name="flags">Syntax flags.</param>
        public BuiltinType(string name, byte sinceMajor, BuiltinTypeFlags flags)
        {
            Name = name;
            SinceMajor = sinceMajor;
            Flags = flags;
        }

        /// <summary>Type name.</summary>
        public string Name { get; }

        /// <summary>First SQL Server major version.</summary>
        public byte SinceMajor { get; }

        /// <summary>Syntax flags.</summary>
        public BuiltinTypeFlags Flags { get; }
    }

    /// <summary>Built-in functions, types, variables and system objects. Immutable and thread-safe.</summary>
    public sealed class BuiltinCatalog
    {
        private static readonly Lazy<BuiltinCatalog> DefaultLazy = new Lazy<BuiltinCatalog>(LoadDefault, true);

        private static readonly CatalogColumn[] NoColumns = new CatalogColumn[0];
        private static readonly CatalogParameter[] NoParameters = new CatalogParameter[0];

        private readonly BuiltinFunction[] _functions;
        private readonly Dictionary<string, BuiltinFunction> _functionsByName;
        private readonly BuiltinType[] _types;
        private readonly string[] _systemVariables;
        private readonly CatalogObject[] _systemObjects;
        private readonly CatalogColumn[][] _columns;
        private readonly CatalogParameter[][] _parameters;

        internal BuiltinCatalog(
            BuiltinFunction[] functions,
            BuiltinType[] types,
            string[] systemVariables,
            CatalogObject[] systemObjects,
            CatalogColumn[][] columns,
            CatalogParameter[][] parameters)
        {
            _functions = functions;
            _types = types;
            _systemVariables = systemVariables;
            _systemObjects = systemObjects;
            _columns = columns;
            _parameters = parameters;
            _functionsByName = new Dictionary<string, BuiltinFunction>(functions.Length, StringComparer.OrdinalIgnoreCase);
            foreach (BuiltinFunction f in functions)
            {
                if (!_functionsByName.ContainsKey(f.Name))
                {
                    _functionsByName.Add(f.Name, f);
                }
            }
        }

        /// <summary>The catalog parsed from the embedded resource (empty when it cannot be loaded; see <see cref="LastLoadError"/>).</summary>
        public static BuiltinCatalog Default => DefaultLazy.Value;

        /// <summary>The last load or parse problem (unknown format, unreadable resource); null when none. Never thrown.</summary>
        public static Exception? LastLoadError { get; internal set; }

        /// <summary>Parses a catalog from text. Never throws for malformed content; returns an empty catalog and sets <see cref="LastLoadError"/> instead.</summary>
        /// <param name="reader">Source reader.</param>
        public static BuiltinCatalog Parse(TextReader reader) => BuiltinCatalogParser.Parse(reader);

        /// <summary>Functions sorted OrdinalIgnoreCase. SinceMajor 0 means unknown ("?").</summary>
        public IReadOnlyList<BuiltinFunction> Functions => _functions;

        /// <summary>Data types.</summary>
        public IReadOnlyList<BuiltinType> DataTypes => _types;

        /// <summary>System variables such as "@@ROWCOUNT".</summary>
        public IReadOnlyList<string> SystemVariables => _systemVariables;

        /// <summary>sys.* and INFORMATION_SCHEMA.* objects (negative ids).</summary>
        public IReadOnlyList<CatalogObject> SystemObjects => _systemObjects;

        /// <summary>Finds a function (OrdinalIgnoreCase).</summary>
        /// <param name="name">Function name.</param>
        /// <param name="function">The function when found.</param>
        public bool TryGetFunction(string name, out BuiltinFunction function)
        {
            if (name != null && _functionsByName.TryGetValue(name, out function))
            {
                return true;
            }

            function = default;
            return false;
        }

        /// <summary>Columns of a system object.</summary>
        /// <param name="systemObjectId">System object id.</param>
        public IReadOnlyList<CatalogColumn> GetSystemColumns(int systemObjectId)
        {
            int index = -systemObjectId - 1;
            return systemObjectId < 0 && index < _columns.Length ? _columns[index] : NoColumns;
        }

        /// <summary>Parameters of a system object.</summary>
        /// <param name="systemObjectId">System object id.</param>
        public IReadOnlyList<CatalogParameter> GetSystemParameters(int systemObjectId)
        {
            int index = -systemObjectId - 1;
            return systemObjectId < 0 && index < _parameters.Length ? _parameters[index] : NoParameters;
        }

        internal static BuiltinCatalog CreateEmpty() => new BuiltinCatalog(
            new BuiltinFunction[0], new BuiltinType[0], new string[0], new CatalogObject[0], new CatalogColumn[0][], new CatalogParameter[0][]);

        private static BuiltinCatalog LoadDefault()
        {
            try
            {
                using (System.IO.Stream? stream = typeof(BuiltinCatalog).Assembly.GetManifestResourceStream("SsmsIntelis.Core.Catalog.BuiltinCatalog.txt"))
                {
                    if (stream == null)
                    {
                        LastLoadError = new FileNotFoundException("Embedded resource BuiltinCatalog.txt not found.");
                        return CreateEmpty();
                    }

                    using (var reader = new StreamReader(stream, new System.Text.UTF8Encoding(false), false, 64 * 1024))
                    {
                        return Parse(reader);
                    }
                }
            }
            catch (Exception ex)
            {
                LastLoadError = ex;
                return CreateEmpty();
            }
        }
    }
}
