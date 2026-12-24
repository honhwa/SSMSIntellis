-- Control flow
DECLARE @i int = 0, @limit int = 10, @name sysname = DB_NAME();

WHILE @i < @limit
BEGIN
    SET @i += 1;
    IF @i = 3 CONTINUE;
    IF @i > 7 BREAK;
    ELSE IF @i % 2 = 0
    BEGIN
        PRINT 'even ' + CAST(@i AS varchar(5));
    END
    ELSE
        PRINT 'odd';
END

IF OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL AND @name <> N'master'
    SELECT 'exists';
ELSE
BEGIN
    RAISERROR('missing %s', 10, 1, @name) WITH NOWAIT;
END

lbl_retry:
SET @i -= 1;
IF @i > 5 GOTO lbl_retry;

WAITFOR DELAY '00:00:01';
WAITFOR TIME '23:59:59';

BEGIN TRY
    SELECT 1 / 0;
END TRY
BEGIN CATCH
    PRINT ERROR_NUMBER();
    THROW;
END CATCH

RETURN;
SELECT 'unreachable';
EXEC @i = dbo.uspGetOrders @CustomerId = 1, @From = '2024-01-01', @Count = @limit OUTPUT;
EXEC dbo.uspGetOrders 1, DEFAULT, @limit OUT;
