-- Batch separators with counts
CREATE TABLE dbo.GoDemo (Id int IDENTITY(1, 1) PRIMARY KEY, Stamp datetime2 DEFAULT SYSDATETIME(), Note varchar(10));
GO
INSERT INTO dbo.GoDemo (Note) VALUES ('x');
GO 10
INSERT dbo.GoDemo (Note) VALUES ('y')
go 3
SELECT COUNT(*) AS Total FROM dbo.GoDemo;
GO
  GO
SELECT 1 AS a
GO -- trailing comment after separator
SELECT 2 AS b
GO /* block */
SELECT 3 AS c;
GO 2
DECLARE @i int = 0;
WHILE @i < 3
BEGIN
    SET @i += 1;
    PRINT 'GO inside a string is not a separator: GO';
END
GO
SELECT 'row' AS word
-- GO in a comment
/*
GO
*/
GO
UPDATE dbo.GoDemo SET Note = 'z' WHERE Id < 5
GO 0
DROP TABLE dbo.GoDemo
GO
