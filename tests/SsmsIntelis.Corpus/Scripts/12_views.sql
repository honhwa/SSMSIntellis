-- Views including schemabinding and indexed view
CREATE VIEW dbo.vOrderTotals
WITH SCHEMABINDING
AS
SELECT o.CustomerId,
       COUNT_BIG(*) AS OrderCount,
       SUM(ISNULL(o.TotalDue, 0)) AS Total
FROM dbo.Orders AS o
GROUP BY o.CustomerId;
GO
CREATE UNIQUE CLUSTERED INDEX UX_vOrderTotals ON dbo.vOrderTotals (CustomerId);
GO

ALTER VIEW dbo.vCustomerOrders
AS
SELECT c.CustomerId, COUNT(o.OrderId) AS OrderCount
FROM dbo.Customers AS c
LEFT JOIN dbo.Orders AS o ON o.CustomerId = c.CustomerId
GROUP BY c.CustomerId
WITH CHECK OPTION;
GO

CREATE OR ALTER VIEW Sales.vRegionSummary (RegionId, RegionName, People)
AS
    SELECT r.RegionId, r.Name, COUNT(*)
    FROM Sales.Regions r
    JOIN Sales.SalesPeople sp ON sp.RegionId = r.RegionId
    GROUP BY r.RegionId, r.Name;
GO

SELECT v.*, c.FirstName
FROM dbo.vOrderTotals AS v WITH (NOEXPAND)
JOIN dbo.Customers AS c ON c.CustomerId = v.CustomerId
WHERE v.Total > 0;

EXEC sp_refreshview N'dbo.vCustomerOrders';
DROP VIEW IF EXISTS dbo.vOrderTotals, Sales.vRegionSummary;
GO
