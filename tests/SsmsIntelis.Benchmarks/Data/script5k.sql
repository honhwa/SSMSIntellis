:setvar DbName Sales
:setvar Schema dbo
USE $(DbName);
GO
-- report query 1
SELECT TOP (48)
    a.Code AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Total ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.Code = a.Id
    LEFT JOIN dbo.Invoices AS j1 ON j1.Status = a.Name AND j1.Status <> 'X'
    INNER JOIN dbo.Invoices AS j2 ON j2.Amount = a.Name AND j2.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j3 ON j3.Price = a.Total
    INNER JOIN dbo.Products AS j4 ON j4.Amount = a.Name
WHERE a.Description BETWEEN '2020-01-01' AND '2024-12-31' /* range 1 */
GROUP BY a.Status, a.Amount
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

DELETE d FROM dbo.Customers d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Products k WHERE k.Id = d.Description);

-- ------------------------------------------------
-- section 3: maintenance notes
/* block comment 3
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 3 done; it''s fine';

-- report query 4
SELECT TOP (85)
    a.Amount AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Amount ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.Description = a.Name AND j0.Status <> 'X'
    LEFT JOIN dbo.Customers AS j1 ON j1.Code = a.CreatedDate
    LEFT JOIN dbo.Categories AS j2 ON j2.Amount = a.Quantity
    LEFT JOIN dbo.Orders AS j3 ON j3.CreatedDate = a.Code
    INNER JOIN dbo.Categories AS j4 ON j4.Name = a.Quantity AND j4.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.Orders e WHERE e.Amount = a.CreatedDate)
GROUP BY a.Total, a.Quantity
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Status = o.Quantity * 1.1, o.Amount = 'upd''d'
FROM dbo.Products o INNER JOIN Sales.Regions p ON p.Amount = o.Code
WHERE p.Id IS NOT NULL; -- line comment 5

CREATE TABLE #tmp6 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp6 (Id, Name, Amount) SELECT o.Status, o.CreatedDate, o.CreatedDate FROM dbo.Categories o;
ALTER TABLE #tmp6 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res6 FROM #tmp6 t WHERE t.Amount > 0;
DROP TABLE #tmp6;

DELETE d FROM dbo.Categories d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Customers k WHERE k.Quantity = d.Code);

-- report query 8
SELECT TOP (39)
    a.CreatedDate AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Name ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.Status = a.Name
    INNER JOIN hr.Employees AS j1 ON j1.Total = a.Id
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 8 */
GROUP BY a.Description, a.Description
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

MERGE dbo.OrderLines AS tgt
USING (SELECT s.Total, s.Total FROM dbo.Orders s) AS src ON tgt.CreatedDate = src.Price
WHEN MATCHED THEN UPDATE SET tgt.Price = src.Price
WHEN NOT MATCHED BY TARGET THEN INSERT (Amount, Quantity) VALUES (src.Price, src.Quantity)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 10
SELECT TOP (33)
    a.Price AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Name ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    INNER JOIN dbo.Products AS j0 ON j0.CreatedDate = a.CreatedDate
    LEFT JOIN dbo.Invoices AS j1 ON j1.Amount = a.CreatedDate AND j1.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j2 ON j2.Total = a.Price
    LEFT JOIN dbo.Categories AS j3 ON j3.CreatedDate = a.Total
WHERE a.Description BETWEEN '2020-01-01' AND '2024-12-31' /* range 10 */
GROUP BY a.Total, a.Name
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

-- report query 11
SELECT TOP (84)
    a.CreatedDate AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Id ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Name = a.Code AND j0.Status <> 'X'
    INNER JOIN dbo.Orders AS j1 ON j1.Quantity = a.Total
    LEFT JOIN dbo.Customers AS j2 ON j2.Status = a.Quantity AND j2.Status <> 'X'
    LEFT JOIN dbo.Invoices AS j3 ON j3.Price = a.Code AND j3.Status <> 'X'
    LEFT JOIN hr.Employees AS j4 ON j4.CreatedDate = a.Quantity
WHERE a.Description BETWEEN '2020-01-01' AND '2024-12-31' /* range 11 */
GROUP BY a.Total, a.Id
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 38, @p1 NVARCHAR(50) = N'Price ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn0(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE TABLE #tmp13 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp13 (Id, Name, Amount) SELECT o.Amount, o.Total, o.CreatedDate FROM dbo.Orders o;
ALTER TABLE #tmp13 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res13 FROM #tmp13 t WHERE t.Amount > 0;
DROP TABLE #tmp13;

UPDATE o SET o.Quantity = o.Name * 1.1, o.Quantity = 'upd''d'
FROM dbo.Orders o INNER JOIN dbo.Shipments p ON p.Quantity = o.Code
WHERE p.Id IS NOT NULL; -- line comment 14

-- ------------------------------------------------
-- section 15: maintenance notes
/* block comment 15
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 15 done; it''s fine';

DECLARE @p0 INT = 350, @p1 NVARCHAR(50) = N'Amount ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn1(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

UPDATE o SET o.Total = o.Name * 1.1, o.Amount = 'upd''d'
FROM hr.Employees o INNER JOIN dbo.Shipments p ON p.Code = o.Description
WHERE p.Name IS NOT NULL; -- line comment 17

DECLARE @p0 INT = 428, @p1 NVARCHAR(50) = N'Description ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn3(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

;WITH base AS (
    SELECT x.Status, x.Code, DENSE_RANK() OVER (PARTITION BY x.Amount ORDER BY x.Total) AS dr
    FROM dbo.Categories x
), agg AS (
    SELECT b.Id, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Code
)
SELECT g.*, t.Id FROM agg g JOIN dbo.Customers t ON t.Status = g.Price WHERE g.maxdr > 1;

GO
-- report query 20
SELECT TOP (36)
    a.Code AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Code ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN Sales.Regions AS j0 ON j0.Id = a.Id
    LEFT JOIN Sales.Regions AS j1 ON j1.Amount = a.Code AND j1.Status <> 'X'
WHERE a.CreatedDate BETWEEN '2020-01-01' AND '2024-12-31' /* range 20 */
GROUP BY a.Total, a.Description
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

-- report query 21
SELECT TOP (51)
    a.Price AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Quantity ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    LEFT JOIN dbo.Products AS j0 ON j0.Amount = a.Name
    INNER JOIN Sales.Regions AS j1 ON j1.Total = a.Description
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.Name = a.Status)
GROUP BY a.Code, a.Status
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

-- report query 22
SELECT TOP (17)
    a.Price AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Description ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Price = a.CreatedDate AND j0.Status <> 'X'
    INNER JOIN dbo.Orders AS j1 ON j1.Quantity = a.Id
    LEFT JOIN dbo.Categories AS j2 ON j2.CreatedDate = a.Quantity
WHERE EXISTS (SELECT 1 FROM Sales.SalesPeople e WHERE e.Id = a.Description)
GROUP BY a.Amount, a.CreatedDate
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen23
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM Sales.SalesPeople c WHERE c.Code = @CustomerId AND c.Code >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

DECLARE @p0 INT = 425, @p1 NVARCHAR(50) = N'Name ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn0(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 25
SELECT TOP (40)
    a.Price AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Description ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.Name = a.CreatedDate
    INNER JOIN dbo.OrderLines AS j1 ON j1.Price = a.Name AND j1.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM Sales.Regions e WHERE e.Status = a.Status)
GROUP BY a.Description, a.Total
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 26
SELECT TOP (60)
    a.Amount AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Total ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.Name = a.Id
    LEFT JOIN dbo.OrderLines AS j1 ON j1.Amount = a.Status
WHERE a.Code BETWEEN '2020-01-01' AND '2024-12-31' /* range 26 */
GROUP BY a.Id, a.Description
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 27
SELECT TOP (42)
    a.Status AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Total ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    INNER JOIN dbo.Customers AS j0 ON j0.CreatedDate = a.Code
    LEFT JOIN dbo.Orders AS j1 ON j1.Amount = a.Code
    LEFT JOIN hr.Employees AS j2 ON j2.Description = a.Description
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 27 */
GROUP BY a.Description, a.CreatedDate
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

-- report query 28
SELECT TOP (65)
    a.Quantity AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Price ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.Code = a.Status
    INNER JOIN dbo.Orders AS j1 ON j1.Amount = a.CreatedDate
WHERE a.Id BETWEEN '2020-01-01' AND '2024-12-31' /* range 28 */
GROUP BY a.Amount, a.Price
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen29
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM Sales.SalesPeople c WHERE c.Status = @CustomerId AND c.Price >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 30
SELECT TOP (15)
    a.Amount AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Id ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Code = a.Code
    INNER JOIN dbo.Shipments AS j1 ON j1.Code = a.CreatedDate
    INNER JOIN dbo.Customers AS j2 ON j2.Amount = a.CreatedDate
    INNER JOIN dbo.Categories AS j3 ON j3.Name = a.Status
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 30 */
GROUP BY a.Name, a.Code
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

GO
CREATE OR ALTER PROCEDURE dbo.usp_Gen31
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Shipments c WHERE c.Name = @CustomerId AND c.Amount >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 32
SELECT TOP (90)
    a.Name AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Price ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Amount = a.Status AND j0.Status <> 'X'
    LEFT JOIN dbo.Customers AS j1 ON j1.Name = a.Code
    INNER JOIN dbo.Orders AS j2 ON j2.CreatedDate = a.Id
    INNER JOIN dbo.Orders AS j3 ON j3.Code = a.Id
    LEFT JOIN dbo.Orders AS j4 ON j4.Code = a.Id AND j4.Status <> 'X'
WHERE a.Description BETWEEN '2020-01-01' AND '2024-12-31' /* range 32 */
GROUP BY a.CreatedDate, a.Name
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

DELETE d FROM dbo.OrderLines d
WHERE NOT EXISTS (SELECT 1 FROM Sales.SalesPeople k WHERE k.CreatedDate = d.Quantity);

-- report query 34
SELECT TOP (16)
    a.Id AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Code ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    INNER JOIN Sales.Regions AS j0 ON j0.Status = a.Quantity AND j0.Status <> 'X'
    INNER JOIN dbo.Orders AS j1 ON j1.Status = a.Status
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 34 */
GROUP BY a.Total, a.Name
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen35
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Categories c WHERE c.Name = @CustomerId AND c.Amount >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Gen36
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Products c WHERE c.Total = @CustomerId AND c.Amount >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

DECLARE @p0 INT = 683, @p1 NVARCHAR(50) = N'Amount ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn7(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE TABLE #tmp38 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp38 (Id, Name, Amount) SELECT o.CreatedDate, o.Status, o.Total FROM hr.Employees o;
ALTER TABLE #tmp38 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res38 FROM #tmp38 t WHERE t.Amount > 0;
DROP TABLE #tmp38;

-- report query 39
SELECT TOP (78)
    a.Total AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Name ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN Sales.Regions AS j0 ON j0.CreatedDate = a.Amount
    LEFT JOIN Sales.Regions AS j1 ON j1.Amount = a.Quantity
    LEFT JOIN dbo.Categories AS j2 ON j2.Id = a.Status
    LEFT JOIN dbo.OrderLines AS j3 ON j3.Name = a.Name AND j3.Status <> 'X'
WHERE a.Code IN (SELECT s.Amount FROM dbo.Products s WHERE s.Description > @p1)
GROUP BY a.Name, a.Quantity
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 115, @p1 NVARCHAR(50) = N'Amount ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn7(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

MERGE dbo.Invoices AS tgt
USING (SELECT s.Name, s.Name FROM dbo.Categories s) AS src ON tgt.Price = src.Total
WHEN MATCHED THEN UPDATE SET tgt.Status = src.CreatedDate
WHEN NOT MATCHED BY TARGET THEN INSERT (Status, Name) VALUES (src.Status, src.Name)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 42
SELECT TOP (93)
    a.Id AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Name ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    LEFT JOIN hr.Employees AS j0 ON j0.Price = a.Status AND j0.Status <> 'X'
    INNER JOIN dbo.Orders AS j1 ON j1.Name = a.Price
