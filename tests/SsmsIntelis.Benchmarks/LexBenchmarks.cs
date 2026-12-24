using BenchmarkDotNet.Attributes;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Benchmarks
{
    /// <summary>Lexer benchmarks on the 5k-line script. Relex benchmarks report mean per relex call.</summary>
    [MemoryDiagnoser]
    public class LexBenchmarks
    {
        private string _base;
        private StringTextSource _baseSrc;
        private int _mid;
        private TokenBuffer _tokens;

        // OneChar
        private StringTextSource _oneCharIns;

        // TypeWord
        private const string Word = "customer";
        private StringTextSource[] _typed;

        // CloseComment
        private StringTextSource _open;
        private StringTextSource _closed;

        [GlobalSetup]
        public void Setup()
        {
            _base = ScriptGenerator.Generate(5000, 1);
            _baseSrc = new StringTextSource(_base);
            int go = _base.IndexOf("\r\nGO\r\n", _base.Length / 2, System.StringComparison.Ordinal);
            _mid = go + 6; // start of a line right after a GO line
            _oneCharIns = new StringTextSource(_base.Insert(_mid, "x"));

            _typed = new StringTextSource[Word.Length];
            for (int i = 1; i <= Word.Length; i++) _typed[i - 1] = new StringTextSource(_base.Insert(_mid, Word.Substring(0, i)));

            string open = _base.Insert(_mid, "/*");
            _open = new StringTextSource(open);
            _closed = new StringTextSource(open.Insert(_mid + 2, "*/"));

            _tokens = new TokenBuffer();
        }

        [GlobalCleanup]
        public void Cleanup() => _tokens.Dispose();

        [Benchmark]
        public int Lex_Full_5k()
        {
            Lexer.LexAll(_baseSrc, _tokens);
            return _tokens.Count;
        }

        /// <summary>Insert one char then delete it (2 relexes, reported per relex).</summary>
        [IterationSetup(Target = nameof(Relex_OneChar_Middle_5k))]
        public void SetupBase() => Lexer.LexAll(_baseSrc, _tokens);

        [Benchmark(OperationsPerInvoke = 2000)]
        public int Relex_OneChar_Middle_5k()
        {
            int n = 0;
            for (int i = 0; i < 1000; i++)
            {
                n += Lexer.Relex(_oneCharIns, _tokens, new TextChange(_mid, 0, 1)).InsertedCount;
                n += Lexer.Relex(_baseSrc, _tokens, new TextChange(_mid, 1, 0)).InsertedCount;
            }

            return n;
        }

        /// <summary>Type 8 chars one by one, then delete all 8 (9 relexes, reported per relex).</summary>
        [IterationSetup(Target = nameof(Relex_TypeWord_5k))]
        public void SetupBase2() => Lexer.LexAll(_baseSrc, _tokens);

        [Benchmark(OperationsPerInvoke = 900)]
        public int Relex_TypeWord_5k()
        {
            int n = 0;
            for (int r = 0; r < 100; r++)
            {
                Lexer.Relex(_typed[0], _tokens, new TextChange(_mid, 0, 1));
                for (int i = 1; i < Word.Length; i++)
                    n += Lexer.Relex(_typed[i], _tokens, new TextChange(_mid + i, 0, 1)).InsertedCount;
                n += Lexer.Relex(_baseSrc, _tokens, new TextChange(_mid, Word.Length, 0)).InsertedCount;
            }

            return n;
        }

        /// <summary>Insert "*/" closing an unterminated comment (rest of script re-lexed), then delete it. Per relex.</summary>
        [IterationSetup(Target = nameof(Relex_CloseComment_5k))]
        public void SetupOpen() => Lexer.LexAll(_open, _tokens);

        [Benchmark(OperationsPerInvoke = 20)]
        public int Relex_CloseComment_5k()
        {
            int n = 0;
            for (int i = 0; i < 10; i++)
            {
                n += Lexer.Relex(_closed, _tokens, new TextChange(_mid + 2, 0, 2)).InsertedCount;
                n += Lexer.Relex(_open, _tokens, new TextChange(_mid + 2, 2, 0)).InsertedCount;
            }

            return n;
        }
    }
}
