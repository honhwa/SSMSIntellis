using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Scopes;
using Xunit;

namespace SsmsIntelis.Core.Tests.Scopes
{
    /// <summary>scopes-symbols.md section 5 (statement scope rows) plus the rules of section 2 and 4.</summary>
    public class StatementScopeTests
    {
        // ------------------------------------------------------------ section 5 rows

        [Fact]
        public void Row_JoinSources()
        {
            using (var f = new ScopeFixture("SELECT o.OrderId FROM dbo.Orders o JOIN dbo.Customers AS c ON c.CustomerId = o.CustomerId"))
            {
                QueryBlock root = f.Scope.Root;
                Assert.Equal(2, root.Sources.Count);
                Assert.Equal("CatalogObject:dbo.Orders o; CatalogObject:dbo.Customers c", ScopeFixture.Sources(root));
                Assert.Equal("OrderId", root.SelectItems[0].Name);
                Assert.Equal("o.OrderId", root.SelectItems[0].ColumnRef.ToString());
            }
        }

        [Fact]
        public void Row_DerivedColumns()
        {
            using (var f = new ScopeFixture("SELECT * FROM (SELECT a = 1, b FROM t) d"))
            {
                SourceRef d = f.Scope.Root.Sources[0];
                Assert.Equal(SourceKind.Derived, d.Kind);
                Assert.Equal("d", d.Alias);
                Assert.Equal("a,b", ScopeFixture.Names(d.Columns));
                Assert.Equal("int", d.Columns[0].TypeName);
                Assert.NotNull(d.Inner);
                Assert.Equal("t", d.Inner.Sources[0].Name.ToString());
            }
        }

        [Fact]
        public void Row_ValuesWithColumnList()
        {
            using (var f = new ScopeFixture("SELECT * FROM (VALUES (1, 'x')) v(Id, Name)"))
            {
                SourceRef v = f.Scope.Root.Sources[0];
                Assert.Equal(SourceKind.Values, v.Kind);
                Assert.Equal("v", v.Alias);
                Assert.Equal("Id,Name", ScopeFixture.Names(v.Columns));
                Assert.Null(v.Name);
            }
        }

        [Fact]
        public void Row_CrossApplyValues()
        {
            using (var f = new ScopeFixture("SELECT * FROM t CROSS APPLY (VALUES (t.a)) v(x)"))
            {
                QueryBlock root = f.Scope.Root;
                Assert.Equal(2, root.Sources.Count);
                Assert.Equal("CatalogObject:t", ScopeFixture.Describe(root.Sources[0]));
                Assert.Equal(SourceKind.Values, root.Sources[1].Kind);
                Assert.Equal("v", root.Sources[1].Alias);
                Assert.Equal("x", ScopeFixture.Names(root.Sources[1].Columns));
            }
        }

        [Fact]
        public void Row_OpenJsonWith()
        {
            using (var f = new ScopeFixture("SELECT * FROM t CROSS APPLY OPENJSON(t.j) WITH (Id int, Name nvarchar(50)) j"))
            {
                SourceRef j = f.Scope.Root.Sources[1];
                Assert.Equal(SourceKind.OpenJson, j.Kind);
                Assert.Equal("j", j.Alias);
                Assert.Equal("Id,Name", ScopeFixture.Names(j.Columns));
                Assert.Equal("nvarchar(50)", j.Columns[1].TypeName);
                Assert.True(j.Opaque);
            }
        }

        [Fact]
        public void OpenJson_WithoutWith_HasKeyValueType()
        {
            using (var f = new ScopeFixture("SELECT * FROM OPENJSON(@j) j"))
            {
                Assert.Equal("key,value,type", ScopeFixture.Names(f.Scope.Root.Sources[0].Columns));
            }
        }

        [Fact]
        public void Row_StringSplit()
        {
            using (var f = new ScopeFixture("SELECT * FROM t CROSS APPLY STRING_SPLIT(t.s, ',') s"))
            {
                SourceRef s = f.Scope.Root.Sources[1];
                Assert.Equal(SourceKind.RowsetFunction, s.Kind);
                Assert.Equal("s", s.Alias);
                Assert.Equal("value", ScopeFixture.Names(s.Columns));
                Assert.True(s.Opaque);
            }
        }

        [Fact]
        public void StringSplit_ThirdArgumentAddsOrdinal()
        {
            using (var f = new ScopeFixture("SELECT * FROM STRING_SPLIT(@s, ',', 1) s"))
            {
                Assert.Equal("value,ordinal", ScopeFixture.Names(f.Scope.Root.Sources[0].Columns));
            }
        }