WHERE a.Status IN (SELECT s.Quantity FROM dbo.OrderLines s WHERE s.Description > @p3)
GROUP BY a.Code, a.Total
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 379, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn3(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 44
SELECT TOP (90)
    a.Description AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Id ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Id = a.Status
    INNER JOIN dbo.Invoices AS j1 ON j1.Status = a.Quantity
WHERE a.Description BETWEEN '2020-01-01' AND '2024-12-31' /* range 44 */
GROUP BY a.Code, a.Name
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

GO
CREATE OR ALTER PROCEDURE dbo.usp_Gen45
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Orders c WHERE c.Total = @CustomerId AND c.Name >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

;WITH base AS (
    SELECT x.Id, x.CreatedDate, DENSE_RANK() OVER (PARTITION BY x.Id ORDER BY x.Price) AS dr
    FROM dbo.Products x
), agg AS (
    SELECT b.Code, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Total
)
SELECT g.*, t.Code FROM agg g JOIN dbo.Products t ON t.Code = g.Amount WHERE g.maxdr > 1;

UPDATE o SET o.Amount = o.Id * 1.1, o.CreatedDate = 'upd''d'
FROM dbo.Categories o INNER JOIN dbo.Invoices p ON p.Amount = o.Total
WHERE p.Amount IS NOT NULL; -- line comment 47

-- report query 48
SELECT TOP (47)
    a.Description AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Description ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Name = a.Name
    INNER JOIN dbo.Customers AS j1 ON j1.Code = a.Name AND j1.Status <> 'X'
    LEFT JOIN dbo.Orders AS j2 ON j2.Price = a.Status AND j2.Status <> 'X'
    INNER JOIN dbo.Shipments AS j3 ON j3.Status = a.Price AND j3.Status <> 'X'
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 48 */
GROUP BY a.Total, a.Description
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 369, @p1 NVARCHAR(50) = N'Code ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn7(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE TABLE #tmp50 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp50 (Id, Name, Amount) SELECT o.Code, o.Name, o.Amount FROM dbo.Customers o;
ALTER TABLE #tmp50 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res50 FROM #tmp50 t WHERE t.Amount > 0;
DROP TABLE #tmp50;

DECLARE @p0 INT = 804, @p1 NVARCHAR(50) = N'Quantity ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn7(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 52
SELECT TOP (75)
    a.Code AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Status ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.CreatedDate = a.Price
    INNER JOIN Sales.SalesPeople AS j1 ON j1.CreatedDate = a.Price AND j1.Status <> 'X'
WHERE a.Code IN (SELECT s.Status FROM dbo.Shipments s WHERE s.Total > @p0)
GROUP BY a.Price, a.Quantity
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

-- report query 53
SELECT TOP (51)
    a.Description AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Code ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.CreatedDate = a.Price
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Price = a.Quantity
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 53 */
GROUP BY a.Code, a.Amount
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 956, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn0(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 55
SELECT TOP (49)
    a.CreatedDate AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Id ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Id = a.Code
    LEFT JOIN dbo.OrderLines AS j1 ON j1.CreatedDate = a.Name
    INNER JOIN dbo.Orders AS j2 ON j2.Code = a.Amount
    INNER JOIN dbo.Categories AS j3 ON j3.Name = a.Quantity
WHERE EXISTS (SELECT 1 FROM dbo.Shipments e WHERE e.Id = a.Total)
GROUP BY a.CreatedDate, a.Amount
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

-- report query 56
SELECT TOP (97)
    a.Description AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Price ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Price = a.Status AND j0.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j1 ON j1.Name = a.Status AND j1.Status <> 'X'
WHERE a.CreatedDate BETWEEN '2020-01-01' AND '2024-12-31' /* range 56 */
GROUP BY a.Name, a.Code
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Status, x.Price, DENSE_RANK() OVER (PARTITION BY x.Name ORDER BY x.Status) AS dr
    FROM dbo.Invoices x
), agg AS (
    SELECT b.Quantity, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Price
)
SELECT g.*, t.Price FROM agg g JOIN Sales.SalesPeople t ON t.CreatedDate = g.Id WHERE g.maxdr > 1;

-- report query 58
SELECT TOP (98)
    a.Status AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Status ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Quantity = a.Amount
    INNER JOIN hr.Employees AS j1 ON j1.Total = a.CreatedDate AND j1.Status <> 'X'
    LEFT JOIN hr.Employees AS j2 ON j2.Amount = a.Quantity AND j2.Status <> 'X'
    INNER JOIN dbo.Categories AS j3 ON j3.Amount = a.Quantity
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 58 */
GROUP BY a.Description, a.Quantity
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 258, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn0(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

GO
UPDATE o SET o.Name = o.CreatedDate * 1.1, o.Price = 'upd''d'
FROM Sales.Regions o INNER JOIN dbo.Invoices p ON p.CreatedDate = o.Code
WHERE p.Description IS NOT NULL; -- line comment 60

DECLARE @p0 INT = 966, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn5(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE TABLE #tmp62 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp62 (Id, Name, Amount) SELECT o.Amount, o.Price, o.Name FROM dbo.Customers o;
ALTER TABLE #tmp62 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res62 FROM #tmp62 t WHERE t.Amount > 0;
DROP TABLE #tmp62;

DELETE d FROM dbo.Categories d
WHERE NOT EXISTS (SELECT 1 FROM Sales.Regions k WHERE k.CreatedDate = d.Id);

DECLARE @p0 INT = 99, @p1 NVARCHAR(50) = N'Name ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn3(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE TABLE #tmp65 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp65 (Id, Name, Amount) SELECT o.Name, o.Status, o.CreatedDate FROM hr.Employees o;
ALTER TABLE #tmp65 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res65 FROM #tmp65 t WHERE t.Amount > 0;
DROP TABLE #tmp65;

DELETE d FROM dbo.OrderLines d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Invoices k WHERE k.Status = d.Name);

;WITH base AS (
    SELECT x.Amount, x.Quantity, DENSE_RANK() OVER (PARTITION BY x.Price ORDER BY x.Amount) AS dr
    FROM dbo.Orders x
), agg AS (
    SELECT b.Amount, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Total
)
SELECT g.*, t.Total FROM agg g JOIN dbo.Categories t ON t.Quantity = g.Status WHERE g.maxdr > 1;

UPDATE o SET o.Code = o.Name * 1.1, o.Status = 'upd''d'
FROM dbo.Customers o INNER JOIN dbo.Categories p ON p.Total = o.Total
WHERE p.CreatedDate IS NOT NULL; -- line comment 68

-- report query 69
SELECT TOP (90)
    a.Id AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Price ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    LEFT JOIN dbo.Products AS j0 ON j0.Quantity = a.Status
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Total = a.Code
    INNER JOIN Sales.SalesPeople AS j2 ON j2.Price = a.Price
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 69 */
GROUP BY a.Name, a.Amount
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

-- report query 70
SELECT TOP (92)
    a.Description AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.CreatedDate ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    INNER JOIN dbo.Products AS j0 ON j0.Id = a.Price AND j0.Status <> 'X'
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.CreatedDate = a.Code
    INNER JOIN Sales.SalesPeople AS j2 ON j2.Name = a.Code AND j2.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j3 ON j3.Total = a.Description AND j3.Status <> 'X'
WHERE a.Status IN (SELECT s.Id FROM dbo.Orders s WHERE s.Code > @p0)
GROUP BY a.Total, a.Amount
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 311, @p1 NVARCHAR(50) = N'Name ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn1(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

UPDATE o SET o.Code = o.Description * 1.1, o.Code = 'upd''d'
FROM dbo.Invoices o INNER JOIN dbo.Invoices p ON p.Price = o.Name
WHERE p.Name IS NOT NULL; -- line comment 72

DECLARE @p0 INT = 76, @p1 NVARCHAR(50) = N'Name ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn3(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

UPDATE o SET o.Status = o.Code * 1.1, o.Name = 'upd''d'
FROM hr.Employees o INNER JOIN dbo.Orders p ON p.Price = o.Name
WHERE p.Status IS NOT NULL; -- line comment 74

;WITH base AS (
    SELECT x.Quantity, x.Price, DENSE_RANK() OVER (PARTITION BY x.Price ORDER BY x.Price) AS dr
    FROM dbo.Shipments x
), agg AS (
    SELECT b.Name, MAX(b.dr) AS maxdr FROM base b GROUP BY b.CreatedDate
)
SELECT g.*, t.CreatedDate FROM agg g JOIN dbo.Orders t ON t.Price = g.Id WHERE g.maxdr > 1;

-- report query 76
SELECT TOP (20)
    a.Id AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Status ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    INNER JOIN Sales.SalesPeople AS j0 ON j0.Description = a.Amount
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Status = a.CreatedDate AND j1.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j2 ON j2.Code = a.Status AND j2.Status <> 'X'
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 76 */
GROUP BY a.Quantity, a.Name
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp77 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp77 (Id, Name, Amount) SELECT o.Amount, o.Price, o.Description FROM dbo.Products o;
ALTER TABLE #tmp77 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res77 FROM #tmp77 t WHERE t.Amount > 0;
DROP TABLE #tmp77;

-- ------------------------------------------------
-- section 78: maintenance notes
/* block comment 78
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 78 done; it''s fine';

-- report query 79
SELECT TOP (55)
    a.Amount AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Total ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.Categories AS j0 ON j0.CreatedDate = a.Amount
    INNER JOIN dbo.Orders AS j1 ON j1.Name = a.Description
WHERE a.Id BETWEEN '2020-01-01' AND '2024-12-31' /* range 79 */
GROUP BY a.Id, a.CreatedDate
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 649, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn1(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE OR ALTER PROCEDURE dbo.usp_Gen81
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Customers c WHERE c.CreatedDate = @CustomerId AND c.Code >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

GO
-- ------------------------------------------------
-- section 82: maintenance notes
/* block comment 82
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 82 done; it''s fine';

DELETE d FROM Sales.Regions d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Orders k WHERE k.Quantity = d.Name);

UPDATE o SET o.Id = o.Status * 1.1, o.Name = 'upd''d'
FROM hr.Employees o INNER JOIN dbo.Customers p ON p.CreatedDate = o.Quantity
WHERE p.Total IS NOT NULL; -- line comment 84

DECLARE @p0 INT = 745, @p1 NVARCHAR(50) = N'Total ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn5(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 86
SELECT TOP (86)
    a.Name AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Name ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN dbo.Customers AS j0 ON j0.Description = a.Id
    LEFT JOIN dbo.Customers AS j1 ON j1.Price = a.Description
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 86 */
GROUP BY a.Total, a.Status
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

-- report query 87
SELECT TOP (75)
    a.Id AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.CreatedDate ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN Sales.Regions AS j0 ON j0.Id = a.Quantity
    INNER JOIN dbo.Customers AS j1 ON j1.Amount = a.Total
    LEFT JOIN dbo.Customers AS j2 ON j2.Code = a.Description AND j2.Status <> 'X'
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 87 */
GROUP BY a.Amount, a.Price
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.CreatedDate = o.Amount * 1.1, o.Code = 'upd''d'
FROM dbo.Shipments o INNER JOIN dbo.Products p ON p.CreatedDate = o.Description
WHERE p.Status IS NOT NULL; -- line comment 88

-- ------------------------------------------------
-- section 89: maintenance notes
/* block comment 89
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 89 done; it''s fine';

CREATE OR ALTER PROCEDURE dbo.usp_Gen90
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Products c WHERE c.Id = @CustomerId AND c.Id >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 91
SELECT TOP (94)
    a.Id AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Id ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    INNER JOIN Sales.SalesPeople AS j0 ON j0.Code = a.CreatedDate
    LEFT JOIN dbo.Categories AS j1 ON j1.Amount = a.Quantity AND j1.Status <> 'X'
    LEFT JOIN dbo.Categories AS j2 ON j2.Amount = a.Name
    INNER JOIN Sales.Regions AS j3 ON j3.Code = a.CreatedDate
WHERE a.Code IN (SELECT s.Id FROM dbo.Products s WHERE s.Id > @p1)
GROUP BY a.Name, a.CreatedDate
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Description, x.Name, DENSE_RANK() OVER (PARTITION BY x.Quantity ORDER BY x.Id) AS dr
    FROM dbo.Products x
), agg AS (
    SELECT b.Name, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Quantity
)
SELECT g.*, t.Code FROM agg g JOIN dbo.Shipments t ON t.Total = g.Status WHERE g.maxdr > 1;

CREATE OR ALTER PROCEDURE dbo.usp_Gen93
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.OrderLines c WHERE c.Name = @CustomerId AND c.Price >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 94
SELECT TOP (95)
    a.Total AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.CreatedDate ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Customers AS j0 ON j0.Total = a.Amount
    INNER JOIN dbo.Orders AS j1 ON j1.Name = a.Status
    INNER JOIN hr.Employees AS j2 ON j2.Total = a.Status AND j2.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j3 ON j3.Quantity = a.CreatedDate
WHERE a.Price IN (SELECT s.Total FROM dbo.Products s WHERE s.Price > @p4)
GROUP BY a.Description, a.Id
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Id, x.Quantity, DENSE_RANK() OVER (PARTITION BY x.Total ORDER BY x.Name) AS dr
    FROM Sales.SalesPeople x
), agg AS (
    SELECT b.Code, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Quantity
)
SELECT g.*, t.Amount FROM agg g JOIN dbo.Shipments t ON t.Code = g.Total WHERE g.maxdr > 1;

-- report query 96
SELECT TOP (11)
    a.Name AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Price ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.Id = a.Description
    INNER JOIN dbo.Products AS j1 ON j1.Name = a.Code
    INNER JOIN dbo.Categories AS j2 ON j2.Code = a.Description AND j2.Status <> 'X'
    INNER JOIN dbo.Categories AS j3 ON j3.Code = a.Total
    INNER JOIN Sales.Regions AS j4 ON j4.Total = a.CreatedDate
WHERE EXISTS (SELECT 1 FROM Sales.Regions e WHERE e.Price = a.Name)
GROUP BY a.Id, a.Name
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

GO
MERGE dbo.Products AS tgt
USING (SELECT s.Amount, s.Quantity FROM dbo.Shipments s) AS src ON tgt.Code = src.Quantity
WHEN MATCHED THEN UPDATE SET tgt.Code = src.Total
WHEN NOT MATCHED BY TARGET THEN INSERT (Id, Status) VALUES (src.CreatedDate, src.Price)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

DECLARE @p0 INT = 200, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn4(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE OR ALTER PROCEDURE dbo.usp_Gen99
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Customers c WHERE c.Status = @CustomerId AND c.Amount >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Gen100
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Products c WHERE c.Price = @CustomerId AND c.Description >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- ------------------------------------------------
-- section 101: maintenance notes
/* block comment 101
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 101 done; it''s fine';

MERGE hr.Employees AS tgt
USING (SELECT s.Total, s.Name FROM dbo.Categories s) AS src ON tgt.Total = src.Id
WHEN MATCHED THEN UPDATE SET tgt.Id = src.Status
WHEN NOT MATCHED BY TARGET THEN INSERT (Quantity, Code) VALUES (src.Id, src.Quantity)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

CREATE OR ALTER PROCEDURE dbo.usp_Gen103
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM Sales.Regions c WHERE c.Status = @CustomerId AND c.Amount >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE TABLE #tmp104 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp104 (Id, Name, Amount) SELECT o.Id, o.Status, o.CreatedDate FROM dbo.Categories o;
ALTER TABLE #tmp104 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res104 FROM #tmp104 t WHERE t.Amount > 0;
DROP TABLE #tmp104;

-- report query 105
SELECT TOP (85)
    a.CreatedDate AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Amount ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.Amount = a.Status
    LEFT JOIN dbo.OrderLines AS j1 ON j1.CreatedDate = a.Price
    LEFT JOIN Sales.Regions AS j2 ON j2.CreatedDate = a.Id
    INNER JOIN dbo.Customers AS j3 ON j3.CreatedDate = a.Total
    LEFT JOIN Sales.SalesPeople AS j4 ON j4.Description = a.Id
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 105 */
GROUP BY a.Amount, a.Total
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

-- report query 106
SELECT TOP (70)
    a.Amount AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Description ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    INNER JOIN dbo.Customers AS j0 ON j0.Description = a.Description
    INNER JOIN dbo.Categories AS j1 ON j1.Id = a.Amount
    INNER JOIN dbo.Shipments AS j2 ON j2.Code = a.Id
    LEFT JOIN dbo.Orders AS j3 ON j3.Quantity = a.Id
    LEFT JOIN Sales.Regions AS j4 ON j4.Status = a.Id
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 106 */
GROUP BY a.Id, a.Price
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 922, @p1 NVARCHAR(50) = N'Description ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn5(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- ------------------------------------------------
-- section 108: maintenance notes
/* block comment 108
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 108 done; it''s fine';

-- report query 109
SELECT TOP (77)
    a.Total AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Total ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.Status = a.Price AND j0.Status <> 'X'
    INNER JOIN Sales.Regions AS j1 ON j1.Description = a.Amount
    LEFT JOIN Sales.Regions AS j2 ON j2.Code = a.Id
    INNER JOIN hr.Employees AS j3 ON j3.Total = a.Total
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 109 */
GROUP BY a.Description, a.Status
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen110
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Categories c WHERE c.Id = @CustomerId AND c.Description >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

GO
DELETE d FROM dbo.Shipments d
WHERE NOT EXISTS (SELECT 1 FROM Sales.Regions k WHERE k.Price = d.Price);

DELETE d FROM dbo.Orders d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Products k WHERE k.Name = d.CreatedDate);

-- report query 113
SELECT TOP (95)
    a.Status AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Total ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.CreatedDate = a.Amount
    INNER JOIN hr.Employees AS j1 ON j1.Description = a.Id
    LEFT JOIN dbo.Orders AS j2 ON j2.Amount = a.Description
WHERE a.Description BETWEEN '2020-01-01' AND '2024-12-31' /* range 113 */
GROUP BY a.CreatedDate, a.CreatedDate
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp114 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp114 (Id, Name, Amount) SELECT o.Id, o.Price, o.Name FROM hr.Employees o;
ALTER TABLE #tmp114 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res114 FROM #tmp114 t WHERE t.Amount > 0;
DROP TABLE #tmp114;

-- report query 115
SELECT TOP (34)
    a.Quantity AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Quantity ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.Orders AS j0 ON j0.Code = a.Status AND j0.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j1 ON j1.Price = a.Price
WHERE a.Description BETWEEN '2020-01-01' AND '2024-12-31' /* range 115 */
GROUP BY a.Code, a.Amount
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen116
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Invoices c WHERE c.Name = @CustomerId AND c.Id >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

DELETE d FROM dbo.Categories d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Orders k WHERE k.Status = d.CreatedDate);

CREATE TABLE #tmp118 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp118 (Id, Name, Amount) SELECT o.Id, o.CreatedDate, o.Description FROM dbo.Categories o;
ALTER TABLE #tmp118 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res118 FROM #tmp118 t WHERE t.Amount > 0;
DROP TABLE #tmp118;

UPDATE o SET o.Name = o.Id * 1.1, o.Total = 'upd''d'
FROM Sales.SalesPeople o INNER JOIN dbo.Products p ON p.Price = o.Price
WHERE p.Price IS NOT NULL; -- line comment 119

-- report query 120
SELECT TOP (41)
    a.Total AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Price ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Description = a.Quantity
    LEFT JOIN dbo.Invoices AS j1 ON j1.Amount = a.Name
    INNER JOIN dbo.Customers AS j2 ON j2.CreatedDate = a.Total
WHERE EXISTS (SELECT 1 FROM dbo.Customers e WHERE e.Quantity = a.Price)
GROUP BY a.Status, a.Amount
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

-- report query 121
SELECT TOP (33)
    a.Quantity AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Total ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    LEFT JOIN hr.Employees AS j0 ON j0.CreatedDate = a.Description
    LEFT JOIN dbo.Categories AS j1 ON j1.Description = a.Status
    LEFT JOIN dbo.Categories AS j2 ON j2.Amount = a.Name
    LEFT JOIN dbo.Products AS j3 ON j3.Id = a.Price
    LEFT JOIN dbo.Customers AS j4 ON j4.Total = a.Name
WHERE a.Price BETWEEN '2020-01-01' AND '2024-12-31' /* range 121 */
GROUP BY a.Quantity, a.Total
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Name, x.Name, DENSE_RANK() OVER (PARTITION BY x.Name ORDER BY x.Code) AS dr
    FROM hr.Employees x
), agg AS (
    SELECT b.Total, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Description
)
SELECT g.*, t.Status FROM agg g JOIN dbo.Customers t ON t.Code = g.Status WHERE g.maxdr > 1;

DECLARE @p0 INT = 617, @p1 NVARCHAR(50) = N'Id ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn4(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 124
SELECT TOP (44)
    a.Quantity AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Code ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN hr.Employees AS j0 ON j0.Amount = a.Status
    LEFT JOIN dbo.Customers AS j1 ON j1.Quantity = a.CreatedDate
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.CreatedDate = a.Code)
GROUP BY a.Amount, a.Amount
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 382, @p1 NVARCHAR(50) = N'Id ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn5(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 126
SELECT TOP (13)
    a.Amount AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Id ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.Orders AS j0 ON j0.CreatedDate = a.Id
    INNER JOIN dbo.Shipments AS j1 ON j1.Total = a.Description
    INNER JOIN hr.Employees AS j2 ON j2.CreatedDate = a.Code
    LEFT JOIN hr.Employees AS j3 ON j3.Code = a.Code AND j3.Status <> 'X'
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 126 */
GROUP BY a.Code, a.Total
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

GO
DECLARE @p0 INT = 512, @p1 NVARCHAR(50) = N'Price ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn3(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

DECLARE @p0 INT = 500, @p1 NVARCHAR(50) = N'Amount ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn4(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

DECLARE @p0 INT = 602, @p1 NVARCHAR(50) = N'Description ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn4(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 130
SELECT TOP (83)
    a.Quantity AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.CreatedDate ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN Sales.Regions AS j0 ON j0.Status = a.Code
    LEFT JOIN hr.Employees AS j1 ON j1.CreatedDate = a.Description
    LEFT JOIN dbo.Invoices AS j2 ON j2.CreatedDate = a.Amount
    LEFT JOIN dbo.Shipments AS j3 ON j3.Description = a.Status
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.Status = a.Status)
GROUP BY a.Price, a.Name
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Id, x.Code, DENSE_RANK() OVER (PARTITION BY x.CreatedDate ORDER BY x.CreatedDate) AS dr
    FROM Sales.SalesPeople x
), agg AS (
    SELECT b.Amount, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Quantity
)
SELECT g.*, t.Amount FROM agg g JOIN dbo.Customers t ON t.Total = g.Status WHERE g.maxdr > 1;

CREATE TABLE #tmp132 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp132 (Id, Name, Amount) SELECT o.CreatedDate, o.Id, o.CreatedDate FROM dbo.Categories o;
ALTER TABLE #tmp132 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res132 FROM #tmp132 t WHERE t.Amount > 0;
DROP TABLE #tmp132;

CREATE OR ALTER PROCEDURE dbo.usp_Gen133
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM Sales.Regions c WHERE c.Status = @CustomerId AND c.Total >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 134
SELECT TOP (89)
    a.Name AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Id ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    INNER JOIN dbo.Categories AS j0 ON j0.Total = a.Code
    LEFT JOIN hr.Employees AS j1 ON j1.CreatedDate = a.Status
    INNER JOIN hr.Employees AS j2 ON j2.Status = a.Description
    LEFT JOIN hr.Employees AS j3 ON j3.CreatedDate = a.Code
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 134 */
GROUP BY a.Status, a.Id
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

MERGE Sales.SalesPeople AS tgt
USING (SELECT s.Id, s.Price FROM dbo.Shipments s) AS src ON tgt.Status = src.Quantity
WHEN MATCHED THEN UPDATE SET tgt.Id = src.Code
WHEN NOT MATCHED BY TARGET THEN INSERT (Description, Total) VALUES (src.Name, src.Amount)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 136
SELECT TOP (71)
    a.Name AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Name ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    INNER JOIN Sales.Regions AS j0 ON j0.Status = a.Id
    INNER JOIN dbo.Invoices AS j1 ON j1.Amount = a.Code
    LEFT JOIN dbo.Customers AS j2 ON j2.Name = a.Id
    LEFT JOIN hr.Employees AS j3 ON j3.Quantity = a.Amount
