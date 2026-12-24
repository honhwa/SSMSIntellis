using System.IO;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Benchmarks
{
    /// <summary>Shared 5k-line workload: document plus 200 seeded caret positions.</summary>
    public static class Workload
    {
        public const int CaretCount = 200;

        public static string LoadScript()
        {
            string path = Path.Combine(System.AppContext.BaseDirectory, "Data", "script5k.sql");
            return File.Exists(path) ? File.ReadAllText(path) : ScriptGenerator.Generate(5000, 1);
        }

        /// <summary>Caret = end of a seeded random non-comment token (typing at the end of a word, after a dot, ...).</summary>
        public static int[] PickCarets(DocumentState doc, int seed)
        {
            var carets = new int[CaretCount];
            uint state = unchecked((uint)seed * 2654435761u + 12345u);
            int n = doc.Tokens.Count;
            for (int i = 0; i < carets.Length; i++)
            {
                int ti;
                while (true)
                {
                    state = unchecked(state * 1664525u + 1013904223u);
                    ti = (int)((state >> 8) % (uint)n);
                    TokenKind k = doc.Tokens[ti].Kind;
                    if (k != TokenKind.LineComment && k != TokenKind.BlockComment && k != TokenKind.BatchSeparator) break;
                }

                carets[i] = doc.Tokens[ti].End;
            }

            return carets;
        }
    }
}
