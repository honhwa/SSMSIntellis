# TestKit, fixture catalog and test conventions

Cards: TEST-001 (TestKit), TEST-002…TEST-005 (tests). Rules: P-01…P-15, P-13 (culture), engine rule E5.

## 1. Projects
- `tests/SsmsIntelis.TestKit` (netstandard2.0, references Core and `xunit.assert`): caret parsing, assertions, `InMemorySchemaCatalog`, fixture loader, embedded fixture `Fixtures/IntelisTest.catalog.txt`. Also used by the Playground and the Benchmarks.
- `tests/SsmsIntelis.Core.Tests` (net10.0 everywhere; plus net48 on Windows): folders `Lexing/`, `Statements/`, `Analysis/`, `Scopes/`, `Matching/`, `Catalog/`, `Completion/Pitfalls/`, `Completion/Contexts/`.
- `tests/SsmsIntelis.Corpus` (net10.0; plus net48 on Windows): corpus fuzz (TEST-005).

## 2. Caret text
```csharp
public static class CaretText {
    public static (string Text, int Caret) Parse(string textWithMarker, char marker = '|');  // exactly one marker, else ArgumentException
}
```
T-SQL uses `|` as bitwise OR. Tests containing a literal `|` pass `marker: '¦'`.

## 3. Assertions
```csharp
public static class CompletionAssert {
    // catalog: null → Fixture.IntelisTest; pass Fixture.ScriptLocal (null catalog) for script-local mode
    public static CompletionResult Run(string textWithCaret, ISchemaCatalog catalog = null, CompletionOptions options = null, char marker = '|');
    public static void Contains(string textWithCaret, params string[] expectedDisplayTexts);
    public static void DoesNotContain(string textWithCaret, params string[] unexpected);
    public static void Empty(string textWithCaret);                       // Items.Count == 0
    public static void First(string textWithCaret, string expectedFirst);
    public static void Order(string textWithCaret, params string[] relativeOrder);   // each present, in this relative order
    public static void ContextIs(string textWithCaret, ContextKind kind);
    public static void Allows(string textWithCaret, CandidateKinds mustHave, CandidateKinds mustNotHave = CandidateKinds.None);
    public static void ReplaceText(string textWithCaret, string expectedReplacedText);
    public static void ItemDetail(string textWithCaret, string displayText, string expectedDetail);
    public static void ItemInsertText(string textWithCaret, string displayText, string expectedInsertText);
}
```
Every `Run` sets `options.ErrorSink` to a collector and **fails the test if any error was reported** (E5). Display texts compare Ordinal. Overloads with a `catalog` parameter exist for each method.

Run modes: by default `Run` builds `new DocumentState(new StringTextSource(text))`. When the environment variable `INTELIS_TEST_INCREMENTAL=1` is set, `Run` builds the same text by typing it char by char through `ApplyChange`, then asserts the token buffer equals a fresh `LexAll` before completing. CI runs both modes on Linux.

## 4. Culture
`[UseCulture("tr-TR")]` (a TestKit `BeforeAfterTestAttribute` that sets CurrentCulture and CurrentUICulture) is applied to the P-13 tests. TEST-003 also runs the whole P-13 group under `de-DE`.

## 5. Fixture `IntelisTest` (file `Fixtures/IntelisTest.catalog.txt`, loaded by `Fixture.IntelisTest`)
Format: tab-separated lines, `#` comments; first token is the record type:
```
db	IntelisTest	dbo                         # name, default schema
databases	master	tempdb	model	msdb	IntelisTest	Northwind
schema	dbo / schema	Sales / schema	hr      # one line each
object	<schema>	<name>	<U|V|IF|TF|FN|P|SN|TT>	[synonym target schema.name]
column	<schema>.<object>	<name>	<type>	<flags comma list: null,identity,computed,hidden,genalways,pk,rowversion>
param	<schema>.<object>	<@name>	<type>	<in|out>	<default|nodefault>
fk	<name>	<fromSchema.fromObject>	<col[,col]>	<toSchema.toObject>	<col[,col]>
```
Contents (TEST-001 writes exactly this; ids are assigned in file order starting at 1):