        [Fact]
        public void GenerateSeries_HasValueColumn()
        {
            using (var f = new ScopeFixture("SELECT * FROM GENERATE_SERIES(1, 10) g"))
            {
                Assert.Equal(SourceKind.RowsetFunction, f.Scope.Root.Sources[0].Kind);
                Assert.Equal("value", ScopeFixture.Names(f.Scope.Root.Sources[0].Columns));
            }
        }

        [Fact]
        public void Row_CteWithExplicitColumns()
        {
            using (var f = new ScopeFixture("WITH c (x, y) AS (SELECT 1, 2) SELECT * FROM c"))
            {
                Assert.Single(f.Scope.Ctes);
                Assert.Equal("c", f.Scope.Ctes[0].Name);
                Assert.Equal("x,y", ScopeFixture.Names(f.Scope.Ctes[0].Columns));
                SourceRef s = f.Scope.Root.Sources[0];
                Assert.Equal(SourceKind.Cte, s.Kind);
                Assert.Equal("x,y", ScopeFixture.Names(s.Columns));
            }
        }

        [Fact]
        public void Row_CteFromSelectItems()
        {
            using (var f = new ScopeFixture("WITH c AS (SELECT OrderId AS Id FROM dbo.Orders) SELECT * FROM c"))
            {
                Assert.Equal("Id", ScopeFixture.Names(f.Scope.Ctes[0].Columns));
                Assert.Equal(SourceKind.Cte, f.Scope.Root.Sources[0].Kind);
                Assert.Equal("Id", ScopeFixture.Names(f.Scope.Root.Sources[0].Columns));
                // the column is a deferred copy of dbo.Orders.OrderId
                ColumnSymbol col = f.Scope.Ctes[0].Columns[0];
                Assert.Equal("dbo.Orders", col.DeferredTable.ToString());
                Assert.Equal("OrderId", col.DeferredColumn);
            }
        }

        [Fact]
        public void Cte_VisibleInLaterCteAndRecursive()
        {
            using (var f = new ScopeFixture("WITH a AS (SELECT 1 x), b AS (SELECT x FROM a), n AS (SELECT 1 i UNION ALL SELECT i + 1 FROM n) SELECT * FROM b, n"))
            {
                Assert.Equal(3, f.Scope.Ctes.Count);
                Assert.Equal(SourceKind.Cte, f.Scope.Ctes[1].Body.Sources[0].Kind);
                Assert.Equal("i", ScopeFixture.Names(f.Scope.Ctes[2].Columns));
                Assert.Equal("Cte:b; Cte:n", ScopeFixture.Sources(f.Scope.Root));
                Assert.Equal("i", ScopeFixture.Names(f.Scope.Root.Sources[1].Columns));
            }
        }

        [Fact]
        public void Row_CorrelatedSubquery()
        {
            const string sql = "SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE l.OrderId = |o.OrderId)";
            using (var f = new ScopeFixture(sql))
            {
                QueryBlock inner = f.Scope.FindInnermost(f.CaretToken);
                Assert.NotSame(f.Scope.Root, inner);
                Assert.Same(f.Scope.Root, inner.Parent);
                Assert.Equal("CatalogObject:dbo.OrderLines l", ScopeFixture.Sources(inner));
                Assert.Equal("CatalogObject:dbo.Orders o", ScopeFixture.Sources(f.Scope.Root));
            }
        }

        [Fact]
        public void FindInnermost_OutsideSubquery_IsRoot()
        {
            using (var f = new ScopeFixture("SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l) AND |o.Id = 1"))
            {
                Assert.Same(f.Scope.Root, f.Scope.FindInnermost(f.CaretToken));
            }
        }

        [Fact]
        public void Row_UpdateTargetIsFromAlias()
        {
            using (var f = new ScopeFixture("UPDATE o SET o.Status = 1 FROM dbo.Orders o"))
            {
                Assert.NotNull(f.Scope.Target);
                Assert.Same(f.Scope.Root.Sources[0], f.Scope.Target);
                Assert.Equal("o", f.Scope.Target.Alias);
                Assert.Equal("dbo.Orders", f.Scope.Target.Name.ToString());
                Assert.Single(f.Scope.Root.Sources);
            }
        }

        [Fact]
        public void Row_UpdateWithoutSchema()
        {
            using (var f = new ScopeFixture("UPDATE Orders SET Status = 1"))
            {
                Assert.Equal(SourceKind.CatalogObject, f.Scope.Target.Kind);
                Assert.Equal("Orders", f.Scope.Target.Name.ToString());
                Assert.Same(f.Scope.Target, f.Scope.Root.Sources[0]);
            }
        }

