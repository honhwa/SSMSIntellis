-- Mixed modern features
WITH docs AS (
    SELECT c.CustomerId,
           JSON_OBJECT('id': c.CustomerId, 'name': CONCAT(c.FirstName, N' ', c.LastName)) AS doc
    FROM dbo.Customers AS c
)
SELECT d.CustomerId, j.[key], j.[value]
FROM docs AS d
CROSS APPLY OPENJSON(d.doc) AS j
WHERE d.CustomerId IN (SELECT value FROM GENERATE_SERIES(1, 100, 3));

SELECT s.value AS part, ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS pos
FROM STRING_SPLIT(N'a;b;c', ';') AS s
WHERE TRIM(s.value) IS DISTINCT FROM N'';

SELECT JSON_ARRAYAGG(p.Name ORDER BY p.Name) AS names, JSON_OBJECTAGG(p.ProductId : p.ListPrice) AS prices
FROM dbo.Products AS p;

SELECT *
FROM dbo.Orders AS o
WHERE o.OrderDate BETWEEN DATEADD(DAY, -7, CAST(GETDATE() AS date)) AND GETDATE()
  AND o.TotalDue IS DISTINCT FROM 0
ORDER BY IIF(o.Status = 0, 0, 1), o.OrderDate DESC;

SELECT VECTOR_DISTANCE('cosine', CAST('[1,2]' AS vector(2)), CAST('[2,1]' AS vector(2))) AS dist;
SELECT REGEXP_LIKE('abc', '^a'), REGEXP_REPLACE('a1', '[0-9]', '#');
SELECT value FROM GENERATE_SERIES(1, 5) WHERE value IS NOT DISTINCT FROM

-- Additional section: small DML round trip
BEGIN TRANSACTION;
    INSERT INTO dbo.Categories (CategoryId, Name) VALUES (900, N'Temp');
    UPDATE dbo.Categories SET Name = N'Temp2' WHERE CategoryId = 900;
    SELECT * FROM dbo.Categories WHERE CategoryId = 900;
    DELETE FROM dbo.Categories WHERE CategoryId = 900;
ROLLBACK TRANSACTION;
SELECT COUNT(*) AS Remaining FROM dbo.Categories;
SELECT 'done' AS msg;
