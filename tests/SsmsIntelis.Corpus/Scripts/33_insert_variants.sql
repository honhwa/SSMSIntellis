-- INSERT variants
INSERT INTO dbo.Customers (FirstName, LastName, Email, CreatedAt)
VALUES (N'Ann', N'Lee', N'ann@example.com', SYSDATETIME()),
       (N'Bob', N'O''Hara', NULL, '2024-01-01');

INSERT dbo.Categories (CategoryId, Name) SELECT 1, N'A' UNION ALL SELECT 2, N'B';

INSERT INTO dbo.Orders (CustomerId, OrderDate, Status, TotalDue)
OUTPUT inserted.OrderId, inserted.CustomerId INTO #new (OrderId, CustomerId)
SELECT c.CustomerId, GETDATE(), 0, 0 FROM dbo.Customers c WHERE c.Email IS NOT NULL;

INSERT INTO dbo.Orders DEFAULT VALUES;
INSERT INTO dbo.Orders WITH (TABLOCK) (CustomerId) EXEC dbo.uspGetOrders @CustomerId = 1;

SET IDENTITY_INSERT dbo.Customers ON;
INSERT INTO dbo.Customers (CustomerId, FirstName, LastName, CreatedAt) VALUES (999, 'X', 'Y', '2024-01-01');
SET IDENTITY_INSERT dbo.Customers OFF;

INSERT INTO @tv (a, b) VALUES (1, 2);
INSERT INTO #tmp SELECT * FROM dbo.Orders;
INSERT INTO sales.Orders (SalesPersonId, Amount) SELECT TOP 5 SalesPersonId, Amount FROM sales.Orders ORDER BY Amount;
INSERT INTO dbo.Orders (CustomerId, OrderDate)
VALUES (1, '2024-01-01'),
       (2,

-- Additional section: small DML round trip
BEGIN TRANSACTION;
    INSERT INTO dbo.Categories (CategoryId, Name) VALUES (900, N'Temp');
    UPDATE dbo.Categories SET Name = N'Temp2' WHERE CategoryId = 900;
    SELECT * FROM dbo.Categories WHERE CategoryId = 900;
    DELETE FROM dbo.Categories WHERE CategoryId = 900;
ROLLBACK TRANSACTION;
SELECT COUNT(*) AS Remaining FROM dbo.Categories;
SELECT 'done' AS msg;
