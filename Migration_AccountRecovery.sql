-- Run once (or repeatedly) against the existing ParkingDB. Does not overwrite user data.
SET XACT_ABORT ON;
IF OBJECT_ID(N'dbo.Users',N'U') IS NULL
    THROW 50003, N'Таблица Users не найдена. Выберите базу ParkingDB.', 1;
IF COL_LENGTH(N'dbo.Users',N'RecoveryHash') IS NULL
    ALTER TABLE dbo.Users ADD RecoveryHash nvarchar(255) NULL;
