using System;
using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders1
{
    internal static class ExpandersKit
    {
        public static CompletionOptions Opts(Action<CompletionOptions> configure)
        {
            var o = new CompletionOptions();
            configure(o);
            return o;
        }

        public static CompletionItem Item(string text, string display, CompletionOptions options = null, ISchemaCatalog catalog = null, CompletionItemKind? kind = null)
        {
            CompletionResult r = CompletionAssert.Run(text, catalog, options);
            CompletionItem item = r.Items.FirstOrDefault(i => i.DisplayText == display && (kind == null || i.Kind == kind.Value));
            Assert.True(item != null, "No item \"" + display + "\" for \"" + text + "\". Items: " + string.Join(", ", r.Items.Take(40).Select(i => i.DisplayText)));
            return item;
        }

        public static string Insert(string text, string display, CompletionOptions options = null, ISchemaCatalog catalog = null, CompletionItemKind? kind = null)
            => Item(text, display, options, catalog, kind).InsertText;

        public static CompletionItem[] StarItems(string text, CompletionOptions options = null, ISchemaCatalog catalog = null)
            => CompletionAssert.Run(text, catalog, options).Items.Where(i => i.Kind == CompletionItemKind.StarExpansion).ToArray();

        public static InMemorySchemaCatalog Small()
        {
            var c = new InMemorySchemaCatalog("Small");
            int t = c.AddObject("dbo", "T", ObjectKinds.Table);
            c.AddColumn(t, "Order", "int");
            c.AddColumn(t, "a b", "int");
            c.AddColumn(t, "Plain", "int");
            return c;
        }
    }
}