        [Fact]
        public void Row_Pivot()
        {
            using (var f = new ScopeFixture("SELECT p.* FROM t PIVOT (SUM(v) FOR k IN ([A], [B])) p"))
            {
                Assert.Single(f.Scope.Root.Sources);
                SourceRef p = f.Scope.Root.Sources[0];
                Assert.Equal(SourceKind.Pivot, p.Kind);
                Assert.True(p.Opaque);
                Assert.Equal("p", p.Alias);
                Assert.Equal("A,B", ScopeFixture.Names(p.Columns));
                Assert.True(f.Scope.Root.SelectItems[0].IsStar);
                Assert.Equal("p", f.Scope.Root.SelectItems[0].StarQualifier.Last);
            }
        }

        [Fact]
        public void Pivot_RemovesAggregatedAndPivotColumnsOfDerivedSource()
        {
            using (var f = new ScopeFixture("SELECT * FROM (SELECT id, k, v FROM t) s PIVOT (MAX(v) FOR k IN (a, b)) p"))
            {
                Assert.Equal("id,a,b", ScopeFixture.Names(f.Scope.Root.Sources[0].Columns));
            }
        }

        [Fact]
        public void Unpivot_ReplacesInListWithValueAndName()
        {
            using (var f = new ScopeFixture("SELECT * FROM (SELECT id, a, b FROM t) s UNPIVOT (v FOR n IN (a, b)) u"))
            {
                SourceRef u = f.Scope.Root.Sources[0];
                Assert.Equal(SourceKind.Unpivot, u.Kind);
                Assert.True(u.Opaque);
                Assert.Equal("id,v,n", ScopeFixture.Names(u.Columns));
            }
        }

        [Fact]
        public void Row_OnClauseLimit()
        {
            using (var f = new ScopeFixture("SELECT * FROM a JOIN b ON | JOIN c ON x = 1"))
            {
                QueryBlock root = f.Scope.Root;
                Assert.Equal(3, root.Sources.Count);
                Assert.Equal(1, root.OnClauseLimit(f.CaretToken));
            }
        }

        [Fact]
        public void OnClauseLimit_SecondJoinSeesAll()
        {
            using (var f = new ScopeFixture("SELECT * FROM a JOIN b ON a.x = b.x JOIN c ON |"))
            {
                Assert.Equal(2, f.Scope.Root.OnClauseLimit(f.CaretToken));
            }
        }

        // ------------------------------------------------------------ section 2 rules

        [Theory]
        [InlineData("SELECT * FROM #tmp t", "TempTable")]
        [InlineData("SELECT * FROM @tv t", "TableVariable")]
        [InlineData("SELECT * FROM dbo.fn(1) t", "TableFunction")]
        [InlineData("SELECT * FROM dbo.Orders t", "CatalogObject")]
        public void Source_Kinds(string sql, string kind)
        {
            using (var f = new ScopeFixture(sql))
            {
                Assert.Equal(kind, f.Scope.Root.Sources[0].Kind.ToString());
                Assert.Equal("t", f.Scope.Root.Sources[0].Alias);
            }
        }

        [Fact]
        public void Source_HintsAndTableSampleDoNotBecomeAliases()
        {
            using (var f = new ScopeFixture("SELECT * FROM dbo.Orders o WITH (NOLOCK) JOIN dbo.Customers c WITH (NOLOCK, INDEX(1)) ON c.Id = o.Id, dbo.Items i (NOLOCK)"))
            {
                Assert.Equal("CatalogObject:dbo.Orders o; CatalogObject:dbo.Customers c; CatalogObject:dbo.Items i", ScopeFixture.Sources(f.Scope.Root));
            }
        }

        [Fact]
        public void Source_CommaSeparatedAndOuterApply()
        {
            using (var f = new ScopeFixture("SELECT * FROM a, b AS bb LEFT OUTER JOIN c ON 1 = 1 OUTER APPLY (SELECT 1 q) z"))
            {
                Assert.Equal("CatalogObject:a; CatalogObject:b bb; CatalogObject:c; Derived: z", ScopeFixture.Sources(f.Scope.Root));
            }
        }

        [Fact]
        public void Source_CteNameIsCaseInsensitive()
        {
            using (var f = new ScopeFixture("WITH Abc AS (SELECT 1 x) SELECT * FROM abc"))
            {
                Assert.Equal(SourceKind.Cte, f.Scope.Root.Sources[0].Kind);
            }
        }

