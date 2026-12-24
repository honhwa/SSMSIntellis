-- Dynamic SQL with sp_executesql and QUOTENAME
DECLARE @table sysname = N'Orders';
DECLARE @schema sysname = N'dbo';
DECLARE @sql nvarchar(max);
DECLARE @cols nvarchar(max);

SELECT @cols = STRING_AGG(QUOTENAME(c.name), N', ') WITHIN GROUP (ORDER BY c.column_id)
FROM sys.columns AS c
WHERE c.object_id = OBJECT_ID(QUOTENAME(@schema) + N'.' + QUOTENAME(@table));

SET @sql = N'SELECT ' + @cols + N' FROM ' + QUOTENAME(@schema) + N'.' + QUOTENAME(@table)
         + N' WHERE CustomerId = @cust AND Status IN (0, 1) -- it''s a comment inside the string' + NCHAR(13) + NCHAR(10)
         + N'ORDER BY 1;';

PRINT @sql;

DECLARE @params nvarchar(200) = N'@cust int';
EXEC sys.sp_executesql @sql, @params, @cust = 42;

EXEC (N'UPDATE dbo.Orders SET Status = 9 WHERE OrderId = -1');
EXECUTE ('SELECT ''quoted '''' value'' AS v');

DECLARE @cnt int, @q nvarchar(500) = N'SELECT @n = COUNT(*) FROM dbo.Customers WHERE LastName LIKE @pat';
EXEC sp_executesql @q, N'@n int OUTPUT, @pat nvarchar(50)', @n = @cnt OUTPUT, @pat = N'S%';
SELECT @cnt AS Matches;

-- string with doubled quotes and unicode
SELECT N'O''Brien' AS n1, '''' AS justquote, N'' AS emptyn, '' AS empty, N'Gr' + N'ü' + N'ße' AS umlaut;
GO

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
