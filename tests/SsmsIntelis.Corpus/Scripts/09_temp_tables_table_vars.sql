-- Temp tables and table variables
IF OBJECT_ID('tempdb..#work') IS NOT NULL DROP TABLE #work;
CREATE TABLE #work (
    Id int NOT NULL PRIMARY KEY,
    CustomerId int NOT NULL,
    Amount money NULL,
    Note nvarchar(200) NULL,
    INDEX IX_work_cust NONCLUSTERED (CustomerId)
);

CREATE TABLE ##shared (k int, v nvarchar(10));
DECLARE @t TABLE (Id int PRIMARY KEY, Label varchar(20) DEFAULT 'none', Created datetime2 DEFAULT SYSDATETIME());

INSERT INTO #work (Id, CustomerId, Amount)
SELECT o.OrderId, o.CustomerId, o.TotalDue FROM dbo.Orders AS o WHERE o.Status = 1;

INSERT @t (Id) SELECT Id FROM #work;

SELECT w.Id, w.Amount, t.Label
INTO #result
FROM #work AS w
JOIN @t AS t ON t.Id = w.Id
WHERE w.Amount IS NOT NULL;

UPDATE w SET Note = N'big'
FROM #work AS w
WHERE w.Amount > 1000;

DELETE FROM @t WHERE Label = 'none' AND Id % 2 = 0;

SELECT r.*, #work.Note FROM #result r INNER JOIN #work ON #work.Id = r.Id;

SELECT * INTO #copy FROM #work WHERE 1 = 0;
ALTER TABLE #copy ADD Extra int NULL;
EXEC tempdb.sys.sp_help '#copy';

DROP TABLE IF EXISTS #copy, #result, #work, ##shared;
GO
