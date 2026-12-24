-- Recursive CTEs: org chart and number series
WITH Chain AS (
    SELECT e.EmployeeId, e.ManagerId, e.FullName, 0 AS Depth,
           CAST(e.FullName AS nvarchar(4000)) AS Path
    FROM hr.Employees AS e
    WHERE e.ManagerId IS NULL

    UNION ALL

    SELECT e.EmployeeId, e.ManagerId, e.FullName, c.Depth + 1,
           CAST(c.Path + N' > ' + e.FullName AS nvarchar(4000))
    FROM hr.Employees AS e
    INNER JOIN Chain AS c ON c.EmployeeId = e.ManagerId
    WHERE c.Depth < 20
)
SELECT EmployeeId, FullName, Depth, Path
FROM Chain
ORDER BY Path
OPTION (MAXRECURSION 25);

WITH n (i) AS (
    SELECT 1
    UNION ALL
    SELECT i + 1 FROM n WHERE i < 100
), squares AS (
    SELECT i, i * i AS sq FROM n
)
SELECT TOP (10) s.i, s.sq,
       SUM(s.sq) OVER (ORDER BY s.i ROWS UNBOUNDED PRECEDING) AS running
FROM squares AS s
WHERE s.sq % 2 = 1
ORDER BY s.i DESC;

;WITH Dates AS (
    SELECT CAST('2024-01-01' AS date) AS d
    UNION ALL
    SELECT DATEADD(DAY, 1, d) FROM Dates WHERE d < '2024-01-31'
)
SELECT d, DATENAME(WEEKDAY, d) AS dayname FROM Dates OPTION (MAXRECURSION 0);
GO
