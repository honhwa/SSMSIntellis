-- PIVOT and UNPIVOT
SELECT CustomerId, [1] AS Jan, [2] AS Feb, [3] AS Mar, [4] AS Apr
FROM (
    SELECT o.CustomerId, MONTH(o.OrderDate) AS m, o.TotalDue
    FROM dbo.Orders AS o
    WHERE o.OrderDate >= '2024-01-01' AND o.OrderDate < '2024-05-01'
) AS src
PIVOT (
    SUM(TotalDue)
    FOR m IN ([1], [2], [3], [4])
) AS pvt
ORDER BY CustomerId;

SELECT u.RegionId, u.Metric, u.Value
FROM (
    SELECT r.RegionId,
           COUNT(sp.SalesPersonId) AS People,
           CAST(SUM(so.Amount) AS decimal(18, 2)) AS Total,
           CAST(AVG(so.Amount) AS decimal(18, 2)) AS Average
    FROM Sales.Regions AS r
    LEFT JOIN Sales.SalesPeople AS sp ON sp.RegionId = r.RegionId
    LEFT JOIN Sales.Orders AS so ON so.SalesPersonId = sp.SalesPersonId
    GROUP BY r.RegionId
) AS agg
UNPIVOT (
    Value FOR Metric IN (People, Total, Average)
) AS u;

-- Pivot over a CTE with a column list in brackets and odd names
WITH base AS (
    SELECT p.CategoryId, c.Name AS [Category Name], p.ListPrice
    FROM dbo.Products AS p
    JOIN dbo.Categories AS c ON c.CategoryId = p.CategoryId
)
SELECT *
FROM base
PIVOT (MAX(ListPrice) FOR [Category Name] IN ([Bikes], [Components], [Clothing & Wear])) AS x;
GO