        [Fact]
        public void Source_QuotedNamesAreUnquoted()
        {
            using (var f = new ScopeFixture("SELECT * FROM [My Db].[dbo].[Order Lines] AS [ol]"))
            {
                SourceRef s = f.Scope.Root.Sources[0];
                Assert.Equal(new[] { "My Db", "dbo", "Order Lines" }, s.Name.Parts);
                Assert.Equal("ol", s.Alias);
            }
        }

        [Fact]
        public void Source_XmlNodesInCrossApplyUsesAliasColumns()
        {
            using (var f = new ScopeFixture("SELECT * FROM t CROSS APPLY t.x.nodes('/a') AS n(c)"))
            {
                SourceRef n = f.Scope.Root.Sources[1];
                Assert.Equal(SourceKind.TableFunction, n.Kind);
                Assert.Equal("n", n.Alias);
                Assert.Equal("c", ScopeFixture.Names(n.Columns));
            }
        }

        [Fact]
        public void Source_ParenthesizedJoinGroup()
        {
            using (var f = new ScopeFixture("SELECT * FROM (a JOIN b ON a.x = b.x) JOIN c ON c.y = a.y WHERE 1 = 1"))
            {
                Assert.Equal("CatalogObject:a; CatalogObject:b; CatalogObject:c", ScopeFixture.Sources(f.Scope.Root));
            }
        }

        [Fact]
        public void Source_DerivedWithExplicitColumnList()
        {
            using (var f = new ScopeFixture("SELECT * FROM (SELECT 1, 2) d (p, q)"))
            {
                Assert.Equal("p,q", ScopeFixture.Names(f.Scope.Root.Sources[0].Columns));
            }
        }

        [Fact]
        public void Derived_UnnamedItemsAreSkippedAndStarIsKept()
        {
            using (var f = new ScopeFixture("SELECT * FROM (SELECT a + 1, b AS bb, * FROM t) d"))
            {
                SourceRef d = f.Scope.Root.Sources[0];
                Assert.Equal("bb", ScopeFixture.Names(d.Columns));
                Assert.Contains(d.Inner.SelectItems, i => i.IsStar);
            }
        }

        [Fact]
        public void Union_SecondBlockIsSiblingWithOwnSources()
        {
            const string sql = "SELECT a FROM t1 UNION ALL SELECT | FROM t2";
            using (var f = new ScopeFixture(sql))
            {
                QueryBlock b = f.Scope.FindInnermost(f.CaretToken);
                Assert.NotSame(f.Scope.Root, b);
                Assert.Null(b.Parent);
                Assert.Equal("CatalogObject:t2", ScopeFixture.Sources(b));
                Assert.Equal("CatalogObject:t1", ScopeFixture.Sources(f.Scope.Root));
            }
        }

        [Fact]
        public void ScansTokensAfterCaret()
        {
            using (var f = new ScopeFixture("SELECT | FROM dbo.Orders"))
            {
                Assert.Equal("CatalogObject:dbo.Orders", ScopeFixture.Sources(f.Scope.FindInnermost(f.CaretToken)));
            }
        }

        [Fact]
        public void TopDistinctAndTrimFromAreNotSources()
        {
            using (var f = new ScopeFixture("SELECT DISTINCT TOP (5) TRIM(' ' FROM a.x) AS tx, a.y FROM dbo.A a"))
            {
                Assert.Equal("CatalogObject:dbo.A a", ScopeFixture.Sources(f.Scope.Root));
                Assert.Equal("tx,y", string.Join(",", Names(f.Scope.Root.SelectItems)));
            }
        }

        [Fact]
        public void SelectInto_RecordsTarget()
        {
            using (var f = new ScopeFixture("SELECT a, b INTO #r FROM t"))
            {
                Assert.Equal("#r", f.Scope.Root.IntoTarget.ToString());
                Assert.Equal("CatalogObject:t", ScopeFixture.Sources(f.Scope.Root));
            }
        }

        // ------------------------------------------------------------ DML targets and OUTPUT

        [Fact]
        public void Delete_AliasTarget()
        {
            using (var f = new ScopeFixture("DELETE d FROM dbo.Orders d JOIN dbo.Customers c ON c.Id = d.CustomerId WHERE c.Id = 1"))
            {
                Assert.Same(f.Scope.Root.Sources[0], f.Scope.Target);
                Assert.Equal("d", f.Scope.Target.Alias);
                Assert.Equal(2, f.Scope.Root.Sources.Count);
            }
        }

        [Fact]
        public void Delete_FromTableDirect()
        {
            using (var f = new ScopeFixture("DELETE FROM dbo.Orders WHERE |"))
            {
                Assert.Equal("dbo.Orders", f.Scope.Target.Name.ToString());
                Assert.Equal("CatalogObject:dbo.Orders", ScopeFixture.Sources(f.Scope.Root));
            }
        }

