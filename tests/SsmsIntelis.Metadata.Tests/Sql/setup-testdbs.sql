-- Creates IntelisMeta_Aw, IntelisMeta_100k, IntelisMeta_RO (idempotent: drops and recreates only these).
-- Run: sqlcmd -E -S <server> -b -i setup-testdbs.sql   (SQL Server 2016+)
:on error exit
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO
IF ISNULL(CAST(SERVERPROPERTY('ProductMajorVersion') AS int), 0) < 13
    RAISERROR (N'IntelisMeta test databases require SQL Server 2016 or later.', 16, 1);
GO
USE master;
GO
-- Drop previous copies (RO first set back to READ_WRITE).
DECLARE @db sysname, @sql nvarchar(max);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR
    SELECT name FROM sys.databases WHERE name IN (N'IntelisMeta_Aw', N'IntelisMeta_100k', N'IntelisMeta_RO');
OPEN c; FETCH NEXT FROM c INTO @db;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF EXISTS (SELECT 1 FROM sys.databases WHERE name = @db AND is_read_only = 1)
    BEGIN
        SET @sql = N'ALTER DATABASE ' + QUOTENAME(@db) + N' SET READ_WRITE WITH ROLLBACK IMMEDIATE';
        EXEC (@sql);
    END
    SET @sql = N'ALTER DATABASE ' + QUOTENAME(@db) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE';
    EXEC (@sql);
    SET @sql = N'DROP DATABASE ' + QUOTENAME(@db);
    EXEC (@sql);
    FETCH NEXT FROM c INTO @db;
END
CLOSE c; DEALLOCATE c;
GO

/* ===================== 1. IntelisMeta_Aw ===================== */
CREATE DATABASE [IntelisMeta_Aw];
ALTER DATABASE [IntelisMeta_Aw] SET RECOVERY SIMPLE;
GO
USE [IntelisMeta_Aw];
GO
EXEC (N'CREATE SCHEMA Sales');
EXEC (N'CREATE SCHEMA Person');
EXEC (N'CREATE SCHEMA Production');
EXEC (N'CREATE SCHEMA HumanResources');
EXEC (N'CREATE SCHEMA Purchasing');
GO
CREATE TYPE dbo.Phone FROM nvarchar(25) NULL;
CREATE TYPE dbo.TT_Ids AS TABLE (Id int NOT NULL);
CREATE TYPE dbo.TT_Pairs AS TABLE (Id int NOT NULL, Name nvarchar(50) NULL);
CREATE SEQUENCE dbo.SeqOrder AS int START WITH 1 INCREMENT BY 1;
CREATE SEQUENCE Sales.SeqInvoice AS bigint START WITH 1000 INCREMENT BY 5;
GO
-- Edge-case tables (12 + 2 + 2 + 2 + 4 + 4 + 3 + 3 = 32 columns)
CREATE TABLE dbo.EdgeTypes (
    Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name nvarchar(100) NOT NULL,
    Notes nvarchar(max) NULL,
    Blob varbinary(max) NULL,
    Price decimal(19,4) NOT NULL,
    Created datetime2(3) NOT NULL,
    Doc xml NULL,
    Loc geography NULL,
    Phone dbo.Phone NULL,
    Sparse1 int SPARSE NULL,
    Calc AS (Price * 2),
    RowVer rowversion NOT NULL);
CREATE TABLE dbo.[Name With Space] (Id int NOT NULL PRIMARY KEY, [My Col] int NULL);
CREATE TABLE dbo.[Odd]]Name] (Id int NOT NULL PRIMARY KEY, [Col]]X] int NULL);
DECLARE @umlaut nchar(1) = NCHAR(196);
DECLARE @kunde nvarchar(400) = N'CREATE TABLE dbo.Kunde_' + @umlaut + N' (Id int NOT NULL PRIMARY KEY, Name_' + @umlaut + N' nvarchar(50) NULL)';
EXEC (@kunde);
CREATE TABLE dbo.TemporalItemHistory (
    Id int NOT NULL, Name nvarchar(50) NOT NULL,
    ValidFrom datetime2(7) NOT NULL, ValidTo datetime2(7) NOT NULL);