WHERE a.Code IN (SELECT s.CreatedDate FROM dbo.Categories s WHERE s.Description > @p4)
GROUP BY a.CreatedDate, a.Code
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

-- report query 137
SELECT TOP (99)
    a.Price AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Amount ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    INNER JOIN dbo.Orders AS j0 ON j0.CreatedDate = a.Id
    INNER JOIN hr.Employees AS j1 ON j1.Id = a.Status
    INNER JOIN dbo.Orders AS j2 ON j2.Description = a.Description
    LEFT JOIN dbo.Shipments AS j3 ON j3.CreatedDate = a.Name
WHERE a.Id BETWEEN '2020-01-01' AND '2024-12-31' /* range 137 */
GROUP BY a.Description, a.Name
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

MERGE dbo.Orders AS tgt
USING (SELECT s.Amount, s.Amount FROM Sales.SalesPeople s) AS src ON tgt.Amount = src.Code
WHEN MATCHED THEN UPDATE SET tgt.Name = src.Price
WHEN NOT MATCHED BY TARGET THEN INSERT (Total, Total) VALUES (src.CreatedDate, src.Name)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

UPDATE o SET o.Status = o.Quantity * 1.1, o.Price = 'upd''d'
FROM dbo.OrderLines o INNER JOIN dbo.Orders p ON p.Description = o.Id
WHERE p.Status IS NOT NULL; -- line comment 139

UPDATE o SET o.Id = o.Description * 1.1, o.Amount = 'upd''d'
FROM Sales.SalesPeople o INNER JOIN hr.Employees p ON p.Amount = o.Price
WHERE p.Name IS NOT NULL; -- line comment 140

-- report query 141
SELECT TOP (81)
    a.Quantity AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Id ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Products AS j0 ON j0.Description = a.CreatedDate AND j0.Status <> 'X'
    INNER JOIN dbo.Orders AS j1 ON j1.Status = a.Status
    LEFT JOIN hr.Employees AS j2 ON j2.CreatedDate = a.Code AND j2.Status <> 'X'
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 141 */
GROUP BY a.Description, a.Description
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

-- report query 142
SELECT TOP (10)
    a.Code AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Price ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN dbo.Customers AS j0 ON j0.Status = a.Amount
    LEFT JOIN dbo.Products AS j1 ON j1.Quantity = a.Code AND j1.Status <> 'X'
    LEFT JOIN dbo.Invoices AS j2 ON j2.Code = a.Status
    INNER JOIN Sales.SalesPeople AS j3 ON j3.Description = a.Code AND j3.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM hr.Employees e WHERE e.CreatedDate = a.Status)
GROUP BY a.Code, a.Price
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

GO
UPDATE o SET o.Status = o.CreatedDate * 1.1, o.Code = 'upd''d'
FROM dbo.Products o INNER JOIN dbo.Categories p ON p.Price = o.Code
WHERE p.Total IS NOT NULL; -- line comment 143

-- report query 144
SELECT TOP (19)
    a.Id AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.CreatedDate ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    INNER JOIN Sales.Regions AS j0 ON j0.CreatedDate = a.Quantity
    LEFT JOIN dbo.Products AS j1 ON j1.Total = a.CreatedDate
    INNER JOIN Sales.Regions AS j2 ON j2.Price = a.Id AND j2.Status <> 'X'
    LEFT JOIN dbo.Products AS j3 ON j3.Name = a.Code
    LEFT JOIN dbo.Categories AS j4 ON j4.Status = a.Total
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 144 */
GROUP BY a.Price, a.Quantity
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

DELETE d FROM dbo.Orders d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Products k WHERE k.Code = d.Amount);

-- report query 146
SELECT TOP (27)
    a.Id AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.CreatedDate ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN hr.Employees AS j0 ON j0.Id = a.Quantity
    INNER JOIN dbo.Invoices AS j1 ON j1.Description = a.Status
    LEFT JOIN hr.Employees AS j2 ON j2.Description = a.Total AND j2.Status <> 'X'
    LEFT JOIN Sales.Regions AS j3 ON j3.Status = a.Name
    LEFT JOIN dbo.Invoices AS j4 ON j4.CreatedDate = a.Status
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 146 */
GROUP BY a.Total, a.Amount
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

-- report query 147
SELECT TOP (26)
    a.Name AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Code ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Status = a.Code
    INNER JOIN Sales.Regions AS j1 ON j1.CreatedDate = a.Code
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 147 */
GROUP BY a.Total, a.Code
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp148 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp148 (Id, Name, Amount) SELECT o.Description, o.Status, o.Description FROM hr.Employees o;
ALTER TABLE #tmp148 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res148 FROM #tmp148 t WHERE t.Amount > 0;
DROP TABLE #tmp148;

-- report query 149
SELECT TOP (85)
    a.Status AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Status ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.Quantity = a.CreatedDate
    LEFT JOIN dbo.Invoices AS j1 ON j1.Name = a.Description
    LEFT JOIN dbo.OrderLines AS j2 ON j2.CreatedDate = a.Quantity
    INNER JOIN Sales.SalesPeople AS j3 ON j3.Status = a.Quantity
WHERE EXISTS (SELECT 1 FROM dbo.Orders e WHERE e.Price = a.Price)
GROUP BY a.Total, a.Quantity
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

-- report query 150
SELECT TOP (43)
    a.Code AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Description ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.Orders AS j0 ON j0.CreatedDate = a.Quantity AND j0.Status <> 'X'
    LEFT JOIN Sales.Regions AS j1 ON j1.Total = a.Status
    LEFT JOIN Sales.Regions AS j2 ON j2.CreatedDate = a.Status AND j2.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.Customers e WHERE e.Name = a.Description)
GROUP BY a.Name, a.Amount
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen151
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Orders c WHERE c.Price = @CustomerId AND c.Description >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 152
SELECT TOP (78)
    a.Quantity AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Total ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    INNER JOIN hr.Employees AS j0 ON j0.Quantity = a.Code
    LEFT JOIN dbo.Orders AS j1 ON j1.Status = a.Total AND j1.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.Total = a.Description)
GROUP BY a.Total, a.Description
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp153 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp153 (Id, Name, Amount) SELECT o.Status, o.Status, o.Amount FROM dbo.Shipments o;
ALTER TABLE #tmp153 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res153 FROM #tmp153 t WHERE t.Amount > 0;
DROP TABLE #tmp153;

-- report query 154
SELECT TOP (98)
    a.Code AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Code ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN hr.Employees AS j0 ON j0.Quantity = a.Amount
    INNER JOIN Sales.SalesPeople AS j1 ON j1.CreatedDate = a.Status AND j1.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j2 ON j2.CreatedDate = a.Quantity
    INNER JOIN dbo.Shipments AS j3 ON j3.Amount = a.CreatedDate
    LEFT JOIN dbo.Products AS j4 ON j4.Status = a.Code
WHERE a.CreatedDate BETWEEN '2020-01-01' AND '2024-12-31' /* range 154 */
GROUP BY a.Total, a.Amount
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

-- report query 155
SELECT TOP (59)
    a.Id AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Price ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.Amount = a.CreatedDate
    LEFT JOIN dbo.Customers AS j1 ON j1.CreatedDate = a.Status
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.Name = a.Total AND j2.Status <> 'X'
    INNER JOIN dbo.Customers AS j3 ON j3.Quantity = a.Quantity
    INNER JOIN Sales.SalesPeople AS j4 ON j4.Status = a.Price
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 155 */
GROUP BY a.Name, a.Status
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

GO
-- report query 156
SELECT TOP (70)
    a.Status AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Price ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Amount = a.Price
    INNER JOIN dbo.Orders AS j1 ON j1.Description = a.Total
    INNER JOIN dbo.Invoices AS j2 ON j2.Code = a.Price
WHERE a.Amount IN (SELECT s.Description FROM dbo.Orders s WHERE s.Amount > @p2)
GROUP BY a.CreatedDate, a.Quantity
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Amount, x.Amount, DENSE_RANK() OVER (PARTITION BY x.Status ORDER BY x.Quantity) AS dr
    FROM dbo.Customers x
), agg AS (
    SELECT b.Price, MAX(b.dr) AS maxdr FROM base b GROUP BY b.CreatedDate
)
SELECT g.*, t.Code FROM agg g JOIN dbo.OrderLines t ON t.Description = g.Name WHERE g.maxdr > 1;

-- report query 158
SELECT TOP (15)
    a.Id AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.CreatedDate ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.Amount = a.Amount AND j0.Status <> 'X'
    INNER JOIN dbo.Invoices AS j1 ON j1.CreatedDate = a.Description
    LEFT JOIN dbo.Products AS j2 ON j2.Quantity = a.Quantity
    INNER JOIN Sales.SalesPeople AS j3 ON j3.Code = a.Amount
WHERE EXISTS (SELECT 1 FROM Sales.Regions e WHERE e.Quantity = a.Id)
GROUP BY a.Quantity, a.Total
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

-- report query 159
SELECT TOP (86)
    a.Quantity AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Amount ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.Id = a.Total
    INNER JOIN dbo.Invoices AS j1 ON j1.Id = a.Name
    INNER JOIN dbo.Products AS j2 ON j2.CreatedDate = a.Id
    LEFT JOIN dbo.Shipments AS j3 ON j3.Code = a.Name AND j3.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j4 ON j4.Name = a.Name
WHERE a.CreatedDate IN (SELECT s.Code FROM hr.Employees s WHERE s.Quantity > @p1)
GROUP BY a.Description, a.Amount
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 811, @p1 NVARCHAR(50) = N'Code ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn0(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

MERGE hr.Employees AS tgt
USING (SELECT s.Total, s.Status FROM dbo.Customers s) AS src ON tgt.Quantity = src.Name
WHEN MATCHED THEN UPDATE SET tgt.Status = src.Description
WHEN NOT MATCHED BY TARGET THEN INSERT (Description, Price) VALUES (src.Description, src.Status)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

CREATE OR ALTER PROCEDURE dbo.usp_Gen162
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM Sales.SalesPeople c WHERE c.Code = @CustomerId AND c.Price >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

UPDATE o SET o.Amount = o.Amount * 1.1, o.Total = 'upd''d'
FROM dbo.Products o INNER JOIN dbo.Orders p ON p.Total = o.Quantity
WHERE p.CreatedDate IS NOT NULL; -- line comment 163

DECLARE @p0 INT = 905, @p1 NVARCHAR(50) = N'Status ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn2(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 165
SELECT TOP (57)
    a.Amount AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Amount ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Code = a.Amount AND j0.Status <> 'X'
    LEFT JOIN dbo.Products AS j1 ON j1.Name = a.Price
    LEFT JOIN dbo.Orders AS j2 ON j2.Quantity = a.Quantity
    LEFT JOIN Sales.Regions AS j3 ON j3.Price = a.Code
    LEFT JOIN dbo.Shipments AS j4 ON j4.Total = a.CreatedDate
WHERE a.Code BETWEEN '2020-01-01' AND '2024-12-31' /* range 165 */
GROUP BY a.Code, a.Name
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 401, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn8(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 167
SELECT TOP (69)
    a.CreatedDate AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Status ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.CreatedDate = a.Id
    INNER JOIN dbo.Products AS j1 ON j1.Amount = a.Amount AND j1.Status <> 'X'
    INNER JOIN dbo.Invoices AS j2 ON j2.Code = a.Status
    LEFT JOIN dbo.Categories AS j3 ON j3.Description = a.Quantity
    LEFT JOIN hr.Employees AS j4 ON j4.Id = a.Status AND j4.Status <> 'X'
WHERE a.Price BETWEEN '2020-01-01' AND '2024-12-31' /* range 167 */
GROUP BY a.Price, a.Description
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen168
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Shipments c WHERE c.Id = @CustomerId AND c.Description >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 169
SELECT TOP (69)
    a.Quantity AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Price ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Code = a.CreatedDate
    LEFT JOIN dbo.Customers AS j1 ON j1.Quantity = a.Price
    INNER JOIN hr.Employees AS j2 ON j2.Id = a.Name
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.Name = a.Price)
GROUP BY a.Amount, a.Total
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

GO
-- ------------------------------------------------
-- section 170: maintenance notes
/* block comment 170
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 170 done; it''s fine';

-- report query 171
SELECT TOP (88)
    a.Status AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Price ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    INNER JOIN dbo.Orders AS j0 ON j0.Code = a.Quantity
    INNER JOIN dbo.Customers AS j1 ON j1.Code = a.Total AND j1.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j2 ON j2.Status = a.Quantity
WHERE a.CreatedDate IN (SELECT s.Description FROM dbo.Categories s WHERE s.Quantity > @p0)
GROUP BY a.Code, a.Price
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Quantity = o.Name * 1.1, o.Name = 'upd''d'
FROM dbo.Categories o INNER JOIN dbo.Orders p ON p.CreatedDate = o.Amount
WHERE p.Id IS NOT NULL; -- line comment 172

-- report query 173
SELECT TOP (82)
    a.Description AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Amount ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.Name = a.Status
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Name = a.Name
    LEFT JOIN dbo.Products AS j2 ON j2.Name = a.Quantity
WHERE a.CreatedDate IN (SELECT s.Description FROM dbo.OrderLines s WHERE s.Price > @p3)
GROUP BY a.Id, a.Total
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

-- report query 174
SELECT TOP (45)
    a.Description AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Code ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN hr.Employees AS j0 ON j0.Price = a.Name
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Quantity = a.Code AND j1.Status <> 'X'
    LEFT JOIN Sales.Regions AS j2 ON j2.Total = a.Description
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 174 */
GROUP BY a.Name, a.Quantity
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

-- report query 175
SELECT TOP (47)
    a.Quantity AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Amount ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.Amount = a.Code AND j0.Status <> 'X'
    INNER JOIN hr.Employees AS j1 ON j1.Id = a.Amount AND j1.Status <> 'X'
    INNER JOIN dbo.Categories AS j2 ON j2.Id = a.Description
    INNER JOIN dbo.Categories AS j3 ON j3.Code = a.Amount
    LEFT JOIN dbo.Orders AS j4 ON j4.CreatedDate = a.Code
WHERE a.CreatedDate BETWEEN '2020-01-01' AND '2024-12-31' /* range 175 */
GROUP BY a.Total, a.Quantity
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 176
SELECT TOP (96)
    a.Name AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Status ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Description = a.Code
    LEFT JOIN Sales.Regions AS j1 ON j1.Amount = a.Name AND j1.Status <> 'X'
    INNER JOIN hr.Employees AS j2 ON j2.Total = a.Total AND j2.Status <> 'X'
    INNER JOIN dbo.Customers AS j3 ON j3.Code = a.Id AND j3.Status <> 'X'
    INNER JOIN Sales.SalesPeople AS j4 ON j4.Quantity = a.Price AND j4.Status <> 'X'
WHERE a.Code BETWEEN '2020-01-01' AND '2024-12-31' /* range 176 */
GROUP BY a.Id, a.Total
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- ------------------------------------------------
-- section 177: maintenance notes
/* block comment 177
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 177 done; it''s fine';

-- report query 178
SELECT TOP (87)
    a.Total AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Status ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.CreatedDate = a.Quantity
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Price = a.Description
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.CreatedDate = a.Quantity
    INNER JOIN dbo.Orders AS j3 ON j3.Quantity = a.Price
    LEFT JOIN dbo.Invoices AS j4 ON j4.CreatedDate = a.Status
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 178 */
GROUP BY a.Id, a.Name
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Id, x.Price, DENSE_RANK() OVER (PARTITION BY x.Name ORDER BY x.Total) AS dr
    FROM dbo.Shipments x
), agg AS (
    SELECT b.Code, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Name
)
SELECT g.*, t.Total FROM agg g JOIN dbo.Shipments t ON t.Description = g.Name WHERE g.maxdr > 1;

-- report query 180
SELECT TOP (52)
    a.CreatedDate AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Id ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    INNER JOIN Sales.SalesPeople AS j0 ON j0.Id = a.Name
    LEFT JOIN hr.Employees AS j1 ON j1.Price = a.Price
WHERE EXISTS (SELECT 1 FROM dbo.OrderLines e WHERE e.Quantity = a.Name)
GROUP BY a.Amount, a.Code
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 802, @p1 NVARCHAR(50) = N'Total ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn6(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE OR ALTER PROCEDURE dbo.usp_Gen182
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Orders c WHERE c.Id = @CustomerId AND c.Price >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

GO
;WITH base AS (
    SELECT x.CreatedDate, x.Name, DENSE_RANK() OVER (PARTITION BY x.Code ORDER BY x.Amount) AS dr
    FROM dbo.OrderLines x
), agg AS (
    SELECT b.Amount, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Id
)
SELECT g.*, t.Id FROM agg g JOIN Sales.Regions t ON t.Quantity = g.Status WHERE g.maxdr > 1;

-- report query 184
SELECT TOP (22)
    a.Status AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Id ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    INNER JOIN Sales.SalesPeople AS j0 ON j0.Description = a.CreatedDate
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Total = a.Name
    LEFT JOIN dbo.Categories AS j2 ON j2.Total = a.Name AND j2.Status <> 'X'
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 184 */
GROUP BY a.Quantity, a.Description
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 837, @p1 NVARCHAR(50) = N'Amount ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn2(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE TABLE #tmp186 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp186 (Id, Name, Amount) SELECT o.Status, o.Name, o.Price FROM dbo.Categories o;
ALTER TABLE #tmp186 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res186 FROM #tmp186 t WHERE t.Amount > 0;
DROP TABLE #tmp186;

-- report query 187
SELECT TOP (38)
    a.Id AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.CreatedDate ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.Code = a.Name
    INNER JOIN dbo.Invoices AS j1 ON j1.Code = a.Code
    LEFT JOIN Sales.Regions AS j2 ON j2.Status = a.Description AND j2.Status <> 'X'
