-- Longer reporting procedure mixing many constructs
CREATE OR ALTER PROCEDURE Sales.uspRegionReport
    @RegionId int = NULL,
    @AsOf date = NULL,
    @TopN int = 5
AS
BEGIN
    SET NOCOUNT ON;
    SET @AsOf = ISNULL(@AsOf, CAST(GETDATE() AS date));

    CREATE TABLE #people (SalesPersonId int PRIMARY KEY, RegionId int, Name nvarchar(100), Total money NOT NULL DEFAULT 0);

    INSERT INTO #people (SalesPersonId, RegionId, Name)
    SELECT sp.SalesPersonId, sp.RegionId, sp.Name
    FROM Sales.SalesPeople AS sp
    WHERE @RegionId IS NULL OR sp.RegionId = @RegionId;

    UPDATE p
       SET Total = ISNULL(t.Amount, 0)
      FROM #people AS p
      LEFT JOIN (
            SELECT so.SalesPersonId, SUM(so.Amount) AS Amount
            FROM Sales.Orders AS so
            GROUP BY so.SalesPersonId
      ) AS t ON t.SalesPersonId = p.SalesPersonId;

    ;WITH ranked AS (
        SELECT p.*, DENSE_RANK() OVER (PARTITION BY p.RegionId ORDER BY p.Total DESC) AS rnk
        FROM #people AS p
    )
    SELECT r.Name AS Region, k.Name, k.Total, k.rnk
    FROM ranked AS k
    JOIN Sales.Regions AS r ON r.RegionId = k.RegionId
    WHERE k.rnk <= @TopN
    ORDER BY r.Name, k.rnk;

    DECLARE @sum money = (SELECT SUM(Total) FROM #people);
    SELECT RegionId, SUM(Total) AS RegionTotal,
           CAST(100.0 * SUM(Total) / NULLIF(@sum, 0) AS decimal(5, 2)) AS Pct
    FROM #people
    GROUP BY RegionId
    WITH ROLLUP;

    DROP TABLE #people;
END;
GO
EXEC Sales.uspRegionReport @RegionId = 1, @TopN = 3;
EXEC Sales.uspRegionReport
