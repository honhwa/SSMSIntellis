using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SsmsIntelis.Core.Catalog;

namespace SsmsIntelis.TestKit
{
    /// <summary>Fixture catalogs used by tests, the Playground and the benchmarks.</summary>
    public static class Fixture
    {
        private static readonly Lazy<InMemorySchemaCatalog> IntelisTestLazy =
            new Lazy<InMemorySchemaCatalog>(LoadIntelisTest);

        /// <summary>The embedded IntelisTest fixture (test-kit.md section 5).</summary>
        public static ISchemaCatalog IntelisTest => IntelisTestLazy.Value;

        /// <summary>
        /// Marker for script-local mode (no catalog). <see cref="CompletionAssert"/> passes a null catalog to the
        /// engine when it sees this instance; a real null argument means "use IntelisTest".
        /// </summary>
        public static ISchemaCatalog ScriptLocal { get; } = new ScriptLocalMarker();

        /// <summary>Parses a catalog in the fixture text format.</summary>
        public static InMemorySchemaCatalog Parse(TextReader reader)
        {
            InMemorySchemaCatalog cat = null;
            var pendingSynonyms = new List<KeyValuePair<int, string>>();
            var fks = new List<string[]>();
            string line;
            int lineNo = 0;
            while ((line = reader.ReadLine()) != null)
            {
                lineNo++;
                if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split('\t');
                switch (f[0])
                {
                    case "db":
                        cat = new InMemorySchemaCatalog(f[1], f[2]);
                        break;
                    case "databases":
                        for (int i = 1; i < f.Length; i++) cat.AddDatabase(f[i]);
                        break;
                    case "schema":
                        cat.AddSchema(f[1]);
                        break;
                    case "object":
                    {
                        int id = cat.AddObject(f[1], f[2], MapKind(f[3], lineNo));
                        if (f.Length > 4 && f[4].Length > 0) pendingSynonyms.Add(new KeyValuePair<int, string>(id, f[4]));
                        break;
                    }
                    case "column":
                        cat.AddColumn(Lookup(cat, f[1], lineNo), f[2], f[3], f.Length > 4 ? MapColumnFlags(f[4], lineNo) : ColumnFlags.None);
                        break;
                    case "param":
                        cat.AddParameter(Lookup(cat, f[1], lineNo), f[2], f[3], f[4] == "out", f[5] == "default");
                        break;
                    case "fk":
                        fks.Add(f);
                        break;
                    default:
                        throw new FormatException("Unknown catalog record '" + f[0] + "' at line " + lineNo);
                }
            }
            foreach (var syn in pendingSynonyms)
                cat.SetSynonymTarget(syn.Key, Lookup(cat, syn.Value, 0));
            foreach (var f in fks)
                cat.AddForeignKey(f[1], Lookup(cat, f[2], 0), f[3].Split(','), Lookup(cat, f[4], 0), f[5].Split(','));
            return cat;
        }

