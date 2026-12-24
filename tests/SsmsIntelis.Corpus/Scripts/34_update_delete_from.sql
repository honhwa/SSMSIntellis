-- UPDATE / DELETE with FROM and aliases
UPDATE o
   SET o.TotalDue = x.Total,
       o.Status = CASE WHEN x.Total > 0 THEN 1 ELSE o.Status END
  FROM dbo.Orders AS o
  JOIN (SELECT OrderId, SUM(LineTotal) AS Total FROM dbo.OrderLines GROUP BY OrderId) AS x ON x.OrderId = o.OrderId
 WHERE o.Status = 0;

UPDATE dbo.Orders SET Status = 2, TotalDue += 1, @last = OrderId WHERE OrderId = 1;
UPDATE TOP (10) dbo.Orders SET Status = 3 WHERE Status = 2;
UPDATE a SET a.Balance = a.Balance * 1.01 FROM dbo.Accounts a WHERE a.Balance > 0;
UPDATE dbo.Customers SET Email = LOWER(Email) FROM dbo.Customers WITH (ROWLOCK);
UPDATE STATISTICS dbo.Orders WITH FULLSCAN;

DELETE o FROM dbo.Orders o LEFT JOIN dbo.Customers c ON c.CustomerId = o.CustomerId WHERE c.CustomerId IS NULL;
DELETE FROM dbo.Orders WHERE OrderId IN (SELECT TOP 5 OrderId FROM dbo.Orders ORDER BY OrderDate);
DELETE TOP (100) FROM dbo.OrderLines OUTPUT deleted.* WHERE Qty = 0;
DELETE dbo.OrderLines;
DELETE FROM dbo.OrderLines WHERE CURRENT OF c1;

UPDATE o SET o.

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
