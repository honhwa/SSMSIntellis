-- Scalar, inline table-valued and multi-statement functions
CREATE FUNCTION dbo.fnFullName2 (@First nvarchar(50), @Last nvarchar(50))
RETURNS nvarchar(101)
WITH SCHEMABINDING, RETURNS NULL ON NULL INPUT
AS
BEGIN
    RETURN LTRIM(RTRIM(@First)) + N' ' + LTRIM(RTRIM(@Last));
END
GO

CREATE FUNCTION dbo.fnOrdersByCustomer2 (@CustomerId int)
RETURNS TABLE
AS
RETURN
(
    SELECT o.OrderId, o.OrderDate, o.TotalDue
    FROM dbo.Orders AS o
    WHERE o.CustomerId = @CustomerId
);
GO

CREATE FUNCTION dbo.fnTopLines (@OrderId int, @Top int)
RETURNS @result TABLE (LineNo int, ProductId int, LineTotal money)
AS
BEGIN
    INSERT INTO @result
    SELECT TOP (@Top) ol.LineNo, ol.ProductId, ol.LineTotal
    FROM dbo.OrderLines AS ol
    WHERE ol.OrderId = @OrderId
    ORDER BY ol.LineTotal DESC;

    IF NOT EXISTS (SELECT 1 FROM @result)
        INSERT @result VALUES (0, 0, 0);

    RETURN;
END
GO

SELECT dbo.fnFullName2(c.FirstName, c.LastName) AS nm, f.OrderId
FROM dbo.Customers AS c
CROSS APPLY dbo.fnOrdersByCustomer2(c.CustomerId) AS f
OUTER APPLY dbo.fnTopLines(f.OrderId, 3) AS t;
GO