WHERE a.Total IN (SELECT s.Id FROM Sales.Regions s WHERE s.Code > @p3)
GROUP BY a.Amount, a.Quantity
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

-- ------------------------------------------------
-- section 188: maintenance notes
/* block comment 188
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 188 done; it''s fine';

CREATE OR ALTER PROCEDURE dbo.usp_Gen189
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Products c WHERE c.Name = @CustomerId AND c.Name >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- ------------------------------------------------
-- section 190: maintenance notes
/* block comment 190
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 190 done; it''s fine';

CREATE OR ALTER PROCEDURE dbo.usp_Gen191
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Invoices c WHERE c.Status = @CustomerId AND c.Price >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 192
SELECT TOP (50)
    a.CreatedDate AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Status ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.Amount = a.CreatedDate
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.Price = a.Amount AND j1.Status <> 'X'
WHERE a.Code BETWEEN '2020-01-01' AND '2024-12-31' /* range 192 */
GROUP BY a.CreatedDate, a.Quantity
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen193
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM hr.Employees c WHERE c.Amount = @CustomerId AND c.Description >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- ------------------------------------------------
-- section 194: maintenance notes
/* block comment 194
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 194 done; it''s fine';

DECLARE @p0 INT = 296, @p1 NVARCHAR(50) = N'Name ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn8(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 196
SELECT TOP (10)
    a.Amount AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Total ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    LEFT JOIN dbo.Customers AS j0 ON j0.Id = a.Name
    LEFT JOIN dbo.Orders AS j1 ON j1.Id = a.Name
WHERE a.Status BETWEEN '2020-01-01' AND '2024-12-31' /* range 196 */
GROUP BY a.Name, a.Code
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

GO
-- report query 197
SELECT TOP (79)
    a.Amount AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Code ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.Status = a.Amount
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Status = a.Description
    LEFT JOIN dbo.Categories AS j2 ON j2.Price = a.Status AND j2.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j3 ON j3.Quantity = a.Status AND j3.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j4 ON j4.Quantity = a.Price AND j4.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM Sales.SalesPeople e WHERE e.Code = a.Code)
GROUP BY a.Name, a.Status
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

MERGE dbo.Categories AS tgt
USING (SELECT s.Price, s.Id FROM dbo.Orders s) AS src ON tgt.Total = src.Name
WHEN MATCHED THEN UPDATE SET tgt.Total = src.Amount
WHEN NOT MATCHED BY TARGET THEN INSERT (Code, CreatedDate) VALUES (src.Price, src.Price)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

CREATE OR ALTER PROCEDURE dbo.usp_Gen199
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Shipments c WHERE c.Amount = @CustomerId AND c.Amount >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

DELETE d FROM dbo.Shipments d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Shipments k WHERE k.Id = d.Total);

;WITH base AS (
    SELECT x.Description, x.Quantity, DENSE_RANK() OVER (PARTITION BY x.Status ORDER BY x.CreatedDate) AS dr
    FROM Sales.Regions x
), agg AS (
    SELECT b.Description, MAX(b.dr) AS maxdr FROM base b GROUP BY b.CreatedDate
)
SELECT g.*, t.Price FROM agg g JOIN dbo.Invoices t ON t.Price = g.Status WHERE g.maxdr > 1;

CREATE OR ALTER PROCEDURE dbo.usp_Gen202
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Customers c WHERE c.Id = @CustomerId AND c.Code >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 203
SELECT TOP (44)
    a.Code AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Total ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    LEFT JOIN hr.Employees AS j0 ON j0.Price = a.Quantity
    INNER JOIN dbo.Categories AS j1 ON j1.Description = a.Id
    LEFT JOIN dbo.Products AS j2 ON j2.Name = a.Total
WHERE a.Quantity IN (SELECT s.Price FROM dbo.OrderLines s WHERE s.Total > @p2)
GROUP BY a.Id, a.Name
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

-- report query 204
SELECT TOP (71)
    a.Status AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Price ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    LEFT JOIN dbo.Products AS j0 ON j0.Total = a.Quantity
    INNER JOIN dbo.Products AS j1 ON j1.Id = a.Status
    LEFT JOIN dbo.Invoices AS j2 ON j2.Code = a.Code AND j2.Status <> 'X'
    LEFT JOIN dbo.Categories AS j3 ON j3.Status = a.Id
    INNER JOIN dbo.Categories AS j4 ON j4.Code = a.Code
WHERE a.Description BETWEEN '2020-01-01' AND '2024-12-31' /* range 204 */
GROUP BY a.CreatedDate, a.Total
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp205 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp205 (Id, Name, Amount) SELECT o.Code, o.Id, o.Status FROM hr.Employees o;
ALTER TABLE #tmp205 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res205 FROM #tmp205 t WHERE t.Amount > 0;
DROP TABLE #tmp205;

-- report query 206
SELECT TOP (41)
    a.CreatedDate AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.CreatedDate ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.Total = a.Total
    LEFT JOIN dbo.Categories AS j1 ON j1.Amount = a.Name AND j1.Status <> 'X'
    INNER JOIN dbo.Shipments AS j2 ON j2.Description = a.Amount AND j2.Status <> 'X'
    LEFT JOIN dbo.Customers AS j3 ON j3.Description = a.Amount AND j3.Status <> 'X'
    LEFT JOIN Sales.SalesPeople AS j4 ON j4.Code = a.Code
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 206 */
GROUP BY a.Amount, a.Name
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp207 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp207 (Id, Name, Amount) SELECT o.Price, o.Description, o.Total FROM dbo.Invoices o;
ALTER TABLE #tmp207 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res207 FROM #tmp207 t WHERE t.Amount > 0;
DROP TABLE #tmp207;

-- ------------------------------------------------
-- section 208: maintenance notes
/* block comment 208
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 208 done; it''s fine';

CREATE OR ALTER PROCEDURE dbo.usp_Gen209
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM hr.Employees c WHERE c.Status = @CustomerId AND c.CreatedDate >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

GO
MERGE dbo.Customers AS tgt
USING (SELECT s.CreatedDate, s.Name FROM Sales.Regions s) AS src ON tgt.Id = src.Status
WHEN MATCHED THEN UPDATE SET tgt.Total = src.Id
WHEN NOT MATCHED BY TARGET THEN INSERT (Id, Amount) VALUES (src.Status, src.Price)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 211
SELECT TOP (56)
    a.Code AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Status ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.Code = a.Description
    INNER JOIN dbo.Products AS j1 ON j1.Id = a.Quantity AND j1.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j2 ON j2.Status = a.CreatedDate
WHERE EXISTS (SELECT 1 FROM Sales.Regions e WHERE e.Price = a.CreatedDate)
GROUP BY a.CreatedDate, a.Status
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

-- report query 212
SELECT TOP (96)
    a.CreatedDate AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.CreatedDate ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.Code = a.CreatedDate
    LEFT JOIN dbo.Categories AS j1 ON j1.Name = a.Name AND j1.Status <> 'X'
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.Description = a.Id
    INNER JOIN Sales.Regions AS j3 ON j3.Price = a.Status AND j3.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j4 ON j4.Price = a.Description AND j4.Status <> 'X'
WHERE a.Code IN (SELECT s.Total FROM hr.Employees s WHERE s.Code > @p0)
GROUP BY a.CreatedDate, a.Total
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

-- report query 213
SELECT TOP (45)
    a.Description AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.CreatedDate ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    LEFT JOIN dbo.Customers AS j0 ON j0.CreatedDate = a.Code
    INNER JOIN dbo.OrderLines AS j1 ON j1.Code = a.Id
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.Total = a.Price
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 213 */
GROUP BY a.Name, a.Total
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

-- report query 214
SELECT TOP (29)
    a.Quantity AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Code ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN Sales.Regions AS j0 ON j0.Id = a.Price
    LEFT JOIN Sales.Regions AS j1 ON j1.Total = a.Status AND j1.Status <> 'X'
    INNER JOIN Sales.Regions AS j2 ON j2.Code = a.Amount
WHERE a.Description IN (SELECT s.Code FROM dbo.Orders s WHERE s.Total > @p2)
GROUP BY a.Name, a.Price
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

-- report query 215
SELECT TOP (89)
    a.Price AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Total ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.Name = a.Quantity
    LEFT JOIN dbo.Invoices AS j1 ON j1.Total = a.Code
    LEFT JOIN dbo.OrderLines AS j2 ON j2.Amount = a.Code
    INNER JOIN dbo.Invoices AS j3 ON j3.Amount = a.Amount
    INNER JOIN dbo.Orders AS j4 ON j4.Id = a.Description AND j4.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.Id = a.Description)
GROUP BY a.Quantity, a.Code
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 216
SELECT TOP (34)
    a.Name AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Code ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.Total = a.Amount
    LEFT JOIN dbo.Customers AS j1 ON j1.Name = a.Total AND j1.Status <> 'X'
    INNER JOIN dbo.Invoices AS j2 ON j2.Id = a.Price AND j2.Status <> 'X'
    INNER JOIN dbo.Products AS j3 ON j3.Name = a.Amount AND j3.Status <> 'X'
    LEFT JOIN Sales.SalesPeople AS j4 ON j4.Name = a.CreatedDate
WHERE EXISTS (SELECT 1 FROM dbo.Categories e WHERE e.Quantity = a.Amount)
GROUP BY a.Price, a.Code
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

-- report query 217
SELECT TOP (78)
    a.Code AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Id ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    INNER JOIN dbo.Products AS j0 ON j0.Code = a.Status AND j0.Status <> 'X'
    LEFT JOIN dbo.Customers AS j1 ON j1.Quantity = a.Amount AND j1.Status <> 'X'
WHERE a.Quantity IN (SELECT s.Id FROM Sales.SalesPeople s WHERE s.Amount > @p1)
GROUP BY a.Quantity, a.Price
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen218
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Orders c WHERE c.Quantity = @CustomerId AND c.Code >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

UPDATE o SET o.Name = o.Total * 1.1, o.Status = 'upd''d'
FROM dbo.Customers o INNER JOIN hr.Employees p ON p.Name = o.Price
WHERE p.Name IS NOT NULL; -- line comment 219

-- report query 220
SELECT TOP (74)
    a.Id AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Id ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    LEFT JOIN hr.Employees AS j0 ON j0.Price = a.Price
    LEFT JOIN Sales.Regions AS j1 ON j1.Status = a.Id AND j1.Status <> 'X'
    INNER JOIN dbo.Customers AS j2 ON j2.CreatedDate = a.Price
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 220 */
GROUP BY a.Price, a.Status
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

GO
CREATE TABLE #tmp221 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp221 (Id, Name, Amount) SELECT o.Status, o.Price, o.CreatedDate FROM dbo.Products o;
ALTER TABLE #tmp221 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res221 FROM #tmp221 t WHERE t.Amount > 0;
DROP TABLE #tmp221;

DECLARE @p0 INT = 942, @p1 NVARCHAR(50) = N'Name ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn7(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE OR ALTER PROCEDURE dbo.usp_Gen223
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Invoices c WHERE c.Id = @CustomerId AND c.Id >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE TABLE #tmp224 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp224 (Id, Name, Amount) SELECT o.Amount, o.Status, o.Amount FROM hr.Employees o;
ALTER TABLE #tmp224 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res224 FROM #tmp224 t WHERE t.Amount > 0;
DROP TABLE #tmp224;

CREATE OR ALTER PROCEDURE dbo.usp_Gen225
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Invoices c WHERE c.Amount = @CustomerId AND c.Price >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

DELETE d FROM dbo.Customers d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Customers k WHERE k.Amount = d.Name);

-- report query 227
SELECT TOP (72)
    a.Quantity AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Quantity ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.Amount = a.Quantity
    INNER JOIN Sales.Regions AS j1 ON j1.Price = a.Name
    INNER JOIN dbo.Customers AS j2 ON j2.Code = a.Amount
    INNER JOIN dbo.Invoices AS j3 ON j3.Quantity = a.Description
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 227 */
GROUP BY a.Total, a.Name
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

-- report query 228
SELECT TOP (93)
    a.Amount AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Description ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Code = a.Total
    LEFT JOIN dbo.Invoices AS j1 ON j1.Quantity = a.Name
    INNER JOIN dbo.Invoices AS j2 ON j2.Price = a.Id
    INNER JOIN Sales.SalesPeople AS j3 ON j3.Code = a.Price
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 228 */
GROUP BY a.Total, a.CreatedDate
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Amount = o.Description * 1.1, o.Code = 'upd''d'
FROM dbo.Products o INNER JOIN dbo.Customers p ON p.CreatedDate = o.Amount
WHERE p.Total IS NOT NULL; -- line comment 229

CREATE OR ALTER PROCEDURE dbo.usp_Gen230
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Customers c WHERE c.Total = @CustomerId AND c.Name >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 231
SELECT TOP (32)
    a.Quantity AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Id ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.Amount = a.Status
    INNER JOIN dbo.Shipments AS j1 ON j1.Status = a.Quantity
    LEFT JOIN dbo.Customers AS j2 ON j2.Status = a.Price AND j2.Status <> 'X'
    INNER JOIN dbo.Orders AS j3 ON j3.Status = a.Quantity
    INNER JOIN dbo.Shipments AS j4 ON j4.Name = a.Name
WHERE a.Name IN (SELECT s.Total FROM dbo.Products s WHERE s.Status > @p0)
GROUP BY a.Code, a.Id
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 319, @p1 NVARCHAR(50) = N'Status ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn2(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

DELETE d FROM dbo.Orders d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Categories k WHERE k.Amount = d.Id);

-- report query 234
SELECT TOP (85)
    a.Id AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Status ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Amount = a.Amount
    INNER JOIN dbo.Shipments AS j1 ON j1.Price = a.Name AND j1.Status <> 'X'
    INNER JOIN dbo.Shipments AS j2 ON j2.CreatedDate = a.Amount AND j2.Status <> 'X'
WHERE a.Amount IN (SELECT s.Name FROM dbo.Customers s WHERE s.Description > @p2)
GROUP BY a.Status, a.Quantity
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

-- report query 235
SELECT TOP (87)
    a.Status AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Quantity ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    INNER JOIN dbo.Customers AS j0 ON j0.Price = a.CreatedDate AND j0.Status <> 'X'
    LEFT JOIN dbo.Categories AS j1 ON j1.Code = a.Status
    LEFT JOIN Sales.Regions AS j2 ON j2.Code = a.Total
    LEFT JOIN dbo.Invoices AS j3 ON j3.Quantity = a.Id AND j3.Status <> 'X'
    INNER JOIN dbo.Categories AS j4 ON j4.Total = a.Code AND j4.Status <> 'X'
WHERE a.Price IN (SELECT s.Amount FROM dbo.Customers s WHERE s.Price > @p4)
GROUP BY a.Amount, a.Description
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

GO
-- report query 236
SELECT TOP (48)
    a.Name AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Total ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    LEFT JOIN Sales.Regions AS j0 ON j0.Name = a.Status
    LEFT JOIN dbo.Invoices AS j1 ON j1.Quantity = a.Quantity
    INNER JOIN Sales.Regions AS j2 ON j2.Name = a.Quantity
    LEFT JOIN Sales.SalesPeople AS j3 ON j3.Price = a.Amount AND j3.Status <> 'X'
    LEFT JOIN dbo.Products AS j4 ON j4.Id = a.Total
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 236 */
GROUP BY a.Description, a.Quantity
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Code = o.Total * 1.1, o.Quantity = 'upd''d'
FROM dbo.Products o INNER JOIN dbo.Shipments p ON p.Price = o.Price
WHERE p.Total IS NOT NULL; -- line comment 237

DELETE d FROM dbo.Orders d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Categories k WHERE k.Id = d.Id);

CREATE TABLE #tmp239 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp239 (Id, Name, Amount) SELECT o.Total, o.Amount, o.CreatedDate FROM dbo.Orders o;
ALTER TABLE #tmp239 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res239 FROM #tmp239 t WHERE t.Amount > 0;
DROP TABLE #tmp239;

-- report query 240
SELECT TOP (32)
    a.Amount AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Total ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    INNER JOIN dbo.Customers AS j0 ON j0.CreatedDate = a.Description
    INNER JOIN dbo.Customers AS j1 ON j1.Amount = a.Id AND j1.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j2 ON j2.Description = a.Status
WHERE a.Code IN (SELECT s.Total FROM dbo.Orders s WHERE s.Amount > @p2)
GROUP BY a.Name, a.Description
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.CreatedDate, x.CreatedDate, DENSE_RANK() OVER (PARTITION BY x.Description ORDER BY x.Price) AS dr
    FROM Sales.SalesPeople x
), agg AS (
    SELECT b.Status, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Name
)
SELECT g.*, t.Status FROM agg g JOIN hr.Employees t ON t.Price = g.Description WHERE g.maxdr > 1;

CREATE OR ALTER PROCEDURE dbo.usp_Gen242
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Products c WHERE c.Quantity = @CustomerId AND c.Code >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 243
SELECT TOP (19)
    a.Status AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Name ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Name = a.Quantity
    LEFT JOIN Sales.Regions AS j1 ON j1.Id = a.Status
    INNER JOIN dbo.OrderLines AS j2 ON j2.Price = a.CreatedDate AND j2.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j3 ON j3.Name = a.Status
    INNER JOIN dbo.Orders AS j4 ON j4.Price = a.Amount
WHERE a.CreatedDate BETWEEN '2020-01-01' AND '2024-12-31' /* range 243 */
GROUP BY a.Status, a.Id
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Name, x.Code, DENSE_RANK() OVER (PARTITION BY x.Id ORDER BY x.Price) AS dr
    FROM dbo.Products x
), agg AS (
    SELECT b.CreatedDate, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Price
)
SELECT g.*, t.Status FROM agg g JOIN dbo.OrderLines t ON t.Code = g.Total WHERE g.maxdr > 1;

CREATE OR ALTER PROCEDURE dbo.usp_Gen245
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM Sales.Regions c WHERE c.Name = @CustomerId AND c.Price >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

UPDATE o SET o.Code = o.CreatedDate * 1.1, o.Amount = 'upd''d'
FROM dbo.Customers o INNER JOIN hr.Employees p ON p.Status = o.Name
WHERE p.Price IS NOT NULL; -- line comment 246

