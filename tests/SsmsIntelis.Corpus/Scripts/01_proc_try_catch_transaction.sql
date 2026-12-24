-- Order intake procedure with TRY/CATCH and an explicit transaction
CREATE OR ALTER PROCEDURE dbo.uspAddOrderSafe
    @CustomerId int,
    @OrderDate date = NULL,
    @Lines dbo.OrderIdList READONLY,
    @NewOrderId int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @started bit = 0;
    DECLARE @msg nvarchar(2048), @sev int, @state int;

    BEGIN TRY
        IF @@TRANCOUNT = 0
        BEGIN
            BEGIN TRANSACTION;
            SET @started = 1;
        END

        IF NOT EXISTS (SELECT 1 FROM dbo.Customers WHERE CustomerId = @CustomerId)
            THROW 50001, 'Unknown customer', 1;

        INSERT INTO dbo.Orders (CustomerId, OrderDate, Status, TotalDue)
        VALUES (@CustomerId, COALESCE(@OrderDate, CAST(SYSDATETIME() AS date)), 0, 0);

        SET @NewOrderId = SCOPE_IDENTITY();

        INSERT INTO dbo.OrderLines (OrderId, LineNo, ProductId, Qty, UnitPrice)
        SELECT @NewOrderId, ROW_NUMBER() OVER (ORDER BY l.Id), l.Id, 1, p.ListPrice
        FROM @Lines AS l
        JOIN dbo.Products AS p ON p.ProductId = l.Id;

        UPDATE o
           SET TotalDue = (SELECT SUM(ol.LineTotal) FROM dbo.OrderLines ol WHERE ol.OrderId = o.OrderId)
          FROM dbo.Orders AS o
         WHERE o.OrderId = @NewOrderId;

        IF @started = 1 COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        SELECT @msg = ERROR_MESSAGE(), @sev = ERROR_SEVERITY(), @state = ERROR_STATE();
        IF XACT_STATE() <> 0 AND @started = 1
            ROLLBACK TRANSACTION;
        SET @NewOrderId = NULL;
        RAISERROR (@msg, @sev, @state);
    END CATCH
END
GO
