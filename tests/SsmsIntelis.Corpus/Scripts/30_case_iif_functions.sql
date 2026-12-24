-- Expressions, CASE, built-in functions
SELECT CASE o.Status WHEN 0 THEN 'new' WHEN 1 THEN 'paid' WHEN 2 THEN 'shipped' ELSE 'other' END AS StatusText,
       CASE WHEN o.TotalDue >= 1000 THEN 'big' WHEN o.TotalDue >= 100 THEN 'mid' ELSE 'small' END AS Size,
       IIF(o.Status = 0, 1, 0) AS IsNew,
       CHOOSE(o.Status + 1, 'a', 'b', 'c') AS Pick,
       COALESCE(NULLIF(o.TotalDue, 0), -1) AS SafeTotal,
       ISNULL(o.TotalDue, 0) AS Zeroed,
       CAST(o.OrderDate AS datetime2(0)) AS OD,
       CONVERT(varchar(10), o.OrderDate, 120) AS Iso,
       TRY_CAST('12x' AS int) AS Bad,
       TRY_CONVERT(date, '2024-02-30') AS BadDate,
       PARSE('12/31/2024' AS date USING 'en-US') AS Parsed,
       FORMAT(o.TotalDue, 'C', 'de-DE') AS Money,
       DATEDIFF(DAY, o.OrderDate, GETDATE()) AS Age,
       DATEDIFF_BIG(SECOND, '2000-01-01', SYSDATETIME()) AS Secs,
       EOMONTH(o.OrderDate, 1) AS NextEom,
       DATETRUNC(MONTH, o.OrderDate) AS MonthStart,
       DATE_BUCKET(WEEK, 2, o.OrderDate) AS Bucket,
       CHAR(65) + CHAR(10) + CHAR(13) AS letters,
       LEFT('abc', 2) + RIGHT('abc', 2) + SUBSTRING('abcdef', 2, 3) AS parts,
       CHARINDEX('b', 'abc') + PATINDEX('%c', 'abc') AS pos,
       CONCAT_WS('-', 'a', NULL, 'b') AS joined,
       REPLICATE('ab', 3) + STUFF('abc', 2, 1, 'X') + REVERSE('abc') AS misc,
       GREATEST(1, 2, 3) AS g, LEAST(1, 2, 3) AS l,
       ABS(-1) + CEILING(1.2) + FLOOR(1.8) + ROUND(1.2345, 2) + SIGN(-5) + POWER(2, 3) + SQRT(16) AS m,
       NEWID() AS guid, RAND(1) AS r, CHECKSUM(o.OrderId) AS cs, HASHBYTES('SHA2_256', 'x') AS h
FROM dbo.Orders AS o;
SELECT CASE WHEN
SELECT IIF(

-- Additional section: procedure call and checks
DECLARE @rc int, @out int;
EXEC @rc = dbo.uspGetOrders @CustomerId = 1, @Count = @out OUTPUT;
IF @rc <> 0 OR @out IS NULL
BEGIN
    PRINT N'unexpected result';
END
SELECT @rc AS ReturnCode, @out AS Cnt;
SELECT TOP (5) * FROM sys.objects ORDER BY create_date DESC;
SELECT name, type_desc FROM sys.tables WHERE name LIKE N'%Order%';
