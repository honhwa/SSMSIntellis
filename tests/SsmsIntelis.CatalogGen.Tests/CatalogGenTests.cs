using System.Collections.Generic;
using SsmsIntelis.CatalogGen;
using Xunit;

namespace SsmsIntelis.CatalogGen.Tests
{
    public class ProbeClassifierTests
    {
        [Theory]
        [InlineData(ProbeKind.Rowset, 208, false, false)]
        [InlineData(ProbeKind.Rowset, 195, false, false)]
        [InlineData(ProbeKind.Scalar, 195, false, false)]
        [InlineData(ProbeKind.Scalar, 174, true, false)]
        [InlineData(ProbeKind.Scalar, 102, true, true)]
        [InlineData(ProbeKind.Scalar, 156, true, true)]
        [InlineData(ProbeKind.NoParens, 207, false, false)]
        [InlineData(ProbeKind.NoParens, 102, true, true)]
        [InlineData(ProbeKind.Scalar, 8144, true, false)]
        [InlineData(ProbeKind.Rowset, 207, true, false)]
        public void Classifies(ProbeKind kind, int error, bool present, bool p102)
        {
            ProbeResult r = ProbeClassifier.Classify(kind, error);
            Assert.Equal(present, r.Present);
            Assert.Equal(p102, r.Probe102);
        }

        [Fact]
        public void NoErrorIsPresent()
        {
            ProbeResult r = ProbeClassifier.Classify(ProbeKind.Scalar, null);
            Assert.True(r.Present);
            Assert.False(r.Probe102);
        }

        [Fact]
        public void BuildsBatches()
        {
            Assert.Equal("SET NOEXEC ON; SELECT * FROM STRING_SPLIT();", ProbeClassifier.BuildBatch(ProbeKind.Rowset, "STRING_SPLIT"));
            Assert.Equal("SET NOEXEC ON; SELECT USER;", ProbeClassifier.BuildBatch(ProbeKind.NoParens, "USER"));
            Assert.Equal("SET NOEXEC ON; SELECT ABS();", ProbeClassifier.BuildBatch(ProbeKind.Scalar, "ABS"));
            Assert.Throws<System.ArgumentException>(() => ProbeClassifier.BuildBatch(ProbeKind.Scalar, "A; DROP TABLE x"));
        }
    }

    public class TypeFormatterTests
    {
        [Theory]
        [InlineData("nvarchar", 100, 0, 0, "nvarchar(50)")]
        [InlineData("nvarchar", -1, 0, 0, "nvarchar(max)")]
        [InlineData("nchar", 20, 0, 0, "nchar(10)")]
        [InlineData("varchar", -1, 0, 0, "varchar(max)")]
        [InlineData("varchar", 30, 0, 0, "varchar(30)")]
        [InlineData("varbinary", 8000, 0, 0, "varbinary(8000)")]
        [InlineData("decimal", 9, 18, 2, "decimal(18,2)")]
        [InlineData("numeric", 9, 10, 0, "numeric(10,0)")]
        [InlineData("datetime2", 8, 27, 7, "datetime2(7)")]
        [InlineData("time", 5, 16, 3, "time(3)")]
        [InlineData("datetimeoffset", 10, 34, 7, "datetimeoffset(7)")]
        [InlineData("int", 4, 10, 0, "int")]
        [InlineData("sysname", 256, 0, 0, "sysname")]
        public void Formats(string type, int len, int prec, int scale, string expected)
        {
            Assert.Equal(expected, TypeFormatter.Format(type, len, prec, scale));
        }
    }

    public class UnionAndWriterTests
    {
        private static ServerSnapshot Server(string version, params string[] presentFunctions)
        {
            var s = new ServerSnapshot("x", version);
            foreach (string f in new[] { "ABS", "JSON_CONTAINS", "GHOST", "USER" })
            {
                bool present = System.Array.IndexOf(presentFunctions, f) >= 0;
                s.Probes[f] = new ProbeResult(present, f == "USER" && present);
            }

            return s;
        }

        private static List<FunctionInput> Inputs() => new List<FunctionInput>
        {
            new FunctionInput("USER", 'S', true),
            new FunctionInput("JSON_CONTAINS", 'S', false),
            new FunctionInput("GHOST", 'S', false),
            new FunctionInput("ABS", 'S', false),
        };

