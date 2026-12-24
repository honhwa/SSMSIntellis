-- STRING_SPLIT and TRIM
DECLARE @csv nvarchar(200) = N' red, green ,blue,,  yellow ';

SELECT value FROM STRING_SPLIT(@csv, N',');
SELECT TRIM(value) AS color FROM STRING_SPLIT(@csv, ',') WHERE TRIM(value) <> '';
SELECT value, ordinal FROM STRING_SPLIT(@csv, ',', 1) ORDER BY ordinal;

SELECT c.CustomerId, TRIM(s.value) AS tag
FROM dbo.Customers AS c
CROSS APPLY STRING_SPLIT(c.Email, N'@') AS s;

SELECT TRIM('  padded  ') AS a,
       TRIM(LEADING '0' FROM '000123') AS b,
       TRIM(TRAILING '.' FROM 'end...') AS c,
       TRIM(BOTH 'x' FROM 'xxhixx') AS d,
       TRIM('#!' FROM '#!tag!#') AS e,
       LTRIM(RTRIM(' old ')) AS f,
       TRIM(CHAR(9) + CHAR(32) FROM N'	 tabbed ') AS g;

SELECT STRING_AGG(TRIM(p.Name), N', ') WITHIN GROUP (ORDER BY p.Name) AS names
FROM dbo.Products AS p;

SELECT * FROM dbo.Customers WHERE TRIM(FirstName) = N'Ann' AND TRIM(BOTH ' ' FROM LastName) LIKE N'S%';
SELECT TRIM(LEADING FROM

-- Additional section: small DML round trip
BEGIN TRANSACTION;
    INSERT INTO dbo.Categories (CategoryId, Name) VALUES (900, N'Temp');
    UPDATE dbo.Categories SET Name = N'Temp2' WHERE CategoryId = 900;
    SELECT * FROM dbo.Categories WHERE CategoryId = 900;
    DELETE FROM dbo.Categories WHERE CategoryId = 900;
ROLLBACK TRANSACTION;
SELECT COUNT(*) AS Remaining FROM dbo.Categories;
SELECT 'done' AS msg;
