using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Expanders1.ExpandersKit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders1
{
    /// <summary>E2 column qualification (CORE-011).</summary>
    public class QualifyTests
    {
        private const string Two = " FROM dbo.Customers c JOIN dbo.Orders o ON c.CustomerId = o.CustomerId";

        private static CompletionOptions Mode(ColumnQualification q) => Opts(o => o.QualifyColumns = q);

        [Fact] public void Ambiguous_column_is_qualified_with_first_source() => Assert.Equal("c.CustomerId", Insert("SELECT CustomerI|" + Two, "CustomerId"));
        [Fact] public void Unambiguous_column_stays_plain_when_ambiguous_mode() => Assert.Equal("FirstName", Insert("SELECT FirstN|" + Two, "FirstName"));
        [Fact] public void Never_keeps_ambiguous_plain() => Assert.Equal("CustomerId", Insert("SELECT CustomerI|" + Two, "CustomerId", Mode(ColumnQualification.Never)));
        [Fact] public void Always_qualifies_unambiguous() => Assert.Equal("c.FirstName", Insert("SELECT FirstN|" + Two, "FirstName", Mode(ColumnQualification.Always)));
        [Fact] public void Always_qualifies_second_source_column() => Assert.Equal("o.OrderDate", Insert("SELECT OrderD|" + Two, "OrderDate", Mode(ColumnQualification.Always)));
        [Fact] public void Always_qualifies_ambiguous_with_first_source() => Assert.Equal("c.CustomerId", Insert("SELECT CustomerI|" + Two, "CustomerId", Mode(ColumnQualification.Always)));
        [Fact] public void Where_clause_is_qualified() => Assert.Equal("c.CustomerId", Insert("SELECT 1" + Two + " WHERE CustomerI|", "CustomerId"));
        [Fact] public void On_clause_is_qualified() => Assert.Equal("c.CustomerId", Insert("SELECT 1 FROM dbo.Customers c JOIN dbo.Orders o ON CustomerI|", "CustomerId"));
        [Fact] public void Group_by_is_qualified() => Assert.Equal("c.CustomerId", Insert("SELECT 1" + Two + " GROUP BY CustomerI|", "CustomerId"));
        [Fact] public void Having_is_qualified() => Assert.Equal("c.CustomerId", Insert("SELECT 1" + Two + " GROUP BY c.CustomerId HAVING CustomerI|", "CustomerId"));
        [Fact] public void Order_by_is_qualified() => Assert.Equal("c.CustomerId", Insert("SELECT 1" + Two + " ORDER BY CustomerI|", "CustomerId"));
        [Fact] public void Order_by_select_alias_stays_plain() => Assert.Equal("cid", Insert("SELECT c.CustomerId AS cid FROM dbo.Customers c ORDER BY ci|", "cid", Mode(ColumnQualification.Always)));
        [Fact] public void Member_position_stays_plain() => Assert.Equal("CustomerId", Insert("SELECT c.CustomerI|" + Two, "CustomerId", Mode(ColumnQualification.Always)));
        [Fact] public void Insert_columns_stay_plain() => Assert.Equal("CustomerId", Insert("INSERT INTO dbo.Customers (CustomerI|", "CustomerId", Mode(ColumnQualification.Always)));
        [Fact] public void Single_source_with_alias_always() => Assert.Equal("o.Status", Insert("SELECT Stat| FROM dbo.Orders o", "Status", Mode(ColumnQualification.Always)));
        [Fact] public void Single_source_without_alias_uses_table_name() => Assert.Equal("Orders.Status", Insert("SELECT Stat| FROM dbo.Orders", "Status", Mode(ColumnQualification.Always)));
        [Fact] public void Single_source_when_ambiguous_stays_plain() => Assert.Equal("Status", Insert("SELECT Stat| FROM dbo.Orders o", "Status"));
        [Fact] public void Set_left_side_stays_plain() => Assert.Equal("Status", Insert("UPDATE o SET Stat| FROM dbo.Orders o", "Status", Mode(ColumnQualification.Always)));
        [Fact] public void Set_left_side_after_comma_stays_plain() => Assert.Equal("Status", Insert("UPDATE o SET TotalDue = 1, Stat| FROM dbo.Orders o", "Status", Mode(ColumnQualification.Always)));
        [Fact] public void Set_right_side_is_qualified() => Assert.Equal("o.Status", Insert("UPDATE o SET TotalDue = Stat| FROM dbo.Orders o", "Status", Mode(ColumnQualification.Always)));
        [Fact] public void Set_right_side_inside_call_is_qualified() => Assert.Equal("o.Status", Insert("UPDATE o SET TotalDue = ISNULL(Stat|, 0) FROM dbo.Orders o", "Status", Mode(ColumnQualification.Always)));
        [Fact] public void Set_right_side_compound_assignment() => Assert.Equal("o.Status", Insert("UPDATE o SET TotalDue += Stat| FROM dbo.Orders o", "Status", Mode(ColumnQualification.Always)));
        [Fact] public void Bracketed_alias_is_quoted() => Assert.Equal("[a b].CustomerId", Insert("SELECT CustomerI| FROM dbo.Customers [a b] JOIN dbo.Orders o ON 1=1", "CustomerId"));
        [Fact] public void Reserved_column_is_bracketed_and_qualified() => Assert.Equal("t.[Order]", Insert("SELECT Ord| FROM dbo.T t", "Order", Mode(ColumnQualification.Always), Small()));
        [Fact] public void Detail_is_unchanged() => Assert.Equal("c, o", Item("SELECT CustomerI|" + Two, "CustomerId").Detail);
        [Fact] public void Plan_is_null_for_columns() => Assert.Null(Item("SELECT CustomerI|" + Two, "CustomerId").Plan);
        [Fact] public void Subquery_qualifies_against_inner_first() => Assert.Equal("o.CustomerId", Insert("SELECT 1 FROM dbo.Customers c WHERE EXISTS (SELECT 1 FROM dbo.Orders o WHERE CustomerI|)", "CustomerId"));
    }
}
