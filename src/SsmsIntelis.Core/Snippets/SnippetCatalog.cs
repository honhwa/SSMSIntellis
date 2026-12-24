using System;
using System.Collections.Generic;

namespace SsmsIntelis.Core.Snippets
{
    /// <summary>Snippets sorted by name (OrdinalIgnoreCase, unique).</summary>
    public sealed class SnippetCatalog
    {
        private const string DefaultResource = "SsmsIntelis.Core.Snippets.DefaultSnippets.json";
        private static readonly Snippet[] None = new Snippet[0];
        private static readonly Lazy<SnippetCatalog> DefaultLazy = new Lazy<SnippetCatalog>(LoadDefault, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);
        private readonly Snippet[] _items;

        /// <summary>A catalog without snippets.</summary>
        public static SnippetCatalog Empty { get; } = new SnippetCatalog(None);

        /// <summary>The embedded default snippets (lowest layer).</summary>
        public static SnippetCatalog Default => DefaultLazy.Value;

        /// <summary>
        /// Parses a snippet file (JSON array of objects with name, description, body). Invalid entries are skipped with one
        /// message each; a file that is not valid JSON structure gives an empty catalog and one message. Never throws.
        /// A repeated name in one file: the last entry wins.
        /// </summary>
        /// <param name="json">File text (a BOM is ignored).</param>
        /// <param name="errorSink">Receives one message per problem; may be null.</param>
        public static SnippetCatalog Parse(string json, Action<string>? errorSink)
        {
            List<Snippet> list = SnippetJsonReader.Read(json, errorSink);
            if (list.Count == 0) return Empty;
            var map = new Dictionary<string, Snippet>(list.Count, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
            {
                map[list[i].Name] = list[i];
            }

            return FromMap(map);
        }

        /// <summary>Merges layers; a later (higher) layer replaces a snippet of the same name.</summary>
        /// <param name="layersLowToHigh">Catalogs from the lowest to the highest layer; null entries are ignored.</param>
        public static SnippetCatalog Merge(params SnippetCatalog[] layersLowToHigh)
        {
            if (layersLowToHigh == null || layersLowToHigh.Length == 0) return Empty;
            var map = new Dictionary<string, Snippet>(StringComparer.OrdinalIgnoreCase);
            for (int l = 0; l < layersLowToHigh.Length; l++)
            {
                SnippetCatalog? layer = layersLowToHigh[l];
                if (layer == null) continue;
                Snippet[] items = layer._items;
                for (int i = 0; i < items.Length; i++)
                {
                    map[items[i].Name] = items[i];
                }
            }

            return FromMap(map);
        }

        private static SnippetCatalog FromMap(Dictionary<string, Snippet> map)
        {
            if (map.Count == 0) return Empty;
            var arr = new Snippet[map.Count];
            map.Values.CopyTo(arr, 0);
            Array.Sort(arr, NameComparer.Instance);
            return new SnippetCatalog(arr);
        }

        private static SnippetCatalog LoadDefault()
        {
            try
            {
                using (System.IO.Stream? s = typeof(SnippetCatalog).Assembly.GetManifestResourceStream(DefaultResource))
                {
                    if (s == null) return Empty;
                    using (var reader = new System.IO.StreamReader(s, new System.Text.UTF8Encoding(false), true))
                    {
                        return Parse(reader.ReadToEnd(), null);
                    }
                }
            }
            catch (Exception)
            {
                return Empty;
            }
        }

        private sealed class NameComparer : IComparer<Snippet>
        {
            public static readonly NameComparer Instance = new NameComparer();

            public int Compare(Snippet x, Snippet y) => string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Wraps an array already sorted by name (OrdinalIgnoreCase) with unique names.</summary>
        internal SnippetCatalog(Snippet[] sortedUnique)
        {
            _items = sortedUnique;
        }

        /// <summary>Snippets sorted by name.</summary>
        public IReadOnlyList<Snippet> Items => _items;

        /// <summary>Finds a snippet by name (OrdinalIgnoreCase).</summary>
        /// <param name="name">Snippet name.</param>
        /// <param name="snippet">The snippet when found.</param>
        public bool TryGet(string name, out Snippet snippet)
        {
            int lo = 0;
            int hi = _items.Length - 1;
            if (name != null)
            {
                while (lo <= hi)
                {
                    int mid = lo + ((hi - lo) >> 1);
                    int c = string.Compare(_items[mid].Name, name, StringComparison.OrdinalIgnoreCase);
                    if (c == 0)
                    {
                        snippet = _items[mid];
                        return true;
                    }

                    if (c < 0) lo = mid + 1;
                    else hi = mid - 1;
                }
            }

            snippet = null!;
            return false;
        }
    }
}
