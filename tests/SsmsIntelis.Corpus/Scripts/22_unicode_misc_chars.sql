-- Odd characters, bidi controls, surrogate pairs, tabs and CR-only line breaks
SELECT N'résumé' AS r, N'Ωmega' AS o, N'日本語テキスト' AS jp, N'😀😀' AS pair;
SELECT 1 AS ünïcödé_alias;
SELECT [Größe], [Café], [naïve] FROM dbo.[Straße];
SELECT	1	AS	tabbed	,	2	AS	more;
SELECT @ünï = 1;
SELECT 1 AS a ‌ ​ b;
SELECT # FROM dbo.Orders;
SELECT ` FROM dbo.Orders;
SELECT ~1, ^1, 1 & 3, 1 | 2, 1 ^ 3, ~0, 5 % 3, 2 << 1;
SELECT 1 <> 2, 1 != 2, 1 !< 2, 1 !> 2, 1 <= 2, 1 >= 2;
SELECT 1 += 1;
SELECT 0x, 0xZZ, 0x1F, 0xdeadBEEF, 1e, 1e+5, 1.e3, .5, 5., 1..2;
SELECT $, $1, $12.50, $-3, £5;
SELECT @@, @@VERSION, @@ROWCOUNT, @@, @, @@@;
SELECT 'ends with backslash\' + '\';
SELECT {d '2024-01-01'}, {fn NOW()}, {ts '2024-01-01 10:00:00'};
SELECT 1 /* before */ + /* after */ 2;
SELECT 1;SELECT 2;;;SELECT 3;
SELECT 1 +
-
- 2;
SELECT N'a' N'b' 'c';
SELECT 𝒳 FROM dbo.𝒴;
SELECT ' ' AS nbsp, ' ' AS emspace;
SELECT 1 AS x/*
*/, 2 AS y;
SELECT 1, 'stop'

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
