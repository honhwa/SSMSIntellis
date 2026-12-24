using System;
using System.Collections.Generic;
using System.Threading;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Matching;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Options;
using SsmsIntelis.Host.Presentation;
using SsmsIntelis.Host.Snippets;
using SsmsIntelis.Host.Usage;

namespace SsmsIntelis.Host.Completion
{
    /// <summary>Per-view completion state. Thread-safe, never throws. Call off the UI thread.</summary>
    public sealed class CompletionController : IDisposable
    {
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly Action<string> _sink;
        private DocumentState? _doc;
        private volatile IntelisOptions _options;
        private volatile SnippetLibrary? _snippets;
        private volatile UsageStore? _usage;
        private bool _disposed;

        /// <summary>Creates a controller; <paramref name="errorSink"/> receives error messages.</summary>
        public CompletionController(IntelisOptions? options = null, Action<string>? errorSink = null)
        {
            _options = (options ?? IntelisOptions.Default).Validate();
            _sink = errorSink ?? (_ => { });
        }

        /// <summary>Current options; replaceable at any time.</summary>
        public IntelisOptions Options
        {
            get => _options;
            set => _options = (value ?? IntelisOptions.Default).Validate();
        }

        /// <summary>
        /// Snippet source shared by all views (owned by the package, not disposed here); null offers no snippets.
        /// Compute reads <see cref="SnippetLibrary.Current"/> without blocking.
        /// </summary>
        public SnippetLibrary? Snippets
        {
            get => _snippets;
            set => _snippets = value;
        }

        /// <summary>Applies the edit (or a full reset when <paramref name="change"/> is null) and returns analysis only.</summary>
        public CompletionContext Analyze(ITextSource text, TextChange? change, int caret)
        {
            _gate.Wait();
            try
            {
                if (_disposed) return CompletionContext.None;
                Sync(text, change);
                return CompletionEngine.Analyze(_doc!, caret, _options.ToCompletionOptions(Report));
            }
            catch (Exception ex)
            {
                Report(ex);
                return CompletionContext.None;
            }
            finally { _gate.Release(); }
        }

        /// <summary>
        /// Usage source shared by all views (owned by the package, not disposed here); null switches "most picked first" off.
        /// It also needs <see cref="IntelisOptions.UsageRanking"/> and a server key (the last argument of Compute).
        /// </summary>
        public UsageStore? Usage
        {
            get => _usage;
            set => _usage = value;
        }

        /// <summary>Applies the edit and computes completions at <paramref name="caret"/>, without "most picked first".</summary>
        public PresentedList Compute(ITextSource text, TextChange? change, int caret, ISchemaCatalog? catalog)
        {
            return Compute(text, change, caret, catalog, null);
        }

        /// <summary>
        /// Counts a committed row for "most picked first". No-op when <see cref="IntelisOptions.UsageRanking"/> is off, no
        /// <see cref="Usage"/> store is set, the key is empty or the row is not a catalog object or column. Never throws.
        /// </summary>
        /// <param name="serverKey">The same server key that was given to Compute.</param>
        /// <param name="item">The committed row.</param>
        public void RecordUsage(string? serverKey, PresentedItem? item)
        {
            try
            {
                UsageStore? store = _usage;
                if (store == null || item == null || string.IsNullOrWhiteSpace(serverKey) || !_options.UsageRanking) return;
                if (item.TryGetUsage(out UsageRef u)) store.Record(serverKey!, u.Database, u);
            }
            catch (Exception ex)
            {
                Report(ex);
            }
        }

        /// <summary>
        /// Applies the edit and computes completions at <paramref name="caret"/>. With <see cref="Usage"/> set,
        /// <see cref="IntelisOptions.UsageRanking"/> on and a <paramref name="usageServerKey"/> (the server name of the connection),
        /// used objects and columns rank first and rows carry their usage identity.
        /// </summary>
        public PresentedList Compute(ITextSource text, TextChange? change, int caret, ISchemaCatalog? catalog, string? usageServerKey)
        {
            _gate.Wait();
            try
            {
                if (_disposed) return PresentedList.Empty;
                Sync(text, change);
                SnippetLibrary? lib = _snippets;
                UsageStore? store = _usage;
                IUsageScores? scores = store != null && !string.IsNullOrWhiteSpace(usageServerKey) ? store.ForServer(usageServerKey!) : null;
                CompletionOptions o = _options.ToCompletionOptions(Report, lib?.Current, lib == null ? null : SnippetVariables.Create(catalog?.DatabaseName), scores);
                o.KeepShortSubstrings = true; // hidden pool for later refilters (G3)
                CompletionResult r = CompletionEngine.GetCompletions(_doc!, caret, catalog, o);
                string filter = r.Context.Filter ?? string.Empty;
                PresentedItem[] pool = ItemPresenter.Present(r.Items, filter);
                return new PresentedList(r.Context, Visible(pool, filter), filter, pool, r.Capped, filter);
            }
            catch (Exception ex)
            {
                Report(ex);
                return PresentedList.Empty;
            }
            finally { _gate.Release(); }
        }

