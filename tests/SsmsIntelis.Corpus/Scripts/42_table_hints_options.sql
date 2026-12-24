-- Hints and options
SELECT * FROM dbo.Orders WITH (NOLOCK);
SELECT * FROM dbo.Orders (NOLOCK);
SELECT * FROM dbo.Orders AS o WITH (UPDLOCK, HOLDLOCK, ROWLOCK);
SELECT * FROM dbo.Orders o WITH (INDEX(PK_Orders), FORCESEEK);
SELECT * FROM dbo.Orders o WITH (INDEX = 1);
SELECT * FROM dbo.Orders FOR SYSTEM_TIME AS OF '2024-01-01';
SELECT * FROM dbo.Accounts FOR SYSTEM_TIME BETWEEN '2023-01-01' AND '2024-01-01';
SELECT * FROM dbo.Accounts FOR SYSTEM_TIME ALL;
SELECT * FROM dbo.Orders TABLESAMPLE (10 PERCENT) REPEATABLE (5);
SELECT * FROM dbo.Orders OPTION (HASH JOIN, MERGE JOIN, MAXDOP 2, RECOMPILE, OPTIMIZE FOR (@a = 1), OPTIMIZE FOR UNKNOWN);
SELECT * FROM dbo.Orders OPTION (USE HINT('DISABLE_PARAMETER_SNIFFING'), QUERYTRACEON 4199);
SELECT * FROM dbo.Orders OPTION (TABLE HINT(dbo.Orders, INDEX(1)));
SELECT * FROM dbo.Orders OPTION (LABEL = 'myquery', FAST 10, FORCE ORDER);
SELECT * FROM dbo.Orders o WITH (SNAPSHOT) JOIN dbo.OrderLines l WITH (NOLOCK) ON l.OrderId = o.OrderId OPTION (KEEPFIXED PLAN);
SELECT * FROM dbo.Orders o WITH (
SELECT * FROM dbo.Orders o OPTION (
SELECT * INTO dbo.OrdersCopy FROM dbo.Orders WITH (NOLOCK) WHERE 1 = 0;
SELECT * FROM dbo.Orders WITH (NOLOCK) WHERE OrderId = @id FOR XML RAW('o'), ROOT('orders'), ELEMENTS XSINIL, TYPE;
SELECT STUFF((SELECT ',' + Name FROM dbo.Products FOR XML PATH('')), 1, 1, '') AS names;
SELECT * FROM dbo.Orders FOR BROWSE;
SELECT * FROM dbo.Orders ORDER BY OrderId OFFSET 5 ROWS;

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
