-- DML trigger that writes an audit trail
CREATE TRIGGER dbo.trgOrdersAudit
ON dbo.Orders
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF TRIGGER_NESTLEVEL(OBJECT_ID('dbo.trgOrdersAudit')) > 1 RETURN;

    DECLARE @op char(1) =
        CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'U'
             WHEN EXISTS (SELECT 1 FROM inserted) THEN 'I'
             ELSE 'D' END;

    INSERT INTO dbo.OrdersAudit (OrderId, Operation, OldStatus, NewStatus, ChangedBy, ChangedAt)
    SELECT COALESCE(i.OrderId, d.OrderId), @op, d.Status, i.Status, SUSER_SNAME(), SYSUTCDATETIME()
    FROM inserted AS i
    FULL OUTER JOIN deleted AS d ON d.OrderId = i.OrderId;

    IF UPDATE(TotalDue) AND @op = 'U'
    BEGIN
        IF EXISTS (SELECT 1 FROM inserted AS i JOIN deleted AS d ON d.OrderId = i.OrderId WHERE i.TotalDue < 0)
        BEGIN
            ROLLBACK TRANSACTION;
            THROW 50010, N'Negative totals are not allowed', 1;
        END
    END
END
GO

CREATE TRIGGER dbo.trgInsteadOfView ON dbo.vCustomerOrders INSTEAD OF DELETE
AS
    DELETE c FROM dbo.Customers AS c JOIN deleted AS d ON d.CustomerId = c.CustomerId;
GO

DISABLE TRIGGER dbo.trgOrdersAudit ON dbo.Orders;
ENABLE TRIGGER ALL ON DATABASE;
GO
CREATE TRIGGER trgDdl ON DATABASE FOR CREATE_TABLE, DROP_TABLE AS
BEGIN
    DECLARE @e xml = EVENTDATA();
    PRINT @e.value('(/EVENT_INSTANCE/ObjectName)[1]', 'sysname');
END
GO
