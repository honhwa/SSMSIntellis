using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Microsoft.VisualStudio.Core.Imaging;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Imaging.Interop;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Text.Adornments;

namespace Spike.AsyncCompletion
{
    [Flags]
    internal enum CommitKeys
    {
        Tab = 1,
        Enter = 2,
        Both = Tab | Enter,
    }

    /// <summary>Per-item spike metadata, stored once in CompletionItem.Properties.</summary>
    internal sealed class ItemInfo
    {
        public int Index;
        public string Kind;
        public CommitKeys Keys;
    }

    /// <summary>
    /// The 5,000 static items Item0000..Item4999, built exactly once (first use, or pre-warmed on a background thread in
    /// InitializeAsync) and handed to every session as the same cached CompletionContext. Nothing is allocated per keystroke:
    /// filtering is done by the default IAsyncCompletionItemManager over this array.
    /// Glyphs: KnownMonikers only (theme-aware via the image service). Kind = i % 6, commit keys = i % 3.
    /// </summary>
    internal static class StaticItems
    {
        public const int Count = 5000;

        public static readonly object InfoKey = typeof(ItemInfo);

        /// <summary>Typed characters that may commit (union). Enforced per item in the commit manager.</summary>
        public static readonly ImmutableArray<char> PotentialCommitChars = ImmutableArray.Create(' ', '(', ',', ';');

        // Per-item typed commit characters: three shared arrays, no per-item allocation.
        private static readonly ImmutableArray<char> CharsBoth = ImmutableArray.Create(' ', '(', ',', ';');
        private static readonly ImmutableArray<char> CharsTab = ImmutableArray.Create(' ', '(');
        private static readonly ImmutableArray<char> CharsEnter = ImmutableArray<char>.Empty;

        private static readonly object Gate = new object();
        private static volatile CompletionContext _context;

        public static long BuildTicks { get; private set; }

        public static CompletionContext GetContext(IAsyncCompletionSource source)
        {
            var ctx = _context;
            if (ctx != null) return ctx;
            lock (Gate)
            {
                if (_context == null) Build(source);
                return _context;
            }
        }

        private static void Build(IAsyncCompletionSource source)
        {
            long t0 = Stopwatch.GetTimestamp();

            var kinds = new[]
            {
                ("Table", KnownMonikers.Table),
                ("View", KnownMonikers.View),
                ("Column", KnownMonikers.Column),
                ("Procedure", KnownMonikers.StoredProcedure),
                ("Function", KnownMonikers.ScalarFunction),
                ("Keyword", KnownMonikers.IntellisenseKeyword),
            };

            var icons = new ImageElement[kinds.Length];
            var filters = new ImmutableArray<CompletionFilter>[kinds.Length];
            var filterStates = ImmutableArray.CreateBuilder<CompletionFilterWithState>(kinds.Length);
            for (int k = 0; k < kinds.Length; k++)
            {
                icons[k] = new ImageElement(ToImageId(kinds[k].Item2), kinds[k].Item1);
                var f = new CompletionFilter(kinds[k].Item1, (k + 1).ToString(), icons[k]);
                filters[k] = ImmutableArray.Create(f);
                filterStates.Add(new CompletionFilterWithState(f, isAvailable: true, isSelected: false));
            }

            string[] suffix = { "tab+enter", "tab", "enter" };
            var builder = ImmutableArray.CreateBuilder<CompletionItem>(Count);
            for (int i = 0; i < Count; i++)
            {
                int k = i % kinds.Length;
                int c = i % 3;
                string text = "Item" + i.ToString("D4");
                var chars = c == 0 ? CharsBoth : c == 1 ? CharsTab : CharsEnter;
                var item = new CompletionItem(
                    displayText: text,
                    source: source,
                    icon: icons[k],
                    filters: filters[k],
                    suffix: suffix[c],
                    insertText: text,
                    sortText: text,
                    filterText: text,
                    automationText: text,
                    attributeIcons: ImmutableArray<ImageElement>.Empty,
                    commitCharacters: chars,
                    applicableToSpan: default,
                    isCommittedAsSnippet: false,
                    isPreselected: false);
                item.Properties[InfoKey] = new ItemInfo
                {
                    Index = i,
                    Kind = kinds[k].Item1,
                    Keys = c == 0 ? CommitKeys.Both : c == 1 ? CommitKeys.Tab : CommitKeys.Enter,
                };
                builder.Add(item);
            }

            BuildTicks = Stopwatch.GetTimestamp() - t0;
            _context = new CompletionContext(builder.MoveToImmutable(), null, InitialSelectionHint.RegularSelection, filterStates.MoveToImmutable());
            SpikeLog.Write("items-built", "count=" + Count + "\tbuildTicks=" + BuildTicks + "\tswFreq=" + SpikeState.SwFrequency);
        }

        public static ItemInfo Info(CompletionItem item)
        {
            if (item != null && item.Properties.TryGetProperty(InfoKey, out ItemInfo info)) return info;
            return null;
        }

        private static ImageId ToImageId(ImageMoniker m) => new ImageId(m.Guid, m.Id);
    }
}
