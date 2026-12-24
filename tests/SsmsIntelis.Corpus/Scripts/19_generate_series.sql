-- GENERATE_SERIES
SELECT value FROM GENERATE_SERIES(1, 10);
SELECT value FROM GENERATE_SERIES(0, 100, 5);
SELECT value FROM GENERATE_SERIES(10, 1, -3) AS g;

SELECT g.value AS n, DATEADD(DAY, g.value, '2024-01-01') AS d
FROM GENERATE_SERIES(0, 30) AS g
WHERE DATEPART(WEEKDAY, DATEADD(DAY, g.value, '2024-01-01')) NOT IN (1, 7);

SELECT c.CustomerId, s.value AS slot
FROM dbo.Customers AS c
CROSS APPLY GENERATE_SERIES(1, 3) AS s
ORDER BY c.CustomerId, s.value;

SELECT CAST(value AS decimal(5, 2)) / 4 AS quarter
FROM GENERATE_SERIES(CAST(0 AS decimal(5, 2)), CAST(2 AS decimal(5, 2)), CAST(0.25 AS decimal(5, 2)));

WITH nums AS (SELECT value AS n FROM GENERATE_SERIES(1, 1000))
SELECT n, n * n AS sq FROM nums WHERE n % 100 = 0;

INSERT INTO dbo.Products (ProductId, Name, CategoryId)
SELECT 1000 + value, CONCAT(N'Gen ', value), value % 3 + 1 FROM GENERATE_SERIES(1, 50);

SELECT value FROM GENERATE_SERIES(1,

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
