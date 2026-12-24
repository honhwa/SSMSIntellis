-- Window functions with explicit frames
SELECT ol.OrderId,
       ol.LineNo,
       ol.LineTotal,
       SUM(ol.LineTotal) OVER (PARTITION BY ol.OrderId ORDER BY ol.LineNo
                               ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) AS RunningTotal,
       AVG(ol.LineTotal) OVER (PARTITION BY ol.OrderId ORDER BY ol.LineNo
                               ROWS BETWEEN 1 PRECEDING AND 1 FOLLOWING) AS MovingAvg,
       MAX(ol.LineTotal) OVER (PARTITION BY ol.OrderId
                               ORDER BY ol.LineNo
                               RANGE BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING) AS MaxInOrder,
       LAG(ol.LineTotal, 1, 0) OVER (PARTITION BY ol.OrderId ORDER BY ol.LineNo) AS Prev,
       LEAD(ol.LineTotal) OVER (PARTITION BY ol.OrderId ORDER BY ol.LineNo) AS NextLine,
       FIRST_VALUE(ol.ProductId) OVER (PARTITION BY ol.OrderId ORDER BY ol.LineTotal DESC) AS TopProduct,
       NTILE(4) OVER (ORDER BY ol.LineTotal) AS Quartile,
       ROW_NUMBER() OVER (PARTITION BY ol.OrderId ORDER BY ol.LineNo) AS rn,
       RANK() OVER (ORDER BY ol.LineTotal DESC) AS rk,
       DENSE_RANK() OVER (ORDER BY ol.LineTotal DESC) AS drk,
       PERCENT_RANK() OVER (ORDER BY ol.LineTotal) AS prk,
       CUME_DIST() OVER (ORDER BY ol.LineTotal) AS cd
FROM dbo.OrderLines AS ol;

SELECT x.*
FROM (
    SELECT o.CustomerId, o.OrderId, o.TotalDue,
           ROW_NUMBER() OVER (PARTITION BY o.CustomerId ORDER BY o.TotalDue DESC) AS rn
    FROM dbo.Orders AS o
) AS x
WHERE x.rn <= 3;

SELECT o.OrderId, o.TotalDue,
       SUM(o.TotalDue) OVER w AS Total,
       COUNT(*) OVER w AS Cnt
FROM dbo.Orders AS o
WINDOW w AS (PARTITION BY o.CustomerId ORDER BY o.OrderDate ROWS BETWEEN 2 PRECEDING AND CURRENT ROW);
GO
