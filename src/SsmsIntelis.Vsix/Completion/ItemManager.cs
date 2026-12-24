using System;
using System.Collections.Immutable;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Diagnostics;
using SsmsIntelis.Vsix.Editor;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Completion
{
    [Export(typeof(IAsyncCompletionItemManagerProvider))]
    [Name("SsmsIntelis.ItemManager")]
    [ContentType("SQL")]
    internal sealed class ItemManagerProvider : IAsyncCompletionItemManagerProvider
    {
        public IAsyncCompletionItemManager GetOrCreate(ITextView textView)
        {
            try { return ViewSession.Of(textView) != null ? ItemManager.Instance : null; }
            catch (Exception ex) { Log.Error("ItemManagerProvider.GetOrCreate", ex); return null; }
        }
    }

    /// <summary>Keeps the Core order (D-026.1): the initial list is not re-sorted, typing goes through Host Refilter.</summary>
    internal sealed class ItemManager : IAsyncCompletionItemManager
    {
        public static readonly ItemManager Instance = new ItemManager();

        private ItemManager() { }

        public Task<ImmutableArray<CompletionItem>> SortCompletionListAsync(IAsyncCompletionSession session,
            AsyncCompletionSessionInitialDataSnapshot data, CancellationToken token)
#pragma warning disable CS0618 // lists are capped by MaxItems; the Core order is kept as is
            => Task.FromResult(data.InitialList);
#pragma warning restore CS0618

        public Task<FilteredCompletionModel> UpdateCompletionListAsync(IAsyncCompletionSession session,
            AsyncCompletionSessionDataSnapshot data, CancellationToken token)
        {
            try
            {
                if (!session.Properties.TryGetProperty(typeof(SessionData), out SessionData sd))
                    return Task.FromResult(Model(ImmutableArray<CompletionItemWithHighlight>.Empty, data));

                string typed = session.ApplicableToSpan.GetText(data.Snapshot);
                // Loop guard: no second restart for the same buffer version (the fresh list's filter may differ from the span text);
                // any edit (typing, backspace) makes a new version, so going back and forth still recomputes.
                int version = data.Snapshot.Version.VersionNumber;
                if (CompletionController.NeedsRecompute(sd.List, typed) && version != sd.View.LastRecomputeVersion
                    && Interlocked.Exchange(ref sd.RecomputeRequested, 1) == 0)
                {
                    sd.View.LastRecomputeVersion = version;
                    RestartForFilter(session, sd.View);
                }
                PresentedList list = string.Equals(typed, sd.List.Typed, StringComparison.Ordinal)
                    ? sd.List
                    : sd.View.Controller.Refilter(sd.List, typed);

                var b = ImmutableArray.CreateBuilder<CompletionItemWithHighlight>(list.Items.Count);
                foreach (var p in list.Items)
                    if (sd.Map.TryGetValue(p, out CompletionItem item)) b.Add(new CompletionItemWithHighlight(item));

                var model = Model(b.ToImmutable(), data);
                long start = sd.View.TakeTypechar();
                if (start != 0)
                    LatencyRecorder.Shared.Record(start, Stopwatch.GetTimestamp(),
                        Interlocked.Increment(ref sd.Updates) == 1 ? LatencyKind.Compute : LatencyKind.Refilter);
                return Task.FromResult(model);
            }
            catch (Exception ex)
            {
                Log.Error("ItemManager.UpdateCompletionListAsync", ex);
                return Task.FromResult(Model(ImmutableArray<CompletionItemWithHighlight>.Empty, data));
            }
        }

        /// <summary>
        /// The list was capped at MaxItems, so refiltering cannot find the dropped candidates (e.g. a database name typed after
        /// "JOIN " in a large database). Replace the session by a fresh one computed for the typed filter, as Ctrl+Space would.
        /// </summary>
        private static void RestartForFilter(IAsyncCompletionSession session, ViewSession view)
        {
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = Microsoft.VisualStudio.Shell.ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await Microsoft.VisualStudio.Shell.ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(alwaysYield: true);
                    if (!IntelisRuntime.Enabled || view.View.IsClosed || view.Placeholders.IsActive) return;
                    if (session.IsDismissed) return; // committed or closed meanwhile
                    session.Dismiss();
                    var open = IntelisRuntime.Broker?.GetSession(view.View);
                    if (open != null && !open.IsDismissed) return;
                    Log.Trace("capped-recompute");
                    view.Filter?.TriggerExplicit();
                }
                catch (Exception ex)
                {
                    Log.Error("ItemManager.RestartForFilter", ex);
                }
            });
#pragma warning restore VSSDK007
        }

        private static FilteredCompletionModel Model(ImmutableArray<CompletionItemWithHighlight> items, AsyncCompletionSessionDataSnapshot data) =>
            new FilteredCompletionModel(items, 0, data.SelectedFilters, UpdateSelectionHint.Selected, centerSelection: true, uniqueItem: null);
    }
}
