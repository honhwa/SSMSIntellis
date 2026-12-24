-- MERGE with OUTPUT into a table variable
DECLARE @changes TABLE (
    Action nvarchar(10) NOT NULL,
    ProductId int NOT NULL,
    OldPrice money NULL,
    NewPrice money NULL
);

MERGE dbo.Products AS tgt
USING (
    VALUES (1, N'Widget', 1, 9.99),
           (2, N'Gadget', 1, 19.50),
           (3, N'Doohickey', 2, 4.25)
) AS src (ProductId, Name, CategoryId, ListPrice)
    ON tgt.ProductId = src.ProductId
WHEN MATCHED AND (tgt.ListPrice <> src.ListPrice OR tgt.Name <> src.Name) THEN
    UPDATE SET tgt.ListPrice = src.ListPrice,
               tgt.Name = src.Name
WHEN NOT MATCHED BY TARGET THEN
    INSERT (ProductId, Name, CategoryId, ListPrice)
    VALUES (src.ProductId, src.Name, src.CategoryId, src.ListPrice)
WHEN NOT MATCHED BY SOURCE AND tgt.CategoryId = 99 THEN
    DELETE
OUTPUT $action,
       COALESCE(inserted.ProductId, deleted.ProductId),
       deleted.ListPrice,
       inserted.ListPrice
  INTO @changes (Action, ProductId, OldPrice, NewPrice);

SELECT c.Action, c.ProductId, c.OldPrice, c.NewPrice
FROM @changes AS c
ORDER BY c.Action, c.ProductId;

-- OUTPUT on a plain UPDATE
UPDATE dbo.Orders
   SET Status = 2
OUTPUT inserted.OrderId, deleted.Status AS OldStatus, inserted.Status AS NewStatus
 WHERE OrderDate < DATEADD(DAY, -30, GETDATE())
   AND Status = 1;
GO
