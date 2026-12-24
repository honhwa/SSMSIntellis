-- Multiple CTEs and CTE-backed DML
WITH recent AS (
    SELECT o.OrderId, o.CustomerId, o.TotalDue FROM dbo.Orders o WHERE o.OrderDate >= DATEADD(MONTH, -3, GETDATE())
),
big AS (
    SELECT r.* FROM recent r WHERE r.TotalDue > (SELECT AVG(TotalDue) FROM recent)
),
per_customer (CustomerId, Cnt, Sum_) AS (
    SELECT CustomerId, COUNT(*), SUM(TotalDue) FROM big GROUP BY CustomerId
)
SELECT c.FirstName, pc.Cnt, pc.Sum_
FROM per_customer pc
JOIN dbo.Customers c ON c.CustomerId = pc.CustomerId
ORDER BY pc.Sum_ DESC;

WITH dup AS (
    SELECT ROW_NUMBER() OVER (PARTITION BY Email ORDER BY CustomerId) AS rn FROM dbo.Customers WHERE Email IS NOT NULL
)
DELETE FROM dup WHERE rn > 1;

WITH tgt AS (SELECT TOP (100) OrderId, Status FROM dbo.Orders ORDER BY OrderDate)
UPDATE tgt SET Status = 5;

;WITH a AS (SELECT 1 AS x), b AS (SELECT x + 1 AS x FROM a), c AS (SELECT x + 1 AS x FROM b)
INSERT INTO dbo.Products (ProductId, Name, CategoryId) SELECT x, 'n', 1 FROM c;

WITH x AS (SELECT 1 AS v) SELECT * FROM x UNION ALL SELECT * FROM x;
WITH x AS (SELECT 1 AS v),

-- Additional section: small DML round trip
BEGIN TRANSACTION;
    INSERT INTO dbo.Categories (CategoryId, Name) VALUES (900, N'Temp');
    UPDATE dbo.Categories SET Name = N'Temp2' WHERE CategoryId = 900;
    SELECT * FROM dbo.Categories WHERE CategoryId = 900;
    DELETE FROM dbo.Categories WHERE CategoryId = 900;
ROLLBACK TRANSACTION;
SELECT COUNT(*) AS Remaining FROM dbo.Categories;
SELECT 'done' AS msg;
