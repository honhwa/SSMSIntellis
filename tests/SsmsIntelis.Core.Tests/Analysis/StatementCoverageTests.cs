using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Analysis
{
    /// <summary>ENABLE/DISABLE TRIGGER and the remaining T-SQL statement starters, with their object contexts.</summary>
    public class StatementCoverageTests
    {
        private static void Kw(string text, params Keyword[] expected)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.Keyword, ctx.Kind);
            foreach (Keyword k in expected) Assert.Contains(k, ctx.AllowedKeywords);
        }

        [Theory]
        [InlineData("|")]
        [InlineData(";|")]
        [InlineData("SELECT 1;\n|")]
        public void New_starters_are_offered(string text)
        {
            Kw(text, Keyword.ENABLE, Keyword.DISABLE, Keyword.DBCC, Keyword.BACKUP, Keyword.RESTORE, Keyword.CHECKPOINT, Keyword.KILL,
                Keyword.RECONFIGURE, Keyword.BULK, Keyword.READTEXT, Keyword.WRITETEXT, Keyword.UPDATETEXT, Keyword.SETUSER,
                Keyword.SHUTDOWN, Keyword.RECEIVE, Keyword.SEND, Keyword.GET, Keyword.MOVE);
        }

        [Theory]
        [InlineData("ENABLE |")]
        [InlineData("DISABLE |")]
        [InlineData(";ENABLE |")]
        [InlineData(";DISABLE |")]
        [InlineData("SELECT * FROM dbo.Orders\nENABLE |")]
        [InlineData("SELECT * FROM dbo.Orders\nDISABLE |")]
        [InlineData("ALTER TABLE dbo.Orders ENABLE |")]
        [InlineData("ALTER TABLE dbo.Orders DISABLE |")]
        public void After_enable_disable_comes_TRIGGER(string text) => Kw(text, Keyword.TRIGGER);

        [Theory]
        [InlineData("ENABLE TRIGGER |")]
        [InlineData("DISABLE TRIGGER |")]
        [InlineData(";ENABLE TRIGGER |")]
        [InlineData("SELECT * FROM dbo.Orders\nDISABLE TRIGGER |")]
        [InlineData("ALTER TABLE dbo.Orders ENABLE TRIGGER |")]
        [InlineData("ALTER TABLE dbo.Orders DISABLE TRIGGER |")]
        public void After_TRIGGER_comes_ALL(string text)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Contains(Keyword.ALL, ctx.AllowedKeywords);
            Assert.True((ctx.Allowed & CandidateKinds.Triggers) != 0);
        }

        [Theory]
        [InlineData("ENABLE TRIGGER ALL |", Keyword.ON)]
        [InlineData("DISABLE TRIGGER trg_a |", Keyword.ON)]
        [InlineData("DISABLE TRIGGER dbo.trg_a, trg_b |", Keyword.ON)]
        [InlineData("ENABLE TRIGGER ALL ON ALL |", Keyword.SERVER)]
        public void Enable_trigger_keyword_chain(string text, Keyword expected) => Kw(text, expected);

        [Theory]
        [InlineData("ENABLE TRIGGER ALL ON |", Keyword.DATABASE)]
        [InlineData("ENABLE TRIGGER ALL ON |", Keyword.ALL)]
        public void Enable_trigger_on_offers_database_and_all_server(string text, Keyword expected)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.ObjectRef, ctx.Kind);
            Assert.Contains(expected, ctx.AllowedKeywords);
        }

        [Fact]
        public void Owner_line_new_starter_after_unterminated_statement()
        {
            Kw("SELECT * FROM dbo.Orders\nEN|", Keyword.ENABLE);
        }

        [Theory]
        [InlineData("ENABLE TRIGGER ALL ON |", new[] { "Orders", "Customers", "vCustomerOrders", "dbo", "Sales" })]
        [InlineData(";ENABLE TRIGGER ALL ON |;", new[] { "Orders", "Customers" })]
        [InlineData(";DISABLE TRIGGER ALL ON dbo.|;", new[] { "Orders", "Customers" })]
        [InlineData("DISABLE TRIGGER ALL ON Sales.|", new[] { "Regions", "Orders" })]
        [InlineData("DISABLE TRIGGER trg_a, trg_b ON dbo.Ord|", new[] { "Orders", "OrderLines" })]
        [InlineData("SELECT * FROM dbo.Orders\nDISABLE TRIGGER ALL ON dbo.|", new[] { "Orders", "Customers" })]
        [InlineData("SELECT * FROM dbo.Orders\nENABLE TRIGGER ALL ON |", new[] { "Orders", "Customers" })]
        [InlineData("DISABLE TRIGGER ALL ON IntelisTest.dbo.|", new[] { "Orders", "Customers" })]
        public void Enable_trigger_on_target(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("ENABLE TRIGGER ALL ON dbo.|", new[] { "uspGetOrders", "fnFullName", "Sales" })]
        [InlineData("ENABLE TRIGGER ALL ON |", new[] { "uspGetOrders", "fnFullName" })]
        public void Enable_trigger_on_target_excludes(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("ENABLE TRIGGER ALL ON DATABASE |")]
        public void Enable_trigger_gives_nothing_here(string text) => Assert.Equal(ContextKind.None, DirectAnalyze.Run(text).Kind);

        [Fact]
        public void Owner_line_with_leading_semicolon()
        {
            Kw(";|", Keyword.ENABLE);
            Kw(";ENABLE |", Keyword.TRIGGER);
            Assert.Contains(Keyword.ALL, DirectAnalyze.Run(";ENABLE TRIGGER |").AllowedKeywords);
            Kw(";ENABLE TRIGGER ALL |", Keyword.ON);
            CompletionAssert.Contains(";ENABLE TRIGGER ALL ON |", "Orders");
            CompletionAssert.Contains(";ENABLE TRIGGER ALL ON dbo.|", "Orders");
        }

        [Fact]
        public void Column_named_enable_does_not_split_a_select()
        {
            Kw("SELECT a enable FROM dbo.Orders |", Keyword.WHERE);
            CompletionAssert.Contains("SELECT enable, | FROM dbo.Orders", "OrderId");
            CompletionAssert.Contains("SELECT o.enable, | FROM dbo.Orders o", "OrderId");
        }

        [Theory]
        [InlineData("ALTER TABLE dbo.Orders |", Keyword.ENABLE)]
        [InlineData("ALTER TABLE dbo.Orders |", Keyword.DISABLE)]
        [InlineData("SEND |", Keyword.ON)]
        [InlineData("GET |", Keyword.CONVERSATION)]
        [InlineData("MOVE |", Keyword.CONVERSATION)]
        [InlineData("END |", Keyword.CONVERSATION)]
        [InlineData("BACKUP |", Keyword.DATABASE)]
        [InlineData("RESTORE |", Keyword.DATABASE)]
        [InlineData("UPDATE |", Keyword.STATISTICS)]
        [InlineData("BULK INSERT dbo.Orders |", Keyword.FROM)]
        [InlineData("UPDATE STATISTICS dbo.Orders |", Keyword.WITH)]
        public void Follow_up_keywords(string text, Keyword expected)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Contains(expected, ctx.AllowedKeywords);
        }

        [Theory]
        [InlineData("UPDATE STATISTICS |", new[] { "Orders", "Customers", "dbo" })]
        [InlineData("UPDATE STATISTICS dbo.|", new[] { "Orders", "Customers" })]
        [InlineData("TRUNCATE TABLE |", new[] { "Orders", "Customers" })]
        [InlineData("TRUNCATE TABLE dbo.|", new[] { "Orders", "Customers" })]
        [InlineData("ALTER INDEX ix_a ON |", new[] { "Orders", "Customers", "dbo" })]
        [InlineData("ALTER INDEX ix_a ON dbo.|", new[] { "Orders", "Customers" })]
        [InlineData("ALTER INDEX ALL ON dbo.|", new[] { "Orders" })]
        [InlineData("CREATE INDEX ix_a ON |", new[] { "Orders", "Customers", "dbo" })]
        [InlineData("CREATE INDEX ix_a ON dbo.|", new[] { "Orders", "Customers" })]
        [InlineData("CREATE UNIQUE NONCLUSTERED INDEX ix_a ON dbo.|", new[] { "Orders", "Customers" })]
        [InlineData("CREATE CLUSTERED INDEX ix_a ON dbo.|", new[] { "Orders", "Customers" })]
        [InlineData("BULK INSERT |", new[] { "Orders", "Customers", "dbo" })]
        [InlineData("BULK INSERT dbo.|", new[] { "Orders", "Customers" })]
        [InlineData("SELECT * FROM dbo.Orders\nBULK INSERT dbo.|", new[] { "Orders", "Customers" })]
        public void Object_contexts(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("CREATE INDEX ix_a ON dbo.Orders (|", new[] { "OrderId", "CustomerId", "OrderDate", "Status", "TotalDue" })]
        [InlineData("CREATE UNIQUE NONCLUSTERED INDEX ix_a ON dbo.Orders (|", new[] { "OrderId", "CustomerId" })]
        [InlineData("CREATE CLUSTERED INDEX ix_a ON dbo.Orders(OrderId, |", new[] { "Status", "TotalDue" })]
        [InlineData("CREATE INDEX ix_a ON dbo.Orders (OrderId) INCLUDE (|", new[] { "Status", "TotalDue" })]
        [InlineData("SELECT * FROM dbo.Orders\nCREATE INDEX ix_a ON Sales.Orders (|", new[] { "SalesOrderId", "Amount" })]
        [InlineData("CREATE INDEX ix_a ON dbo.Orders (Cust|", new[] { "CustomerId" })]
        public void Create_index_column_list(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("UPDATE STATISTICS dbo.Orders |", new[] { "SET" })]
        [InlineData("BULK INSERT dbo.Orders |", new[] { "INTO" })]
        public void Wrong_keywords_not_offered(string text, string[] unexpected)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            foreach (string u in unexpected) Assert.DoesNotContain(ctx.AllowedKeywords, k => k.ToString() == u);
        }

        [Theory]
        [InlineData("KILL |")]
        [InlineData("CHECKPOINT |")]
        [InlineData("RECONFIGURE |")]
        [InlineData("SHUTDOWN |")]
        [InlineData("RECEIVE |")]
        [InlineData("SETUSER |")]
        public void Starters_without_follow_up_context_stay_quiet(string text)
        {
            Assert.Equal(ContextKind.None, DirectAnalyze.Run(text).Kind);
        }

        [Fact]
        public void Statement_after_new_starter_is_split()
        {
            // KILL ends at the SELECT keyword; the SELECT list sees its own columns.
            CompletionAssert.Contains("KILL 52\nSELECT | FROM dbo.Orders", "OrderId");
            CompletionAssert.Contains("DBCC CHECKDB\nSELECT | FROM dbo.Orders", "OrderId");
        }
    }
}
