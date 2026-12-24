-- Multi-part names, cross-database, four-part, synonyms
SELECT * FROM IntelisTest.dbo.Orders;
SELECT * FROM IntelisTest..Orders;
SELECT * FROM master.sys.databases WHERE name = DB_NAME();
SELECT * FROM msdb.dbo.sysjobs j JOIN msdb.dbo.sysjobhistory h ON h.job_id = j.job_id;
SELECT * FROM [SRV01].[IntelisTest].[dbo].[Orders];
SELECT * FROM SRV01.IntelisTest..Orders;
SELECT o.OrderId FROM IntelisTest.dbo.Orders o WHERE o.OrderId > 1;
SELECT dbo.Orders.OrderId, dbo.Customers.FirstName FROM dbo.Orders JOIN dbo.Customers ON dbo.Customers.CustomerId = dbo.Orders.CustomerId;
SELECT IntelisTest.dbo.Orders.OrderId FROM IntelisTest.dbo.Orders;
SELECT Orders.OrderId FROM Orders;
SELECT sys.objects.name FROM sys.objects;
SELECT * FROM sys.sql_modules m JOIN sys.objects o ON o.object_id = m.object_id WHERE o.type IN ('P', 'FN', 'IF', 'TF', 'V');
SELECT * FROM INFORMATION_SCHEMA.COLUMNS c WHERE c.TABLE_NAME = 'Orders' ORDER BY c.ORDINAL_POSITION;
SELECT * FROM dbo.Cust;
SELECT OBJECT_NAME(object_id), OBJECT_SCHEMA_NAME(object_id) + '.' + OBJECT_NAME(object_id) FROM sys.all_sql_modules;
SELECT * FROM tempdb.sys.objects WHERE name LIKE '#%';
SELECT * FROM ::fn_virtualfilestats(NULL, NULL);
SELECT dbo.fnFullName(N'a', N'b'), IntelisTest.dbo.fnFullName(N'a', N'b'), [dbo].[fnFullName](N'a', N'b');
SELECT x.* FROM IntelisTest.dbo.fnOrdersByCustomer(1) x;
SELECT * FROM a.b.c.d.e;
SELECT * FROM ..t;
SELECT * FROM .t;
SELECT * FROM a..;
SELECT * FROM a.b..c;
USE IntelisTest; SELECT * FROM Sales.Orders; USE tempdb;
SELECT * FROM IntelisTest.

-- Additional section: reporting queries
SELECT c.CustomerId, c.FirstName, c.LastName
FROM dbo.Customers AS c
WHERE c.CreatedAt >= '2024-01-01'
ORDER BY c.LastName, c.FirstName;

SELECT p.ProductId, p.Name, p.ListPrice
FROM dbo.Products AS p
WHERE p.ListPrice IS NOT NULL
  AND p.CategoryId IN (1, 2, 3)
ORDER BY p.ListPrice DESC;
