-- Permissions and admin statements
CREATE LOGIN [corp\reader] FROM WINDOWS WITH DEFAULT_DATABASE = [master];
CREATE LOGIN app_login WITH PASSWORD = 'Placeholder#Only1', CHECK_POLICY = ON;
CREATE USER reader FOR LOGIN [corp\reader] WITH DEFAULT_SCHEMA = dbo;
CREATE ROLE report_readers AUTHORIZATION dbo;
ALTER ROLE report_readers ADD MEMBER reader;
ALTER SERVER ROLE sysadmin ADD MEMBER app_login;
GRANT SELECT, EXECUTE ON SCHEMA::Sales TO report_readers;
GRANT SELECT ON OBJECT::dbo.Orders (OrderId, TotalDue) TO reader WITH GRANT OPTION;
DENY DELETE ON dbo.Orders TO reader CASCADE;
REVOKE INSERT, UPDATE ON dbo.Orders FROM reader;
GRANT VIEW DEFINITION TO reader;
EXECUTE AS USER = 'reader';
SELECT USER_NAME(), SUSER_SNAME();
REVERT;
ALTER DATABASE IntelisTest SET RECOVERY SIMPLE WITH NO_WAIT;
ALTER DATABASE [Intelis Test] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
BACKUP DATABASE IntelisTest TO DISK = N'C:\backup\it.bak' WITH COMPRESSION, CHECKSUM, STATS = 10;
RESTORE VERIFYONLY FROM DISK = N'C:\backup\it.bak';
DBCC CHECKDB (IntelisTest) WITH NO_INFOMSGS;
DBCC SHRINKFILE (1, 100);
CHECKPOINT;
USE master;
USE [IntelisTest];
KILL 55;
SHUTDOWN WITH NOWAIT;
SELECT HAS_PERMS_BY_NAME('dbo.Orders', 'OBJECT', 'SELECT');
CREATE CERTIFICATE c1 WITH SUBJECT = 'x';
DROP USER IF EXISTS reader;
GRANT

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
