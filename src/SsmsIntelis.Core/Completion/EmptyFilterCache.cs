using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SsmsIntelis.Core.Catalog;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>
    /// Sorted top-K candidates of the unqualified object list for an empty filter, cached per catalog snapshot
    /// (identity of the <see cref="ISchemaCatalog.Objects"/> list) and per candidate-kind set, default schema, context and K.
    /// A new snapshot has a new list, so the old entries are dropped with it (weak table).
    /// </summary>
    internal static class EmptyFilterCache
    {
        private const int MaxEntries = 8;

        private sealed class Entry
        {
            public ObjectKinds Wanted;
            public string Schema = string.Empty;
            public ContextKind Context;
            public int Capacity;
            public Candidate[] Items = null!;
        }

        private sealed class Slot
        {
            public int Count;
            public CatalogObject First;
            public CatalogObject Last;
            public readonly Entry?[] Entries = new Entry?[MaxEntries];
            public int Next;
        }

        private static readonly ConditionalWeakTable<IReadOnlyList<CatalogObject>, Slot> Table = new ConditionalWeakTable<IReadOnlyList<CatalogObject>, Slot>();

        public static Candidate[] Get(IReadOnlyList<CatalogObject> objects, ObjectKinds wanted, string defaultSchema, ContextKind context, int capacity)
        {
            int count = objects.Count;
            Slot slot = Table.GetValue(objects, _ => new Slot());
            lock (slot)
            {
                // Cheap guard against a list that was mutated in place.
                CatalogObject first = count > 0 ? objects[0] : default;
                CatalogObject last = count > 0 ? objects[count - 1] : default;
                if (slot.Count != count || !SameObject(slot.First, first) || !SameObject(slot.Last, last))
                {
                    for (int i = 0; i < slot.Entries.Length; i++) slot.Entries[i] = null;
                    slot.Count = count;
                    slot.First = first;
                    slot.Last = last;
                }

                for (int i = 0; i < slot.Entries.Length; i++)
                {
                    Entry? e = slot.Entries[i];
                    if (e != null && e.Wanted == wanted && e.Context == context && e.Capacity == capacity
                        && string.Equals(e.Schema, defaultSchema, System.StringComparison.Ordinal))
                    {
                        return e.Items;
                    }
                }

                using (var rk = new Ranker(context, string.Empty, true, capacity))
                {
                    CandidateProvider.AddCatalogObjectsTo(rk, objects, wanted, defaultSchema);
                    var entry = new Entry { Wanted = wanted, Schema = defaultSchema, Context = context, Capacity = capacity, Items = rk.DrainCandidates() };
                    slot.Entries[slot.Next] = entry;
                    slot.Next = (slot.Next + 1) % MaxEntries;
                    return entry.Items;
                }
            }
        }

        private static bool SameObject(CatalogObject a, CatalogObject b) => a.Id == b.Id && ReferenceEquals(a.Name, b.Name);
    }
}
