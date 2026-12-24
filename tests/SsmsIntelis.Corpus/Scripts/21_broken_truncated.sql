-- Intentionally broken statements
SELECT FROM dbo.Orders;
SELECT o. FROM dbo.Orders o;
SELECT o.OrderId FROM dbo.Orders o WHERE;
SELECT o.OrderId FROM dbo.Orders o WHERE o.;
SELECT * FROM ;
SELECT * FROM dbo.;
SELECT * FROM dbo.Orders o JOIN ;
SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON ;
SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = ;
INSERT INTO dbo.Orders (;
INSERT INTO dbo.Orders () VALUES ();
INSERT INTO dbo.Orders (CustomerId, ) VALUES (1, );
UPDATE dbo.Orders SET ;
UPDATE dbo.Orders SET Status = WHERE;
DELETE FROM;
DELETE dbo.Orders FROM;
EXEC ;
EXEC dbo.uspGetOrders @CustomerId = , @From;
EXEC dbo.uspGetOrders @;
CREATE TABLE (
CREATE TABLE dbo.T (a int,, b);
ALTER TABLE dbo.Orders ADD;
SELECT ((((1)))
SELECT 1))))
SELECT CASE WHEN THEN ELSE END;
SELECT CASE WHEN 1 = 1 THEN
SELECT TOP ( FROM dbo.Orders;
SELECT COUNT( FROM dbo.Orders;
SELECT a.b.c.d.e.f.g.h FROM x.y.z.w.v;
SELECT , , , FROM , , ;
WITH cte AS ( SELECT
WITH cte (a, b) AS SELECT 1, 2 SELECT * FROM cte;
BEGIN TRY SELECT 1 END CATCH
IF WHILE BEGIN END
DECLARE @ int;
DECLARE @x;
SET @x
SET = 1
GO GO GO
))) ((( ,,, ... ;;;
SELECT 1 FROM dbo.Orders AS AS o;
SELECT * FROM dbo.Orders o o2 o3;
