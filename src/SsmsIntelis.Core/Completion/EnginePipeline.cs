using System;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>The internal pipeline stages behind <see cref="CompletionEngine"/>.</summary>
    internal static class EnginePipeline
    {
        internal static CompletionContext Analyze(DocumentState document, int caret, CompletionOptions options)
        {
            return Analysis.ContextAnalyzer.Analyze(document, caret, options.ExpandStar);
        }

        internal static CompletionResult GetCompletions(DocumentState document, int caret, ISchemaCatalog? catalog, CompletionOptions options)
        {
            CompletionContext context = Analysis.ContextAnalyzer.Analyze(document, caret, options.ExpandStar);
            if (context.Kind == ContextKind.None || context.Allowed == CandidateKinds.None)
            {
                return new CompletionResult(context, Array.Empty<CompletionItem>());
            }

            int length = document.Text.Length;
            int clamped = caret < 0 ? 0 : caret > length ? length : caret;
            DocumentState? patched = PatchUnterminatedIdentifier(document, context, clamped);
            try
            {
                using (var ranker = new Ranker(context.Kind, context.Filter, options.Ranked, options.MaxItems, options.KeepShortSubstrings))
                {
                    ranker.Usage = options.Usage;
                    if (options.Usage != null && catalog != null) ranker.CurrentOwner = new UsageOwner(catalog.DatabaseName);
                    var provider = new CandidateProvider(patched ?? document, context, clamped, catalog, ranker, options.CrossDatabase, options);
                    provider.SnippetSource = options.Snippets;
                    provider.SnippetVariables = options.SnippetVariable;
                    provider.Collect();
                    CompletionItem[] items = ranker.Finish(catalog?.DefaultSchema, context.FilterIsBracketed, provider);
                    items = provider.AttachSnippetPlans(items);
                    return new CompletionResult(context, items, ranker.Capped);
                }
            }
            finally
            {
                patched?.Dispose();
            }
        }

        /// <summary>
        /// An unterminated "[word" swallows the rest of its line (including a following FROM clause). The scope builder then
        /// sees no sources, so the provider works on a copy of the document where the identifier is closed at the caret.
        /// </summary>
        private static DocumentState? PatchUnterminatedIdentifier(DocumentState document, CompletionContext context, int caret)
        {
            if (!context.FilterIsBracketed) return null;
            TokenBuffer tokens = document.Tokens;
            int ti = context.CaretTokenIndex;
            if (ti < 0 || ti >= tokens.Count) return null;
            ref readonly Token t = ref tokens[ti];
            if (t.Kind != TokenKind.QuotedIdentifier || (t.Flags & TokenFlags.Unterminated) == 0) return null;
            if (t.Start >= caret || caret >= t.End) return null;

            ITextSource text = document.Text;
            char closer = text[t.Start] == '[' ? ']' : '"';
            var buffer = new char[text.Length + 1];
            text.CopyTo(0, buffer, 0, caret);
            buffer[caret] = closer;
            text.CopyTo(caret, buffer, caret + 1, text.Length - caret);
            return new DocumentState(new StringTextSource(new string(buffer)));
        }
    }
}
