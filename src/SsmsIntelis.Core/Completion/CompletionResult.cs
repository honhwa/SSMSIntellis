using System;
using System.Collections.Generic;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>Result of a completion request.</summary>
    public sealed class CompletionResult
    {
        /// <summary>The empty result.</summary>
        public static CompletionResult Empty { get; } = new CompletionResult(CompletionContext.None, new CompletionItem[0]);

        internal CompletionResult(CompletionContext context, IReadOnlyList<CompletionItem> items, bool capped = false)
        {
            Context = context ?? throw new ArgumentNullException(nameof(context));
            Items = items ?? throw new ArgumentNullException(nameof(items));
            Capped = capped;
        }

        /// <summary>
        /// True when more candidates matched than MaxItems kept. Refiltering these items then cannot find the dropped ones:
        /// a longer filter needs a fresh computation.
        /// </summary>
        public bool Capped { get; }

        /// <summary>The analyzed context.</summary>
        public CompletionContext Context { get; }

        /// <summary>Ranked items.</summary>
        public IReadOnlyList<CompletionItem> Items { get; }
    }
}
