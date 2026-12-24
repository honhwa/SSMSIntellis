-- Table value constructors and APPLY with VALUES
SELECT v.n, v.s
FROM (VALUES (1, 'one'), (2, 'two'), (3, 'three')) AS v (n, s);

SELECT c.CustomerId, m.MetricName, m.MetricValue
FROM dbo.Customers c
CROSS APPLY (VALUES ('first', c.FirstName), ('last', c.LastName), ('mail', c.Email)) AS m (MetricName, MetricValue);

SELECT MAX(x.v) AS mx
FROM dbo.Orders o
CROSS APPLY (VALUES (o.TotalDue), (o.TotalDue * 2), (-o.TotalDue)) AS x (v);

SELECT * FROM (VALUES (1), (2)) AS t(a) WHERE a IN (SELECT a FROM (VALUES (2), (3)) AS u(a));
SELECT t.* FROM (VALUES (N'x', 1), (N'y''z', 2)) t (name, id);

SELECT * FROM OPENROWSET(BULK 'C:\data\file.csv', SINGLE_CLOB) AS r;
SELECT * FROM OPENQUERY(LinkedSrv, 'SELECT 1 AS a') q;
SELECT * FROM [LinkedSrv].[remoteDb].[dbo].[RemoteTable] r WHERE r.Id = 1;
SELECT * FROM OPENDATASOURCE('SQLNCLI', 'Data Source=x;').db.dbo.t;
SELECT * FROM sys.dm_exec_requests r CROSS APPLY sys.dm_exec_sql_text(r.sql_handle) t CROSS APPLY sys.dm_exec_query_plan(r.plan_handle) p;
SELECT * FROM fn_my_permissions(NULL, 'DATABASE');
SELECT * FROM (VALUES (1, 2),

-- Additional section: small DML round trip
BEGIN TRANSACTION;
    INSERT INTO dbo.Categories (CategoryId, Name) VALUES (900, N'Temp');
    UPDATE dbo.Categories SET Name = N'Temp2' WHERE CategoryId = 900;
    SELECT * FROM dbo.Categories WHERE CategoryId = 900;
    DELETE FROM dbo.Categories WHERE CategoryId = 900;
ROLLBACK TRANSACTION;
SELECT COUNT(*) AS Remaining FROM dbo.Categories;
SELECT 'done' AS msg;
