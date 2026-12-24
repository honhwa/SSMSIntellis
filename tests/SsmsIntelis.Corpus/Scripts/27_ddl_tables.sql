-- DDL: tables, constraints, indexes
CREATE TABLE dbo.Shipments (
    ShipmentId int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Shipments PRIMARY KEY CLUSTERED,
    OrderId int NOT NULL,
    Carrier nvarchar(50) NOT NULL CONSTRAINT DF_Shipments_Carrier DEFAULT (N'unknown'),
    ShippedAt datetime2(3) NULL,
    Weight decimal(9, 3) NOT NULL CONSTRAINT CK_Shipments_Weight CHECK (Weight >= 0),
    TrackingCode AS (UPPER(LEFT(Carrier, 3)) + CAST(ShipmentId AS varchar(10))) PERSISTED,
    RowVer rowversion,
    SysStart datetime2 GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    SysEnd datetime2 GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (SysStart, SysEnd),
    CONSTRAINT FK_Shipments_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders (OrderId) ON DELETE CASCADE ON UPDATE NO ACTION,
    CONSTRAINT UQ_Shipments_Track UNIQUE (TrackingCode)
) WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = dbo.ShipmentsHistory));
GO
CREATE NONCLUSTERED INDEX IX_Shipments_Order ON dbo.Shipments (OrderId) INCLUDE (Carrier, ShippedAt) WHERE ShippedAt IS NOT NULL WITH (FILLFACTOR = 90, ONLINE = ON);
CREATE UNIQUE INDEX UX_Shipments ON dbo.Shipments (Carrier ASC, ShippedAt DESC);
ALTER TABLE dbo.Shipments ADD Notes nvarchar(max) NULL, Priority tinyint NOT NULL DEFAULT 0;
ALTER TABLE dbo.Shipments ALTER COLUMN Notes nvarchar(500) NULL;
ALTER TABLE dbo.Shipments DROP CONSTRAINT DF_Shipments_Carrier;
ALTER TABLE dbo.Shipments WITH CHECK ADD CONSTRAINT CK_Prio CHECK (Priority BETWEEN 0 AND 5);
ALTER TABLE dbo.Shipments NOCHECK CONSTRAINT ALL;
EXEC sp_rename 'dbo.Shipments.Notes', 'Remarks', 'COLUMN';
CREATE TYPE dbo.CodeList AS TABLE (Code varchar(10) PRIMARY KEY, Descr nvarchar(100));
CREATE SYNONYM dbo.Ship FOR dbo.Shipments;
CREATE SEQUENCE dbo.OrderSeq AS bigint START WITH 1000 INCREMENT BY 1 CACHE 50;
SELECT NEXT VALUE FOR dbo.OrderSeq AS nextId;
CREATE SCHEMA Archive AUTHORIZATION dbo;
GO
TRUNCATE TABLE dbo.Shipments;
DROP INDEX IF EXISTS IX_Shipments_Order ON dbo.Shipments;
DROP TABLE IF EXISTS dbo.Shipments;
