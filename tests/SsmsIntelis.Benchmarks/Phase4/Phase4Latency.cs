using System;
using System.Collections.Generic;
using System.Diagnostics;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Presentation;
using SsmsIntelis.TestKit;

namespace SsmsIntelis.Benchmarks.Phase4
{
    /// <summary>PERF-004 percentile and delta harness (Stopwatch based, like <see cref="Latency"/>).</summary>
    public static class Phase4Latency
    {
        private static readonly double TickMs = 1000.0 / Stopwatch.Frequency;

        public static Dictionary<string, Dictionary<string, double>> Run(bool print)
        {
            var res = new Dictionary<string, Dictionary<string, double>>();
            Script(res, print);
            Materialize(res, print);
            CrossDbMember(res, print);
            Refilter(res, print);
            return res;
        }

        private static void Put(Dictionary<string, Dictionary<string, double>> r, string n, string k, double v)
        {
            if (!r.TryGetValue(n, out var d)) r[n] = d = new Dictionary<string, double>();
            d[k] = v;
        }

        /// <summary>All expanders and cross-db off, snippets empty: the Phase 3 behaviour.</summary>
        public static CompletionOptions Off()
        {
            var o = new CompletionOptions { QualifyColumns = ColumnQualification.Never, AddFunctionParentheses = false, ExpandStar = false, ExpandInsert = false, ExpandExec = false, CrossDatabase = false, JoinConditions = JoinRules.ForeignKeys | JoinRules.SameNamePk };
            o.Alias.Enabled = false;
            return o;
        }

        public static CompletionOptions On() => new CompletionOptions { QualifyColumns = ColumnQualification.Always };

        // ---- 5k script, p95 per scenario ----

        private static void Script(Dictionary<string, Dictionary<string, double>> res, bool print)
        {
            var doc = new DocumentState(new StringTextSource(Workload.LoadScript()));
            int[] carets = Workload.PickCarets(doc, 7);
            SnippetCatalog snips = SnippetCatalog.Parse(Phase4Data.SnippetsJson(), null);
            foreach (var spec in new[] { new { Name = "10k", Objs = 1000 }, new { Name = "100k", Objs = 10000 } })
            {
                var plain = (InMemorySchemaCatalog)Fixture.Large(spec.Objs, 10, 1);
                var wrapped = Phase4Data.Wrap((InMemorySchemaCatalog)Fixture.Large(spec.Objs, 10, 1), Phase4Data.BigSnapshot(), Phase4Data.BigDb);
                var sBase = Off();
                var sSnip = Off(); sSnip.Snippets = snips;
                var sExp = new CompletionOptions();
                var sCross = Off(); sCross.CrossDatabase = true;
                var sFull = new CompletionOptions { Snippets = snips };
                var scenarios = new[]
                {
                    new Scn("base", sBase, plain), new Scn("snippets1000", sSnip, plain), new Scn("expanders", sExp, plain),
                    new Scn("crossdb", sCross, wrapped), new Scn("full", sFull, wrapped),
                };
                const int Passes = 5;
                var p95 = new double[scenarios.Length][];
                for (int s = 0; s < scenarios.Length; s++) p95[s] = new double[Passes];
                for (int pass = 0; pass < Passes; pass++)
                    for (int s = 0; s < scenarios.Length; s++)
                        p95[s][pass] = P95(scenarios[s], doc, carets, out _);
                var med = new double[scenarios.Length];
                double[] dSnip = new double[Passes];
                for (int pass = 0; pass < Passes; pass++) dSnip[pass] = p95[1][pass] - p95[0][pass];
                for (int s = 0; s < scenarios.Length; s++)
                {
                    Array.Sort(p95[s]); med[s] = p95[s][Passes / 2];
                    if (print) Console.WriteLine("PHASE4 script {0} {1}: p95 median-of-{2}={3:F3} ms (passes {4})", spec.Name, scenarios[s].Name, Passes, med[s], string.Join("/", Array.ConvertAll(p95[s], x => x.ToString("F3"))));
                }

                Array.Sort(dSnip);
                Put(res, "Snippets1000_Delta_" + spec.Name, "deltaP95Ms", dSnip[Passes / 2]);
                if (print) Console.WriteLine("PHASE4 script {0}: snippets paired delta p95 per pass sorted = {1} (median {2:F3} ms, max {3:F3} ms)", spec.Name, string.Join("/", Array.ConvertAll(dSnip, x => x.ToString("F3"))), dSnip[Passes / 2], dSnip[Passes - 1]);
                Put(res, "Script_Full_" + spec.Name, "p95Ms", med[4]);
                if (print)
                {
                    Console.WriteLine("PHASE4 script {0}: snippets delta p95 = {1:F3} ms; expanders delta = {2:F3} ms; crossdb delta = {3:F3} ms; full delta = {4:F3} ms",
                        spec.Name, med[1] - med[0], med[2] - med[0], med[3] - med[0], med[4] - med[0]);
                }
            }

            doc.Dispose();
        }

