-- Procedure definition features
CREATE PROCEDURE dbo.uspSearchOrders
    @CustomerId int = NULL,
    @FromDate date = '1900-01-01',
    @ToDate date = NULL,
    @Status tinyint = NULL,
    @PageSize int = 50,
    @PageNo int = 1,
    @Total int = NULL OUTPUT,
    @Debug bit = 0
WITH RECOMPILE, EXECUTE AS OWNER
AS
SET NOCOUNT ON;

SELECT @Total = COUNT(*)
FROM dbo.Orders o
WHERE (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
  AND o.OrderDate >= @FromDate
  AND (@ToDate IS NULL OR o.OrderDate < @ToDate)
  AND (@Status IS NULL OR o.Status = @Status);

SELECT o.OrderId, o.CustomerId, o.OrderDate, o.Status, o.TotalDue
FROM dbo.Orders o
WHERE (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
  AND o.OrderDate >= @FromDate
  AND (@ToDate IS NULL OR o.OrderDate < @ToDate)
  AND (@Status IS NULL OR o.Status = @Status)
ORDER BY o.OrderDate DESC, o.OrderId
OFFSET (@PageNo - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY
OPTION (RECOMPILE);

IF @Debug = 1
    PRINT CONCAT('Total=', @Total, ' page=', @PageNo);
GO
EXEC dbo.uspSearchOrders @CustomerId = 5, @Total = NULL;
EXEC dbo.uspSearchOrders;
EXEC dbo.uspSearchOrders 5, '2024-01-01', @Debug = 1;
EXEC [dbo].[uspSearchOrders] @CustomerId = 5, @;
