SELECT 1 AS aFROM dbo.Orders
WHERE OrderId = 1
  AND Status = 2ORDER BY 1;
GO
SELECT 2
-- comment ends at CR only
SELECT 3 -- trailing
, 4;
UPDATE dbo.Orders
   SET Status = 1
-- one
WHERE OrderId = 3;



DELETE FROM dbo.Orders
WHERE OrderId = -3;

INSERT INTO dbo.Orders (CustomerId, OrderDate, Status, TotalDue)
VALUES (1, '2024-01-01', 0, 10),
       (2, '2024-01-02', 0, 20);

SELECT SCOPE_IDENTITY();
PRINT 'done';
GO
PRINT 'again';
GO 2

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