        [Fact]
        public void Update_TargetWithSchemaIsAddedAlongsideFromSources()
        {
            using (var f = new ScopeFixture("UPDATE dbo.Orders SET Status = 1 FROM dbo.Customers c WHERE c.Id = 1"))
            {
                Assert.Equal("dbo.Orders", f.Scope.Target.Name.ToString());
                Assert.Equal("CatalogObject:dbo.Orders; CatalogObject:dbo.Customers c", ScopeFixture.Sources(f.Scope.Root));
            }
        }

        [Fact]
        public void Insert_TargetOnly_AndSelectBodyIsOwnBlock()
        {
            const string sql = "INSERT INTO dbo.Orders (a, b) SELECT x, | FROM dbo.Src s";
            using (var f = new ScopeFixture(sql))
            {
                Assert.Equal("dbo.Orders", f.Scope.Target.Name.ToString());
                Assert.Empty(f.Scope.Root.Sources);
                QueryBlock sel = f.Scope.FindInnermost(f.CaretToken);
                Assert.NotSame(f.Scope.Root, sel);
                Assert.Equal("CatalogObject:dbo.Src s", ScopeFixture.Sources(sel));
            }
        }

        [Fact]
        public void Insert_TableVariableAndTempTargets()
        {
            using (var f = new ScopeFixture("INSERT @t (a) VALUES (1)"))
            {
                Assert.Equal(SourceKind.TableVariable, f.Scope.Target.Kind);
            }

            using (var f = new ScopeFixture("INSERT INTO #t (a) VALUES ((SELECT 1))"))
            {
                Assert.Equal(SourceKind.TempTable, f.Scope.Target.Kind);
            }
        }

        [Fact]
        public void Merge_BothAreRootSources()
        {
            using (var f = new ScopeFixture("MERGE INTO dbo.T AS t USING dbo.S AS s ON t.id = s.id WHEN MATCHED THEN UPDATE SET a = s.a WHEN NOT MATCHED THEN INSERT (a) VALUES (s.a);"))
            {
                Assert.Equal("CatalogObject:dbo.T t; CatalogObject:dbo.S s", ScopeFixture.Sources(f.Scope.Root));
                Assert.Same(f.Scope.Root.Sources[0], f.Scope.Target);
            }
        }

        [Fact]
        public void Merge_UsingDerivedSource()
        {
            using (var f = new ScopeFixture("MERGE dbo.T t USING (SELECT id, v FROM dbo.S) s ON t.id = s.id WHEN MATCHED THEN DELETE;"))
            {
                Assert.Equal(SourceKind.Derived, f.Scope.Root.Sources[1].Kind);
                Assert.Equal("id,v", ScopeFixture.Names(f.Scope.Root.Sources[1].Columns));
            }
        }

        [Fact]
        public void Output_AddsInsertedAndDeletedPseudoSources()
        {
            using (var f = new ScopeFixture("UPDATE dbo.Orders SET Status = 1 OUTPUT inserted.Id, deleted.Status"))
            {
                QueryBlock root = f.Scope.Root;
                Assert.Equal(3, root.Sources.Count);
                Assert.Equal(SourceKind.Inserted, root.Sources[1].Kind);
                Assert.Equal("inserted", root.Sources[1].ExposedName);
                Assert.Equal("dbo.Orders", root.Sources[1].Name.ToString());
                Assert.Equal(SourceKind.Deleted, root.Sources[2].Kind);
            }
        }

        [Fact]
        public void Output_InsertHasOnlyInserted_DeleteOnlyDeleted()
        {
            using (var f = new ScopeFixture("INSERT INTO dbo.T (a) OUTPUT inserted.a VALUES (1)"))
            {
                Assert.Single(f.Scope.Root.Sources);
                Assert.Equal(SourceKind.Inserted, f.Scope.Root.Sources[0].Kind);
            }

            using (var f = new ScopeFixture("DELETE FROM dbo.T OUTPUT deleted.a WHERE a = 1"))
            {
                Assert.Equal("CatalogObject:dbo.T; Deleted:dbo.T deleted", ScopeFixture.Sources(f.Scope.Root));
            }
        }

        [Fact]
        public void CteWithDml_UpdateTargetIsCte()
        {
            using (var f = new ScopeFixture("WITH c AS (SELECT Id, Name FROM dbo.T) UPDATE c SET Name = 'x'"))
            {
                Assert.Equal(SourceKind.Cte, f.Scope.Target.Kind);
                Assert.Equal("Id,Name", ScopeFixture.Names(f.Scope.Target.Columns));
            }
        }

