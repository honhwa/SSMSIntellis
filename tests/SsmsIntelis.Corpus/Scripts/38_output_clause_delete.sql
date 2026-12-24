-- OUTPUT with archiving pattern inside a transaction
BEGIN TRAN;

DELETE TOP (1000) o
OUTPUT deleted.OrderId, deleted.CustomerId, deleted.OrderDate, deleted.Status, deleted.TotalDue
  INTO Archive.Orders (OrderId, CustomerId, OrderDate, Status, TotalDue)
FROM dbo.Orders AS o
WHERE o.OrderDate < DATEADD(YEAR, -5, SYSDATETIME())
  AND NOT EXISTS (SELECT 1 FROM dbo.OrderLines ol WHERE ol.OrderId = o.OrderId AND ol.Qty < 0);

IF @@ROWCOUNT = 0
BEGIN
    ROLLBACK;
    PRINT 'nothing to archive';
END
ELSE COMMIT;

SAVE TRANSACTION sp1;
ROLLBACK TRANSACTION sp1;
BEGIN DISTRIBUTED TRANSACTION;
COMMIT TRAN;
BEGIN TRANSACTION archive_tx WITH MARK 'archive run';
COMMIT TRANSACTION archive_tx;

SELECT XACT_STATE() AS xs, @@TRANCOUNT AS tc;
DECLARE @moved TABLE (id int);
UPDATE dbo.Orders SET Status = 9 OUTPUT inserted.OrderId INTO @moved WHERE OrderDate < '2000-01-01';
SELECT COUNT(*) FROM @moved;
MERGE INTO dbo.Orders AS t USING @moved AS m ON t.OrderId = m.id WHEN MATCHED THEN DELETE OUTPUT deleted.*;
BEGIN TRAN

-- Additional section: procedure call and checks
DECLARE @rc int, @out int;
EXEC @rc = dbo.uspGetOrders @CustomerId = 1, @Count = @out OUTPUT;
IF @rc <> 0 OR @out IS NULL
BEGIN
    PRINT N'unexpected result';
END
SELECT @rc AS ReturnCode, @out AS Cnt;
SELECT TOP (5) * FROM sys.objects ORDER BY create_date DESC;
SELECT name, type_desc FROM sys.tables WHERE name LIKE N'%Order%';
