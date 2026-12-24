using System;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Host.Completion
{
    /// <summary>JIT warm-up of the completion path.</summary>
    public static class Warmup
    {
        private static readonly string[] Scripts = { "SELECT ", "SELECT * FROM ", "SET " };

        /// <summary>Loads the built-in catalog and runs three fixed completions. Safe to call repeatedly; never throws.</summary>
        public static void Run()
        {
            try
            {
                _ = BuiltinCatalog.Default;
                foreach (string s in Scripts)
                {
                    using (var doc = new DocumentState(new StringTextSource(s)))
                    {
                        CompletionEngine.GetCompletions(doc, s.Length, null, CompletionOptions.Default);
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
