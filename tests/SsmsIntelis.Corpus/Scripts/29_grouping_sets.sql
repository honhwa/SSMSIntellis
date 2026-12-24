-- GROUP BY variants
SELECT c.CategoryId, p.ProductId, SUM(ol.LineTotal) AS Total, GROUPING(c.CategoryId) AS g1, GROUPING_ID(c.CategoryId, p.ProductId) AS gid
FROM dbo.OrderLines ol
JOIN dbo.Products p ON p.ProductId = ol.ProductId
JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
GROUP BY ROLLUP (c.CategoryId, p.ProductId);

SELECT CategoryId, ProductId, COUNT(*) FROM dbo.Products GROUP BY CUBE (CategoryId, ProductId);
SELECT CategoryId, ProductId, COUNT(*) FROM dbo.Products
GROUP BY GROUPING SETS ((CategoryId, ProductId), (CategoryId), ());

SELECT CustomerId, YEAR(OrderDate) AS y, MONTH(OrderDate) AS m, COUNT(*) AS n
FROM dbo.Orders
GROUP BY CustomerId, YEAR(OrderDate), MONTH(OrderDate)
HAVING COUNT(*) > 1 AND SUM(TotalDue) > 100
ORDER BY CustomerId, y DESC, m DESC;

SELECT Status, COUNT(*) FROM dbo.Orders GROUP BY ALL Status;
SELECT COUNT(DISTINCT CustomerId) AS dc, COUNT_BIG(*) AS cb, APPROX_COUNT_DISTINCT(CustomerId) AS ac, STDEV(TotalDue) AS sd, VAR(TotalDue) AS v FROM dbo.Orders;
SELECT CustomerId, STRING_AGG(CAST(OrderId AS varchar(10)), ',') WITHIN GROUP (ORDER BY OrderId) AS ids FROM dbo.Orders GROUP BY CustomerId;
SELECT Status, PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY TotalDue) OVER (PARTITION BY Status) AS median FROM dbo.Orders;
SELECT 1 GROUP BY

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
