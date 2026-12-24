-- Strings with doubled quotes and N prefixes
SELECT 'it''s' AS a,
       N'it''s' AS b,
       '''' AS c,
       '''''' AS d,
       N'''' AS e,
       '' AS f,
       N'' AS g,
       'multi
line' AS h,
       N'tab	char' AS i,
       'a' + 'b' + N'c' AS j,
       'Semi;colon' AS k,
       'GO' AS l,
       'select * from dbo.Orders where 1=1' AS m,
       N'日本語' AS n,
       N'emoji 😀 pair' AS o;

DECLARE @s nvarchar(100) = N'He said "hi" and ''left''';
SET @s = REPLACE(@s, '''', '''''');
PRINT @s;

SELECT * FROM dbo.Customers WHERE LastName = 'O''Neil' OR FirstName = N'D''Arcy';
SELECT CHAR(39) + CHAR(39) AS twoquotes, UNICODE(N'ß') AS code;
IF @s LIKE '%''%' ESCAPE '\' PRINT 'has quote';
SELECT N'unterminated string follows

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
