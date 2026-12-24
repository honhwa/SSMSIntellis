-- Bracketed and double-quoted identifiers
SET QUOTED_IDENTIFIER ON;
GO
SELECT [c].[CustomerId], [c].[First Name], [c].[Weird]]Name], [c].[select], [c].[from]
FROM [dbo].[Customers] AS [c]
WHERE [c].[Last Name] = 'x';

SELECT "o"."OrderId", "o"."Order Date", "o"."a""b"
FROM "dbo"."Orders" AS "o";

SELECT t.[ ] AS blank, t.[]] AS bracket, t.[a.b] AS dotted, t.[a b c] AS spaced
FROM [Some Database].[My Schema].[Table With Spaces & Symbols!] AS t;

CREATE TABLE [dbo].[Straße] ([StraßeId] int NOT NULL PRIMARY KEY, [Größe] int NULL);
SELECT s.[Größe] FROM dbo.[Straße] AS s;

CREATE TABLE dbo.[Order] ([Index] int, [Key] int, [Table] sysname, [User] sysname);
SELECT [Index], [Key], [Table], [User] FROM dbo.[Order] WHERE [Key] > 1;

SELECT * FROM [master].[sys].[objects];
SELECT * FROM [My.Server].[db].[sch].[obj];
SELECT 1 AS [alias with ] bracket], 2 AS "alias with quote";
SELECT [unterminated identifier

-- Additional section: small DML round trip
BEGIN TRANSACTION;
    INSERT INTO dbo.Categories (CategoryId, Name) VALUES (900, N'Temp');
    UPDATE dbo.Categories SET Name = N'Temp2' WHERE CategoryId = 900;
    SELECT * FROM dbo.Categories WHERE CategoryId = 900;
    DELETE FROM dbo.Categories WHERE CategoryId = 900;
ROLLBACK TRANSACTION;
SELECT COUNT(*) AS Remaining FROM dbo.Categories;
SELECT 'done' AS msg;