CREATE TABLE dbo.TemporalItem (
    Id int NOT NULL PRIMARY KEY,
    Name nvarchar(50) NOT NULL,
    ValidFrom datetime2(7) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    ValidTo datetime2(7) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (ValidFrom, ValidTo))
    WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = dbo.TemporalItemHistory));
CREATE TABLE dbo.CompKey (A int NOT NULL, B int NOT NULL, V int NULL, CONSTRAINT PK_CompKey PRIMARY KEY (A, B));
CREATE TABLE dbo.CompChild (Id int NOT NULL PRIMARY KEY, A int NOT NULL, B int NOT NULL,
    CONSTRAINT FK_CompChild_CompKey FOREIGN KEY (A, B) REFERENCES dbo.CompKey (A, B));
GO
-- Graph tables, SQL 2017+ only (node 2 + 2 internal cols, edge 1 + 8 internal cols)
IF ISNULL(CAST(SERVERPROPERTY('ProductMajorVersion') AS int), 0) >= 14
BEGIN
    EXEC (N'CREATE TABLE dbo.GNode (Id int NOT NULL, Name nvarchar(50) NULL) AS NODE');
    EXEC (N'CREATE TABLE dbo.GEdge (Since int NULL) AS EDGE');
END
GO
-- 60 generated tables Tbl01..Tbl60 x 9 columns, schema rotates; FKs: Tbl01 self + Tbl02..Tbl29 -> previous table (29)
DECLARE @i int = 1, @n nchar(2), @s sysname, @ps sysname, @sql nvarchar(max);
WHILE @i <= 60
BEGIN
    SET @n  = RIGHT(N'0' + CONVERT(nvarchar(2), @i), 2);
    SET @s  = CHOOSE(@i % 6 + 1, N'dbo', N'Sales', N'Person', N'Production', N'HumanResources', N'Purchasing');
    SET @ps = CHOOSE((@i - 1) % 6 + 1, N'dbo', N'Sales', N'Person', N'Production', N'HumanResources', N'Purchasing');
    SET @sql = N'CREATE TABLE ' + @s + N'.Tbl' + @n + N' (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Tbl' + @n + N' PRIMARY KEY,
        ParentId int NULL, OtherId int NULL, Code nvarchar(20) NOT NULL, Name nvarchar(100) NULL,
        Amount decimal(19,4) NULL, Flag bit NOT NULL DEFAULT 0,
        ModifiedDate datetime2(3) NOT NULL DEFAULT SYSDATETIME(), Rowguid uniqueidentifier NOT NULL DEFAULT NEWID()'
      + CASE WHEN @i = 1 THEN N', CONSTRAINT UQ_Tbl01_Code UNIQUE (Code), CONSTRAINT FK_Tbl01 FOREIGN KEY (ParentId) REFERENCES Sales.Tbl01 (Id)'
             WHEN @i BETWEEN 2 AND 29 THEN N', CONSTRAINT FK_Tbl' + @n + N' FOREIGN KEY (ParentId) REFERENCES ' + @ps + N'.Tbl' + RIGHT(N'0' + CONVERT(nvarchar(2), @i - 1), 2) + N' (Id)'
             ELSE N'' END + N')';
    EXEC (@sql);
    SET @i += 1;