        // ------------------------------------------------------------ select items (section 2 rule 7, section 4)

        private static IEnumerable<string> Names(List<SelectItem> items)
        {
            foreach (SelectItem i in items) yield return i.Name ?? "<null>";
        }

        [Fact]
        public void SelectItems_AliasForms()
        {
            using (var f = new ScopeFixture("SELECT a, b AS x, c y, z = d, e.f, g.h AS [i j], COUNT(*) cnt, a + 1, 'lit' AS s FROM t"))
            {
                Assert.Equal("a,x,y,z,f,i j,cnt,<null>,s", string.Join(",", Names(f.Scope.Root.SelectItems)));
                SelectItem z = f.Scope.Root.SelectItems[3];
                Assert.Equal("d", z.ColumnRef.ToString());
                SelectItem y = f.Scope.Root.SelectItems[2];
                Assert.Equal("c", y.ColumnRef.ToString());
            }
        }

        [Fact]
        public void SelectItems_StarForms()
        {
            using (var f = new ScopeFixture("SELECT *, o.*, dbo.o2.* FROM t"))
            {
                List<SelectItem> items = f.Scope.Root.SelectItems;
                Assert.True(items[0].IsStar);
                Assert.Null(items[0].StarQualifier);
                Assert.True(items[1].IsStar);
                Assert.Equal("o", items[1].StarQualifier.ToString());
                Assert.True(items[2].IsStar);
                Assert.Equal("dbo.o2", items[2].StarQualifier.ToString());
            }
        }

        [Fact]
        public void SelectItems_LastTokenIsEndOfExpressionBeforeAlias()
        {
            const string sql = "SELECT CAST(a AS int) AS x, b.c d, e = f + 1 FROM t";
            using (var f = new ScopeFixture(sql))
            {
                List<SelectItem> items = f.Scope.Root.SelectItems;
                Assert.Equal("CAST(a AS int)", ExprText(f, items[0]));
                Assert.Equal("b.c", ExprText(f, items[1]));
                Assert.Equal("f + 1", ExprText(f, items[2]));
            }
        }

        private static string ExprText(ScopeFixture f, SelectItem item)
        {
            int start = f.Doc.Tokens[item.FirstToken].Start;
            int end = f.Doc.Tokens[item.LastToken].End;
            return f.Text.Substring(start, end - start);
        }

        [Fact]
        public void SelectItems_SubqueryInsideItemIsChildBlock()
        {
            const string sql = "SELECT (SELECT MAX(x) FROM u WHERE u.k = t.k) AS m, | FROM t";
            using (var f = new ScopeFixture(sql))
            {
                Assert.Single(f.Scope.Root.SelectItems.FindAll(i => i.Name == "m"));
                Assert.Same(f.Scope.Root, f.Scope.FindInnermost(f.CaretToken));
                QueryBlock child = f.Scope.FindInnermost(f.Doc.Tokens.FindIndexAtOrBefore(f.Text.IndexOf("MAX", StringComparison.Ordinal)));
                Assert.Same(f.Scope.Root, child.Parent);
                Assert.Equal("CatalogObject:u", ScopeFixture.Sources(child));
            }
        }

        [Theory]
        [InlineData("SELECT CAST(1 AS BIGINT) a", "bigint")]
        [InlineData("SELECT TRY_CAST(x AS NVARCHAR( MAX )) a", "nvarchar(max)")]
        [InlineData("SELECT CONVERT(DECIMAL(10, 2), x, 1) a", "decimal(10,2)")]
        [InlineData("SELECT TRY_CONVERT(date, x) a", "date")]
        [InlineData("SELECT CAST(x AS dbo.MyType) a", "dbo.MyType")]
        [InlineData("SELECT CAST(x AS [My Type]) a", "[My Type]")]
        [InlineData("SELECT 1 a", "int")]
        [InlineData("SELECT 2147483648 a", "bigint")]
        [InlineData("SELECT -5 a", "int")]
        [InlineData("SELECT 1.5 a", "numeric(2,1)")]
        [InlineData("SELECT 0.25 a", "numeric(2,2)")]
        [InlineData("SELECT 'abc' a", "varchar(3)")]
        [InlineData("SELECT 'it''s' a", "varchar(4)")]
        [InlineData("SELECT N'xy' a", "nvarchar(2)")]
        [InlineData("SELECT CASE WHEN 1=1 THEN N'x' END a", "nvarchar(1)")]
        [InlineData("SELECT CASE WHEN a = 1 THEN NULL WHEN a = 2 THEN 5 ELSE 7 END a", "int")]
        [InlineData("SELECT CASE WHEN a = 1 THEN NULL ELSE CAST(1 AS tinyint) END a", "tinyint")]
        [InlineData("SELECT CASE a WHEN 1 THEN (CASE WHEN b THEN 'x' END) END a", "varchar(1)")]
        [InlineData("SELECT NULL a", null)]
        [InlineData("SELECT a + 1 x", null)]
        [InlineData("SELECT GETDATE() x", null)]
        [InlineData("SELECT CASE WHEN a = 1 THEN NULL END x", null)]
        [InlineData("SELECT o.OrderDate x FROM dbo.Orders o", null)]
        public void TypeInference(string sql, string expected)
        {
            using (var f = new ScopeFixture(sql))
            {
                Assert.Equal(expected, f.Scope.Root.SelectItems[0].InferredType);
            }
        }