-- report query 247
SELECT TOP (59)
    a.Name AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Total ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN hr.Employees AS j0 ON j0.Id = a.CreatedDate AND j0.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j1 ON j1.Price = a.Description
    LEFT JOIN dbo.Customers AS j2 ON j2.Price = a.Description
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 247 */
GROUP BY a.Total, a.Status
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 248
SELECT TOP (62)
    a.Id AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Total ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.Quantity = a.Total
    LEFT JOIN dbo.Invoices AS j1 ON j1.Price = a.Total
    LEFT JOIN dbo.Orders AS j2 ON j2.Name = a.Price
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 248 */
GROUP BY a.Name, a.Price
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Code = o.Total * 1.1, o.Quantity = 'upd''d'
FROM dbo.Customers o INNER JOIN dbo.Categories p ON p.Status = o.Price
WHERE p.CreatedDate IS NOT NULL; -- line comment 249

GO
MERGE dbo.Products AS tgt
USING (SELECT s.Quantity, s.Description FROM dbo.Invoices s) AS src ON tgt.Description = src.Description
WHEN MATCHED THEN UPDATE SET tgt.Code = src.Id
WHEN NOT MATCHED BY TARGET THEN INSERT (CreatedDate, Id) VALUES (src.CreatedDate, src.Status)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 251
SELECT TOP (87)
    a.Name AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Total ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Status = a.Status AND j0.Status <> 'X'
    LEFT JOIN dbo.Customers AS j1 ON j1.Name = a.Amount
    LEFT JOIN dbo.Invoices AS j2 ON j2.Price = a.Total
    LEFT JOIN Sales.SalesPeople AS j3 ON j3.CreatedDate = a.Status
    LEFT JOIN dbo.Customers AS j4 ON j4.Name = a.Amount
WHERE a.Name IN (SELECT s.Total FROM dbo.Shipments s WHERE s.Name > @p2)
GROUP BY a.Status, a.Name
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 252
SELECT TOP (17)
    a.Id AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Status ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.Id = a.Status AND j0.Status <> 'X'
    LEFT JOIN dbo.Categories AS j1 ON j1.Description = a.Price
    INNER JOIN dbo.Customers AS j2 ON j2.Amount = a.Price AND j2.Status <> 'X'
    INNER JOIN Sales.SalesPeople AS j3 ON j3.Total = a.CreatedDate
WHERE a.CreatedDate BETWEEN '2020-01-01' AND '2024-12-31' /* range 252 */
GROUP BY a.Id, a.Amount
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

-- report query 253
SELECT TOP (37)
    a.CreatedDate AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Status ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.CreatedDate = a.Quantity
    INNER JOIN dbo.OrderLines AS j1 ON j1.Status = a.Status
    INNER JOIN dbo.Categories AS j2 ON j2.CreatedDate = a.Amount
    INNER JOIN dbo.Products AS j3 ON j3.Status = a.Description
WHERE EXISTS (SELECT 1 FROM dbo.Categories e WHERE e.Amount = a.Total)
GROUP BY a.Amount, a.Id
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Code = o.Amount * 1.1, o.Code = 'upd''d'
FROM hr.Employees o INNER JOIN Sales.Regions p ON p.Price = o.Name
WHERE p.Quantity IS NOT NULL; -- line comment 254

CREATE TABLE #tmp255 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp255 (Id, Name, Amount) SELECT o.Amount, o.Status, o.Code FROM Sales.Regions o;
ALTER TABLE #tmp255 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res255 FROM #tmp255 t WHERE t.Amount > 0;
DROP TABLE #tmp255;

-- report query 256
SELECT TOP (48)
    a.Price AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Id ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    INNER JOIN dbo.Products AS j0 ON j0.Status = a.Id AND j0.Status <> 'X'
    LEFT JOIN Sales.Regions AS j1 ON j1.Id = a.Total
    INNER JOIN dbo.Categories AS j2 ON j2.CreatedDate = a.Quantity
    INNER JOIN dbo.Categories AS j3 ON j3.Description = a.CreatedDate
    INNER JOIN dbo.Products AS j4 ON j4.Quantity = a.Status
WHERE EXISTS (SELECT 1 FROM dbo.Customers e WHERE e.Description = a.Quantity)
GROUP BY a.Price, a.Status
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Status, x.Name, DENSE_RANK() OVER (PARTITION BY x.Total ORDER BY x.CreatedDate) AS dr
    FROM dbo.OrderLines x
), agg AS (
    SELECT b.Name, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Name
)
SELECT g.*, t.Description FROM agg g JOIN Sales.Regions t ON t.Amount = g.Price WHERE g.maxdr > 1;

-- report query 258
SELECT TOP (32)
    a.Price AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Description ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.Code = a.Description
    LEFT JOIN dbo.Orders AS j1 ON j1.Quantity = a.Total AND j1.Status <> 'X'
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.Status = a.Id AND j2.Status <> 'X'
    INNER JOIN dbo.Shipments AS j3 ON j3.Total = a.Price AND j3.Status <> 'X'
    INNER JOIN Sales.SalesPeople AS j4 ON j4.Id = a.Description
WHERE a.Status BETWEEN '2020-01-01' AND '2024-12-31' /* range 258 */
GROUP BY a.Total, a.Id
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 259
SELECT TOP (80)
    a.Price AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.CreatedDate ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.Price = a.Amount
    LEFT JOIN Sales.Regions AS j1 ON j1.Status = a.Quantity AND j1.Status <> 'X'
    LEFT JOIN dbo.Orders AS j2 ON j2.Name = a.Status
WHERE a.Price BETWEEN '2020-01-01' AND '2024-12-31' /* range 259 */
GROUP BY a.Description, a.Price
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 260
SELECT TOP (16)
    a.Name AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Quantity ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    INNER JOIN dbo.Products AS j0 ON j0.CreatedDate = a.Description AND j0.Status <> 'X'
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Description = a.Quantity
    LEFT JOIN dbo.OrderLines AS j2 ON j2.Name = a.Code
WHERE a.Description BETWEEN '2020-01-01' AND '2024-12-31' /* range 260 */
GROUP BY a.Id, a.Amount
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

-- report query 261
SELECT TOP (78)
    a.CreatedDate AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Id ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    INNER JOIN Sales.Regions AS j0 ON j0.CreatedDate = a.Description AND j0.Status <> 'X'
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.Price = a.Code AND j1.Status <> 'X'
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 261 */
GROUP BY a.Code, a.CreatedDate
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

GO
-- ------------------------------------------------
-- section 262: maintenance notes
/* block comment 262
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 262 done; it''s fine';

;WITH base AS (
    SELECT x.Price, x.Id, DENSE_RANK() OVER (PARTITION BY x.Status ORDER BY x.Name) AS dr
    FROM hr.Employees x
), agg AS (
    SELECT b.Description, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Name
)
SELECT g.*, t.Name FROM agg g JOIN dbo.Categories t ON t.Name = g.Total WHERE g.maxdr > 1;

-- report query 264
SELECT TOP (17)
    a.Id AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Total ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Products AS j0 ON j0.Amount = a.Status
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.CreatedDate = a.Id
WHERE EXISTS (SELECT 1 FROM hr.Employees e WHERE e.Total = a.Code)
GROUP BY a.Price, a.Amount
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

MERGE dbo.OrderLines AS tgt
USING (SELECT s.Price, s.Description FROM dbo.Products s) AS src ON tgt.CreatedDate = src.Amount
WHEN MATCHED THEN UPDATE SET tgt.Code = src.Status
WHEN NOT MATCHED BY TARGET THEN INSERT (Id, Code) VALUES (src.Total, src.Total)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

;WITH base AS (
    SELECT x.Name, x.Amount, DENSE_RANK() OVER (PARTITION BY x.Id ORDER BY x.Name) AS dr
    FROM dbo.Products x
), agg AS (
    SELECT b.Name, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Description
)
SELECT g.*, t.Amount FROM agg g JOIN dbo.Categories t ON t.Id = g.CreatedDate WHERE g.maxdr > 1;

-- report query 267
SELECT TOP (35)
    a.Code AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Amount ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Total = a.Quantity AND j0.Status <> 'X'
    LEFT JOIN dbo.Categories AS j1 ON j1.Amount = a.Status
    INNER JOIN dbo.Categories AS j2 ON j2.Code = a.Price AND j2.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM Sales.Regions e WHERE e.CreatedDate = a.Description)
GROUP BY a.Id, a.Id
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Price = o.Description * 1.1, o.Total = 'upd''d'
FROM dbo.Invoices o INNER JOIN dbo.Customers p ON p.Code = o.Name
WHERE p.Id IS NOT NULL; -- line comment 268

DECLARE @p0 INT = 977, @p1 NVARCHAR(50) = N'Id ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn1(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE OR ALTER PROCEDURE dbo.usp_Gen270
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Customers c WHERE c.Total = @CustomerId AND c.Name >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

DELETE d FROM dbo.Invoices d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Orders k WHERE k.CreatedDate = d.Total);

-- report query 272
SELECT TOP (81)
    a.Code AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Name ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN Sales.Regions AS j0 ON j0.CreatedDate = a.Status
    LEFT JOIN dbo.Shipments AS j1 ON j1.CreatedDate = a.Quantity
    INNER JOIN dbo.OrderLines AS j2 ON j2.Price = a.CreatedDate
    INNER JOIN dbo.Products AS j3 ON j3.Amount = a.Id AND j3.Status <> 'X'
WHERE a.CreatedDate IN (SELECT s.Status FROM dbo.Customers s WHERE s.Quantity > @p3)
GROUP BY a.Name, a.Status
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

-- report query 273
SELECT TOP (46)
    a.Quantity AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Price ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.Status = a.Total AND j0.Status <> 'X'
    INNER JOIN dbo.Customers AS j1 ON j1.Total = a.Status AND j1.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j2 ON j2.Description = a.Status
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.Status = a.Total)
GROUP BY a.Quantity, a.Total
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Price, x.CreatedDate, DENSE_RANK() OVER (PARTITION BY x.Code ORDER BY x.Name) AS dr
    FROM Sales.SalesPeople x
), agg AS (
    SELECT b.Status, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Total
)
SELECT g.*, t.Status FROM agg g JOIN dbo.Shipments t ON t.Id = g.Amount WHERE g.maxdr > 1;

-- report query 275
SELECT TOP (36)
    a.Status AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Status ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Status = a.Quantity
    INNER JOIN dbo.Invoices AS j1 ON j1.Price = a.Name
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.CreatedDate = a.Total
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 275 */
GROUP BY a.Id, a.CreatedDate
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

-- report query 276
SELECT TOP (95)
    a.Name AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Total ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Price = a.Description
    INNER JOIN Sales.Regions AS j1 ON j1.Total = a.Amount AND j1.Status <> 'X'
    LEFT JOIN Sales.Regions AS j2 ON j2.Id = a.Price
WHERE EXISTS (SELECT 1 FROM hr.Employees e WHERE e.Total = a.Status)
GROUP BY a.Code, a.Name
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

GO
CREATE TABLE #tmp277 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp277 (Id, Name, Amount) SELECT o.Name, o.Total, o.Code FROM dbo.Customers o;
ALTER TABLE #tmp277 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res277 FROM #tmp277 t WHERE t.Amount > 0;
DROP TABLE #tmp277;

-- report query 278
SELECT TOP (50)
    a.Price AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.CreatedDate ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.Status = a.Code
    LEFT JOIN dbo.Customers AS j1 ON j1.Price = a.CreatedDate AND j1.Status <> 'X'
    LEFT JOIN dbo.Categories AS j2 ON j2.Code = a.Price
    INNER JOIN dbo.Products AS j3 ON j3.Id = a.CreatedDate
    LEFT JOIN dbo.Categories AS j4 ON j4.Price = a.Id AND j4.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.Invoices e WHERE e.Status = a.Status)
GROUP BY a.Quantity, a.Amount
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

-- report query 279
SELECT TOP (33)
    a.Name AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Amount ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Price = a.Description
    INNER JOIN dbo.Customers AS j1 ON j1.Description = a.Name
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 279 */
GROUP BY a.Price, a.Status
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 832, @p1 NVARCHAR(50) = N'Quantity ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn8(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 281
SELECT TOP (15)
    a.Description AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Id ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    INNER JOIN dbo.Products AS j0 ON j0.Total = a.Quantity AND j0.Status <> 'X'
    LEFT JOIN hr.Employees AS j1 ON j1.Status = a.Description
WHERE EXISTS (SELECT 1 FROM dbo.Shipments e WHERE e.Code = a.Name)
GROUP BY a.Name, a.Code
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

DELETE d FROM dbo.Invoices d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Orders k WHERE k.Name = d.Code);

CREATE OR ALTER PROCEDURE dbo.usp_Gen283
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Customers c WHERE c.Code = @CustomerId AND c.Code >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 284
SELECT TOP (44)
    a.Code AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.CreatedDate ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    INNER JOIN hr.Employees AS j0 ON j0.Total = a.Amount AND j0.Status <> 'X'
    INNER JOIN dbo.Categories AS j1 ON j1.Amount = a.Total
WHERE EXISTS (SELECT 1 FROM dbo.Invoices e WHERE e.Description = a.Id)
GROUP BY a.Total, a.CreatedDate
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- ------------------------------------------------
-- section 285: maintenance notes
/* block comment 285
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 285 done; it''s fine';

DECLARE @p0 INT = 366, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn1(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

DELETE d FROM dbo.OrderLines d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Categories k WHERE k.Description = d.Quantity);

UPDATE o SET o.Quantity = o.Quantity * 1.1, o.CreatedDate = 'upd''d'
FROM dbo.Categories o INNER JOIN dbo.Customers p ON p.CreatedDate = o.Description
WHERE p.Price IS NOT NULL; -- line comment 288

UPDATE o SET o.Id = o.Id * 1.1, o.Amount = 'upd''d'
FROM dbo.Invoices o INNER JOIN Sales.SalesPeople p ON p.CreatedDate = o.Amount
WHERE p.Name IS NOT NULL; -- line comment 289

;WITH base AS (
    SELECT x.Amount, x.Price, DENSE_RANK() OVER (PARTITION BY x.Description ORDER BY x.Description) AS dr
    FROM Sales.Regions x
), agg AS (
    SELECT b.Id, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Description
)
SELECT g.*, t.Description FROM agg g JOIN hr.Employees t ON t.Description = g.Total WHERE g.maxdr > 1;

-- ------------------------------------------------
-- section 291: maintenance notes
/* block comment 291
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 291 done; it''s fine';

CREATE TABLE #tmp292 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp292 (Id, Name, Amount) SELECT o.Status, o.Price, o.Total FROM hr.Employees o;
ALTER TABLE #tmp292 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res292 FROM #tmp292 t WHERE t.Amount > 0;
DROP TABLE #tmp292;

-- report query 293
SELECT TOP (69)
    a.Name AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Total ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.Total = a.Total
    INNER JOIN dbo.Customers AS j1 ON j1.CreatedDate = a.Code
    LEFT JOIN hr.Employees AS j2 ON j2.Name = a.CreatedDate
    LEFT JOIN hr.Employees AS j3 ON j3.CreatedDate = a.Quantity AND j3.Status <> 'X'
WHERE a.Status IN (SELECT s.Status FROM Sales.SalesPeople s WHERE s.Amount > @p0)
GROUP BY a.Price, a.CreatedDate
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

GO
-- report query 294
SELECT TOP (79)
    a.Quantity AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.CreatedDate ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Price = a.CreatedDate AND j0.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j1 ON j1.Price = a.Quantity
    LEFT JOIN Sales.Regions AS j2 ON j2.Name = a.Name
WHERE EXISTS (SELECT 1 FROM hr.Employees e WHERE e.Code = a.Quantity)
GROUP BY a.Amount, a.Status
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 295
SELECT TOP (64)
    a.Description AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Total ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.CreatedDate = a.Code AND j0.Status <> 'X'
    LEFT JOIN dbo.Invoices AS j1 ON j1.Code = a.CreatedDate
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.Name = a.Price)
GROUP BY a.Amount, a.Description
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen296
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.OrderLines c WHERE c.Id = @CustomerId AND c.CreatedDate >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE TABLE #tmp297 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp297 (Id, Name, Amount) SELECT o.Code, o.Code, o.Status FROM dbo.Products o;
ALTER TABLE #tmp297 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res297 FROM #tmp297 t WHERE t.Amount > 0;
DROP TABLE #tmp297;

DELETE d FROM Sales.SalesPeople d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Shipments k WHERE k.Quantity = d.Quantity);

DECLARE @p0 INT = 767, @p1 NVARCHAR(50) = N'Amount ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn8(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- ------------------------------------------------
-- section 300: maintenance notes
/* block comment 300
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 300 done; it''s fine';

-- report query 301
SELECT TOP (52)
    a.Quantity AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.CreatedDate ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN Sales.SalesPeople AS j0 ON j0.Quantity = a.Name
    INNER JOIN dbo.Shipments AS j1 ON j1.Name = a.Price
    INNER JOIN Sales.Regions AS j2 ON j2.Name = a.Status
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 301 */
GROUP BY a.Total, a.Amount
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Status, x.Status, DENSE_RANK() OVER (PARTITION BY x.Name ORDER BY x.Name) AS dr
    FROM dbo.Customers x
), agg AS (
    SELECT b.Total, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Quantity
)
SELECT g.*, t.Status FROM agg g JOIN dbo.Invoices t ON t.Status = g.Amount WHERE g.maxdr > 1;

-- report query 303
SELECT TOP (63)
    a.Description AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Quantity ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.Categories AS j0 ON j0.Amount = a.Total AND j0.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j1 ON j1.Id = a.Price
    LEFT JOIN dbo.Orders AS j2 ON j2.Code = a.Amount
    INNER JOIN dbo.Products AS j3 ON j3.Code = a.Quantity
WHERE a.Code BETWEEN '2020-01-01' AND '2024-12-31' /* range 303 */
GROUP BY a.Id, a.Quantity
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

