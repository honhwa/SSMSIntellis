using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.Core.Imaging;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Imaging.Interop;
using Microsoft.VisualStudio.Text.Adornments;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Host.Presentation;

namespace SsmsIntelis.Vsix.Completion
{
    /// <summary>
    /// Host GlyphId (a KnownMonikers name chosen by HOST-001) → ImageElement, created once and cached.
    /// Every entry references a real KnownMonikers member, so a typo fails the build. "Sum" and "Misc" are not
    /// KnownMonikers members: they map to Aggregate and QuestionMark (Host names unchanged; see the SSMS-001 report).
    /// </summary>
    internal static class GlyphMap
    {
        private static readonly Dictionary<string, ImageElement> Map = Build();
        private static readonly ImageElement Fallback = Element(KnownMonikers.QuestionMark);

        public static ImageElement Get(string glyphId) =>
            glyphId != null && Map.TryGetValue(glyphId, out ImageElement e) ? e : Fallback;

        /// <summary>Kinds whose Host glyph name has no entry here (expected empty; checked at package load).</summary>
        public static List<CompletionItemKind> MissingKinds()
        {
            var missing = new List<CompletionItemKind>();
            foreach (CompletionItemKind k in Enum.GetValues(typeof(CompletionItemKind)))
                if (!Map.ContainsKey(ItemPresenter.GlyphFor(k))) missing.Add(k);
            return missing;
        }

        private static Dictionary<string, ImageElement> Build()
        {
            var m = new Dictionary<string, ImageElement>(StringComparer.Ordinal);
            void Add(string name, ImageMoniker moniker) => m[name] = Element(moniker);
            Add("IntellisenseKeyword", KnownMonikers.IntellisenseKeyword);
            Add("Database", KnownMonikers.Database);
            Add("Namespace", KnownMonikers.Namespace);
            Add("Table", KnownMonikers.Table);
            Add("View", KnownMonikers.View);
            Add("TableFunction", KnownMonikers.TableFunction);
            Add("Method", KnownMonikers.Method);
            Add("Sum", KnownMonikers.Aggregate);
            Add("StoredProcedure", KnownMonikers.StoredProcedure);
            Add("Synonym", KnownMonikers.Synonym);
            Add("Column", KnownMonikers.Column);
            Add("LocalVariable", KnownMonikers.LocalVariable);
            Add("GlobalVariable", KnownMonikers.GlobalVariable);
            Add("Parameter", KnownMonikers.Parameter);
            Add("Type", KnownMonikers.Type);
            Add("Rename", KnownMonikers.Rename);
            Add("Join", KnownMonikers.Join);
            Add("GroupBy", KnownMonikers.GroupBy);
            Add("Misc", KnownMonikers.QuestionMark);
            // Phase 4 (SSMS-003): Trigger, Snippet, StarExpansion. All three names exist in KnownMonikers (ImageCatalog 17.0+).
            Add("Event", KnownMonikers.Event);
            Add("Snippet", KnownMonikers.Snippet);
            Add("SelectAll", KnownMonikers.SelectAll);
            return m;
        }

        private static ImageElement Element(ImageMoniker moniker) => new ImageElement(new ImageId(moniker.Guid, moniker.Id));
    }
}
