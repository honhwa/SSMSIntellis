# BuiltinCatalog and CatalogGen design

Cards: CAT-001 (input files, T1), CAT-002 (CatalogGen tool + Core reader, metadata agent T2), CAT-003 (generate and validate, T1). Rules: P-10, P-15; D-018e, D-019.2/3.

## 1. File format: `src/SsmsIntelis.Core/Catalog/BuiltinCatalog.txt` (embedded resource)
- UTF-8 without BOM, `\n` line endings, tab-separated fields. Empty lines are ignored. Lines starting with `#` are comments.
- Header lines (exactly these, first): `@format\t1` and `@servers\t<major.minor.build of each server, ';'-separated, ascending>`. No dates, so the output is reproducible.
- Sections in this order. Each starts with a line `[name]`, and rows are sorted OrdinalIgnoreCase, then Ordinal, by the first field(s) listed:

| Section | Row fields | Notes |
|---|---|---|
| `[functions]` | `NAME  CATEGORY  SINCE  FLAGS` | CATEGORY ∈ `S` Scalar, `A` Aggregate, `W` Window, `R` Rowset. SINCE ∈ `16`, `17` or `?`. FLAGS: comma list from {`noparens`, `probe102`, `absent`} or empty |
| `[types]` | `NAME  SINCE  FLAGS` | FLAGS from {`len`, `max`, `prec`, `scale`}; sort by NAME |
| `[sysvars]` | `NAME` | e.g. `@@ROWCOUNT` |
| `[sysobjects]` | `SCHEMA  NAME  TYPE  SINCE` | TYPE = `sys.all_objects.type` trimmed (V, P, X, IF, TF, FN, FS, FT, PC) |
| `[syscolumns]` | `SCHEMA  OBJECT  ORDINAL  NAME  TYPE` | sort by SCHEMA, OBJECT, then ORDINAL numeric. TYPE formatted as §4 |
| `[sysparams]` | `SCHEMA  OBJECT  ORDINAL  NAME  TYPE  OUTPUT` | OUTPUT `1`/`0`; ordinal 0 (function return value) excluded |

`SINCE` = the lowest SQL Server major version among the generator's servers where the item is present (`16` = SQL 2022 or earlier, `17` = new in SQL 2025). `?` = probe inconclusive.

## 2. Core reader (`SsmsIntelis.Core.Catalog.BuiltinCatalog`, contract in `core-contracts.md`)
- `Parse(TextReader)`: line-by-line, splitting on `\t` with spans. Strings are interned through a per-parse `Dictionary<string,string>(StringComparer.Ordinal)` (type names repeat).
- System objects get negative Ids (−1, −2, … in file order). `GetSystemColumns(id)` / `GetSystemParameters(id)` return arrays built at parse time.
- Unknown sections are skipped and an unknown `@format` → empty catalog plus an `InvalidDataException` reported once via a static `LastLoadError` property (never thrown from `Default`).
- `Default` parses the embedded resource `SsmsIntelis.Core.Catalog.BuiltinCatalog.txt` on first access (Lazy, thread-safe). Budget: ≤ 40 ms on net48 for the full file (PERF-002 measures).

## 3. Inputs (CAT-001 creates them exactly as listed here)

### 3.1 `tools/CatalogGen/input/functions.tsv` (header line `NAME\tCATEGORY\tFLAGS`, then one row per name)
Aggregate (`A`): APPROX_COUNT_DISTINCT, APPROX_PERCENTILE_CONT, APPROX_PERCENTILE_DISC, AVG, CHECKSUM_AGG, COUNT, COUNT_BIG, GROUPING, GROUPING_ID, JSON_ARRAYAGG, JSON_OBJECTAGG, MAX, MIN, PRODUCT, STDEV, STDEVP, STRING_AGG, SUM, VAR, VARP

Window (`W`): CUME_DIST, DENSE_RANK, FIRST_VALUE, LAG, LAST_VALUE, LEAD, NTILE, PERCENT_RANK, PERCENTILE_CONT, PERCENTILE_DISC, RANK, ROW_NUMBER

Rowset (`R`): CONTAINSTABLE, FREETEXTTABLE, GENERATE_SERIES, OPENDATASOURCE, OPENJSON, OPENQUERY, OPENROWSET, OPENXML, REGEXP_MATCHES, REGEXP_SPLIT_TO_TABLE, STRING_SPLIT

