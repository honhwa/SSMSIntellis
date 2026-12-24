using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Expanders;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Presentation;
using SsmsIntelis.Metadata.Snapshot;
using SsmsIntelis.TestKit;

namespace SsmsIntelis.Benchmarks.Phase4
{
    /// <summary>PERF-004: Phase 4 benchmarks (mean and allocation; p95 and deltas come from <c>--phase4-latency</c>).</summary>
    [MemoryDiagnoser]
    public class Phase4Benchmarks
    {
        private InMemorySchemaCatalog _wide;
        private IReadOnlyList<CatalogColumn> _wideColumns;
        private DocumentState _insertDoc, _starDoc, _memberDoc, _scriptDoc;
        private int _insertCaret, _starCaret, _memberCaret;
        private string _snippetsJson;
        private ISchemaCatalog _crossDb;
        private ISchemaCatalog _fixture, _large;
        private int[] _carets;
        private CompletionController _controller;
        private PresentedList _list;

        [GlobalSetup]
        public void Setup()
        {
            _wide = Phase4Data.Wide(out int insertable);
            _wideColumns = _wide.GetColumns(1);

            string insert = "INSERT INTO Wide";
            _insertDoc = new DocumentState(new StringTextSource(insert)); _insertCaret = insert.Length;
            string star = "SELECT * FROM dbo.Wide";
            _starDoc = new DocumentState(new StringTextSource(star)); _starCaret = "SELECT *".Length;

            // Sanity: the benchmark must exercise the real expansion.
            var ir = CompletionEngine.GetCompletions(_insertDoc, _insertCaret, _wide, null);
            InsertPlan plan = ir.Items.Count == 0 ? null : ir.Items[0].Plan;
            if (plan == null || plan.Placeholders.Count != insertable) throw new InvalidOperationException("INSERT plan missing or wrong (" + (plan == null ? "null" : plan.Placeholders.Count.ToString()) + " vs " + insertable + ")");
            var sr = CompletionEngine.GetCompletions(_starDoc, _starCaret, _wide, null);
            if (sr.Items.Count == 0 || sr.Items[0].Kind != CompletionItemKind.StarExpansion) throw new InvalidOperationException("star expansion missing");

            _snippetsJson = Phase4Data.SnippetsJson();
            if (SnippetCatalog.Parse(_snippetsJson, null).Items.Count != 1000) throw new InvalidOperationException("snippets1000.json does not hold 1000 snippets");

            var cur = (InMemorySchemaCatalog)Fixture.Large(10000, 10, 1);
            _crossDb = Phase4Data.Wrap(cur, Phase4Data.BigSnapshot(), Phase4Data.BigDb);
            string member = "SELECT x. FROM Big.s03.T0421 x";
            _memberDoc = new DocumentState(new StringTextSource(member)); _memberCaret = "SELECT x.".Length;
            var mr = CompletionEngine.GetCompletions(_memberDoc, _memberCaret, _crossDb, null);
            if (mr.Items.Count != 50) throw new InvalidOperationException("cross-db member completion returned " + mr.Items.Count + " items, expected 50");

            _scriptDoc = new DocumentState(new StringTextSource(Workload.LoadScript()));
            _carets = Workload.PickCarets(_scriptDoc, 7);
            _fixture = Fixture.IntelisTest;
            _large = Fixture.Large(10000, 10, 1);
            foreach (int c in _carets)
            {
                CompletionEngine.GetCompletions(_scriptDoc, c, _fixture, null);
                CompletionEngine.GetCompletions(_scriptDoc, c, _large, null);
            }

            // 10k presented rows for Refilter (names of the 10k-object catalog).
            var objs = _large.Objects;
            var rows = new PresentedItem[objs.Count];
            for (int i = 0; i < rows.Length; i++)
                rows[i] = new PresentedItem(objs[i].Name, objs[i].Name, objs[i].Name, i, "Table", string.Empty, CompletionItemKind.Table, 0);
            _controller = new CompletionController();
            _list = new PresentedList(CompletionContext.None, rows, string.Empty, rows);
            if (_controller.Refilter(_list, "cust").Items.Count == 0) throw new InvalidOperationException("Refilter returned no rows");
        }

        [GlobalCleanup]
        public void Cleanup()
        {
            _insertDoc.Dispose(); _starDoc.Dispose(); _memberDoc.Dispose(); _scriptDoc.Dispose();
            _controller.Dispose();
        }

        /// <summary>E5 plan builder alone over the 1,000-column table (internal API).</summary>
        [Benchmark] public int Insert_1000col_Plan() => InsertExpander.Build("dbo.Wide", _wideColumns, false, true, string.Empty).Text.Length;

        /// <summary>INSERT INTO Wide|: analysis, candidates, ranking and the forced plan (end to end).</summary>
        [Benchmark]
        public int Insert_1000col_Complete()
        {
            var r = CompletionEngine.GetCompletions(_insertDoc, _insertCaret, _wide, null);
            return r.Items[0].Plan.Text.Length;
        }

        /// <summary>SELECT *| FROM dbo.Wide: end to end including the forced text.</summary>
        [Benchmark]
        public int Star_1000col_Complete()
        {
            var r = CompletionEngine.GetCompletions(_starDoc, _starCaret, _wide, null);
            return r.Items[0].InsertText.Length;
        }

        [Benchmark] public int Snippet_Parse_1000() => SnippetCatalog.Parse(_snippetsJson, null).Items.Count;

        /// <summary>The ready path of CrossDatabaseCatalog.TryGetDatabase (mixed case on purpose).</summary>
        [Benchmark] public bool CrossDb_TryGetDatabase_Ready() => _crossDb is ICrossDatabaseCatalog x && x.TryGetDatabase("bIG", out _);

        /// <summary>Member completion on a referenced 100k-column catalog through CrossDatabaseCatalog.</summary>
        [Benchmark] public int CrossDb_Member_100k() => CompletionEngine.GetCompletions(_memberDoc, _memberCaret, _crossDb, null).Items.Count;

        /// <summary>HOST-001 budget: Refilter of 10k items (p95 from the latency harness).</summary>
        [Benchmark] public int Refilter_10k() => _controller.Refilter(_list, "cust").Items.Count;

        /// <summary>Typing-path allocation vs the PERF-002 baseline (24,115 B / 24,386 B on net48), default options.</summary>
        [Benchmark(OperationsPerInvoke = Workload.CaretCount)]
        public int Typing_Fixture_Alloc()
        {
            int n = 0;
            foreach (int c in _carets) n += CompletionEngine.GetCompletions(_scriptDoc, c, _fixture, CompletionOptions.Default).Items.Count;
            return n;
        }

        [Benchmark(OperationsPerInvoke = Workload.CaretCount)]
        public int Typing_Large_Alloc()
        {
            int n = 0;
            foreach (int c in _carets) n += CompletionEngine.GetCompletions(_scriptDoc, c, _large, CompletionOptions.Default).Items.Count;
            return n;
        }
    }
}
