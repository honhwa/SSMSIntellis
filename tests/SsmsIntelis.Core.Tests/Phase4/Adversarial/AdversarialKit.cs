using System;
using System.Globalization;
using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Adversarial
{
    /// <summary>Helpers for the TEST-006 adversarial tests (expansions are on by default in <see cref="CompletionOptions"/>).</summary>
    internal static class AdversarialKit
    {
        public static CompletionItem Item(string text, string display, ISchemaCatalog catalog = null, CompletionOptions options = null, CompletionItemKind? kind = null)
        {
            CompletionResult r = CompletionAssert.Run(text, catalog, options);
            CompletionItem item = r.Items.FirstOrDefault(i => i.DisplayText == display && (kind == null || i.Kind == kind.Value));
            Assert.True(item != null, "No item \"" + display + "\" for \"" + text + "\". Items: " + string.Join(", ", r.Items.Take(40).Select(i => i.DisplayText)));
            return item;
        }

        public static string Insert(string text, string display, ISchemaCatalog catalog = null, CompletionOptions options = null, CompletionItemKind? kind = null)
            => Item(text, display, catalog, options, kind).InsertText;

        public static CompletionItem[] OfKind(string text, CompletionItemKind kind, ISchemaCatalog catalog = null, CompletionOptions options = null)
            => CompletionAssert.Run(text, catalog, options).Items.Where(i => i.Kind == kind).ToArray();

        public static CompletionItem[] Stars(string text, ISchemaCatalog catalog = null, CompletionOptions options = null)
            => OfKind(text, CompletionItemKind.StarExpansion, catalog, options);

        public static string[] Names(string text, ISchemaCatalog catalog = null, CompletionOptions options = null)
            => CompletionAssert.Run(text, catalog, options).Items.Select(i => i.DisplayText).ToArray();

        /// <summary>Runs <paramref name="f"/> with the given current culture, then restores the previous one.</summary>
        public static T Under<T>(string culture, Func<T> f)
        {
            CultureInfo oldC = CultureInfo.CurrentCulture, oldU = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo c = CultureInfo.GetCultureInfo(culture);
                CultureInfo.CurrentCulture = c;
                CultureInfo.CurrentUICulture = c;
                return f();
            }
            finally
            {
                CultureInfo.CurrentCulture = oldC;
                CultureInfo.CurrentUICulture = oldU;
            }
        }
    }
}
