-- SPIKE-005 scenario script. Context for Copilot only. Never execute it (NOEXEC keeps it harmless if you do).
SET NOEXEC ON;
GO

CREATE TABLE dbo.Customers
(
    CustomerId   int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
    CustomerName nvarchar(200)     NOT NULL,
    Email        nvarchar(320)     NULL,
    CountryCode  char(2)           NOT NULL,
    CreatedAt    datetime2(3)      NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.Products
(
    ProductId   int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
    ProductName nvarchar(200)     NOT NULL,
    Category    nvarchar(100)     NOT NULL,
    UnitPrice   decimal(12,2)     NOT NULL
);

CREATE TABLE dbo.Orders
(
    OrderId    int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Orders PRIMARY KEY,
    CustomerId int               NOT NULL CONSTRAINT FK_Orders_Customers REFERENCES dbo.Customers (CustomerId),
    OrderDate  datetime2(3)      NOT NULL,
    Status     varchar(20)       NOT NULL
);

CREATE TABLE dbo.OrderLines
(
    OrderLineId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrderLines PRIMARY KEY,
    OrderId     int               NOT NULL CONSTRAINT FK_OrderLines_Orders REFERENCES dbo.Orders (OrderId),
    ProductId   int               NOT NULL CONSTRAINT FK_OrderLines_Products REFERENCES dbo.Products (ProductId),
    Quantity    int               NOT NULL,
    UnitPrice   decimal(12,2)     NOT NULL
);
GO

SELECT c.CustomerName, o.OrderId, o.OrderDate
FROM dbo.Orders AS o
JOIN dbo.Customers AS c ON c.CustomerId = o.CustomerId
WHERE o.Status = 'Shipped';
GO

-- NES area: used by scenarios 7 and 8 (see OWNER_STEPS.md)
SELECT p.ProductName, p.Category, p.UnitPrice
FROM dbo.Products AS p
WHERE p.UnitPrice > 100
ORDER BY p.UnitPrice DESC;
GO

-- ===== scenario area: click on the next EMPTY line below for each scenario =====



























