        [Fact]
        public void TypeNames_BuiltinsLowerCaseUserTypesAsWritten()
        {
            using (var f = new ScopeFixture("SELECT * FROM t CROSS APPLY OPENJSON(t.j) WITH (A NVARCHAR( MAX ), B DECIMAL(10, 2), C dbo.MyType, D Varchar(20) '$.d' , E int '$.e' AS JSON) j"))
            {
                IReadOnlyList<ColumnSymbol> c = f.Scope.Root.Sources[1].Columns;
                Assert.Equal("nvarchar(max)", c[0].TypeName);
                Assert.Equal("decimal(10,2)", c[1].TypeName);
                Assert.Equal("dbo.MyType", c[2].TypeName);
                Assert.Equal("varchar(20)", c[3].TypeName);
                Assert.Equal("int", c[4].TypeName);
            }
        }

        [Fact]
        public void DerivedColumns_DeferToCatalogColumns()
        {
            using (var f = new ScopeFixture("SELECT * FROM (SELECT o.OrderDate, o.Total AS T, CAST(1 AS int) AS C FROM dbo.Orders o) d"))
            {
                IReadOnlyList<ColumnSymbol> c = f.Scope.Root.Sources[0].Columns;
                Assert.Equal("dbo.Orders", c[0].DeferredTable.ToString());
                Assert.Equal("OrderDate", c[0].DeferredColumn);
                Assert.Equal("T", c[1].Name);
                Assert.Equal("Total", c[1].DeferredColumn);
                Assert.Equal("int", c[2].TypeName);
                Assert.Null(c[2].DeferredTable);
            }
        }

        // ------------------------------------------------------------ robustness (never throws)

        public static IEnumerable<object[]> Garbled()
        {
            string[] cases =
            {
                "SELECT * FROM (SELECT",
                "SELECT * FROM t AS",
                "WITH c AS (",
                "WITH c AS",
                "WITH",
                "WITH c (a, b",
                "SELECT * FROM t PIVOT (",
                "SELECT * FROM t PIVOT (SUM(v) FOR",
                "SELECT * FROM t UNPIVOT (v FOR n IN (",
                "SELECT * FROM (VALUES (1, 2",
                "SELECT * FROM t CROSS APPLY OPENJSON(",
                "SELECT * FROM t CROSS APPLY OPENJSON(t.j) WITH (",
                "SELECT * FROM t CROSS APPLY OPENJSON(t.j) WITH (a int, ",
                "SELECT * FROM STRING_SPLIT(",
                "SELECT ( ( ( SELECT",
                "SELECT ))) FROM ((( t",
                "SELECT a, , , FROM , t,, u JOIN ON",
                "SELECT FROM",
                "SELECT * FROM",
                "SELECT * FROM dbo.",
                "SELECT * FROM t JOIN",
                "SELECT * FROM t JOIN u ON",
                "SELECT CASE WHEN",
                "SELECT CAST(",
                "SELECT CAST(x AS",
                "SELECT CONVERT(",
                "UPDATE",
                "UPDATE SET",
                "UPDATE t SET a = (SELECT",
                "DELETE FROM",
                "DELETE",
                "INSERT INTO",
                "INSERT INTO t (",
                "INSERT INTO t VALUES (",
                "MERGE",
                "MERGE t USING",
                "MERGE t USING (SELECT",
                "UPDATE t SET a = 1 OUTPUT",
                "SELECT 1 UNION",
                "SELECT 1 UNION ALL (",
                "(((",
                ")))",
                "SELECT * INTO",
                "SELECT * FROM t WITH (",
                "SELECT * FROM t TABLESAMPLE (",
                "SELECT a = FROM t",
                "SELECT 'unterminated",
                "SELECT [unterminated FROM t",
                "SELECT /* unterminated comment FROM t",
                "SELECT N' FROM t",
                "SELECT 1 + FROM t",
                "; ; ;",
                "GO",
                "EXEC p @a = (SELECT",
                "IF EXISTS (SELECT 1 FROM t WHERE",
                "SET @x = (SELECT",
            };
            foreach (string c in cases) yield return new object[] { c };
        }

