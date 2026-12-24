using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Host.Presentation;

namespace SsmsIntelis.Host.Completion
{
    /// <summary>Immutable result of a compute or refilter.</summary>
    public sealed class PresentedList
    {
        /// <summary>An empty list.</summary>
        public static PresentedList Empty { get; } = new PresentedList(CompletionContext.None, new PresentedItem[0], string.Empty);

        /// <summary>Creates a list.</summary>
        public PresentedList(CompletionContext context, IReadOnlyList<PresentedItem> items, string typed, IReadOnlyList<PresentedItem>? pool = null,
            bool capped = false, string? computed = null)
        {
            Context = context;
            Items = items;
            Typed = typed;
            Pool = pool ?? items;
            Capped = capped;
            Computed = computed ?? typed;
        }

        /// <summary>The filter the engine computed <see cref="Pool"/> for (kept by refilters, unlike <see cref="Typed"/>).</summary>
        public string Computed { get; }

        /// <summary>
        /// The engine kept only MaxItems of more matches: <see cref="Pool"/> is incomplete, so a changed filter needs a fresh
        /// computation (see <see cref="CompletionController.NeedsRecompute"/>), not a refilter.
        /// </summary>
        public bool Capped { get; }

        /// <summary>The analysis context the list belongs to.</summary>
        public CompletionContext Context { get; }
        /// <summary>The rows in display order.</summary>
        public IReadOnlyList<PresentedItem> Items { get; }
        /// <summary>
        /// Every candidate a refilter may bring back, including rows hidden for now (short-filter substring matches,
        /// G3); <see cref="Items"/> is the visible subset in the same order.
        /// </summary>
        public IReadOnlyList<PresentedItem> Pool { get; }
        /// <summary>The filter text the rows were ranked against.</summary>
        public string Typed { get; }
    }
}