        private static CatalogData Build(bool reverseServers = false)
        {
            ServerSnapshot s16 = Server("16.0.4236.2", "ABS", "USER");
            s16.Types.AddRange(new[] { "int", "nvarchar" });
            s16.Objects.Add(new SysObject("sys", "objects", "V"));
            s16.Columns.Add(new SysColumn("sys", "objects", 1, "name", "sysname"));

            ServerSnapshot s17 = Server("17.0.1000.7", "ABS", "USER", "JSON_CONTAINS");
            s17.Types.AddRange(new[] { "int", "nvarchar", "vector" });
            s17.Objects.Add(new SysObject("sys", "objects", "V"));
            s17.Objects.Add(new SysObject("sys", "newview", "V"));
            s17.Columns.Add(new SysColumn("sys", "objects", 1, "name", "sysname"));
            s17.Columns.Add(new SysColumn("sys", "objects", 2, "extra", "int"));
            s17.Parameters.Add(new SysParam("sys", "newview", 1, "@p", "int", true));

            var list = reverseServers ? new List<ServerSnapshot> { s17, s16 } : new List<ServerSnapshot> { s16, s17 };
            var flags = new Dictionary<string, string> { { "nvarchar", "len,max" }, { "vector", "len" } };
            return CatalogUnion.Merge(list, Inputs(), new[] { "@@SPID", "@@ERROR" }, flags);
        }

        [Fact]
        public void SinceRules()
        {
            CatalogData d = Build();
            FunctionRow abs = d.Functions.Find(f => f.Name == "ABS");
            FunctionRow json = d.Functions.Find(f => f.Name == "JSON_CONTAINS");
            FunctionRow ghost = d.Functions.Find(f => f.Name == "GHOST");
            Assert.Equal(16, abs.Since);
            Assert.Equal(17, json.Since);
            Assert.True(ghost.Absent);
            Assert.Equal(0, ghost.Since);
            Assert.True(d.Functions.Find(f => f.Name == "USER").Probe102);
            Assert.Equal(16, d.Types.Find(t => t.Name == "int").Since);
            Assert.Equal(17, d.Types.Find(t => t.Name == "vector").Since);
            Assert.Equal(17, d.Objects.Find(o => o.Name == "newview").Since);
            Assert.Equal(16, d.Objects.Find(o => o.Name == "objects").Since);
        }

        [Fact]
        public void ColumnsComeFromHighestServer()
        {
            CatalogData d = Build();
            Assert.Equal(2, d.Columns.Count);
            Assert.Single(d.Parameters);
        }

        [Fact]
        public void WriterOutputFormat()
        {
            string text = CatalogWriter.Write(Build());
            string expected =
                "@format\t1\n" +
                "@servers\t16.0.4236;17.0.1000\n" +
                "[functions]\n" +
                "ABS\tS\t16\t\n" +
                "GHOST\tS\t?\tabsent\n" +
                "JSON_CONTAINS\tS\t17\t\n" +
                "USER\tS\t16\tnoparens,probe102\n" +
                "[types]\n" +
                "int\t16\t\n" +
                "nvarchar\t16\tlen,max\n" +
                "vector\t17\tlen\n" +
                "[sysvars]\n" +
                "@@ERROR\n" +
                "@@SPID\n" +
                "[sysobjects]\n" +
                "sys\tnewview\tV\t17\n" +
                "sys\tobjects\tV\t16\n" +
                "[syscolumns]\n" +
                "sys\tobjects\t1\tname\tsysname\n" +
                "sys\tobjects\t2\textra\tint\n" +
                "[sysparams]\n" +
                "sys\tnewview\t1\t@p\tint\t1\n";
            Assert.Equal(expected, text);
        }

        [Fact]
        public void WriterIsDeterministicRegardlessOfInputOrder()
        {
            string a = CatalogWriter.Write(Build());
            string b = CatalogWriter.Write(Build());
            string c = CatalogWriter.Write(Build(reverseServers: true));
            Assert.Equal(a, b);
            Assert.Equal(a, c);
            Assert.DoesNotContain("\r", a);
        }

        [Fact]
        public void ReportListsAbsentAndProbe102()
        {
            string r = CatalogWriter.WriteReport(Build());
            Assert.Contains("absent functions (1):", r);
            Assert.Contains("  GHOST", r);
            Assert.Contains("probe102 functions (owner review) (1):", r);
            Assert.Contains("  sys.newview", r);
        }

        [Fact]
        public void InputParsers()
        {
            List<FunctionInput> f = InputFiles.ParseFunctions(new[] { "NAME\tCATEGORY\tFLAGS", "ABS\tS\t", "USER\tS\tnoparens", "STRING_SPLIT\tR\t" });
            Assert.Equal(3, f.Count);
            Assert.Equal(ProbeKind.NoParens, f[1].Kind);
            Assert.Equal(ProbeKind.Rowset, f[2].Kind);
            Assert.Equal(new[] { "@@A", "@@B" }, InputFiles.ParseSysVars(new[] { "@@A", "", "@@B" }));
            Dictionary<string, string> tf = InputFiles.ParseTypeFlags(new[] { "NAME\tFLAGS", "decimal\tprec,scale" });
            Assert.Equal("prec,scale", tf["decimal"]);
        }
    }
}
