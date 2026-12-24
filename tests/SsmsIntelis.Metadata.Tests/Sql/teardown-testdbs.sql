-- Drops ONLY IntelisMeta_Aw, IntelisMeta_100k, IntelisMeta_RO. Run: sqlcmd -E -S <server> -b -i teardown-testdbs.sql
:on error exit
USE master;
GO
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