MERGE dbo.Categories AS tgt
USING (SELECT s.Description, s.Code FROM dbo.Customers s) AS src ON tgt.Quantity = src.Status
WHEN MATCHED THEN UPDATE SET tgt.Status = src.Id
WHEN NOT MATCHED BY TARGET THEN INSERT (Price, Code) VALUES (src.Total, src.Amount)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 305
SELECT TOP (24)
    a.Amount AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Status ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    INNER JOIN Sales.Regions AS j0 ON j0.Total = a.Id
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Amount = a.Description
WHERE EXISTS (SELECT 1 FROM dbo.OrderLines e WHERE e.Price = a.Name)
GROUP BY a.Description, a.Quantity
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

-- report query 306
SELECT TOP (35)
    a.Amount AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Amount ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Amount = a.Id
    LEFT JOIN dbo.Orders AS j1 ON j1.Price = a.Quantity AND j1.Status <> 'X'
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.Description = a.Code
    LEFT JOIN dbo.Customers AS j3 ON j3.Status = a.Price
    INNER JOIN dbo.Products AS j4 ON j4.Amount = a.Name
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.Status = a.Description)
GROUP BY a.Price, a.Name
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

MERGE dbo.Customers AS tgt
USING (SELECT s.Status, s.Name FROM dbo.Orders s) AS src ON tgt.Amount = src.Description
WHEN MATCHED THEN UPDATE SET tgt.Description = src.Total
WHEN NOT MATCHED BY TARGET THEN INSERT (Quantity, Id) VALUES (src.Total, src.CreatedDate)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

GO
-- report query 308
SELECT TOP (26)
    a.Price AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Code ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.Amount = a.Price AND j0.Status <> 'X'
    LEFT JOIN dbo.Orders AS j1 ON j1.Price = a.Code
    LEFT JOIN Sales.Regions AS j2 ON j2.Amount = a.Quantity AND j2.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.Customers e WHERE e.Total = a.Amount)
GROUP BY a.Total, a.Id
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

-- report query 309
SELECT TOP (73)
    a.Amount AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Description ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.Amount = a.Price
    LEFT JOIN dbo.Products AS j1 ON j1.Total = a.Description
    LEFT JOIN hr.Employees AS j2 ON j2.Amount = a.CreatedDate AND j2.Status <> 'X'
    LEFT JOIN dbo.Invoices AS j3 ON j3.CreatedDate = a.Total
WHERE a.Name IN (SELECT s.Amount FROM Sales.Regions s WHERE s.Name > @p3)
GROUP BY a.Status, a.Id
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

-- ------------------------------------------------
-- section 310: maintenance notes
/* block comment 310
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 310 done; it''s fine';

UPDATE o SET o.Quantity = o.Price * 1.1, o.Quantity = 'upd''d'
FROM dbo.Categories o INNER JOIN hr.Employees p ON p.Amount = o.CreatedDate
WHERE p.Id IS NOT NULL; -- line comment 311

-- report query 312
SELECT TOP (16)
    a.Code AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.CreatedDate ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    INNER JOIN Sales.Regions AS j0 ON j0.Price = a.Code AND j0.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j1 ON j1.CreatedDate = a.Description
WHERE a.Id BETWEEN '2020-01-01' AND '2024-12-31' /* range 312 */
GROUP BY a.Status, a.Quantity
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Description = o.Status * 1.1, o.Code = 'upd''d'
FROM Sales.Regions o INNER JOIN dbo.OrderLines p ON p.Price = o.Id
WHERE p.Price IS NOT NULL; -- line comment 313

CREATE OR ALTER PROCEDURE dbo.usp_Gen314
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Shipments c WHERE c.Total = @CustomerId AND c.Quantity >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Gen315
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM Sales.Regions c WHERE c.Description = @CustomerId AND c.Description >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 316
SELECT TOP (92)
    a.Name AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Code ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Total = a.CreatedDate AND j0.Status <> 'X'
    LEFT JOIN dbo.Orders AS j1 ON j1.Total = a.Quantity
    INNER JOIN dbo.Orders AS j2 ON j2.Amount = a.Status AND j2.Status <> 'X'
    INNER JOIN Sales.SalesPeople AS j3 ON j3.Description = a.Code
WHERE a.Code BETWEEN '2020-01-01' AND '2024-12-31' /* range 316 */
GROUP BY a.Price, a.Code
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

DELETE d FROM dbo.Categories d
WHERE NOT EXISTS (SELECT 1 FROM dbo.OrderLines k WHERE k.Quantity = d.Quantity);

DECLARE @p0 INT = 308, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn7(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE TABLE #tmp319 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp319 (Id, Name, Amount) SELECT o.Name, o.Code, o.Total FROM dbo.Invoices o;
ALTER TABLE #tmp319 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res319 FROM #tmp319 t WHERE t.Amount > 0;
DROP TABLE #tmp319;

-- ------------------------------------------------
-- section 320: maintenance notes
/* block comment 320
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 320 done; it''s fine';

-- report query 321
SELECT TOP (47)
    a.Description AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Amount ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    LEFT JOIN dbo.Customers AS j0 ON j0.Code = a.Id
    INNER JOIN hr.Employees AS j1 ON j1.Total = a.Description
    INNER JOIN Sales.SalesPeople AS j2 ON j2.Price = a.Status
    LEFT JOIN dbo.OrderLines AS j3 ON j3.CreatedDate = a.Id AND j3.Status <> 'X'
WHERE a.Price IN (SELECT s.Name FROM dbo.OrderLines s WHERE s.Description > @p4)
GROUP BY a.Price, a.Total
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 498, @p1 NVARCHAR(50) = N'Quantity ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn1(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

GO
UPDATE o SET o.Total = o.Description * 1.1, o.Quantity = 'upd''d'
FROM dbo.Shipments o INNER JOIN dbo.Products p ON p.Amount = o.Price
WHERE p.Price IS NOT NULL; -- line comment 323

;WITH base AS (
    SELECT x.Description, x.Total, DENSE_RANK() OVER (PARTITION BY x.CreatedDate ORDER BY x.Status) AS dr
    FROM dbo.Orders x
), agg AS (
    SELECT b.Id, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Code
)
SELECT g.*, t.Name FROM agg g JOIN Sales.SalesPeople t ON t.Name = g.Description WHERE g.maxdr > 1;

-- report query 325
SELECT TOP (34)
    a.Status AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Description ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    INNER JOIN hr.Employees AS j0 ON j0.Total = a.Price
    INNER JOIN dbo.OrderLines AS j1 ON j1.Total = a.Amount
    LEFT JOIN dbo.Products AS j2 ON j2.Status = a.Code
    INNER JOIN Sales.Regions AS j3 ON j3.CreatedDate = a.Name
WHERE a.Price BETWEEN '2020-01-01' AND '2024-12-31' /* range 325 */
GROUP BY a.Total, a.Amount
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

-- report query 326
SELECT TOP (63)
    a.Status AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Total ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.CreatedDate = a.CreatedDate
    INNER JOIN dbo.Products AS j1 ON j1.Name = a.Name
WHERE a.Description IN (SELECT s.Total FROM dbo.Orders s WHERE s.Amount > @p2)
GROUP BY a.Name, a.Status
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp327 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp327 (Id, Name, Amount) SELECT o.Price, o.Name, o.Price FROM dbo.Shipments o;
ALTER TABLE #tmp327 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res327 FROM #tmp327 t WHERE t.Amount > 0;
DROP TABLE #tmp327;

-- ------------------------------------------------
-- section 328: maintenance notes
/* block comment 328
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 328 done; it''s fine';

-- report query 329
SELECT TOP (30)
    a.Id AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Total ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.CreatedDate = a.Code
    LEFT JOIN dbo.Shipments AS j1 ON j1.Quantity = a.Code AND j1.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.Invoices e WHERE e.Id = a.Id)
GROUP BY a.CreatedDate, a.Description
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Name = o.Status * 1.1, o.Amount = 'upd''d'
FROM dbo.Customers o INNER JOIN Sales.SalesPeople p ON p.Description = o.Status
WHERE p.Amount IS NOT NULL; -- line comment 330

-- report query 331
SELECT TOP (14)
    a.Id AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.CreatedDate ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Name = a.Amount
    INNER JOIN dbo.Customers AS j1 ON j1.Total = a.Status
WHERE a.Price BETWEEN '2020-01-01' AND '2024-12-31' /* range 331 */
GROUP BY a.Price, a.Code
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

-- report query 332
SELECT TOP (75)
    a.Name AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Status ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    LEFT JOIN hr.Employees AS j0 ON j0.Quantity = a.Amount
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.Total = a.Code
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.Amount = a.Id
WHERE a.Id BETWEEN '2020-01-01' AND '2024-12-31' /* range 332 */
GROUP BY a.CreatedDate, a.Id
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp333 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp333 (Id, Name, Amount) SELECT o.Amount, o.Amount, o.Quantity FROM dbo.Categories o;
ALTER TABLE #tmp333 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res333 FROM #tmp333 t WHERE t.Amount > 0;
DROP TABLE #tmp333;

CREATE OR ALTER PROCEDURE dbo.usp_Gen334
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Orders c WHERE c.Id = @CustomerId AND c.Name >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 335
SELECT TOP (93)
    a.Code AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Quantity ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    INNER JOIN dbo.Categories AS j0 ON j0.Name = a.Price
    INNER JOIN dbo.Invoices AS j1 ON j1.Price = a.Status
    LEFT JOIN dbo.Customers AS j2 ON j2.Quantity = a.Price
    INNER JOIN dbo.Invoices AS j3 ON j3.Quantity = a.CreatedDate
    INNER JOIN Sales.Regions AS j4 ON j4.Code = a.Quantity
WHERE EXISTS (SELECT 1 FROM dbo.Categories e WHERE e.Status = a.Description)
GROUP BY a.Status, a.Status
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

-- report query 336
SELECT TOP (24)
    a.Code AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Quantity ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.CreatedDate = a.Id AND j0.Status <> 'X'
    LEFT JOIN dbo.Categories AS j1 ON j1.Price = a.Description
WHERE a.CreatedDate IN (SELECT s.Price FROM dbo.Customers s WHERE s.Price > @p2)
GROUP BY a.Amount, a.Amount
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

GO
;WITH base AS (
    SELECT x.Code, x.Code, DENSE_RANK() OVER (PARTITION BY x.Description ORDER BY x.CreatedDate) AS dr
    FROM hr.Employees x
), agg AS (
    SELECT b.Total, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Id
)
SELECT g.*, t.Price FROM agg g JOIN dbo.Shipments t ON t.Description = g.Quantity WHERE g.maxdr > 1;

UPDATE o SET o.Price = o.Price * 1.1, o.Name = 'upd''d'
FROM Sales.SalesPeople o INNER JOIN dbo.Orders p ON p.Total = o.Name
WHERE p.Quantity IS NOT NULL; -- line comment 338

-- report query 339
SELECT TOP (46)
    a.Price AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Description ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.Id = a.Code AND j0.Status <> 'X'
    INNER JOIN dbo.Categories AS j1 ON j1.Amount = a.Status AND j1.Status <> 'X'
    INNER JOIN dbo.Customers AS j2 ON j2.Total = a.Price
WHERE a.Description IN (SELECT s.Total FROM Sales.SalesPeople s WHERE s.Id > @p2)
GROUP BY a.Quantity, a.Quantity
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp340 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp340 (Id, Name, Amount) SELECT o.Status, o.Total, o.Amount FROM dbo.Customers o;
ALTER TABLE #tmp340 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res340 FROM #tmp340 t WHERE t.Amount > 0;
DROP TABLE #tmp340;

-- report query 341
SELECT TOP (10)
    a.Total AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Id ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.Status = a.Name
    LEFT JOIN dbo.Invoices AS j1 ON j1.Quantity = a.Status
    INNER JOIN dbo.Categories AS j2 ON j2.Description = a.Quantity
WHERE EXISTS (SELECT 1 FROM dbo.OrderLines e WHERE e.Total = a.Status)
GROUP BY a.Name, a.Price
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

MERGE dbo.Invoices AS tgt
USING (SELECT s.Total, s.Code FROM hr.Employees s) AS src ON tgt.CreatedDate = src.Name
WHEN MATCHED THEN UPDATE SET tgt.Id = src.Code
WHEN NOT MATCHED BY TARGET THEN INSERT (Total, Description) VALUES (src.CreatedDate, src.Total)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 343
SELECT TOP (61)
    a.CreatedDate AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Description ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN hr.Employees AS j0 ON j0.Id = a.Description
    INNER JOIN dbo.Products AS j1 ON j1.Description = a.Name AND j1.Status <> 'X'
    INNER JOIN dbo.Shipments AS j2 ON j2.Status = a.Price
    INNER JOIN dbo.Customers AS j3 ON j3.Status = a.Total
WHERE a.Price BETWEEN '2020-01-01' AND '2024-12-31' /* range 343 */
GROUP BY a.Amount, a.Status
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 558, @p1 NVARCHAR(50) = N'Id ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn3(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 345
SELECT TOP (50)
    a.Amount AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Price ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.Status = a.Price AND j0.Status <> 'X'
    INNER JOIN dbo.Invoices AS j1 ON j1.Code = a.Price AND j1.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j2 ON j2.Name = a.Amount AND j2.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j3 ON j3.Price = a.CreatedDate
    LEFT JOIN Sales.Regions AS j4 ON j4.Total = a.Id
WHERE a.Code BETWEEN '2020-01-01' AND '2024-12-31' /* range 345 */
GROUP BY a.Status, a.Name
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Description, x.Id, DENSE_RANK() OVER (PARTITION BY x.Amount ORDER BY x.Description) AS dr
    FROM dbo.Products x
), agg AS (
    SELECT b.Amount, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Description
)
SELECT g.*, t.Amount FROM agg g JOIN dbo.Categories t ON t.Code = g.Description WHERE g.maxdr > 1;

DECLARE @p0 INT = 32, @p1 NVARCHAR(50) = N'Code ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn7(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

UPDATE o SET o.Price = o.Id * 1.1, o.Quantity = 'upd''d'
FROM Sales.SalesPeople o INNER JOIN dbo.OrderLines p ON p.CreatedDate = o.Price
WHERE p.Id IS NOT NULL; -- line comment 348

CREATE OR ALTER PROCEDURE dbo.usp_Gen349
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.OrderLines c WHERE c.Amount = @CustomerId AND c.Quantity >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- ------------------------------------------------
-- section 350: maintenance notes
/* block comment 350
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 350 done; it''s fine';

CREATE TABLE #tmp351 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp351 (Id, Name, Amount) SELECT o.Amount, o.Name, o.Name FROM dbo.Invoices o;
ALTER TABLE #tmp351 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res351 FROM #tmp351 t WHERE t.Amount > 0;
DROP TABLE #tmp351;

-- report query 352
SELECT TOP (17)
    a.Total AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Description ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Total = a.Total AND j0.Status <> 'X'
    LEFT JOIN dbo.Customers AS j1 ON j1.CreatedDate = a.Name
    INNER JOIN Sales.SalesPeople AS j2 ON j2.Id = a.CreatedDate AND j2.Status <> 'X'
    INNER JOIN dbo.Invoices AS j3 ON j3.Quantity = a.Description
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 352 */
GROUP BY a.Amount, a.Price
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

GO
CREATE TABLE #tmp353 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp353 (Id, Name, Amount) SELECT o.Price, o.Quantity, o.Quantity FROM Sales.Regions o;
ALTER TABLE #tmp353 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res353 FROM #tmp353 t WHERE t.Amount > 0;
DROP TABLE #tmp353;

-- report query 354
SELECT TOP (96)
    a.Status AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Name ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    INNER JOIN dbo.Orders AS j0 ON j0.Name = a.Amount
    LEFT JOIN dbo.Customers AS j1 ON j1.Amount = a.Status AND j1.Status <> 'X'
    INNER JOIN dbo.Products AS j2 ON j2.Description = a.Id AND j2.Status <> 'X'
    INNER JOIN dbo.Shipments AS j3 ON j3.Name = a.CreatedDate
WHERE a.Id BETWEEN '2020-01-01' AND '2024-12-31' /* range 354 */
GROUP BY a.Quantity, a.Description
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- ------------------------------------------------
-- section 355: maintenance notes
/* block comment 355
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 355 done; it''s fine';

-- ------------------------------------------------
-- section 356: maintenance notes
/* block comment 356
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 356 done; it''s fine';

CREATE TABLE #tmp357 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp357 (Id, Name, Amount) SELECT o.Status, o.Amount, o.Code FROM Sales.SalesPeople o;
ALTER TABLE #tmp357 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res357 FROM #tmp357 t WHERE t.Amount > 0;
DROP TABLE #tmp357;

-- report query 358
SELECT TOP (15)
    a.CreatedDate AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Description ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Code = a.Amount
    INNER JOIN Sales.SalesPeople AS j1 ON j1.Quantity = a.CreatedDate AND j1.Status <> 'X'
    INNER JOIN Sales.SalesPeople AS j2 ON j2.Id = a.Description
    LEFT JOIN dbo.Products AS j3 ON j3.Description = a.Code AND j3.Status <> 'X'
    INNER JOIN dbo.Categories AS j4 ON j4.Amount = a.Code
WHERE EXISTS (SELECT 1 FROM Sales.Regions e WHERE e.Description = a.Id)
GROUP BY a.Status, a.Status
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen359
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Invoices c WHERE c.Id = @CustomerId AND c.CreatedDate >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Gen360
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Shipments c WHERE c.Status = @CustomerId AND c.Status >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- ------------------------------------------------
-- section 361: maintenance notes
/* block comment 361
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 361 done; it''s fine';

-- report query 362
SELECT TOP (48)
    a.Description AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Code ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN Sales.Regions AS j0 ON j0.Quantity = a.Total AND j0.Status <> 'X'
    LEFT JOIN dbo.Orders AS j1 ON j1.Quantity = a.CreatedDate
    INNER JOIN dbo.OrderLines AS j2 ON j2.Name = a.Quantity
    LEFT JOIN dbo.Customers AS j3 ON j3.Name = a.Total
    LEFT JOIN dbo.Shipments AS j4 ON j4.Price = a.Description AND j4.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.Orders e WHERE e.Description = a.Quantity)
GROUP BY a.Status, a.Id
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.CreatedDate, x.Name, DENSE_RANK() OVER (PARTITION BY x.Id ORDER BY x.Price) AS dr
    FROM Sales.Regions x
), agg AS (
    SELECT b.Name, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Total
)
SELECT g.*, t.Status FROM agg g JOIN Sales.Regions t ON t.Quantity = g.Quantity WHERE g.maxdr > 1;

-- report query 364
SELECT TOP (71)
    a.Code AS [Key], a.Name, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Amount ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.CreatedDate = a.Code AND j0.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j1 ON j1.Status = a.Id
    INNER JOIN dbo.Invoices AS j2 ON j2.Description = a.Price AND j2.Status <> 'X'
    LEFT JOIN hr.Employees AS j3 ON j3.Id = a.CreatedDate AND j3.Status <> 'X'
    LEFT JOIN dbo.Customers AS j4 ON j4.Description = a.Price
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 364 */
GROUP BY a.Total, a.Description
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

