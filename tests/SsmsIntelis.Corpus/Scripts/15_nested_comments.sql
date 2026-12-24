/* top-level comment /* nested level 1 /* nested level 2 */ still level 1 */ still level 0 */
SELECT 1 AS a /* inline */, 2 AS b -- line comment /* not a block
FROM dbo.Customers /* unusual: FROM dbo.Orders */ AS c
WHERE c.CustomerId = /* mid-expression */ 5;

/*
   SELECT *
   FROM dbo.Orders  /* disabled by a developer */
   WHERE 1 = 1
*/

-- /* this block never opens
SELECT 'string with /* not a comment */ inside' AS s,
       N'--also not a comment' AS s2,
       '/*' AS open_marker,
       '*/' AS close_marker;

SELECT c.CustomerId /* a */ , /* b */ c.FirstName /* c */
FROM /* d */ dbo.Customers /* e */ c /* f */
JOIN /* g */ dbo.Orders /* h */ o /* i */ ON /* j */ o.CustomerId = c.CustomerId;

/**/
/***/
/* * / */
/* ** */ SELECT 4;
--
---
-- -- --
SELECT 5 --
;
/* unterminated nested /* comment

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
