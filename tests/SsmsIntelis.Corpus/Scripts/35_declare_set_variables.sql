-- Variables
DECLARE @a int = 1, @b varchar(20) = 'x', @c decimal(10, 2) = 1.50, @d datetime2(7) = SYSDATETIME();
DECLARE @e nvarchar(max), @f uniqueidentifier = NEWID(), @g xml = N'<r a="1"><c>t</c></r>', @h varbinary(8) = 0xCAFEBABE;
DECLARE @tv dbo.OrderIdList, @cur CURSOR, @tbl TABLE (id int);

SET @a = @a + 1;
SET @a += 5; SET @a -= 1; SET @a *= 2; SET @a /= 3; SET @a %= 4; SET @a &= 7; SET @a |= 8; SET @a ^= 1;
SET @e = N'abc' + CONVERT(nvarchar(10), @a);
SELECT @a = MAX(OrderId), @b = MIN(Status) FROM dbo.Orders;
SELECT @a, @b, @c;
SELECT @e = @e + FirstName FROM dbo.Customers;
SET @g.modify('insert <n/> into (/r)[1]');
SELECT @g.value('(/r/c)[1]', 'varchar(10)') AS t, @g.exist('/r[@a="1"]') AS ex;
SELECT x.n.value('@a', 'int') FROM @g.nodes('/r') AS x(n);

SET NOCOUNT ON; SET XACT_ABORT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER OFF;
SET TRANSACTION ISOLATION LEVEL SNAPSHOT;
SET LANGUAGE us_english; SET DATEFORMAT dmy; SET LOCK_TIMEOUT 5000; SET ROWCOUNT 0;
SET STATISTICS IO, TIME ON;
SET @a = (SELECT COUNT(*) FROM dbo.Orders);
SET @@
SELECT @@IDENTITY, @@SPID, @@TRANCOUNT, @@ERROR, @@SERVERNAME, @@LANGUAGE, @@MAX_CONNECTIONS;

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