-- report query 365
SELECT TOP (39)
    a.Quantity AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Quantity ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN Sales.SalesPeople AS j0 ON j0.Code = a.Quantity
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.Total = a.Description
    INNER JOIN dbo.Shipments AS j2 ON j2.Quantity = a.Amount
    LEFT JOIN Sales.Regions AS j3 ON j3.Name = a.Id
    INNER JOIN dbo.OrderLines AS j4 ON j4.Status = a.Status
WHERE a.Quantity IN (SELECT s.Id FROM dbo.Customers s WHERE s.Id > @p3)
GROUP BY a.Name, a.Id
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

GO
DELETE d FROM Sales.SalesPeople d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Customers k WHERE k.Price = d.Total);

-- ------------------------------------------------
-- section 367: maintenance notes
/* block comment 367
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 367 done; it''s fine';

-- report query 368
SELECT TOP (97)
    a.Total AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Price ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.Name = a.Code AND j0.Status <> 'X'
    INNER JOIN dbo.Customers AS j1 ON j1.Description = a.Price
WHERE EXISTS (SELECT 1 FROM hr.Employees e WHERE e.CreatedDate = a.Code)
GROUP BY a.CreatedDate, a.Total
HAVING COUNT(*) > 8
ORDER BY Cnt DESC, [Key];

-- report query 369
SELECT TOP (41)
    a.Amount AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Status ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    INNER JOIN dbo.Customers AS j0 ON j0.Amount = a.Total
    LEFT JOIN hr.Employees AS j1 ON j1.Price = a.Name
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 369 */
GROUP BY a.Status, a.Description
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

DELETE d FROM dbo.Customers d
WHERE NOT EXISTS (SELECT 1 FROM Sales.SalesPeople k WHERE k.Quantity = d.Status);

DECLARE @p0 INT = 726, @p1 NVARCHAR(50) = N'Total ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn5(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 372
SELECT TOP (62)
    a.Code AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Quantity ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN hr.Employees AS j0 ON j0.Id = a.Description
    INNER JOIN dbo.OrderLines AS j1 ON j1.Status = a.Id
    LEFT JOIN dbo.Categories AS j2 ON j2.Quantity = a.CreatedDate
    LEFT JOIN Sales.SalesPeople AS j3 ON j3.Name = a.Quantity
WHERE a.Status BETWEEN '2020-01-01' AND '2024-12-31' /* range 372 */
GROUP BY a.CreatedDate, a.Total
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

-- report query 373
SELECT TOP (36)
    a.Id AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Id ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.Total IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.CreatedDate = a.CreatedDate
    LEFT JOIN dbo.Invoices AS j1 ON j1.Description = a.Code
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 373 */
GROUP BY a.Price, a.Code
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

-- report query 374
SELECT TOP (42)
    a.Amount AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Quantity ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.CreatedDate = a.Description
    INNER JOIN dbo.Shipments AS j1 ON j1.Name = a.Description
WHERE EXISTS (SELECT 1 FROM dbo.Products e WHERE e.Description = a.Description)
GROUP BY a.Quantity, a.CreatedDate
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

-- report query 375
SELECT TOP (70)
    a.CreatedDate AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Id ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN Sales.SalesPeople AS j0 ON j0.Price = a.Quantity AND j0.Status <> 'X'
    LEFT JOIN dbo.Products AS j1 ON j1.Id = a.Name
    INNER JOIN dbo.Orders AS j2 ON j2.Total = a.Id AND j2.Status <> 'X'
    LEFT JOIN Sales.Regions AS j3 ON j3.Status = a.Id AND j3.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.Customers e WHERE e.Id = a.Id)
GROUP BY a.Name, a.Status
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

DELETE d FROM Sales.SalesPeople d
WHERE NOT EXISTS (SELECT 1 FROM dbo.OrderLines k WHERE k.CreatedDate = d.CreatedDate);

CREATE TABLE #tmp377 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp377 (Id, Name, Amount) SELECT o.Total, o.Description, o.Code FROM dbo.Categories o;
ALTER TABLE #tmp377 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res377 FROM #tmp377 t WHERE t.Amount > 0;
DROP TABLE #tmp377;

MERGE Sales.Regions AS tgt
USING (SELECT s.Status, s.Description FROM Sales.Regions s) AS src ON tgt.Amount = src.CreatedDate
WHEN MATCHED THEN UPDATE SET tgt.Price = src.Status
WHEN NOT MATCHED BY TARGET THEN INSERT (CreatedDate, Amount) VALUES (src.Quantity, src.Name)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 379
SELECT TOP (44)
    a.CreatedDate AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Code ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    LEFT JOIN hr.Employees AS j0 ON j0.Amount = a.Amount AND j0.Status <> 'X'
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.Name = a.Name
    LEFT JOIN dbo.Orders AS j2 ON j2.CreatedDate = a.Amount AND j2.Status <> 'X'
    INNER JOIN dbo.Invoices AS j3 ON j3.Status = a.Id
WHERE EXISTS (SELECT 1 FROM Sales.Regions e WHERE e.Total = a.Amount)
GROUP BY a.Code, a.Description
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Price = o.Name * 1.1, o.Price = 'upd''d'
FROM Sales.Regions o INNER JOIN dbo.Shipments p ON p.Description = o.Status
WHERE p.Id IS NOT NULL; -- line comment 380

;WITH base AS (
    SELECT x.Name, x.Code, DENSE_RANK() OVER (PARTITION BY x.Quantity ORDER BY x.Description) AS dr
    FROM dbo.Products x
), agg AS (
    SELECT b.Status, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Name
)
SELECT g.*, t.Code FROM agg g JOIN Sales.SalesPeople t ON t.Price = g.Description WHERE g.maxdr > 1;

GO
-- report query 382
SELECT TOP (57)
    a.Description AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Description ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    INNER JOIN Sales.Regions AS j0 ON j0.Total = a.Status
    LEFT JOIN dbo.Categories AS j1 ON j1.Amount = a.Price AND j1.Status <> 'X'
    INNER JOIN dbo.Invoices AS j2 ON j2.Quantity = a.Price AND j2.Status <> 'X'
WHERE a.Price BETWEEN '2020-01-01' AND '2024-12-31' /* range 382 */
GROUP BY a.Total, a.CreatedDate
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

-- report query 383
SELECT TOP (69)
    a.Status AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Price ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Amount = a.Id
    INNER JOIN dbo.Shipments AS j1 ON j1.Name = a.Quantity AND j1.Status <> 'X'
    INNER JOIN dbo.Invoices AS j2 ON j2.Id = a.Amount
    LEFT JOIN dbo.Invoices AS j3 ON j3.Quantity = a.Code
WHERE a.CreatedDate IN (SELECT s.Id FROM dbo.Products s WHERE s.Amount > @p1)
GROUP BY a.CreatedDate, a.Quantity
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

-- report query 384
SELECT TOP (27)
    a.Id AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Status ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.Status = a.Id
    LEFT JOIN Sales.Regions AS j1 ON j1.Amount = a.Total
    INNER JOIN dbo.Products AS j2 ON j2.Price = a.Quantity
    LEFT JOIN Sales.Regions AS j3 ON j3.Quantity = a.Code
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 384 */
GROUP BY a.Total, a.Description
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

-- report query 385
SELECT TOP (18)
    a.Status AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Description ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    LEFT JOIN dbo.Products AS j0 ON j0.Quantity = a.Quantity AND j0.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j1 ON j1.Price = a.Description
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 385 */
GROUP BY a.Total, a.Code
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp386 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp386 (Id, Name, Amount) SELECT o.Amount, o.Quantity, o.Amount FROM dbo.Orders o;
ALTER TABLE #tmp386 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res386 FROM #tmp386 t WHERE t.Amount > 0;
DROP TABLE #tmp386;

-- report query 387
SELECT TOP (47)
    a.Name AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Amount ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.Code = a.Amount
    LEFT JOIN dbo.OrderLines AS j1 ON j1.Quantity = a.Status AND j1.Status <> 'X'
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 387 */
GROUP BY a.Status, a.CreatedDate
HAVING COUNT(*) > 7
ORDER BY Cnt DESC, [Key];

DELETE d FROM dbo.Invoices d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Orders k WHERE k.Status = d.Status);

;WITH base AS (
    SELECT x.Description, x.Name, DENSE_RANK() OVER (PARTITION BY x.Amount ORDER BY x.Amount) AS dr
    FROM dbo.Products x
), agg AS (
    SELECT b.Price, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Status
)
SELECT g.*, t.Name FROM agg g JOIN dbo.Orders t ON t.Description = g.Id WHERE g.maxdr > 1;

DELETE d FROM Sales.SalesPeople d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Shipments k WHERE k.Amount = d.Status);

CREATE OR ALTER PROCEDURE dbo.usp_Gen391
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM Sales.Regions c WHERE c.Quantity = @CustomerId AND c.Code >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Gen392
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Invoices c WHERE c.Price = @CustomerId AND c.Quantity >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

UPDATE o SET o.Price = o.Total * 1.1, o.Id = 'upd''d'
FROM dbo.OrderLines o INNER JOIN dbo.Categories p ON p.Description = o.Total
WHERE p.Amount IS NOT NULL; -- line comment 393

MERGE dbo.Shipments AS tgt
USING (SELECT s.Code, s.Quantity FROM dbo.Invoices s) AS src ON tgt.Total = src.Total
WHEN MATCHED THEN UPDATE SET tgt.Id = src.Quantity
WHEN NOT MATCHED BY TARGET THEN INSERT (Description, Code) VALUES (src.Amount, src.Quantity)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

;WITH base AS (
    SELECT x.Price, x.Price, DENSE_RANK() OVER (PARTITION BY x.CreatedDate ORDER BY x.Id) AS dr
    FROM dbo.Invoices x
), agg AS (
    SELECT b.Status, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Code
)
SELECT g.*, t.Amount FROM agg g JOIN Sales.SalesPeople t ON t.Code = g.Total WHERE g.maxdr > 1;

-- report query 396
SELECT TOP (14)
    a.Amount AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Status ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Description = a.Status
    INNER JOIN Sales.Regions AS j1 ON j1.Id = a.Name
    INNER JOIN dbo.Orders AS j2 ON j2.Code = a.Total
    LEFT JOIN hr.Employees AS j3 ON j3.Name = a.Code
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 396 */
GROUP BY a.Code, a.Total
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

GO
-- report query 397
SELECT TOP (65)
    a.Status AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Price ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Id = a.Price AND j0.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j1 ON j1.Id = a.Name
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.Quantity = a.Amount AND j2.Status <> 'X'
    LEFT JOIN dbo.Products AS j3 ON j3.Code = a.Description AND j3.Status <> 'X'
WHERE a.Total BETWEEN '2020-01-01' AND '2024-12-31' /* range 397 */
GROUP BY a.Quantity, a.Id
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen398
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Orders c WHERE c.Status = @CustomerId AND c.Description >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

DECLARE @p0 INT = 229, @p1 NVARCHAR(50) = N'Id ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn4(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE OR ALTER PROCEDURE dbo.usp_Gen400
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Orders c WHERE c.Price = @CustomerId AND c.Price >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Gen401
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Products c WHERE c.Status = @CustomerId AND c.Code >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Gen402
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Invoices c WHERE c.Total = @CustomerId AND c.Amount >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 403
SELECT TOP (54)
    a.Total AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Description ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM hr.Employees AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.Name = a.Quantity AND j0.Status <> 'X'
    LEFT JOIN Sales.Regions AS j1 ON j1.Code = a.Id AND j1.Status <> 'X'
    LEFT JOIN dbo.Products AS j2 ON j2.Description = a.Amount
    LEFT JOIN hr.Employees AS j3 ON j3.Description = a.Amount
    LEFT JOIN Sales.SalesPeople AS j4 ON j4.Amount = a.Status
WHERE EXISTS (SELECT 1 FROM dbo.OrderLines e WHERE e.Status = a.Total)
GROUP BY a.Status, a.Status
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Quantity = o.Status * 1.1, o.Code = 'upd''d'
FROM Sales.Regions o INNER JOIN dbo.Categories p ON p.Price = o.Description
WHERE p.Name IS NOT NULL; -- line comment 404

DECLARE @p0 INT = 907, @p1 NVARCHAR(50) = N'Description ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn4(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 406
SELECT TOP (37)
    a.Code AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Price) OVER (PARTITION BY a.Status ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Name > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    INNER JOIN dbo.Categories AS j0 ON j0.Id = a.Name
    LEFT JOIN dbo.Shipments AS j1 ON j1.Code = a.Quantity AND j1.Status <> 'X'
    LEFT JOIN hr.Employees AS j2 ON j2.Status = a.Quantity
    LEFT JOIN dbo.Orders AS j3 ON j3.Code = a.Price
WHERE EXISTS (SELECT 1 FROM Sales.SalesPeople e WHERE e.Description = a.Code)
GROUP BY a.CreatedDate, a.Total
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Amount = o.Quantity * 1.1, o.Id = 'upd''d'
FROM Sales.Regions o INNER JOIN dbo.Shipments p ON p.Description = o.Status
WHERE p.Total IS NOT NULL; -- line comment 407

-- report query 408
SELECT TOP (50)
    a.Quantity AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Description ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.Total = a.Amount
    INNER JOIN dbo.Invoices AS j1 ON j1.Code = a.Id
    INNER JOIN dbo.Orders AS j2 ON j2.Amount = a.Code
    LEFT JOIN Sales.SalesPeople AS j3 ON j3.Description = a.Quantity AND j3.Status <> 'X'
    LEFT JOIN dbo.Categories AS j4 ON j4.CreatedDate = a.Amount AND j4.Status <> 'X'
WHERE a.CreatedDate BETWEEN '2020-01-01' AND '2024-12-31' /* range 408 */
GROUP BY a.Amount, a.Total
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

GO
-- report query 409
SELECT TOP (62)
    a.Total AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Quantity ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Quantity > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Amount = a.Description AND j0.Status <> 'X'
    LEFT JOIN dbo.Products AS j1 ON j1.CreatedDate = a.CreatedDate
    LEFT JOIN dbo.Orders AS j2 ON j2.Description = a.Name
WHERE EXISTS (SELECT 1 FROM dbo.Shipments e WHERE e.Price = a.Description)
GROUP BY a.Price, a.Amount
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

-- report query 410
SELECT TOP (43)
    a.CreatedDate AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Code ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Name DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.CreatedDate IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.Code = a.Price
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.Amount = a.Total
WHERE a.Status IN (SELECT s.Total FROM dbo.Customers s WHERE s.Quantity > @p2)
GROUP BY a.Id, a.Total
HAVING COUNT(*) > 9
ORDER BY Cnt DESC, [Key];

DELETE d FROM dbo.Invoices d
WHERE NOT EXISTS (SELECT 1 FROM Sales.SalesPeople k WHERE k.Quantity = d.Description);

DELETE d FROM Sales.Regions d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Shipments k WHERE k.Code = d.Quantity);

DELETE d FROM Sales.SalesPeople d
WHERE NOT EXISTS (SELECT 1 FROM Sales.SalesPeople k WHERE k.Price = d.Code);

-- report query 414
SELECT TOP (18)
    a.Status AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Name ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Description IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.Id = a.Status
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.Amount = a.Status
    LEFT JOIN dbo.Orders AS j2 ON j2.CreatedDate = a.Amount
    LEFT JOIN dbo.Shipments AS j3 ON j3.Name = a.CreatedDate
    INNER JOIN Sales.SalesPeople AS j4 ON j4.Description = a.Amount AND j4.Status <> 'X'
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 414 */
GROUP BY a.Code, a.Description
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

DELETE d FROM Sales.Regions d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Customers k WHERE k.Code = d.CreatedDate);

CREATE OR ALTER PROCEDURE dbo.usp_Gen416
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM hr.Employees c WHERE c.Quantity = @CustomerId AND c.Price >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 417
SELECT TOP (92)
    a.Id AS [Key], a.Quantity, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Total ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    LEFT JOIN dbo.Orders AS j0 ON j0.Code = a.CreatedDate
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.Status = a.Quantity AND j1.Status <> 'X'
    LEFT JOIN Sales.Regions AS j2 ON j2.Quantity = a.Quantity
WHERE EXISTS (SELECT 1 FROM dbo.Invoices e WHERE e.Code = a.Name)
GROUP BY a.Description, a.Status
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

MERGE dbo.Invoices AS tgt
USING (SELECT s.Status, s.Quantity FROM Sales.SalesPeople s) AS src ON tgt.Code = src.Description
WHEN MATCHED THEN UPDATE SET tgt.CreatedDate = src.CreatedDate
WHEN NOT MATCHED BY TARGET THEN INSERT (Description, Code) VALUES (src.Name, src.Name)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 419
SELECT TOP (24)
    a.Name AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Price ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.Orders AS j0 ON j0.Status = a.Total AND j0.Status <> 'X'
    LEFT JOIN dbo.Orders AS j1 ON j1.Description = a.Quantity
    INNER JOIN dbo.OrderLines AS j2 ON j2.Id = a.Name
    INNER JOIN hr.Employees AS j3 ON j3.Id = a.Total