Scalar (`S`), FLAGS empty unless noted:
- String: ASCII, BASE64_DECODE, BASE64_ENCODE, CHAR, CHARINDEX, CONCAT, CONCAT_WS, DIFFERENCE, EDIT_DISTANCE, EDIT_DISTANCE_SIMILARITY, FORMAT, JARO_WINKLER_DISTANCE, JARO_WINKLER_SIMILARITY, LEFT, LEN, LOWER, LTRIM, NCHAR, PATINDEX, QUOTENAME, REGEXP_COUNT, REGEXP_INSTR, REGEXP_LIKE, REGEXP_REPLACE, REGEXP_SUBSTR, REPLACE, REPLICATE, REVERSE, RIGHT, RTRIM, SOUNDEX, SPACE, STR, STRING_ESCAPE, STUFF, SUBSTRING, TRANSLATE, TRIM, UNICODE, UNISTR, UPPER
- Date/time: CURRENT_DATE (noparens), CURRENT_TIMESTAMP (noparens), DATE_BUCKET, DATEADD, DATEDIFF, DATEDIFF_BIG, DATEFROMPARTS, DATENAME, DATEPART, DATETIME2FROMPARTS, DATETIMEFROMPARTS, DATETIMEOFFSETFROMPARTS, DATETRUNC, DAY, EOMONTH, GETDATE, GETUTCDATE, ISDATE, MONTH, SMALLDATETIMEFROMPARTS, SWITCHOFFSET, SYSDATETIME, SYSDATETIMEOFFSET, SYSUTCDATETIME, TIMEFROMPARTS, TODATETIMEOFFSET, YEAR
- Math: ABS, ACOS, ASIN, ATAN, ATN2, CEILING, COS, COT, DEGREES, EXP, FLOOR, GREATEST, LEAST, LOG, LOG10, PI, POWER, RADIANS, RAND, ROUND, SIGN, SIN, SQRT, SQUARE, TAN
- Conversion/logical: CAST, CHOOSE, COALESCE, CONVERT, IIF, ISNULL, NULLIF, PARSE, TRY_CAST, TRY_CONVERT, TRY_PARSE
- JSON: ISJSON, JSON_ARRAY, JSON_CONTAINS, JSON_MODIFY, JSON_OBJECT, JSON_PATH_EXISTS, JSON_QUERY, JSON_VALUE
- Bit: BIT_COUNT, GET_BIT, LEFT_SHIFT, RIGHT_SHIFT, SET_BIT
- Vector: VECTOR_DISTANCE, VECTOR_NORM, VECTOR_NORMALIZE, VECTORPROPERTY
- System/metadata/security: APP_NAME, BINARY_CHECKSUM, CHECKSUM, COL_LENGTH, COL_NAME, COLUMNPROPERTY, COMPRESS, CONNECTIONPROPERTY, CONTEXT_INFO, CURRENT_REQUEST_ID, CURRENT_TRANSACTION_ID, CURRENT_USER (noparens), DATABASEPROPERTYEX, DATALENGTH, DB_ID, DB_NAME, DECOMPRESS, ERROR_LINE, ERROR_MESSAGE, ERROR_NUMBER, ERROR_PROCEDURE, ERROR_SEVERITY, ERROR_STATE, FILE_ID, FILE_NAME, FILEGROUP_ID, FILEGROUP_NAME, FORMATMESSAGE, GETANSINULL, HAS_DBACCESS, HAS_PERMS_BY_NAME, HASHBYTES, HOST_ID, HOST_NAME, IDENT_CURRENT, IDENT_INCR, IDENT_SEED, IDENTITY, INDEX_COL, INDEXKEY_PROPERTY, INDEXPROPERTY, IS_MEMBER, IS_ROLEMEMBER, IS_SRVROLEMEMBER, ISNUMERIC, MIN_ACTIVE_ROWVERSION, NEWID, NEWSEQUENTIALID, OBJECT_DEFINITION, OBJECT_ID, OBJECT_NAME, OBJECT_SCHEMA_NAME, OBJECTPROPERTY, OBJECTPROPERTYEX, ORIGINAL_DB_NAME, ORIGINAL_LOGIN, PARSENAME, ROWCOUNT_BIG, SCHEMA_ID, SCHEMA_NAME, SCOPE_IDENTITY, SERVERPROPERTY, SESSION_CONTEXT, SESSION_USER (noparens), STATS_DATE, SUSER_ID, SUSER_NAME, SUSER_SID, SUSER_SNAME, SYSTEM_USER (noparens), TYPE_ID, TYPE_NAME, TYPEPROPERTY, USER (noparens), USER_ID, USER_NAME, XACT_STATE