        /// <summary>
        /// Builds a deterministic synthetic catalog for benchmarks: the same arguments always give the same names.
        /// Names look like <c>Table0001</c> and <c>CustomerAddress0001</c>.
        /// </summary>
        public static ISchemaCatalog Large(int objects, int columnsPerObject, int seed)
        {
            string[] prefixes = { "Table", "Customer", "CustomerAddress", "Order", "OrderLine", "Product", "ProductCategory", "Invoice", "InvoicePayment", "Employee", "SalesRegion", "Account", "AuditLog", "Shipment" };
            string[] words = { "Id", "Name", "Code", "Date", "Amount", "Status", "Total", "Created", "Modified", "Quantity", "Price", "Description", "Type", "Flag", "Number" };
            string[] types = { "int", "nvarchar(50)", "datetime2(7)", "money", "bit", "uniqueidentifier" };
            string[] schemas = { "dbo", "Sales", "hr" };

            var cat = new InMemorySchemaCatalog("Large", "dbo");
            cat.AddDatabase("master");
            cat.AddDatabase("tempdb");
            foreach (var s in schemas) cat.AddSchema(s);

            // Own LCG: System.Random sequences are not guaranteed identical across runtimes.
            uint state = unchecked((uint)seed * 2654435761u + 12345u);
            Func<int, int> next = max =>
            {
                state = unchecked(state * 1664525u + 1013904223u);
                return (int)((state >> 8) % (uint)max);
            };

            for (int i = 0; i < objects; i++)
            {
                string schema = schemas[next(schemas.Length)];
                string name = prefixes[next(prefixes.Length)] + (i + 1).ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
                var kind = next(10) == 0 ? ObjectKinds.View : ObjectKinds.Table;
                int id = cat.AddObject(schema, name, kind);
                for (int c = 0; c < columnsPerObject; c++)
                {
                    string col = c == 0 ? name + "Id" : words[next(words.Length)] + (c + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    cat.AddColumn(id, col, c == 0 ? "int" : types[next(types.Length)], c == 0 ? ColumnFlags.PrimaryKey : ColumnFlags.None);
                }
            }
            return cat;
        }

        private static InMemorySchemaCatalog LoadIntelisTest()
        {
            var asm = typeof(Fixture).Assembly;
            string resource = null;
            foreach (var n in asm.GetManifestResourceNames())
                if (n.EndsWith("IntelisTest.catalog.txt", StringComparison.Ordinal)) { resource = n; break; }
            if (resource == null) throw new InvalidOperationException("Embedded resource IntelisTest.catalog.txt not found.");
            using (var stream = asm.GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream))
                return Parse(reader);
        }

        private static int Lookup(InMemorySchemaCatalog cat, string qualified, int lineNo)
        {
            int dot = qualified.IndexOf('.');
            if (dot > 0 && cat.TryGetObject(qualified.Substring(0, dot), qualified.Substring(dot + 1), out var o)) return o.Id;
            throw new FormatException("Unknown object '" + qualified + "' (line " + lineNo + ")");
        }

        private static ObjectKinds MapKind(string code, int lineNo)
        {
            switch (code)
            {
                case "U": return ObjectKinds.Table;
                case "V": return ObjectKinds.View;
                case "IF":
                case "TF": return ObjectKinds.TableFunction;
                case "FN": return ObjectKinds.ScalarFunction;
                case "P": return ObjectKinds.Procedure;
                case "SN": return ObjectKinds.Synonym;
                case "TT": return ObjectKinds.TableType;
                default: throw new FormatException("Unknown object kind '" + code + "' (line " + lineNo + ")");
            }
        }

        private static ColumnFlags MapColumnFlags(string list, int lineNo)
        {
            var flags = ColumnFlags.None;
            if (list.Length == 0) return flags;
            foreach (var t in list.Split(','))
            {
                switch (t)
                {
                    case "null": flags |= ColumnFlags.Nullable; break;
                    case "identity": flags |= ColumnFlags.Identity; break;
                    case "computed": flags |= ColumnFlags.Computed; break;
                    case "hidden": flags |= ColumnFlags.Hidden; break;
                    case "genalways": flags |= ColumnFlags.GeneratedAlways; break;
                    case "pk": flags |= ColumnFlags.PrimaryKey; break;
                    case "rowversion": flags |= ColumnFlags.RowVersion; break;
                    default: throw new FormatException("Unknown column flag '" + t + "' (line " + lineNo + ")");
                }
            }
            return flags;
        }

        private sealed class ScriptLocalMarker : ISchemaCatalog
        {
            public string DatabaseName => "";
            public string DefaultSchema => "dbo";
            public IReadOnlyList<string> Databases => new string[0];
            public IReadOnlyList<string> Schemas => new string[0];
            public IReadOnlyList<CatalogObject> Objects => new CatalogObject[0];
            public bool TryGetObject(string schemaOrNull, string name, out CatalogObject obj) { obj = default(CatalogObject); return false; }
            public IReadOnlyList<CatalogColumn> GetColumns(int objectId) => new CatalogColumn[0];
            public IReadOnlyList<CatalogParameter> GetParameters(int objectId) => new CatalogParameter[0];
            public IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId) => new CatalogForeignKey[0];
        }
    }
}
