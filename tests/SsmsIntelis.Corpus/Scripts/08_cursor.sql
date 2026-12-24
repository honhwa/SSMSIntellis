-- Cursor loop
DECLARE @id int, @name nvarchar(100), @total money;
DECLARE cur CURSOR LOCAL FAST_FORWARD READ_ONLY FOR
    SELECT c.CustomerId, c.FirstName + N' ' + c.LastName, SUM(o.TotalDue)
    FROM dbo.Customers AS c
    LEFT JOIN dbo.Orders AS o ON o.CustomerId = c.CustomerId
    GROUP BY c.CustomerId, c.FirstName, c.LastName
    HAVING SUM(o.TotalDue) > 100
    ORDER BY 3 DESC;

OPEN cur;
FETCH NEXT FROM cur INTO @id, @name, @total;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF @total > 1000
        PRINT CONCAT(@name, N' is a key account (', @total, N')');
    ELSE IF @total > 500
        PRINT @name + N' is a growth account';
    ELSE
        PRINT @name;

    FETCH NEXT FROM cur INTO @id, @name, @total;
END
CLOSE cur;
DEALLOCATE cur;

DECLARE upd CURSOR SCROLL DYNAMIC FOR SELECT OrderId, Status FROM dbo.Orders FOR UPDATE OF Status;
OPEN upd;
FETCH FIRST FROM upd INTO @id, @total;
UPDATE dbo.Orders SET Status = 3 WHERE CURRENT OF upd;
FETCH ABSOLUTE 5 FROM upd;
CLOSE upd;
DEALLOCATE upd;
GO
