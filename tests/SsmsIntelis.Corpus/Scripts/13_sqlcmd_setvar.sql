:setvar DatabaseName IntelisTest
:setvar SchemaName dbo
:setvar RowLimit 100
:on error exit
:r $(ScriptDir)\common.sql
USE [$(DatabaseName)];
GO
PRINT N'Deploying to $(DatabaseName) on $(ServerName)';
GO
SELECT TOP ($(RowLimit)) o.OrderId, o.TotalDue
FROM [$(SchemaName)].Orders AS o
WHERE o.OrderDate >= '$(StartDate)'
ORDER BY o.OrderId;
GO
IF DB_ID(N'$(DatabaseName)') IS NULL
    RAISERROR(N'Database $(DatabaseName) is missing', 16, 1);
GO
:setvar Suffix _backup
SELECT * INTO [$(SchemaName)].[Orders$(Suffix)] FROM $(SchemaName).Orders;
GO
EXEC xp_cmdshell 'echo $(DatabaseName)';
:ERROR stderr
:out $(OutFile)
SELECT $(RowLimit) AS lim, '$(DatabaseName)' AS db, $(Missing) AS broken;
GO
:out stdout
:exit(SELECT 0)

-- Additional section: small DML round trip
BEGIN TRANSACTION;
    INSERT INTO dbo.Categories (CategoryId, Name) VALUES (900, N'Temp');
    UPDATE dbo.Categories SET Name = N'Temp2' WHERE CategoryId = 900;
    SELECT * FROM dbo.Categories WHERE CategoryId = 900;
    DELETE FROM dbo.Categories WHERE CategoryId = 900;
ROLLBACK TRANSACTION;
SELECT COUNT(*) AS Remaining FROM dbo.Categories;
SELECT 'done' AS msg;
