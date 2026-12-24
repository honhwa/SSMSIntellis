using System;
using System.Collections.Generic;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>Result of a completion request.</summary>
    public sealed class CompletionResult
    {
        /// <summary>The empty result.</summary>
        public static CompletionResult Empty { get; } = new CompletionResult(CompletionContext.None, new CompletionItem[0]);

        internal CompletionResult(CompletionContext context, IReadOnlyList<CompletionItem> items)
        {
            Context = context ?? throw new ArgumentNullException(nameof(context));
            Items = items ?? throw new ArgumentNullException(nameof(items));
        }

        /// <summary>The analyzed context.</summary>
        public CompletionContext Context { get; }

        /// <summary>Ranked items.</summary>
        public IReadOnlyList<CompletionItem> Items { get; }
    }
}
