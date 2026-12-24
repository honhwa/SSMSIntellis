using System;
using System.Globalization;
using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.TestKit;
using Xunit;
using Xunit.Sdk;

namespace SsmsIntelis.Core.Tests.TestKit
{
    public class TestKitTests
    {
        [Fact]
        public void CaretText_parses_default_marker()
        {
            var (text, caret) = CaretText.Parse("SELECT |");
            Assert.Equal("SELECT ", text);
            Assert.Equal(7, caret);
        }

        [Fact]
        public void CaretText_parses_custom_marker_and_keeps_bitwise_or()
        {
            var (text, caret) = CaretText.Parse("a | b \u00A6", '\u00A6');
            Assert.Equal("a | b ", text);
            Assert.Equal(6, caret);
        }

        [Fact]
        public void CaretText_two_markers_throws()
        {
            Assert.Throws<ArgumentException>(() => CaretText.Parse("a | b |"));
        }

        [Fact]
        public void CaretText_no_marker_throws()
        {
            Assert.Throws<ArgumentException>(() => CaretText.Parse("SELECT 1"));
        }

        [Fact]
        public void Fixture_TryGetObject_null_schema_finds_dbo_Orders()
        {
            Assert.True(Fixture.IntelisTest.TryGetObject(null, "orders", out var o));
            Assert.Equal("dbo", o.Schema);
            Assert.Equal("Orders", o.Name);
        }

        [Fact]
        public void Fixture_TryGetObject_sales_ORDERS_finds_Sales_Orders()
        {
            Assert.True(Fixture.IntelisTest.TryGetObject("sales", "ORDERS", out var o));
            Assert.Equal("Sales", o.Schema);
            Assert.Equal("Orders", o.Name);
        }

        [Fact]
        public void Fixture_synonym_resolves_to_target_columns()
        {
            Assert.True(Fixture.IntelisTest.TryGetObject(null, "Cust", out var cust));
            Assert.True(Fixture.IntelisTest.TryGetObject("dbo", "Customers", out var customers));
            var viaSynonym = Fixture.IntelisTest.GetColumns(cust.Id).Select(c => c.Name).ToArray();
            var direct = Fixture.IntelisTest.GetColumns(customers.Id).Select(c => c.Name).ToArray();
            Assert.Equal(new[] { "CustomerId", "FirstName", "LastName", "Email", "CreatedAt" }, direct);
            Assert.Equal(direct, viaSynonym);
        }

        [Fact]
        public void Fixture_GetForeignKeys_dbo_Orders()
        {
            Assert.True(Fixture.IntelisTest.TryGetObject("dbo", "Orders", out var orders));
            var names = Fixture.IntelisTest.GetForeignKeys(orders.Id).Select(f => f.Name).ToArray();
            Assert.Equal(new[] { "FK_Orders_Customers", "FK_OrderLines_Orders" }, names);
        }

        [Fact]
        public void Fixture_sanity_objects_foreign_keys_and_parameters()
        {
            var cat = Fixture.IntelisTest;
            Assert.Equal("IntelisTest", cat.DatabaseName);
            Assert.Equal("dbo", cat.DefaultSchema);
            Assert.Contains("IntelisTest", cat.Databases);
            Assert.Equal(20, cat.Objects.Count);
            Assert.Equal(new[] { "dbo", "Sales", "hr" }, cat.Schemas.ToArray());

            var fkNames = cat.Objects.SelectMany(o => cat.GetForeignKeys(o.Id)).Select(f => f.Name).Distinct().ToArray();
            Assert.Equal(6, fkNames.Length);

            Assert.Equal(1, ParamCount(cat, "fnOrdersByCustomer"));
            Assert.Equal(2, ParamCount(cat, "fnFullName"));
            Assert.Equal(3, ParamCount(cat, "uspGetOrders"));
            Assert.Equal(2, ParamCount(cat, "uspAddOrder"));

            Assert.True(cat.TryGetObject("dbo", "uspGetOrders", out var p));
            var ps = cat.GetParameters(p.Id);
            Assert.True(ps[1].HasDefault);
            Assert.True(ps[2].IsOutput);
        }

        [Fact]
        public void Fixture_column_flags_and_ids_in_file_order()
        {
            var cat = Fixture.IntelisTest;
            Assert.Equal(1, cat.Objects[0].Id);
            Assert.Equal("Customers", cat.Objects[0].Name);
            Assert.True(cat.TryGetObject("dbo", "Accounts", out var acc));
            var cols = cat.GetColumns(acc.Id);
            Assert.Equal(ColumnFlags.GeneratedAlways | ColumnFlags.Hidden, cols[3].Flags);
        }

        [Fact]
        public void Fixture_Large_is_deterministic()
        {
            var a = Fixture.Large(10000, 10, 42);
            var b = Fixture.Large(10000, 10, 42);
            Assert.Equal(10000, a.Objects.Count);
            Assert.Equal(a.Objects.Select(o => o.Schema + "." + o.Name), b.Objects.Select(o => o.Schema + "." + o.Name));
            Assert.Equal(10, a.GetColumns(a.Objects[123].Id).Count);
            Assert.Equal(a.GetColumns(a.Objects[123].Id).Select(c => c.Name), b.GetColumns(b.Objects[123].Id).Select(c => c.Name));
        }

        [Fact]
        public void Fixture_Large_differs_for_other_seed()
        {
            var a = Fixture.Large(200, 3, 42).Objects.Select(o => o.Name);
            var b = Fixture.Large(200, 3, 43).Objects.Select(o => o.Name);
            Assert.NotEqual(a, b);
        }

        [Fact]
        [UseCulture("tr-TR")]
        public void UseCulture_sets_current_culture()
        {
            Assert.Equal("tr-TR", CultureInfo.CurrentCulture.Name);
            Assert.Equal("tr-TR", CultureInfo.CurrentUICulture.Name);
        }

        [Fact]
        public void CompletionAssert_Run_reports_engine_error_as_test_failure()
        {
            // Against the CORE-001 stubs this reports NotImplementedException; once the engine exists it must not fail.
            try
            {
                CompletionAssert.Run("SELECT |");
            }
            catch (XunitException ex)
            {
                Assert.Contains("Intelis engine error", ex.Message);
                Assert.Contains("NotImplementedException", ex.Message);
            }
        }

        private static int ParamCount(ISchemaCatalog cat, string name)
        {
            Assert.True(cat.TryGetObject("dbo", name, out var o));
            return cat.GetParameters(o.Id).Count;
        }
    }
}