END
GO
-- 20 views, 25 procs, 10 scalar fns, 5 inline TVFs, 5 multi-statement TVFs
DECLARE @i int = 1, @n nchar(2), @s sysname, @sql nvarchar(max);
WHILE @i <= 25
BEGIN
    SET @n = RIGHT(N'0' + CONVERT(nvarchar(2), @i), 2);
    SET @s = CHOOSE(@i % 6 + 1, N'dbo', N'Sales', N'Person', N'Production', N'HumanResources', N'Purchasing');
    IF @i <= 20
    BEGIN
        SET @sql = N'CREATE VIEW ' + @s + N'.Vw' + @n + N' AS SELECT Id, Name, Amount FROM ' + @s + N'.Tbl' + @n;
        EXEC (@sql);
    END
    SET @sql = N'CREATE PROCEDURE ' + @s + N'.Usp' + @n + N' @Id int'
      + CASE WHEN @i % 2 = 0 THEN N', @Name nvarchar(50) = NULL' ELSE N'' END
      + CASE WHEN @i % 3 = 0 THEN N', @Total int OUTPUT' ELSE N'' END
      + N' AS BEGIN SET NOCOUNT ON; '
      + CASE WHEN @i % 3 = 0 THEN N'SET @Total = 0; ' ELSE N'' END
      + N'SELECT Id, Name FROM ' + @s + N'.Tbl' + @n + N' WHERE Id = @Id; END';
    EXEC (@sql);
    IF @i <= 10
    BEGIN
        SET @sql = N'CREATE FUNCTION ' + @s + N'.FnScalar' + @n + N' (@x int) RETURNS int AS BEGIN RETURN @x + 1; END';
        EXEC (@sql);
    END
    IF @i <= 5
    BEGIN
        SET @sql = N'CREATE FUNCTION ' + @s + N'.FnInline' + @n + N' (@Id int) RETURNS TABLE AS RETURN (SELECT Id, Name FROM ' + @s + N'.Tbl' + @n + N' WHERE Id = @Id)';
        EXEC (@sql);
        SET @sql = N'CREATE FUNCTION ' + @s + N'.FnMulti' + @n + N' (@Id int) RETURNS @t TABLE (Id int, Name nvarchar(100)) AS BEGIN INSERT @t SELECT Id, Name FROM ' + @s + N'.Tbl' + @n + N' WHERE Id = @Id; RETURN; END';
        EXEC (@sql);
    END
    SET @i += 1;
END
GO
CREATE SYNONYM dbo.SynTable FOR Sales.Tbl01;
CREATE SYNONYM dbo.SynProc FOR Sales.Usp01;
CREATE SYNONYM dbo.SynMissing FOR dbo.DoesNotExist;
GO

/* ===================== 2. IntelisMeta_100k ===================== */
USE master;
GO
CREATE DATABASE [IntelisMeta_100k];
ALTER DATABASE [IntelisMeta_100k] SET RECOVERY SIMPLE;
GO
USE [IntelisMeta_100k];
GO
SET XACT_ABORT ON;
DECLARE @k int = 0;
WHILE @k < 10
BEGIN
    DECLARE @schemaSql nvarchar(100) = N'CREATE SCHEMA s0' + CONVERT(nvarchar(1), @k);
    EXEC (@schemaSql);
    SET @k += 1;
END
GO
-- 2000 tables T0000..T1999 x 50 columns (C01 PK, C02 int, C03..C50 mixed types); table i in schema s0((i/10)%10);
-- every 10th table (i%10=0) has IDENTITY PK; tables 1..1000 carry FK(C02) -> previous table C01.
SET XACT_ABORT ON;
DECLARE @cols nvarchar(max) =
    (SELECT N', C' + RIGHT(N'0' + CONVERT(nvarchar(2), n), 2) + N' '
          + CASE WHEN n = 2 THEN N'int'
                 ELSE CHOOSE(n % 6 + 1, N'nvarchar(50)', N'bigint', N'varchar(100)', N'datetime2(3)', N'decimal(19,4)', N'bit') END
          + N' NULL'
     FROM (SELECT TOP (50) n = ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) FROM sys.all_objects) x
     WHERE n >= 2 ORDER BY n
     FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)');
