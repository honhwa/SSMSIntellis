-- Rare statements that the engine must tolerate
CREATE QUEUE dbo.q1 WITH STATUS = ON, RETENTION = OFF;
CREATE SERVICE s1 ON QUEUE dbo.q1 ([DEFAULT]);
DECLARE @h uniqueidentifier;
BEGIN DIALOG CONVERSATION @h FROM SERVICE s1 TO SERVICE 's2' ON CONTRACT [DEFAULT] WITH ENCRYPTION = OFF;
SEND ON CONVERSATION @h MESSAGE TYPE [DEFAULT] (N'payload');
WAITFOR (RECEIVE TOP (1) conversation_handle, message_body FROM dbo.q1), TIMEOUT 1000;
END CONVERSATION @h;
CREATE FULLTEXT CATALOG ftc AS DEFAULT;
CREATE PARTITION FUNCTION pf (int) AS RANGE LEFT FOR VALUES (10, 20, 30);
CREATE PARTITION SCHEME ps AS PARTITION pf ALL TO ([PRIMARY]);
CREATE EXTERNAL DATA SOURCE eds WITH (TYPE = HADOOP, LOCATION = 'wasbs://c@a.blob.core.windows.net');
CREATE XML SCHEMA COLLECTION xsc AS N'<schema xmlns="http://www.w3.org/2001/XMLSchema"/>';
CREATE ASSEMBLY asm FROM 0x4D5A WITH PERMISSION_SET = SAFE;
CREATE AGGREGATE dbo.agg (@x int) RETURNS int EXTERNAL NAME asm.[ns.Agg];
CREATE EVENT SESSION es ON SERVER ADD EVENT sqlserver.sql_statement_completed (WHERE duration > 1000) ADD TARGET package0.ring_buffer WITH (MAX_MEMORY = 4096 KB);
ALTER EVENT SESSION es ON SERVER STATE = START;
CREATE RESOURCE POOL rp WITH (MAX_CPU_PERCENT = 50);
CREATE MESSAGE TYPE mt VALIDATION = NONE;
CREATE DEFAULT d1 AS 0;
CREATE RULE r1 AS @x > 0;
CREATE STATISTICS st1 ON dbo.Orders (CustomerId, Status) WITH SAMPLE 50 PERCENT;
CREATE COLUMNSTORE INDEX cci ON dbo.OrderLines (OrderId, ProductId, Qty);
CREATE SPATIAL INDEX si ON dbo.Geo (g) USING GEOGRAPHY_GRID;
CREATE XML INDEX xi ON dbo.Docs (x) USING XML INDEX pxi FOR PATH;
SELECT geography::Point(47.6, -122.3, 4326).STDistance(geography::Point(0, 0, 4326)) AS d;
SELECT hierarchyid::GetRoot().ToString();
DECLARE @bad int = 1 +;

-- Additional section: small DML round trip
BEGIN TRANSACTION;
    INSERT INTO dbo.Categories (CategoryId, Name) VALUES (900, N'Temp');
    UPDATE dbo.Categories SET Name = N'Temp2' WHERE CategoryId = 900;
    SELECT * FROM dbo.Categories WHERE CategoryId = 900;
    DELETE FROM dbo.Categories WHERE CategoryId = 900;
ROLLBACK TRANSACTION;
SELECT COUNT(*) AS Remaining FROM dbo.Categories;
SELECT 'done' AS msg;