        /// <summary>
        /// After a referenced database finished loading: true when the caret context's qualifier or target, or a name in the caret's
        /// statement, starts with <paramref name="db"/> followed by a dot, so a new session can show its objects. Never throws.
        /// </summary>
        public bool ShouldRestartAfterLoad(ITextSource text, int caret, string db)
        {
            try
            {
                if (text == null || string.IsNullOrEmpty(db)) return false;
                CompletionContext ctx = Analyze(text, null, caret);
                if (ctx == null || ctx.Kind == ContextKind.None) return false;
                if (StartsWith(ctx.Qualifier, db) || StartsWith(ctx.TargetObject, db)) return true;
                _gate.Wait();
                try
                {
                    if (_disposed || _doc == null) return false;
                    var tokens = _doc.Tokens;
                    int first = ctx.StatementFirstToken, last = Math.Min(ctx.StatementLastToken, tokens.Count - 1);
                    if (first < 0) return false;
                    for (int i = first; i < last; i++)
                    {
                        TokenKind k = tokens[i].Kind;
                        if ((k == TokenKind.Word || k == TokenKind.QuotedIdentifier) && tokens[i + 1].Kind == TokenKind.Dot
                            && TokenText.EqualsIgnoreCase(text, tokens[i], db)) return true;
                    }
                    return false;
                }
                finally { _gate.Release(); }
            }
            catch (Exception ex)
            {
                Report(ex);
                return false;
            }
        }

        private static bool StartsWith(MultiPartName? name, string db) =>
            name != null && name.Count > 0 && string.Equals(name.Parts[0], db, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// True when the pool cannot answer <paramref name="typed"/>, so the view must recompute:
        /// <list type="bullet">
        /// <item>typed no longer extends the filter the pool was computed for (backspace after a recompute for a longer word:
        /// the pool holds only matches of the longer word);</item>
        /// <item>the pool was capped at MaxItems and typed differs from its filter (a database name after "JOIN " in a
        /// 1,300-object database was beyond the cap).</item>
        /// </list>
        /// </summary>
        public static bool NeedsRecompute(PresentedList list, string typed)
        {
            if (list == null) return false;
            typed = (typed ?? string.Empty).TrimStart('[', '"');
            if (typed.Length == 0) return false; // word deleted: no list pops up again
            if (!typed.StartsWith(list.Computed.TrimStart('[', '"'), StringComparison.OrdinalIgnoreCase)) return true;
            return list.Capped && !string.Equals(typed, list.Computed.TrimStart('[', '"'), StringComparison.Ordinal);
        }

        /// <summary>Re-ranks an existing list for new typed text without re-analysis (D-021.2: score, then Core order). Complete only when the list is not capped.</summary>
        public PresentedList Refilter(PresentedList list, string typed)
        {
            try
            {
                typed = typed ?? string.Empty;
                // A number has no completion context in the engine either (F3): no rows, so nothing can be committed.
                if (Policy.TriggerPolicy.IsNumericWord(typed)) return new PresentedList(list.Context, new PresentedItem[0], typed, list.Pool, list.Capped, list.Computed);
                IReadOnlyList<PresentedItem> src = list.Pool;
                var scored = new List<KeyValuePair<int, PresentedItem>>(src.Count);
                for (int i = 0; i < src.Count; i++)
                {
                    int m = Matcher.RankScore(src[i].FilterText.AsSpan(), typed.AsSpan(), out _);
                    if (m > 0)
                    {
                        int usage = (src[i].UsageLevel > 0 ? UsageBoost.Bonus(src[i].UsageLevel, typed.Length == 0) : 0)
                            + UsageBoost.JoinLift(src[i].Kind, typed.Length == 0);
                        scored.Add(new KeyValuePair<int, PresentedItem>(src[i].BaseScore + m + usage, src[i]));
                    }
                }
                scored.Sort(Compare);
                var res = new PresentedItem[scored.Count];
                for (int i = 0; i < res.Length; i++) res[i] = scored[i].Value;
                return new PresentedList(list.Context, res, typed, list.Pool, list.Capped, list.Computed);
            }
            catch (Exception ex)
            {
                Report(ex);
                return list;
            }
        }

        /// <summary>Pool rows that are list matches for <paramref name="filter"/> (drops short-filter substrings), Core order kept.</summary>
        private static IReadOnlyList<PresentedItem> Visible(PresentedItem[] pool, string filter)
        {
            if (filter.Length >= Matcher.MinSubstringFilter) return pool;
            List<PresentedItem>? keep = null;
            for (int i = 0; i < pool.Length; i++)
            {
                bool show = Matcher.RankScore(pool[i].FilterText.AsSpan(), filter.AsSpan(), out _) > 0;
                if (!show && keep == null) { keep = new List<PresentedItem>(pool.Length); for (int j = 0; j < i; j++) keep.Add(pool[j]); }
                else if (show && keep != null) keep.Add(pool[i]);
            }

            return keep == null ? pool : (IReadOnlyList<PresentedItem>)keep.ToArray();
        }

        private static int Compare(KeyValuePair<int, PresentedItem> a, KeyValuePair<int, PresentedItem> b)
        {
            int c;
            if (a.Key != b.Key) return a.Key > b.Key ? -1 : 1;
            // Core CandidateComparer order (matcher-ranker.md section 6): name ignore-case, name ordinal, kind, detail.
            PresentedItem x = a.Value, y = b.Value;
            c = string.Compare(x.DisplayText, y.DisplayText, StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.DisplayText, y.DisplayText);
            if (c != 0) return c;
            if (x.Kind != y.Kind) return x.Kind < y.Kind ? -1 : 1;
            c = string.CompareOrdinal(x.Suffix, y.Suffix);
            return c != 0 ? c : x.SortIndex.CompareTo(y.SortIndex);
        }

        private void Sync(ITextSource text, TextChange? change)
        {
            if (_doc == null) _doc = new DocumentState(text);
            else if (change.HasValue) _doc.ApplyChange(text, change.Value);
            else _doc.Reset(text);
        }

        private void Report(Exception ex) => Report(ex.GetType().Name + ": " + ex.Message);

        private void Report(string message)
        {
            try { _sink(message); } catch { }
        }

        /// <summary>Releases the document state.</summary>
        public void Dispose()
        {
            _gate.Wait();
            try
            {
                _disposed = true;
                _doc?.Dispose();
                _doc = null;
            }
            finally { _gate.Release(); }
        }
    }
}
