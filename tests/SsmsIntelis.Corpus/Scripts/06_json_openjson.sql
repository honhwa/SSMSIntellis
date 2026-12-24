-- JSON handling
DECLARE @json nvarchar(max) = N'{
  "orders": [
    {"id": 1, "customer": {"name": "Ann", "tags": ["a", "b"]}, "total": 12.50},
    {"id": 2, "customer": {"name": "Bob", "tags": []}, "total": 7}
  ],
  "generated": "2024-03-01T10:00:00"
}';

SELECT j.id, j.name, j.total, j.tags
FROM OPENJSON(@json, '$.orders')
WITH (
    id int '$.id',
    name nvarchar(50) '$.customer.name',
    total decimal(10, 2) '$.total',
    tags nvarchar(max) '$.customer.tags' AS JSON
) AS j;

SELECT [key], value, type FROM OPENJSON(@json);

SELECT JSON_VALUE(@json, '$.generated') AS gen,
       JSON_QUERY(@json, '$.orders[0].customer') AS cust,
       ISJSON(@json) AS ok;

SELECT JSON_OBJECT('id': c.CustomerId, 'name': c.FirstName + N' ' + c.LastName, 'email': c.Email ABSENT ON NULL) AS doc
FROM dbo.Customers AS c;

SELECT JSON_ARRAY(1, 'two', NULL, 4.5 NULL ON NULL) AS arr;

SELECT c.CustomerId, c.FirstName
FROM dbo.Customers AS c
FOR JSON PATH, ROOT('customers'), INCLUDE_NULL_VALUES;

SELECT o.OrderId, o.TotalDue FROM dbo.Orders AS o FOR JSON AUTO, WITHOUT_ARRAY_WRAPPER;

SET @json = JSON_MODIFY(@json, '$.generated', CONVERT(varchar(30), SYSUTCDATETIME(), 126));
SELECT @json;
GO
