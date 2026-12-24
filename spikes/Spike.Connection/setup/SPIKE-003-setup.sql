/*
  SPIKE-003 setup (idempotent, safe to run repeatedly).
  Run in SSMS with Windows authentication against the PRIMARY instance from OWNER_STEPS.md
  (default: localhost; alternative: localhost\SQL2025). Needs sysadmin (or dbcreator + securityadmin).

  What it does:
    - creates databases IntelisA and IntelisB if they are missing
    - creates one small marker table in each (dbo.OnlyInIntelisA / dbo.OnlyInIntelisB) so they are distinguishable
    - creates a database user for the EXISTING login intelis_sql in both and adds it to db_datareader
  What it does NOT do:
    - it never creates, alters or enables the login, and never touches any password
*/
SET NOCOUNT ON;

IF SUSER_ID(N'intelis_sql') IS NULL
BEGIN
    RAISERROR(N'Login intelis_sql does not exist on this instance. Create it first (this script does not create logins). Nothing was changed.', 16, 1);
END
ELSE
BEGIN
    IF DB_ID(N'IntelisA') IS NULL EXEC (N'CREATE DATABASE [IntelisA];');
    IF DB_ID(N'IntelisB') IS NULL EXEC (N'CREATE DATABASE [IntelisB];');

    CREATE TABLE #verify
    (
        database_name sysname NOT NULL,
        marker_table  sysname NULL,
        user_exists   bit     NOT NULL,
        is_datareader bit     NOT NULL
    );

    DECLARE @db sysname, @marker sysname, @proc nvarchar(300), @sql nvarchar(max);
    DECLARE dbs CURSOR LOCAL FAST_FORWARD FOR
        SELECT v.db, v.marker FROM (VALUES (N'IntelisA', N'OnlyInIntelisA'), (N'IntelisB', N'OnlyInIntelisB')) AS v(db, marker);
    OPEN dbs;
    FETCH NEXT FROM dbs INTO @db, @marker;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @proc = QUOTENAME(@db) + N'.sys.sp_executesql';
        SET @sql = N'
IF OBJECT_ID(N''dbo.' + @marker + N''', N''U'') IS NULL
    EXEC (N''CREATE TABLE dbo.' + @marker + N' (Id int NOT NULL PRIMARY KEY, Label nvarchar(50) NOT NULL);'');
EXEC (N''IF NOT EXISTS (SELECT 1 FROM dbo.' + @marker + N') INSERT dbo.' + @marker + N' (Id, Label) VALUES (1, DB_NAME());'');
IF DATABASE_PRINCIPAL_ID(N''intelis_sql'') IS NULL
    CREATE USER [intelis_sql] FOR LOGIN [intelis_sql];
IF ISNULL(IS_ROLEMEMBER(N''db_datareader'', N''intelis_sql''), 0) = 0
    ALTER ROLE [db_datareader] ADD MEMBER [intelis_sql];
INSERT #verify (database_name, marker_table, user_exists, is_datareader)
SELECT DB_NAME(),
       (SELECT TOP (1) name FROM sys.tables WHERE name = N''' + @marker + N'''),
       CASE WHEN DATABASE_PRINCIPAL_ID(N''intelis_sql'') IS NULL THEN 0 ELSE 1 END,
       ISNULL(IS_ROLEMEMBER(N''db_datareader'', N''intelis_sql''), 0);';
        EXEC @proc @sql;
        FETCH NEXT FROM dbs INTO @db, @marker;
    END
    CLOSE dbs;
    DEALLOCATE dbs;

    -- Result 1: expect two rows, marker_table filled, user_exists = 1, is_datareader = 1.
    SELECT @@SERVERNAME AS server_name, database_name, marker_table, user_exists, is_datareader FROM #verify ORDER BY database_name;

    -- Result 2: warnings only (nothing is changed). sql_auth_enabled must be 1 and login_disabled must be 0
    -- for the Change Connection step with intelis_sql.
    SELECT CASE WHEN CONVERT(int, SERVERPROPERTY('IsIntegratedSecurityOnly')) = 1 THEN 0 ELSE 1 END AS sql_auth_enabled,
           sp.is_disabled AS login_disabled,
           sp.default_database_name AS login_default_database
    FROM sys.server_principals AS sp
    WHERE sp.name = N'intelis_sql';

    DROP TABLE #verify;
END
