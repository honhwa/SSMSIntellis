-- IS [NOT] DISTINCT FROM
SELECT c.CustomerId, c.Email
FROM dbo.Customers AS c
WHERE c.Email IS DISTINCT FROM N'a@example.com';

SELECT a.CustomerId, b.CustomerId
FROM dbo.Customers AS a
JOIN dbo.Customers AS b
  ON a.Email IS NOT DISTINCT FROM b.Email
 AND a.CustomerId < b.CustomerId;

UPDATE o
   SET Status = 2
  FROM dbo.Orders AS o
  JOIN dbo.Customers AS c ON c.CustomerId = o.CustomerId
 WHERE o.TotalDue IS DISTINCT FROM NULL
   AND c.Email IS NOT DISTINCT FROM NULL;

DECLARE @x int = NULL, @y int = 1;
SELECT CASE WHEN @x IS DISTINCT FROM @y THEN 'different' ELSE 'same' END AS r,
       IIF(@x IS NOT DISTINCT FROM NULL, 1, 0) AS isnull_like;

SELECT * FROM dbo.Orders WHERE Status IS DISTINCT FROM (SELECT MAX(Status) FROM dbo.Orders);
SELECT * FROM dbo.Orders WHERE Status IS DISTINCT FROM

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
