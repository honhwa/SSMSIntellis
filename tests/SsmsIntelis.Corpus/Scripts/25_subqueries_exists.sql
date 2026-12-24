-- Subqueries: scalar, IN, EXISTS, correlated, derived tables
SELECT c.CustomerId,
       (SELECT COUNT(*) FROM dbo.Orders o WHERE o.CustomerId = c.CustomerId) AS Orders,
       (SELECT MAX(o.TotalDue) FROM dbo.Orders o WHERE o.CustomerId = c.CustomerId) AS Biggest
FROM dbo.Customers c
WHERE EXISTS (SELECT 1 FROM dbo.Orders o WHERE o.CustomerId = c.CustomerId AND o.Status = 1)
  AND c.CustomerId NOT IN (SELECT CustomerId FROM dbo.Orders WHERE Status = 9)
  AND NOT EXISTS (
        SELECT 1 FROM dbo.Orders o2
        WHERE o2.CustomerId = c.CustomerId
          AND EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE l.OrderId = o2.OrderId AND l.Qty > 100));

SELECT d.CustomerId, d.Total
FROM (SELECT o.CustomerId, SUM(o.TotalDue) AS Total FROM dbo.Orders o GROUP BY o.CustomerId) AS d
WHERE d.Total > ALL (SELECT 100 UNION SELECT 200)
  AND d.Total > ANY (SELECT AVG(TotalDue) FROM dbo.Orders)
  AND d.Total >= SOME (SELECT 5);

SELECT * FROM dbo.Orders WHERE OrderId IN (SELECT OrderId FROM dbo.OrderLines WHERE ProductId IN (SELECT ProductId FROM dbo.Products WHERE ListPrice > (SELECT AVG(ListPrice) FROM dbo.Products)));

SELECT o.OrderId, (SELECT TOP 1 ol.ProductId FROM dbo.OrderLines ol WHERE ol.OrderId = o.OrderId ORDER BY ol.LineTotal DESC) AS TopProduct FROM dbo.Orders o;
SELECT c.CustomerId FROM dbo.Customers c WHERE (SELECT COUNT(*) FROM dbo.Orders o WHERE o.CustomerId = c.CustomerId AND o.OrderDate > (SELECT MIN(OrderDate)

-- Additional section: reporting queries
SELECT c.CustomerId, c.FirstName, c.LastName
FROM dbo.Customers AS c
WHERE c.CreatedAt >= '2024-01-01'
ORDER BY c.LastName, c.FirstName;

SELECT p.ProductId, p.Name, p.ListPrice
FROM dbo.Products AS p
WHERE p.ListPrice IS NOT NULL
  AND p.CategoryId IN (1, 2, 3)
ORDER BY p.ListPrice DESC;
