using System;
using System.IO;
using BenchmarkDotNet.Attributes;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Matching;
using SsmsIntelis.Core.Scopes;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;

namespace SsmsIntelis.Benchmarks
{
    /// <summary>
    /// Analyze/complete benchmarks on the 5k-line script. Caret benchmarks cycle through 200 seeded carets
    /// per invocation and report the mean per caret (OperationsPerInvoke = 200); the p95 over carets comes from <c>--latency</c>.
    /// </summary>
    [MemoryDiagnoser]
    public class EngineBenchmarks
    {
        private DocumentState _doc;
        private int[] _carets;
        private ISchemaCatalog _fixture;
        private ISchemaCatalog _large;
        private string[] _names;
        private string _builtinText;

        [GlobalSetup]
        public void Setup()
        {
            _doc = new DocumentState(new StringTextSource(Workload.LoadScript()));
            _carets = Workload.PickCarets(_doc, 7);
            _fixture = Fixture.IntelisTest;
            _large = Fixture.Large(10000, 10, 1);
            var objs = _large.Objects;
            _names = new string[objs.Count];
            for (int i = 0; i < _names.Length; i++) _names[i] = objs[i].Name;

            // Warm the lazily built caches so setup cost is not measured.
            _ = BuiltinCatalog.Default;
            foreach (int c in _carets)
            {
                CompletionEngine.GetCompletions(_doc, c, _fixture, null);
                CompletionEngine.GetCompletions(_doc, c, _large, null);
            }

            using (var s = typeof(BuiltinCatalog).Assembly.GetManifestResourceStream("SsmsIntelis.Core.Catalog.BuiltinCatalog.txt"))
            using (var r = new StreamReader(s)) _builtinText = r.ReadToEnd();
        }

        [GlobalCleanup]
        public void Cleanup() => _doc.Dispose();

        [Benchmark(OperationsPerInvoke = Workload.CaretCount)]
        public int Locate_5k()
        {
            int n = 0;
            foreach (int c in _carets) n += _doc.Statements.LocateForCaret(c).FirstToken;
            return n;
        }

        [Benchmark(OperationsPerInvoke = Workload.CaretCount)]
        public int Analyze_5k()
        {
            int n = 0;
            foreach (int c in _carets) n += (int)CompletionEngine.Analyze(_doc, c, null).Kind;
            return n;
        }

        /// <summary>Uncached symbol build with the caret at the end of the script (all declarations visible).</summary>
        [Benchmark]
        public int ScriptSymbols_5k_End()
        {
            ScriptSymbols s = ScriptSymbols.Build(_doc.Tokens, _doc.Text, _doc.Statements, _doc.Tokens.Count - 1);
            return s.Variables.Count + s.TempTables.Count;
        }

        [Benchmark(OperationsPerInvoke = Workload.CaretCount)]
        public int Complete_5k_Fixture()
        {
            int n = 0;
            foreach (int c in _carets) n += CompletionEngine.GetCompletions(_doc, c, _fixture, null).Items.Count;
            return n;
        }

        [Benchmark(OperationsPerInvoke = Workload.CaretCount)]
        public int Complete_5k_Large()
        {
            int n = 0;
            foreach (int c in _carets) n += CompletionEngine.GetCompletions(_doc, c, _large, null).Items.Count;
            return n;
        }

        /// <summary>Match + top-K over 10k object names, filter "cust".</summary>
        [Benchmark]
        public int Match_10kObjects()
        {
            var top = new TopK<int>(500);
            try
            {
                var names = _names;
                for (int i = 0; i < names.Length; i++)
                {
                    int score = Matcher.Score(names[i].AsSpan(), "cust".AsSpan(), out MatchKind kind);
                    if (kind != MatchKind.None) top.Offer(score, i);
                }

                return top.Count;
            }
            finally { top.Dispose(); }
        }

        [Benchmark]
        public int BuiltinCatalog_Load()
        {
            using (var reader = new StringReader(_builtinText)) return BuiltinCatalog.Parse(reader).Functions.Count;
        }
    }
}