        private sealed class Scn
        {
            public Scn(string n, CompletionOptions o, ISchemaCatalog c) { Name = n; Options = o; Catalog = c; }
            public string Name; public CompletionOptions Options; public ISchemaCatalog Catalog;
        }

        private static double P95(Scn s, DocumentState doc, int[] carets, out double mean)
        {
            const int Warm = 3, Rounds = 30;
            for (int r = 0; r < Warm; r++) foreach (int c in carets) CompletionEngine.GetCompletions(doc, c, s.Catalog, s.Options);
            var samples = new double[Rounds * carets.Length];
            int k = 0; double sum = 0;
            for (int r = 0; r < Rounds; r++)
                foreach (int c in carets)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    CompletionEngine.GetCompletions(doc, c, s.Catalog, s.Options);
                    double ms = (Stopwatch.GetTimestamp() - t0) * TickMs;
                    samples[k++] = ms; sum += ms;
                }

            Array.Sort(samples);
            mean = sum / samples.Length;
            return samples[(int)(samples.Length * 0.95)];
        }

        // ---- materialize 500 items: expanders on vs off ----

        private static void Materialize(Dictionary<string, Dictionary<string, double>> res, bool print)
        {
            var large = Fixture.Large(10000, 10, 1);
            var objs = large.Objects;
            CatalogObject t1 = default(CatalogObject), t2 = default(CatalogObject);
            int found = 0;
            for (int i = 0; i < objs.Count && found < 2; i++)
                if (objs[i].Kind == ObjectKinds.Table) { if (found == 0) t1 = objs[i]; else t2 = objs[i]; found++; }
            string cols = "SELECT  FROM " + t1.Schema + "." + t1.Name + " x JOIN " + t2.Schema + "." + t2.Name + " y ON 1 = 1";
            var cases = new[]
            {
                new Mat("FromAlias (500 tables)", "SELECT * FROM ", "SELECT * FROM ".Length, large),
                new Mat("SelectCols+functions", cols, "SELECT ".Length, large),
                new Mat("InsertTarget (500 tables)", "INSERT INTO ", "INSERT INTO ".Length, large),
                new Mat("Exec (procedures)", "EXEC ", "EXEC ".Length, Fixture.IntelisTest),
            };
            double worst = double.MinValue;
            foreach (var m in cases)
            {
                var doc = new DocumentState(new StringTextSource(m.Text));
                var off = Off(); var on = On();
                int n = CompletionEngine.GetCompletions(doc, m.Caret, m.Catalog, on).Items.Count;
                MeanPair(doc, m, off, on, false, out double offMean, out double onMean);
                MeanPair(doc, m, off, on, true, out double offForced, out double onForced);
                double delta = onMean - offMean;
                if (delta > worst) worst = delta;
                if (print) Console.WriteLine("PHASE4 materialize {0}: items={1} off={2:F3} on={3:F3} delta={4:F3} ms; forced (read InsertText+Plan of all) off={5:F3} on={6:F3} delta={7:F3} ms",
                    m.Name, n, offMean, onMean, delta, offForced, onForced, onForced - offForced);
                doc.Dispose();
            }

            {
                // Attribution: alias alone on the 500-table FROM list.
                var m = cases[0];
                var doc = new DocumentState(new StringTextSource(m.Text));
                var off = Off(); var aliasOnly = Off(); aliasOnly.Alias.Enabled = true;
                MeanPair(doc, m, off, aliasOnly, false, out double o1, out double o2);
                if (print) Console.WriteLine("PHASE4 materialize FromAlias attribution (alias only): off={0:F3} alias={1:F3} delta={2:F3} ms", o1, o2, o2 - o1);
                var join = Off(); join.JoinConditions = JoinRules.All;
                doc.Dispose();
            }

            Put(res, "Materialize_Delta", "deltaMeanMs", worst);
        }

        private sealed class Mat
        {
            public Mat(string n, string t, int c, ISchemaCatalog cat) { Name = n; Text = t; Caret = c; Catalog = cat; }
            public string Name, Text; public int Caret; public ISchemaCatalog Catalog;
        }

