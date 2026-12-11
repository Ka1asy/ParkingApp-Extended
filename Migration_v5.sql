-- Apply after Migration_Extended.sql to an existing ParkingApp database.
SET XACT_ABORT ON;
IF OBJECT_ID(N'dbo.ParkingSessions',N'U') IS NULL OR OBJECT_ID(N'dbo.BookingRequests',N'U') IS NULL THROW 50004,N'Выберите базу ParkingApp.',1;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.BookingRequests',N'GuestUserId') IS NULL ALTER TABLE dbo.BookingRequests ADD GuestUserId int NULL REFERENCES dbo.Users(Id);
IF COL_LENGTH(N'dbo.BookingRequests',N'PlannedMinutes') IS NULL ALTER TABLE dbo.BookingRequests ADD PlannedMinutes int NOT NULL CONSTRAINT DF_Booking_PlannedMinutes DEFAULT 120 CHECK(PlannedMinutes BETWEEN 15 AND 1440);
IF COL_LENGTH(N'dbo.ParkingSessions',N'GuestUserId') IS NULL ALTER TABLE dbo.ParkingSessions ADD GuestUserId int NULL REFERENCES dbo.Users(Id);
IF COL_LENGTH(N'dbo.ParkingSessions',N'ExpectedEnd') IS NULL BEGIN
    ALTER TABLE dbo.ParkingSessions ADD ExpectedEnd datetime2 NULL;
    EXEC(N'UPDATE dbo.ParkingSessions SET ExpectedEnd=DATEADD(minute,120,TimeIn) WHERE Status=N''Активна''');
END;
IF OBJECT_ID(N'dbo.SessionNotifications',N'U') IS NULL CREATE TABLE dbo.SessionNotifications(SessionId int NOT NULL REFERENCES dbo.ParkingSessions(Id),UserId int NOT NULL REFERENCES dbo.Users(Id),Kind nvarchar(10) NOT NULL CHECK(Kind IN(N'due',N'closed')),EventTime datetime2 NOT NULL,ReadAt datetime2 NULL,PRIMARY KEY(SessionId,UserId,Kind));
IF OBJECT_ID(N'dbo.BackupNotificationReads',N'U') IS NULL CREATE TABLE dbo.BackupNotificationReads(AuditId bigint NOT NULL REFERENCES dbo.AuditLog(Id),UserId int NOT NULL REFERENCES dbo.Users(Id),ReadAt datetime2 NOT NULL DEFAULT SYSDATETIME(),PRIMARY KEY(AuditId,UserId));
COMMIT;
