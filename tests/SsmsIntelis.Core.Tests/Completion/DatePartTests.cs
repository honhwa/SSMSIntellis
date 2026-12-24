using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion
{
    /// <summary>PH4-I1: the first argument of DATEADD and friends offers date parts, not expressions.</summary>
    public class DatePartTests
    {
        private static InMemorySchemaCatalog Catalog()
        {
            var cat = new InMemorySchemaCatalog("Db");
            cat.AddSchema("dbo");
            cat.AddObject("dbo", "Orders", ObjectKinds.Table);
            return cat;
        }

        private static string[] Names(string text) => CompletionAssert.Run(text).Items.Select(i => i.DisplayText).ToArray();

        [Theory]
        [InlineData("SELECT DATEADD(|")]
        [InlineData("SELECT DATEDIFF(|")]
        [InlineData("SELECT DATEDIFF_BIG(|")]
        [InlineData("SELECT DATEPART(|")]
        [InlineData("SELECT DATENAME(|")]
        [InlineData("SELECT DATETRUNC(|")]
        [InlineData("SELECT DATE_BUCKET(|")]
        [InlineData("SELECT dateadd(|")]
        [InlineData("SELECT DATEADD(|)")]
        [InlineData("SELECT 1 WHERE DATEPART(|) = 2")]
        [InlineData("SELECT DATEADD(/* c */ |")]
        public void First_argument_offers_dateparts(string text)
        {
            string[] n = Names(text);
            Assert.Contains("year", n);
            Assert.Contains("day", n);
            Assert.Contains("hour", n);
            Assert.DoesNotContain("ABS", n);
            Assert.DoesNotContain("PI", n);
        }

        [Fact]
        public void Dateadd_offers_the_full_canonical_list()
        {
            string[] n = Names("SELECT DATEADD(|");
            Assert.Equal(new[] { "day", "dayofyear", "hour", "microsecond", "millisecond", "minute", "month", "nanosecond", "quarter", "second", "week", "weekday", "year" },
                n.OrderBy(x => x, System.StringComparer.Ordinal).ToArray());
        }

        [Fact]
        public void Datepart_and_datename_add_iso_week_and_tzoffset()
        {
            Assert.Contains("iso_week", Names("SELECT DATEPART(|"));
            Assert.Contains("TZoffset", Names("SELECT DATEPART(|"));
            Assert.Contains("TZoffset", Names("SELECT DATENAME(|"));
            Assert.DoesNotContain("TZoffset", Names("SELECT DATEADD(|"));
            Assert.DoesNotContain("TZoffset", Names("SELECT DATEDIFF(|"));
            Assert.DoesNotContain("iso_week", Names("SELECT DATEADD(|"));
        }

        [Fact]
        public void Datetrunc_and_date_bucket_are_restricted()
        {
            string[] t = Names("SELECT DATETRUNC(|");
            Assert.Contains("iso_week", t);
            Assert.Contains("microsecond", t);
            Assert.DoesNotContain("weekday", t);
            Assert.DoesNotContain("nanosecond", t);
            string[] b = Names("SELECT DATE_BUCKET(|");
            Assert.Contains("week", b);
            Assert.Contains("millisecond", b);
            Assert.DoesNotContain("microsecond", b);
            Assert.DoesNotContain("dayofyear", b);
            Assert.Contains("day", b);
            Assert.DoesNotContain("weekday", b);
        }

        [Theory]
        [InlineData("SELECT DATEADD(mm|", "month")]
        [InlineData("SELECT DATEADD(yy|", "year")]
        [InlineData("SELECT DATEADD(yyyy|", "year")]
        [InlineData("SELECT DATEDIFF(dd|", "day")]
        [InlineData("SELECT DATEPART(hh|", "hour")]
        [InlineData("SELECT DATEPART(mi|", "minute")]
        [InlineData("SELECT DATEPART(dy|", "dayofyear")]
        [InlineData("SELECT DATEPART(isowk|", "iso_week")]
        [InlineData("SELECT DATEPART(tz|", "TZoffset")]
        [InlineData("SELECT DATEADD(ns|", "nanosecond")]
        [InlineData("SELECT DATEADD(MM|", "month")]
        public void Abbreviation_surfaces_the_canonical_name(string text, string expected)
        {
            Assert.Contains(expected, Names(text));
        }

        [Theory]
        [InlineData("SELECT DATEADD(mm|", "month")]
        [InlineData("SELECT DATEADD(m|", "month")]
        [InlineData("SELECT DATEADD(d|", "day")]
        [InlineData("SELECT DATEADD(w|", "weekday")]
        [InlineData("SELECT DATEADD(n|", "minute")]
        [InlineData("SELECT DATEADD(da|", "day")]
        public void Best_match_is_first(string text, string expected) => CompletionAssert.First(text, expected);

        [Fact]
        public void Abbreviations_are_shown_as_detail() => CompletionAssert.ItemDetail("SELECT DATEADD(|", "month", "mm, m");

        [Theory]
        [InlineData("SELECT DATEADD(day, |")]
        [InlineData("SELECT DATEADD(day, 1, |")]
        [InlineData("SELECT DATEDIFF(day, a, |")]
        [InlineData("SELECT DATEADD(day |")]
        [InlineData("SELECT EOMONTH(|")]
        [InlineData("SELECT DATEFROMPARTS(|")]
        [InlineData("SELECT dbo.DATEADD(|")]
        [InlineData("SELECT DATEADD('|")]
        [InlineData("SELECT DATEADD(1|")]
        [InlineData("SELECT ABS(|")]
        [InlineData("SELECT (|")]
        [InlineData("SELECT DATEADD(day, DATEADD(day, 1, |")]
        public void Elsewhere_no_dateparts(string text)
        {
            string[] n = Names(text);
            Assert.DoesNotContain("dayofyear", n);
            Assert.DoesNotContain("microsecond", n);
        }

        [Fact]
        public void Second_argument_keeps_the_expression_list() => CompletionAssert.Contains("SELECT DATEADD(day, |", "ABS", "PI");

        [Fact]
        public void Eomonth_keeps_the_expression_list() => CompletionAssert.Contains("SELECT EOMONTH(|", "ABS");

        [Fact]
        public void Nested_call_in_third_argument() => CompletionAssert.Contains("SELECT DATEADD(day, 1, DATEADD(|", "month", "year");

        [Fact]
        public void Nested_call_inside_other_function() => CompletionAssert.Contains("SELECT ISNULL(DATEPART(|", "hour");

        [Fact]
        public void Nested_argument_two_of_inner_is_expression() => CompletionAssert.Contains("SELECT DATEADD(day, DATEDIFF(day, |", "ABS");

        [Fact]
        public void Inside_string_nothing() => CompletionAssert.Empty("SELECT DATEADD('da|");

        [Fact]
        public void Variable_keeps_variable_rules() => CompletionAssert.ContextIs("SELECT DATEADD(@|", ContextKind.Variable);

        [Fact]
        public void Context_allows_only_dateparts() =>
            CompletionAssert.Allows("SELECT DATEADD(|", CandidateKinds.DateParts, CandidateKinds.Columns | CandidateKinds.ScalarFunctions | CandidateKinds.Keywords);

        [Fact]
        public void Replace_span_is_the_word_only() => CompletionAssert.ReplaceText("SELECT DATEADD(da|y, 1, x)", "day");

        [Fact]
        public void Insert_text_is_the_name_only() => CompletionAssert.ItemInsertText("SELECT DATEADD(|, 1, x)", "month", "month");

        [Fact]
        public void Catalog_mode_has_no_columns_or_objects()
        {
            var r = CompletionAssert.Run("SELECT DATEADD(|", Catalog());
            Assert.DoesNotContain(r.Items, i => i.DisplayText == "Orders");
            Assert.Contains(r.Items, i => i.DisplayText == "year");
        }

        [Fact]
        public void Catalog_mode_second_argument_keeps_expressions()
        {
            CompletionAssert.Contains("SELECT DATEADD(day, | FROM dbo.Orders o", Catalog(), "ABS");
        }

        [Fact]
        public void Items_are_keyword_kind()
        {
            Assert.All(CompletionAssert.Run("SELECT DATEADD(|").Items, i => Assert.Equal(CompletionItemKind.Keyword, i.Kind));
        }
    }
}