        // Interleaved blocks (off, on, off, on, ...) so drift hits both equally; medians of block means.
        private static void MeanPair(DocumentState doc, Mat m, CompletionOptions off, CompletionOptions on, bool force, out double offMean, out double onMean)
        {
            const int Block = 40, Blocks = 31;
            for (int i = 0; i < 60; i++) { Run(doc, m, off, force); Run(doc, m, on, force); }
            var a = new double[Blocks]; var b = new double[Blocks];
            for (int k = 0; k < Blocks; k++)
            {
                long t0 = Stopwatch.GetTimestamp();
                for (int i = 0; i < Block; i++) Run(doc, m, off, force);
                long t1 = Stopwatch.GetTimestamp();
                for (int i = 0; i < Block; i++) Run(doc, m, on, force);
                long t2 = Stopwatch.GetTimestamp();
                a[k] = (t1 - t0) * TickMs / Block; b[k] = (t2 - t1) * TickMs / Block;
            }

            Array.Sort(a); Array.Sort(b);
            offMean = a[Blocks / 2]; onMean = b[Blocks / 2];
        }

        private static int Run(DocumentState doc, Mat m, CompletionOptions o, bool force)
        {
            var r = CompletionEngine.GetCompletions(doc, m.Caret, m.Catalog, o);
            int n = 0;
            if (force)
                for (int i = 0; i < r.Items.Count; i++) { n += r.Items[i].InsertText.Length; if (r.Items[i].Plan != null) n++; }
            return n + r.Items.Count;
        }

        // ---- member completion on the referenced 100k catalog ----

        private static void CrossDbMember(Dictionary<string, Dictionary<string, double>> res, bool print)
        {
            var wrapped = Phase4Data.Wrap((InMemorySchemaCatalog)Fixture.Large(10000, 10, 1), Phase4Data.BigSnapshot(), Phase4Data.BigDb);
            var cases = new[]
            {
                new Mat("alias member  x.|", "SELECT x. FROM Big.s03.T0421 x", "SELECT x.".Length, wrapped),
                new Mat("db.schema.| objects", "SELECT * FROM Big.s03.", "SELECT * FROM Big.s03.".Length, wrapped),
                new Mat("db.| schemas", "SELECT * FROM Big.", "SELECT * FROM Big.".Length, wrapped),
                new Mat("db.schema.obj. columns", "SELECT Big.s03.T0421. FROM Big.s03.T0421", "SELECT Big.s03.T0421.".Length, wrapped),
            };
            double worst = 0;
            foreach (var m in cases)
            {
                var doc = new DocumentState(new StringTextSource(m.Text));
                int items = CompletionEngine.GetCompletions(doc, m.Caret, m.Catalog, null).Items.Count;
                for (int i = 0; i < 2000; i++) CompletionEngine.GetCompletions(doc, m.Caret, m.Catalog, null);
                var samples = new double[5000];
                for (int i = 0; i < samples.Length; i++)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    CompletionEngine.GetCompletions(doc, m.Caret, m.Catalog, null);
                    samples[i] = (Stopwatch.GetTimestamp() - t0) * TickMs;
                }

                Array.Sort(samples);
                double p95 = samples[(int)(samples.Length * 0.95)];
                if (m.Name.StartsWith("alias", StringComparison.Ordinal) && p95 > worst) worst = p95;
                if (print) Console.WriteLine("PHASE4 crossdb {0}: items={1} p50={2:F3} p95={3:F3} max={4:F3} ms", m.Name, items, samples[samples.Length / 2], p95, samples[samples.Length - 1]);
                doc.Dispose();
            }

            Put(res, "CrossDb_Member_100k_p95", "p95Ms", worst);
        }

        // ---- Refilter 10k ----

        private static void Refilter(Dictionary<string, Dictionary<string, double>> res, bool print)
        {
            var objs = Fixture.Large(10000, 10, 1).Objects;
            var rows = new PresentedItem[objs.Count];
            for (int i = 0; i < rows.Length; i++)
                rows[i] = new PresentedItem(objs[i].Name, objs[i].Name, objs[i].Name, i, "Table", string.Empty, CompletionItemKind.Table, 0);
            var list = new PresentedList(CompletionContext.None, rows, string.Empty, rows);
            using (var ctl = new CompletionController())
            {
                string[] typed = { "c", "cu", "cus", "cust", "custo", "Cust", "or", "ord", "ordl", "acc" };
                for (int r = 0; r < 30; r++) foreach (string t in typed) ctl.Refilter(list, t);
                var samples = new double[typed.Length * 100];
                int k = 0;
                for (int r = 0; r < 100; r++)
                    foreach (string t in typed)
                    {
                        long t0 = Stopwatch.GetTimestamp();
                        ctl.Refilter(list, t);
                        samples[k++] = (Stopwatch.GetTimestamp() - t0) * TickMs;
                    }

                Array.Sort(samples);
                double p95 = samples[(int)(samples.Length * 0.95)];
                Put(res, "Refilter_10k_p95", "p95Ms", p95);
                if (print) Console.WriteLine("PHASE4 refilter 10k: n={0} p50={1:F3} p95={2:F3} max={3:F3} ms", samples.Length, samples[samples.Length / 2], p95, samples[samples.Length - 1]);
            }
        }
    }
}