### 3.2 `tools/CatalogGen/input/sysvars.txt` (one per line, this order)
@@CONNECTIONS @@CPU_BUSY @@CURSOR_ROWS @@DATEFIRST @@DBTS @@ERROR @@FETCH_STATUS @@IDENTITY @@IDLE @@IO_BUSY @@LANGID @@LANGUAGE @@LOCK_TIMEOUT @@MAX_CONNECTIONS @@MAX_PRECISION @@NESTLEVEL @@OPTIONS @@PACK_RECEIVED @@PACK_SENT @@PACKET_ERRORS @@PROCID @@REMSERVER @@ROWCOUNT @@SERVERNAME @@SERVICENAME @@SPID @@TEXTSIZE @@TIMETICKS @@TOTAL_ERRORS @@TOTAL_READ @@TOTAL_WRITE @@TRANCOUNT @@VERSION

### 3.3 `tools/CatalogGen/input/type-flags.tsv` (`NAME\tFLAGS`)
binary `len`; char `len`; datetime2 `scale`; datetimeoffset `scale`; decimal `prec,scale`; nchar `len`; numeric `prec,scale`; nvarchar `len,max`; time `scale`; varbinary `len,max`; varchar `len,max`; vector `len`; float `prec`. Types not listed → empty flags.

## 4. CatalogGen tool (`tools/CatalogGen`, console app, net10.0, Microsoft.Data.SqlClient; never shipped)
CLI: `dotnet run --project tools/CatalogGen -- --server localhost --server "localhost\SQL2025" --input tools/CatalogGen/input --out src/SsmsIntelis.Core/Catalog/BuiltinCatalog.txt --report artifacts/catalog/report.txt`
- Connection: `Data Source=<server>;Initial Catalog=master;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;Application Name=SsmsIntelis.CatalogGen`. No SQL auth, no passwords.
- Server version: `SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(32))` → major = first number.
- **Function probe** per function per server, each its own batch on a fresh command:
  - Rowset: `SET NOEXEC ON; SELECT * FROM <NAME>();` → absent if the error number is 208 or 195.
  - `noparens`: `SET NOEXEC ON; SELECT <NAME>;` → absent if 207.
  - Others: `SET NOEXEC ON; SELECT <NAME>();` → absent if 195.
  - Any other result (no error, 174, 189, 102, 156, 8144, …) → present. If the result was error 102 or 156 on any server, add flag `probe102` (needs owner review: a syntax error can hide absence).
  - Always run `SET NOEXEC OFF;` afterwards.
  - SINCE = lowest major where present. Present nowhere → SINCE `?` and flag `absent` (kept, listed in the report).
- **Types:** `SELECT name FROM sys.types WHERE is_user_defined = 0` → union over servers, flags from `type-flags.tsv`.
- **System objects:** `SELECT s.name, o.name, RTRIM(o.type) FROM sys.all_objects o JOIN sys.schemas s ON s.schema_id = o.schema_id WHERE o.is_ms_shipped = 1 AND s.name IN (N'sys', N'INFORMATION_SCHEMA') AND o.type IN ('V','P','X','IF','TF','FN','FS','FT','PC')`.
- **Columns:** `sys.all_columns` for those objects (views and table functions), `c.column_id` as ORDINAL, TYPE = `TYPE_NAME(c.user_type_id)` plus `(n)` for len types (`max` when max_length = −1; nchar/nvarchar n = max_length/2), `(p,s)` for decimal/numeric, `(s)` for datetime2/time/datetimeoffset.
- **Parameters:** `sys.all_parameters` for procs/functions, `parameter_id > 0`, TYPE formatted the same, OUTPUT = `is_output`.
- Union over servers. When an object exists on several servers, its columns/params come from the **highest** version server.
- **Report** (`artifacts/catalog/report.txt`): per server version; counts per section; lists of `absent` and `probe102` functions; objects present only on 17.
- Deterministic output: same servers → byte-identical file.

## 5. Validation (CAT-003)
- Every name in `functions.tsv` appears exactly once in `[functions]` with the same category.
- `COUNT`, `SUM`, `STRING_AGG`, `JSON_OBJECTAGG`, `JSON_ARRAYAGG`, `GROUPING` are `A`; `ROW_NUMBER`, `LAG` are `W` (P-10).
- `[types]` includes int, bigint, nvarchar, datetime2, decimal, uniqueidentifier, xml, sql_variant; on SQL 2025 also vector and json.
- `[sysobjects]` includes `sys objects V`, `sys tables V`, `sys columns V`, `INFORMATION_SCHEMA COLUMNS V`, `sys sp_executesql X` (or `P`).
- The Core reader round-trip test (CAT-002) passes on the generated file.
