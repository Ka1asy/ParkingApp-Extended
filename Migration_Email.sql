-- Add optional, verified email and expiring one-time code challenges to an existing ParkingApp DB.
SET XACT_ABORT ON;
IF OBJECT_ID(N'dbo.Users',N'U') IS NULL THROW 50005,N'Выберите базу ParkingApp.',1;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Users',N'Email') IS NULL ALTER TABLE dbo.Users ADD Email nvarchar(254) NULL;
IF COL_LENGTH(N'dbo.Users',N'EmailVerified') IS NULL ALTER TABLE dbo.Users ADD EmailVerified bit NOT NULL CONSTRAINT DF_Users_EmailVerified DEFAULT 0;
IF OBJECT_ID(N'dbo.EmailCodes',N'U') IS NULL BEGIN
CREATE TABLE dbo.EmailCodes(Id bigint IDENTITY PRIMARY KEY,UserId int NOT NULL REFERENCES dbo.Users(Id),Purpose nvarchar(10) NOT NULL CHECK(Purpose IN(N'verify',N'reset')),Email nvarchar(254) NOT NULL,CodeHash nvarchar(255) NOT NULL,RequestedAt datetime2 NOT NULL DEFAULT SYSDATETIME(),ExpiresAt datetime2 NOT NULL,AttemptsRemaining int NOT NULL DEFAULT 5 CHECK(AttemptsRemaining BETWEEN 0 AND 5),UsedAt datetime2 NULL);
CREATE INDEX IX_EmailCodes_UserPurpose ON dbo.EmailCodes(UserId,Purpose,RequestedAt DESC,Id DESC);
END;
COMMIT;
