-- Run against the existing ParkingDB, not master. Existing rows are preserved.
SET XACT_ABORT ON;
IF OBJECT_ID(N'dbo.Users',N'U') IS NULL
    THROW 50003, N'Таблица Users не найдена. Выберите ParkingDB.', 1;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Users',N'RecoveryHash') IS NULL
    ALTER TABLE dbo.Users ADD RecoveryHash nvarchar(255) NULL;
IF COL_LENGTH(N'dbo.Users',N'IsBlocked') IS NULL
    ALTER TABLE dbo.Users ADD IsBlocked bit NOT NULL CONSTRAINT DF_Users_IsBlocked DEFAULT 0;
IF OBJECT_ID(N'dbo.AuditLog',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLog (
        Id bigint IDENTITY PRIMARY KEY, OccurredAt datetime2 NOT NULL DEFAULT SYSDATETIME(),
        UserId int NULL REFERENCES dbo.Users(Id), Actor nvarchar(150) NOT NULL,
        Action nvarchar(100) NOT NULL, Details nvarchar(500) NOT NULL);
    CREATE INDEX IX_AuditLog_Time ON dbo.AuditLog(OccurredAt DESC,Id DESC);
END;
COMMIT;