WHERE a.CreatedDate IN (SELECT s.Quantity FROM hr.Employees s WHERE s.Name > @p3)
GROUP BY a.Name, a.Quantity
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

-- report query 420
SELECT TOP (42)
    a.Amount AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Code) OVER (PARTITION BY a.Name ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Id DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    LEFT JOIN dbo.Shipments AS j0 ON j0.Quantity = a.Status
    LEFT JOIN dbo.Orders AS j1 ON j1.Amount = a.Quantity
WHERE EXISTS (SELECT 1 FROM Sales.Regions e WHERE e.Amount = a.Quantity)
GROUP BY a.Description, a.Id
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp421 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp421 (Id, Name, Amount) SELECT o.Status, o.CreatedDate, o.Code FROM dbo.Invoices o;
ALTER TABLE #tmp421 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res421 FROM #tmp421 t WHERE t.Amount > 0;
DROP TABLE #tmp421;

MERGE dbo.Orders AS tgt
USING (SELECT s.Price, s.Amount FROM dbo.Products s) AS src ON tgt.Name = src.Price
WHEN MATCHED THEN UPDATE SET tgt.Description = src.Total
WHEN NOT MATCHED BY TARGET THEN INSERT (Amount, Quantity) VALUES (src.Name, src.Id)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

-- report query 423
SELECT TOP (75)
    a.Total AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Name) OVER (PARTITION BY a.Code ORDER BY a.Code) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.Total = a.CreatedDate
    INNER JOIN dbo.Customers AS j1 ON j1.Total = a.CreatedDate
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 423 */
GROUP BY a.Quantity, a.Description
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

GO
-- report query 424
SELECT TOP (10)
    a.Total AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Price ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Amount DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    INNER JOIN Sales.SalesPeople AS j0 ON j0.Amount = a.Amount
    INNER JOIN dbo.Categories AS j1 ON j1.Quantity = a.Id
    INNER JOIN dbo.Shipments AS j2 ON j2.Code = a.Description
    LEFT JOIN dbo.Orders AS j3 ON j3.Code = a.Price
    LEFT JOIN dbo.Customers AS j4 ON j4.Total = a.Amount AND j4.Status <> 'X'
WHERE a.CreatedDate BETWEEN '2020-01-01' AND '2024-12-31' /* range 424 */
GROUP BY a.Name, a.Price
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

-- report query 425
SELECT TOP (27)
    a.Name AS [Key], a.CreatedDate, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Amount ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Products AS a
    INNER JOIN dbo.Products AS j0 ON j0.CreatedDate = a.Price
    INNER JOIN dbo.Invoices AS j1 ON j1.Description = a.Amount
WHERE a.Name BETWEEN '2020-01-01' AND '2024-12-31' /* range 425 */
GROUP BY a.Total, a.Total
HAVING COUNT(*) > 3
ORDER BY Cnt DESC, [Key];

-- ------------------------------------------------
-- section 426: maintenance notes
/* block comment 426
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 426 done; it''s fine';

-- report query 427
SELECT TOP (73)
    a.Total AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Code ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Code > 100 THEN 'high' WHEN a.Amount IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Shipments AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Description = a.Description
    INNER JOIN dbo.Customers AS j1 ON j1.Amount = a.Price
    LEFT JOIN hr.Employees AS j2 ON j2.CreatedDate = a.Id AND j2.Status <> 'X'
    INNER JOIN dbo.Orders AS j3 ON j3.Total = a.Quantity
    INNER JOIN Sales.Regions AS j4 ON j4.Amount = a.Price
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 427 */
GROUP BY a.Amount, a.CreatedDate
HAVING COUNT(*) > 4
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Total, x.Total, DENSE_RANK() OVER (PARTITION BY x.Amount ORDER BY x.Id) AS dr
    FROM Sales.Regions x
), agg AS (
    SELECT b.Quantity, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Price
)
SELECT g.*, t.Status FROM agg g JOIN Sales.Regions t ON t.Name = g.Id WHERE g.maxdr > 1;

DECLARE @p0 INT = 856, @p1 NVARCHAR(50) = N'Amount ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn7(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 430
SELECT TOP (83)
    a.Id AS [Key], a.Amount, COUNT(*) AS Cnt,
    SUM(a.Quantity) OVER (PARTITION BY a.Description ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.Shipments AS j0 ON j0.Price = a.Id
    INNER JOIN dbo.Orders AS j1 ON j1.Description = a.Amount
    INNER JOIN dbo.Shipments AS j2 ON j2.Description = a.Code AND j2.Status <> 'X'
    INNER JOIN hr.Employees AS j3 ON j3.CreatedDate = a.Status AND j3.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM dbo.OrderLines e WHERE e.Description = a.Quantity)
GROUP BY a.Amount, a.Id
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 910, @p1 NVARCHAR(50) = N'Price ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn0(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- report query 432
SELECT TOP (42)
    a.Status AS [Key], a.Id, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.CreatedDate ORDER BY a.Quantity) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.CreatedDate > 100 THEN 'high' WHEN a.Id IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Invoices AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.Name = a.Id
    LEFT JOIN Sales.Regions AS j1 ON j1.Price = a.Code AND j1.Status <> 'X'
WHERE a.Status BETWEEN '2020-01-01' AND '2024-12-31' /* range 432 */
GROUP BY a.Total, a.CreatedDate
HAVING COUNT(*) > 1
ORDER BY Cnt DESC, [Key];

DELETE d FROM Sales.Regions d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Invoices k WHERE k.Status = d.Amount);

-- ------------------------------------------------
-- section 434: maintenance notes
/* block comment 434
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 434 done; it''s fine';

-- report query 435
SELECT TOP (55)
    a.Description AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Id ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Description DESC) AS rn,
    CASE WHEN a.Price > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.Name = a.Code AND j0.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j1 ON j1.Name = a.Code AND j1.Status <> 'X'
    INNER JOIN Sales.Regions AS j2 ON j2.Price = a.Amount AND j2.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM hr.Employees e WHERE e.Price = a.Total)
GROUP BY a.Description, a.Id
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Status, x.Name, DENSE_RANK() OVER (PARTITION BY x.Status ORDER BY x.Code) AS dr
    FROM dbo.Invoices x
), agg AS (
    SELECT b.CreatedDate, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Name
)
SELECT g.*, t.Quantity FROM agg g JOIN dbo.Invoices t ON t.Amount = g.Quantity WHERE g.maxdr > 1;

-- ------------------------------------------------
-- section 437: maintenance notes
/* block comment 437
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 437 done; it''s fine';

-- report query 438
SELECT TOP (23)
    a.Total AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Status ORDER BY a.Id) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN dbo.Invoices AS j0 ON j0.Price = a.Name
    LEFT JOIN hr.Employees AS j1 ON j1.Code = a.Quantity AND j1.Status <> 'X'
    LEFT JOIN dbo.Shipments AS j2 ON j2.CreatedDate = a.Status AND j2.Status <> 'X'
    LEFT JOIN dbo.OrderLines AS j3 ON j3.Total = a.Quantity AND j3.Status <> 'X'
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 438 */
GROUP BY a.Code, a.Name
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

GO
DECLARE @p0 INT = 177, @p1 NVARCHAR(50) = N'Amount ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn3(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- ------------------------------------------------
-- section 440: maintenance notes
/* block comment 440
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 440 done; it''s fine';

-- report query 441
SELECT TOP (66)
    a.Quantity AS [Key], a.Price, COUNT(*) AS Cnt,
    SUM(a.Status) OVER (PARTITION BY a.Description ORDER BY a.Total) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Customers AS a
    LEFT JOIN dbo.Categories AS j0 ON j0.Description = a.Amount AND j0.Status <> 'X'
    INNER JOIN hr.Employees AS j1 ON j1.Status = a.Quantity AND j1.Status <> 'X'
    INNER JOIN dbo.Shipments AS j2 ON j2.Id = a.Code AND j2.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j3 ON j3.Id = a.Status
WHERE a.Id BETWEEN '2020-01-01' AND '2024-12-31' /* range 441 */
GROUP BY a.Code, a.Id
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

UPDATE o SET o.Description = o.Price * 1.1, o.Status = 'upd''d'
FROM Sales.Regions o INNER JOIN dbo.Categories p ON p.Total = o.Description
WHERE p.Quantity IS NOT NULL; -- line comment 442

CREATE TABLE #tmp443 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp443 (Id, Name, Amount) SELECT o.Name, o.Amount, o.CreatedDate FROM Sales.SalesPeople o;
ALTER TABLE #tmp443 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res443 FROM #tmp443 t WHERE t.Amount > 0;
DROP TABLE #tmp443;

-- report query 444
SELECT TOP (97)
    a.Code AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.CreatedDate) OVER (PARTITION BY a.Status ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Code DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Code IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN Sales.SalesPeople AS j0 ON j0.Quantity = a.Id
    INNER JOIN dbo.Orders AS j1 ON j1.CreatedDate = a.Price
    LEFT JOIN Sales.SalesPeople AS j2 ON j2.Description = a.Code
    INNER JOIN hr.Employees AS j3 ON j3.Quantity = a.Price
WHERE a.Status BETWEEN '2020-01-01' AND '2024-12-31' /* range 444 */
GROUP BY a.Quantity, a.Price
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

CREATE TABLE #tmp445 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp445 (Id, Name, Amount) SELECT o.Status, o.Code, o.Total FROM dbo.Categories o;
ALTER TABLE #tmp445 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res445 FROM #tmp445 t WHERE t.Amount > 0;
DROP TABLE #tmp445;

-- report query 446
SELECT TOP (37)
    a.Quantity AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Description) OVER (PARTITION BY a.Description ORDER BY a.Name) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Total DESC) AS rn,
    CASE WHEN a.Total > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    LEFT JOIN Sales.Regions AS j0 ON j0.Description = a.Status
    INNER JOIN dbo.Customers AS j1 ON j1.Name = a.Status
    INNER JOIN dbo.Customers AS j2 ON j2.Code = a.Amount AND j2.Status <> 'X'
WHERE a.Amount BETWEEN '2020-01-01' AND '2024-12-31' /* range 446 */
GROUP BY a.CreatedDate, a.Description
HAVING COUNT(*) > 6
ORDER BY Cnt DESC, [Key];

CREATE OR ALTER PROCEDURE dbo.usp_Gen447
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Invoices c WHERE c.Total = @CustomerId AND c.Total >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 448
SELECT TOP (92)
    a.Description AS [Key], a.Code, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Price ORDER BY a.Price) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Status DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.SalesPeople AS a
    INNER JOIN dbo.Invoices AS j0 ON j0.Description = a.CreatedDate AND j0.Status <> 'X'
    INNER JOIN hr.Employees AS j1 ON j1.Price = a.Quantity
    LEFT JOIN dbo.Customers AS j2 ON j2.Total = a.Quantity
    LEFT JOIN dbo.Customers AS j3 ON j3.Description = a.Id
WHERE a.Price BETWEEN '2020-01-01' AND '2024-12-31' /* range 448 */
GROUP BY a.Code, a.Quantity
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

DECLARE @p0 INT = 565, @p1 NVARCHAR(50) = N'CreatedDate ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn1(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

DELETE d FROM dbo.OrderLines d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Customers k WHERE k.Total = d.Price);

CREATE OR ALTER PROCEDURE dbo.usp_Gen451
    @CustomerId INT,
    @From DATE = NULL,
    @Result INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    /* outer /* nested comment */ still comment */
    BEGIN TRY
        SELECT @Result = COUNT(*) FROM dbo.Invoices c WHERE c.Description = @CustomerId AND c.Quantity >= ISNULL(@From, '19000101');
    END TRY
    BEGIN CATCH
        THROW;
    END CATCH
END;
GO

-- report query 452
SELECT TOP (22)
    a.CreatedDate AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Amount) OVER (PARTITION BY a.Status ORDER BY a.CreatedDate) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Quantity DESC) AS rn,
    CASE WHEN a.Id > 100 THEN 'high' WHEN a.Name IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    INNER JOIN dbo.OrderLines AS j0 ON j0.Price = a.Description AND j0.Status <> 'X'
    INNER JOIN Sales.SalesPeople AS j1 ON j1.CreatedDate = a.Price
    INNER JOIN Sales.SalesPeople AS j2 ON j2.Name = a.Description AND j2.Status <> 'X'
    LEFT JOIN dbo.Invoices AS j3 ON j3.Code = a.Id AND j3.Status <> 'X'
    INNER JOIN dbo.OrderLines AS j4 ON j4.Status = a.Name AND j4.Status <> 'X'
WHERE a.Quantity BETWEEN '2020-01-01' AND '2024-12-31' /* range 452 */
GROUP BY a.CreatedDate, a.Code
HAVING COUNT(*) > 2
ORDER BY Cnt DESC, [Key];

GO
-- report query 453
SELECT TOP (16)
    a.Name AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.CreatedDate ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Amount > 100 THEN 'high' WHEN a.Quantity IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Categories AS a
    LEFT JOIN dbo.Products AS j0 ON j0.Amount = a.Total
    INNER JOIN dbo.Categories AS j1 ON j1.Quantity = a.Price
WHERE a.CreatedDate BETWEEN '2020-01-01' AND '2024-12-31' /* range 453 */
GROUP BY a.Total, a.Total
HAVING COUNT(*) > 5
ORDER BY Cnt DESC, [Key];

MERGE Sales.SalesPeople AS tgt
USING (SELECT s.Id, s.Id FROM dbo.Shipments s) AS src ON tgt.Quantity = src.CreatedDate
WHEN MATCHED THEN UPDATE SET tgt.Description = src.Code
WHEN NOT MATCHED BY TARGET THEN INSERT (Status, CreatedDate) VALUES (src.Amount, src.Name)
WHEN NOT MATCHED BY SOURCE THEN DELETE;

DECLARE @p0 INT = 541, @p1 NVARCHAR(50) = N'Quantity ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn3(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

DECLARE @p0 INT = 5, @p1 NVARCHAR(50) = N'Amount ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn7(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

DELETE d FROM dbo.Orders d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Orders k WHERE k.CreatedDate = d.Description);

-- report query 458
SELECT TOP (93)
    a.Id AS [Key], a.Status, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Description ORDER BY a.Description) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.Price DESC) AS rn,
    CASE WHEN a.Description > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.OrderLines AS a
    LEFT JOIN dbo.OrderLines AS j0 ON j0.Amount = a.Quantity AND j0.Status <> 'X'
    LEFT JOIN Sales.SalesPeople AS j1 ON j1.Quantity = a.Name AND j1.Status <> 'X'
    LEFT JOIN dbo.Products AS j2 ON j2.CreatedDate = a.Description
    LEFT JOIN dbo.Shipments AS j3 ON j3.Description = a.Description
WHERE a.Id BETWEEN '2020-01-01' AND '2024-12-31' /* range 458 */
GROUP BY a.Code, a.Description
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

;WITH base AS (
    SELECT x.Id, x.CreatedDate, DENSE_RANK() OVER (PARTITION BY x.Price ORDER BY x.Price) AS dr
    FROM dbo.Invoices x
), agg AS (
    SELECT b.Total, MAX(b.dr) AS maxdr FROM base b GROUP BY b.Status
)
SELECT g.*, t.Name FROM agg g JOIN dbo.Orders t ON t.Id = g.Quantity WHERE g.maxdr > 1;

-- ------------------------------------------------
-- section 460: maintenance notes
/* block comment 460
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 460 done; it''s fine';

DECLARE @p0 INT = 164, @p1 NVARCHAR(50) = N'Quantity ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn4(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

-- ------------------------------------------------
-- section 462: maintenance notes
/* block comment 462
   /* nested level 2 */
   SELECT 'not code' -- ignored
*/
PRINT 'section 462 done; it''s fine';

DECLARE @p0 INT = 839, @p1 NVARCHAR(50) = N'Status ''quoted''', @p2 DATETIME2 = SYSDATETIME();
DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));
SET @p0 = @p0 + $(Schema).fn0(@p1);
IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));

CREATE TABLE #tmp464 (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);
INSERT INTO #tmp464 (Id, Name, Amount) SELECT o.Total, o.Name, o.Price FROM hr.Employees o;
ALTER TABLE #tmp464 ADD Flag BIT NOT NULL DEFAULT 0;
SELECT t.Id, t.Name INTO #res464 FROM #tmp464 t WHERE t.Amount > 0;
DROP TABLE #tmp464;

-- report query 465
SELECT TOP (67)
    a.Description AS [Key], a.Description, COUNT(*) AS Cnt,
    SUM(a.Total) OVER (PARTITION BY a.Price ORDER BY a.Status) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Price IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM dbo.Orders AS a
    LEFT JOIN Sales.Regions AS j0 ON j0.Description = a.Description AND j0.Status <> 'X'
    LEFT JOIN dbo.Invoices AS j1 ON j1.Id = a.Code AND j1.Status <> 'X'
    LEFT JOIN dbo.Products AS j2 ON j2.Price = a.Amount AND j2.Status <> 'X'
WHERE EXISTS (SELECT 1 FROM hr.Employees e WHERE e.Code = a.Amount)
GROUP BY a.Name, a.Amount
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

-- report query 466
SELECT TOP (86)
    a.Id AS [Key], a.Total, COUNT(*) AS Cnt,
    SUM(a.Id) OVER (PARTITION BY a.Description ORDER BY a.Amount) AS RunningTotal,
    ROW_NUMBER() OVER (ORDER BY a.CreatedDate DESC) AS rn,
    CASE WHEN a.Status > 100 THEN 'high' WHEN a.Status IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket
FROM Sales.Regions AS a
    INNER JOIN Sales.SalesPeople AS j0 ON j0.CreatedDate = a.Name
    INNER JOIN dbo.Categories AS j1 ON j1.Amount = a.Id AND j1.Status <> 'X'
    INNER JOIN Sales.SalesPeople AS j2 ON j2.Id = a.Name AND j2.Status <> 'X'
WHERE a.Code BETWEEN '2020-01-01' AND '2024-12-31' /* range 466 */
GROUP BY a.Description, a.Name
HAVING COUNT(*) > 0
ORDER BY Cnt DESC, [Key];