DECLARE @i int = 0, @id nchar(4), @s sysname, @ps sysname, @sql nvarchar(max);
BEGIN TRAN;
WHILE @i < 2000
BEGIN
    SET @id = RIGHT(N'0000' + CONVERT(nvarchar(4), @i), 4);
    SET @s  = N's0' + CONVERT(nvarchar(1), (@i / 10) % 10);
    SET @ps = N's0' + CONVERT(nvarchar(1), (((@i - 1) / 10) % 10 + 10) % 10);
    SET @sql = N'CREATE TABLE ' + @s + N'.T' + @id + N' (C01 int '
      + CASE WHEN @i % 10 = 0 THEN N'IDENTITY(1,1) ' ELSE N'' END
      + N'NOT NULL CONSTRAINT PK_T' + @id + N' PRIMARY KEY' + @cols
      + CASE WHEN @i BETWEEN 1 AND 1000
             THEN N', CONSTRAINT FK_T' + @id + N' FOREIGN KEY (C02) REFERENCES ' + @ps + N'.T' + RIGHT(N'0000' + CONVERT(nvarchar(4), @i - 1), 4) + N' (C01)'
             ELSE N'' END + N')';
    EXEC (@sql);
    SET @i += 1;
END
COMMIT;
GO
-- 200 views V0000..V0199 (5 cols) and 200 procs P0000..P0199 (5 params) over tables T0000..T0199
SET XACT_ABORT ON;
DECLARE @i int = 0, @id nchar(4), @s sysname, @sql nvarchar(max);
BEGIN TRAN;
WHILE @i < 200
BEGIN
    SET @id = RIGHT(N'0000' + CONVERT(nvarchar(4), @i), 4);
    SET @s  = N's0' + CONVERT(nvarchar(1), (@i / 10) % 10);
    SET @sql = N'CREATE VIEW ' + @s + N'.V' + @id + N' AS SELECT C01, C02, C03, C04, C05 FROM ' + @s + N'.T' + @id;
    EXEC (@sql);
    SET @sql = N'CREATE PROCEDURE ' + @s + N'.P' + @id
      + N' @p1 int, @p2 bigint = NULL, @p3 nvarchar(50) = NULL, @p4 datetime2(3) = NULL, @p5 int = NULL OUTPUT'
      + N' AS BEGIN SET NOCOUNT ON; SET @p5 = @p1; SELECT C01 FROM ' + @s + N'.T' + @id + N' WHERE C01 = @p1; END';
    EXEC (@sql);
    SET @i += 1;
END
COMMIT;
GO

/* ===================== 3. IntelisMeta_RO ===================== */
USE master;
GO
CREATE DATABASE [IntelisMeta_RO];
ALTER DATABASE [IntelisMeta_RO] SET RECOVERY SIMPLE;
GO
USE [IntelisMeta_RO];
GO
CREATE TABLE dbo.R1 (Id int IDENTITY(1,1) NOT NULL PRIMARY KEY, Name nvarchar(50) NULL, Val decimal(19,4) NULL);
CREATE TABLE dbo.R2 (Id int IDENTITY(1,1) NOT NULL PRIMARY KEY, Name nvarchar(50) NULL, Val decimal(19,4) NULL, R1Id int NULL,
    CONSTRAINT FK_R2_R1 FOREIGN KEY (R1Id) REFERENCES dbo.R1 (Id));
CREATE TABLE dbo.R3 (Id int IDENTITY(1,1) NOT NULL PRIMARY KEY, Name nvarchar(50) NULL, Val decimal(19,4) NULL);
CREATE TABLE dbo.R4 (Id int IDENTITY(1,1) NOT NULL PRIMARY KEY, Name nvarchar(50) NULL, Val decimal(19,4) NULL);
CREATE TABLE dbo.R5 (Id int IDENTITY(1,1) NOT NULL PRIMARY KEY, Name nvarchar(50) NULL, Val decimal(19,4) NULL);
GO
CREATE VIEW dbo.VwR1 AS SELECT Id, Name FROM dbo.R1;
GO
CREATE PROCEDURE dbo.UspR1 @Id int, @Name nvarchar(50) = NULL AS BEGIN SET NOCOUNT ON; SELECT Id, Name FROM dbo.R1 WHERE Id = @Id; END;
GO
USE master;
GO
ALTER DATABASE [IntelisMeta_RO] SET READ_ONLY WITH ROLLBACK IMMEDIATE;
GO
