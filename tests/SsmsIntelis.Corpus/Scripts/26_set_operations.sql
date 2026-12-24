-- UNION / INTERSECT / EXCEPT
SELECT CustomerId FROM dbo.Orders WHERE Status = 1
UNION
SELECT CustomerId FROM dbo.Orders WHERE Status = 2
UNION ALL
SELECT CustomerId FROM dbo.Customers WHERE Email IS NULL;

SELECT ProductId FROM dbo.OrderLines
INTERSECT
SELECT ProductId FROM dbo.Products WHERE ListPrice > 10
EXCEPT
SELECT ProductId FROM dbo.Products WHERE CategoryId = 3;

(SELECT 1 AS a UNION SELECT 2) INTERSECT (SELECT 2 UNION SELECT 3);

SELECT x.a FROM (
    SELECT 1 AS a
    UNION ALL
    SELECT 2
    UNION ALL
    SELECT 3
) x
ORDER BY x.a DESC
OFFSET 1 ROWS FETCH NEXT 1 ROWS ONLY;

SELECT TOP 5 WITH TIES Name, ListPrice FROM dbo.Products ORDER BY ListPrice DESC;
SELECT TOP 10 PERCENT * FROM dbo.Orders ORDER BY OrderDate;
SELECT DISTINCT TOP (3) CustomerId FROM dbo.Orders;

SELECT 1 UNION
SELECT 2 UNION ALL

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
