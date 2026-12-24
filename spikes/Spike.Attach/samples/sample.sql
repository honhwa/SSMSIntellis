-- SPIKE-001 sample: opened .sql file scenario
SELECT name, object_id, type_desc
FROM sys.objects
WHERE is_ms_shipped = 0;