| Object | Kind | Columns (type, flags) |
|---|---|---|
| dbo.Customers | U | CustomerId int pk,identity · FirstName nvarchar(50) · LastName nvarchar(50) · Email nvarchar(200) null · CreatedAt datetime2(7) |
| dbo.Orders | U | OrderId int pk,identity · CustomerId int · OrderDate date · Status tinyint · TotalDue money · RowVer rowversion rowversion |
| dbo.OrderLines | U | OrderId int pk · LineNo int pk · ProductId int · Qty int · UnitPrice money · LineTotal money computed |
| dbo.Products | U | ProductId int pk · Name nvarchar(100) · CategoryId int · ListPrice money null |
| dbo.Categories | U | CategoryId int pk · Name nvarchar(50) |
| dbo.TBL_Contact | U | ContactId int pk · ContactName nvarchar(100) |
| dbo.Accounts | U | AccountId int pk · Balance money · ValidFrom datetime2(7) genalways · ValidTo datetime2(7) genalways,hidden |
| dbo.Straße | U | StraßeId int pk · Größe int null |
| dbo.Invoices | U | InvoiceId int pk · Id int · IsPaid bit |
| Sales.Regions | U | RegionId int pk · Name nvarchar(50) |
| Sales.SalesPeople | U | SalesPersonId int pk · RegionId int · Name nvarchar(100) |
| Sales.Orders | U | SalesOrderId int pk · SalesPersonId int · Amount money |
| hr.Employees | U | EmployeeId int pk · ManagerId int null · FullName nvarchar(100) |
| dbo.vCustomerOrders | V | CustomerId int · OrderCount int |
| dbo.fnOrdersByCustomer | IF | OrderId int · OrderDate date |
| dbo.fnFullName | FN | (no columns) |
| dbo.uspGetOrders | P | (no columns) |
| dbo.uspAddOrder | P | (no columns) |
| dbo.Cust | SN → dbo.Customers | (columns of the target) |
| dbo.OrderIdList | TT | Id int |

Parameters: dbo.fnOrdersByCustomer `@CustomerId int in nodefault`; dbo.fnFullName `@First nvarchar(50) in nodefault`, `@Last nvarchar(50) in nodefault`; dbo.uspGetOrders `@CustomerId int in nodefault`, `@From date in default`, `@Count int out nodefault`; dbo.uspAddOrder `@CustomerId int in nodefault`, `@Lines dbo.OrderIdList in nodefault`.

Foreign keys: `FK_Orders_Customers` dbo.Orders(CustomerId) → dbo.Customers(CustomerId); `FK_OrderLines_Orders` dbo.OrderLines(OrderId) → dbo.Orders(OrderId); `FK_OrderLines_Products` dbo.OrderLines(ProductId) → dbo.Products(ProductId); `FK_Products_Categories` dbo.Products(CategoryId) → dbo.Categories(CategoryId); `FK_SalesPeople_Regions` Sales.SalesPeople(RegionId) → Sales.Regions(RegionId); `FK_Employees_Manager` hr.Employees(ManagerId) → hr.Employees(EmployeeId).

`Fixture.Large(int objects, int columnsPerObject, int seed)` builds a synthetic catalog (names like `Table0001`, `CustomerAddress0001`, mixed CamelCase) for benchmarks.

## 6. Conventions
- One test per example. Test names: `P01_no_suggestions_inside_string_literal`, `Ctx_ObjectRef_after_FROM`. Pitfall tests live in `Completion/Pitfalls/P01_P03Tests.cs` etc. (grouped by rule ID).
- Expected values come **only** from the design docs (`context-analyzer.md` §6–9, `scopes-symbols.md`, `matcher-ranker.md`) and this fixture. If a doc doesn't determine the expected result, report `NEEDS-SPEC <test name>: <question>` and leave the test out. Don't guess.
- Tests may fail until the component exists. The test card's report lists the failing ones; CORE cards turn them green.
- Caret tests count toward the Phase 1 exit (≥ 400): every `[Fact]` and every `[InlineData]` row that calls `CompletionAssert` counts as one.

## 7. Resolved NEEDS-SPEC (2026-12-20, lead-architect)
- `sys.` / `INFORMATION_SCHEMA.` tests use the real embedded `BuiltinCatalog.Default` (the fixture has no system objects). Assert only names that `builtin-catalog.md` §5 guarantees: `sys.objects`, `sys.tables`, `sys.columns` (views), `INFORMATION_SCHEMA.COLUMNS` (view), `sys.sp_executesql` (procedure), and their columns (e.g. `sys.objects`: `name`, `object_id`, `type` `char(2)`; `INFORMATION_SCHEMA.COLUMNS`: `TABLE_NAME`, `COLUMN_NAME`).
- GroupByAll InsertText separator is exactly `", "`; tests may compare verbatim (`matcher-ranker.md` §5).
- Self-join FK expectations use `FK_Employees_Manager` (`matcher-ranker.md` §4).
