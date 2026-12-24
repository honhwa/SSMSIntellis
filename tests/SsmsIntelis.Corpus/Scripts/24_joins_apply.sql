-- Join variety
SELECT c.CustomerId, o.OrderId, ol.LineNo, p.Name, cat.Name AS Category
FROM dbo.Customers AS c
INNER JOIN dbo.Orders AS o ON o.CustomerId = c.CustomerId
LEFT OUTER JOIN dbo.OrderLines AS ol ON ol.OrderId = o.OrderId
RIGHT JOIN dbo.Products AS p ON p.ProductId = ol.ProductId
FULL JOIN dbo.Categories AS cat ON cat.CategoryId = p.CategoryId
CROSS JOIN (SELECT 1 AS one) AS k
WHERE c.CustomerId IS NOT NULL;

SELECT c.CustomerId, x.OrderId
FROM dbo.Customers c
CROSS APPLY (SELECT TOP (1) o.OrderId FROM dbo.Orders o WHERE o.CustomerId = c.CustomerId ORDER BY o.OrderDate DESC) AS x;

SELECT c.CustomerId, x.cnt
FROM dbo.Customers c
OUTER APPLY (SELECT COUNT(*) AS cnt FROM dbo.Orders o WHERE o.CustomerId = c.CustomerId) x;

SELECT a.EmployeeId, a.FullName, b.FullName AS Manager
FROM hr.Employees a
LEFT JOIN hr.Employees b ON b.EmployeeId = a.ManagerId;

SELECT * FROM dbo.Orders o, dbo.Customers c WHERE o.CustomerId = c.CustomerId;
SELECT * FROM dbo.Orders o INNER HASH JOIN dbo.Customers c ON c.CustomerId = o.CustomerId OPTION (MAXDOP 1);
SELECT * FROM dbo.Orders o WITH (NOLOCK, INDEX(0)) INNER LOOP JOIN dbo.OrderLines ol WITH (READPAST) ON ol.OrderId = o.OrderId;

SELECT * FROM (dbo.Orders o JOIN dbo.Customers c ON c.CustomerId = o.CustomerId) JOIN dbo.OrderLines ol ON ol.OrderId = o.OrderId;
SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = c.CustomerId AND (c.Email LIKE '%@%' OR c.Email IS NULL)

-- Additional section: small DML round trip
BEGIN TRANSACTION;
    INSERT INTO dbo.Categories (CategoryId, Name) VALUES (900, N'Temp');
    UPDATE dbo.Categories SET Name = N'Temp2' WHERE CategoryId = 900;
    SELECT * FROM dbo.Categories WHERE CategoryId = 900;
    DELETE FROM dbo.Categories WHERE CategoryId = 900;
ROLLBACK TRANSACTION;
SELECT COUNT(*) AS Remaining FROM dbo.Categories;
SELECT 'done' AS msg;
