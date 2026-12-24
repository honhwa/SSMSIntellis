using System;
using SsmsIntelis.Core.Catalog;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>Facade. Never throws (E5): failures yield an empty result and go to <see cref="CompletionOptions.ErrorSink"/>.</summary>
    public static class CompletionEngine
    {
        /// <summary>Analyzes the caret position.</summary>
        /// <param name="document">Document state.</param>
        /// <param name="caret">Caret offset.</param>
        /// <param name="options">Options; null means defaults.</param>
        public static CompletionContext Analyze(DocumentState document, int caret, CompletionOptions options)
        {
            try
            {
                return EnginePipeline.Analyze(document, caret, options ?? CompletionOptions.Default);
            }
            catch (Exception ex)
            {
                Report(options, ex);
                return CompletionContext.None;
            }
        }

        /// <summary>Computes completion items.</summary>
        /// <param name="document">Document state.</param>
        /// <param name="caret">Caret offset.</param>
        /// <param name="catalogOrNull">Schema catalog; null selects script-local mode.</param>
        /// <param name="options">Options; null means defaults.</param>
        public static CompletionResult GetCompletions(DocumentState document, int caret, ISchemaCatalog? catalogOrNull, CompletionOptions options)
        {
            try
            {
                return EnginePipeline.GetCompletions(document, caret, catalogOrNull, options ?? CompletionOptions.Default);
            }
            catch (Exception ex)
            {
                Report(options, ex);
                return CompletionResult.Empty;
            }
        }

        private static void Report(CompletionOptions? options, Exception ex)
        {
            try
            {
                options?.ErrorSink?.Invoke(ex);
            }
            catch (Exception)
            {
                // A faulty sink must not break the facade (E5).
            }
        }
    }
}
