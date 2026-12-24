using System.IO;
using SsmsIntelis.Core.Catalog;
using Xunit;

namespace SsmsIntelis.Core.Tests.Catalog
{
    public class BuiltinCatalogParserTests
    {
        private const string Sample =
            "@format\t1\n" +
            "@servers\t16.0.1000;17.0.900\n" +
            "# comment\n" +
            "\n" +
            "[functions]\n" +
            "COUNT\tA\t16\t\n" +
            "CURRENT_USER\tS\t16\tnoparens\n" +
            "GETDATE\tS\t16\t\n" +
            "JSON_CONTAINS\tS\t17\t\n" +
            "MYSTERY\tS\t?\tabsent,probe102\n" +
            "ROW_NUMBER\tW\t16\t\n" +
            "STRING_SPLIT\tR\t16\t\n" +
            "[types]\n" +
            "int\t16\t\n" +
            "nvarchar\t16\tlen,max\n" +
            "decimal\t16\tprec,scale\n" +
            "vector\t17\tlen\n" +
            "[futuresection]\n" +
            "whatever\tgoes\there\n" +
            "[sysvars]\n" +
            "@@ERROR\n" +
            "@@ROWCOUNT\n" +
            "[sysobjects]\n" +
            "INFORMATION_SCHEMA\tCOLUMNS\tV\t16\n" +
            "sys\tobjects\tV\t16\n" +
            "sys\tsp_executesql\tX\t16\n" +
            "sys\tdm_exec_sessions\tV\t16\n" +
            "[syscolumns]\n" +
            "sys\tobjects\t1\tname\tsysname\n" +
            "sys\tobjects\t2\tobject_id\tint\n" +
            "[sysparams]\n" +
            "sys\tsp_executesql\t1\t@stmt\tnvarchar(max)\t0\n" +
            "sys\tsp_executesql\t2\t@params\tnvarchar(max)\t1\n";

        private static BuiltinCatalog Load(string text) => BuiltinCatalog.Parse(new StringReader(text));

        [Fact]
        public void ParsesAllSections()
        {
            BuiltinCatalog c = Load(Sample);

            Assert.Equal(7, c.Functions.Count);
            Assert.Equal(4, c.DataTypes.Count);
            Assert.Equal(new[] { "@@ERROR", "@@ROWCOUNT" }, c.SystemVariables);
            Assert.Equal(4, c.SystemObjects.Count);

            Assert.True(c.TryGetFunction("count", out BuiltinFunction count));
            Assert.Equal(FunctionCategory.Aggregate, count.Category);
            Assert.True(count.IsAggregate);
            Assert.Equal(16, count.SinceMajor);

            Assert.True(c.TryGetFunction("Current_User", out BuiltinFunction cu));
            Assert.True(cu.NoParentheses);
            Assert.True(c.TryGetFunction("JSON_CONTAINS", out BuiltinFunction jc));
            Assert.Equal(17, jc.SinceMajor);
            Assert.True(c.TryGetFunction("MYSTERY", out BuiltinFunction m));
            Assert.Equal(0, m.SinceMajor);
            Assert.Equal(FunctionCategory.Window, Get(c, "row_number").Category);
            Assert.Equal(FunctionCategory.Rowset, Get(c, "string_split").Category);
            Assert.False(c.TryGetFunction("nope", out _));
        }

        private static BuiltinFunction Get(BuiltinCatalog c, string n)
        {
            Assert.True(c.TryGetFunction(n, out BuiltinFunction f));
            return f;
        }

        [Fact]
        public void FunctionsAreSortedOrdinalIgnoreCase()
        {
            BuiltinCatalog c = Load("@format\t1\n[functions]\nzeta\tS\t16\t\nAlpha\tS\t16\t\nbeta\tS\t16\t\n");
            Assert.Equal(new[] { "Alpha", "beta", "zeta" }, new[] { c.Functions[0].Name, c.Functions[1].Name, c.Functions[2].Name });
        }

        [Fact]
        public void TypeFlagsAreMapped()
        {
            BuiltinCatalog c = Load(Sample);
            Assert.Equal(BuiltinTypeFlags.None, c.DataTypes[0].Flags);
            Assert.Equal(BuiltinTypeFlags.Length | BuiltinTypeFlags.Max, c.DataTypes[1].Flags);
            Assert.Equal(BuiltinTypeFlags.Precision | BuiltinTypeFlags.Scale, c.DataTypes[2].Flags);
            Assert.Equal(17, c.DataTypes[3].SinceMajor);
        }

        [Fact]
        public void SystemObjectIdsAreNegativeInFileOrder()
        {
            BuiltinCatalog c = Load(Sample);
            for (int i = 0; i < c.SystemObjects.Count; i++)
            {
                Assert.Equal(-(i + 1), c.SystemObjects[i].Id);
            }

            Assert.Equal("INFORMATION_SCHEMA", c.SystemObjects[0].Schema);
            Assert.Equal(ObjectKinds.View, c.SystemObjects[0].Kind);
            Assert.Equal(ObjectKinds.Procedure, c.SystemObjects[2].Kind);
        }

        [Fact]
        public void ColumnsAndParametersAttachToTheirObject()
        {
            BuiltinCatalog c = Load(Sample);
            var cols = c.GetSystemColumns(-2);
            Assert.Equal(2, cols.Count);
            Assert.Equal("name", cols[0].Name);
            Assert.Equal("sysname", cols[0].TypeName);
            Assert.Equal(2, cols[1].Ordinal);

            var ps = c.GetSystemParameters(-3);
            Assert.Equal(2, ps.Count);
            Assert.Equal("@stmt", ps[0].Name);
            Assert.False(ps[0].IsOutput);
            Assert.True(ps[1].IsOutput);

            Assert.Empty(c.GetSystemColumns(-1));
            Assert.Empty(c.GetSystemColumns(5));
            Assert.Empty(c.GetSystemColumns(-999));
            Assert.Empty(c.GetSystemParameters(0));
        }

        [Fact]
        public void TypeNamesAreInterned()
        {
            BuiltinCatalog c = Load(Sample);
            Assert.Same(c.GetSystemParameters(-3)[0].TypeName, c.GetSystemParameters(-3)[1].TypeName);
        }

        [Fact]
        public void UnknownFormatGivesEmptyCatalogAndLastLoadError()
        {
            BuiltinCatalog.LastLoadError = null;
            BuiltinCatalog c = Load("@format\t99\n[functions]\nABS\tS\t16\t\n");

            Assert.Empty(c.Functions);
            Assert.Empty(c.SystemObjects);
            Assert.IsType<InvalidDataException>(BuiltinCatalog.LastLoadError);
        }

        [Fact]
        public void PlaceholderParsesToEmptyCatalog()
        {
            BuiltinCatalog c = Load("@format\t1\n@servers\t\n");
            Assert.Empty(c.Functions);
            Assert.Empty(c.DataTypes);
            Assert.Empty(c.SystemVariables);
            Assert.Empty(c.SystemObjects);
        }

        [Fact]
        public void MalformedRowsAreSkipped()
        {
            BuiltinCatalog c = Load("@format\t1\n[functions]\nBAD\n\tS\t16\t\nGOOD\tS\t16\t\n[syscolumns]\nx\ty\t1\tn\tint\n");
            Assert.Single(c.Functions);
        }

        [Fact]
        public void DefaultNeverThrows()
        {
            BuiltinCatalog c = BuiltinCatalog.Default;
            Assert.NotNull(c);
            Assert.Same(c, BuiltinCatalog.Default);
        }
    }
}