        [Theory]
        [MemberData(nameof(Garbled))]
        public void Garbled_NeverThrows(string sql)
        {
            int before = StatementScope.InternalErrors;
            using (var f = new ScopeFixture(sql))
            {
                Assert.NotNull(f.Scope.Root);
                for (int i = 0; i < f.Doc.Tokens.Count; i++) Assert.NotNull(f.Scope.FindInnermost(i));
                Assert.NotNull(f.Scope.FindInnermost(-1));
                Assert.NotNull(f.Scope.FindInnermost(1000));
                f.Scope.Root.OnClauseLimit(0);
            }

            Assert.Equal(before, StatementScope.InternalErrors);
        }

        [Fact]
        public void EveryPrefixOfRealStatements_NeverThrows()
        {
            string[] statements =
            {
                "WITH c (x, y) AS (SELECT a, b FROM dbo.T WHERE a > (SELECT MAX(z) FROM u)), d AS (SELECT * FROM c) SELECT TOP (5) c.x, d.*, CASE WHEN c.y = 1 THEN N'a' ELSE 'b' END AS k FROM c INNER JOIN d ON d.x = c.x CROSS APPLY (VALUES (c.x, 1)) v(p, q) OUTER APPLY OPENJSON(c.y) WITH (Id int '$.id', Nm nvarchar(10)) j WHERE EXISTS (SELECT 1 FROM dbo.U u WHERE u.k = c.x) GROUP BY c.x ORDER BY 1 OPTION (RECOMPILE)",
                "SELECT p.* FROM (SELECT a, k, v FROM t) s PIVOT (SUM(v) FOR k IN ([A], [B])) p UNPIVOT (w FOR m IN (A, B)) u UNION ALL SELECT * FROM STRING_SPLIT(@s, ',', 1)",
                "UPDATE o SET o.Status = (SELECT TOP 1 s FROM x WHERE x.k = o.k) OUTPUT inserted.Id, deleted.Status INTO @t FROM dbo.Orders o WITH (ROWLOCK) JOIN dbo.C c ON c.Id = o.CId WHERE c.Z IN (1, 2)",
                "MERGE INTO dbo.T WITH (HOLDLOCK) AS t USING (VALUES (1, 'a'), (2, 'b')) AS s (id, v) ON t.id = s.id WHEN MATCHED AND t.v <> s.v THEN UPDATE SET v = s.v WHEN NOT MATCHED BY TARGET THEN INSERT (id, v) VALUES (s.id, s.v) WHEN NOT MATCHED BY SOURCE THEN DELETE OUTPUT $action, inserted.id;",
                "INSERT INTO #t (a, b) SELECT TOP (3) a, b INTO #r FROM (SELECT 1 a, 2 b) d UNION SELECT 3, 4",
                "DELETE TOP (10) FROM dbo.T OUTPUT deleted.* WHERE Id IN (SELECT Id FROM dbo.U)",
            };

            int before = StatementScope.InternalErrors;
            foreach (string sql in statements)
            {
                // prefixes
                for (int len = 0; len <= sql.Length; len++)
                {
                    using (var f = new ScopeFixture(sql.Substring(0, len)))
                    {
                        Assert.NotNull(f.Scope.Root);
                        Assert.NotNull(f.Scope.FindInnermost(f.Doc.Tokens.Count - 1));
                    }
                }

                // suffixes (garbled start)
                for (int start = 0; start < sql.Length; start += 3)
                {
                    using (var f = new ScopeFixture(sql.Substring(start)))
                    {
                        Assert.NotNull(f.Scope.Root);
                    }
                }
            }

            Assert.Equal(before, StatementScope.InternalErrors);
        }

        [Fact]
        public void DeepNesting_DoesNotOverflow()
        {
            string open = new string('(', 3000);
            using (var f = new ScopeFixture(open + "SELECT 1 FROM t" + new string(')', 3000)))
            {
                Assert.NotNull(f.Scope.Root);
            }

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 2000; i++) sb.Append("SELECT * FROM (");
            using (var f = new ScopeFixture(sb.ToString()))
            {
                Assert.NotNull(f.Scope.Root);
            }
        }
    }
}
