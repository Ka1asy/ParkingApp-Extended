-- Execute in a NEW empty database (ParkingDB for production).
-- Existing databases and user records are never overwritten.
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb')
    THROW 50001, N'Выберите отдельную базу данных.', 1;
IF EXISTS (SELECT 1 FROM sys.tables)
    THROW 50002, N'Скрипт предназначен только для пустой базы.', 1;
BEGIN TRANSACTION;
CREATE TABLE Roles (Id int NOT NULL PRIMARY KEY, Name nvarchar(50) NOT NULL UNIQUE);
CREATE TABLE Users (
    Id int IDENTITY PRIMARY KEY, Login nvarchar(50) NOT NULL UNIQUE,
    PasswordHash nvarchar(255) NOT NULL, FullName nvarchar(150) NOT NULL,
    RecoveryHash nvarchar(255) NULL, IsBlocked bit NOT NULL DEFAULT 0,
    Email nvarchar(254) NULL, EmailVerified bit NOT NULL DEFAULT 0,
    RoleId int NOT NULL REFERENCES Roles(Id));
CREATE TABLE EmailCodes(Id bigint IDENTITY PRIMARY KEY,UserId int NOT NULL REFERENCES Users(Id),Purpose nvarchar(10) NOT NULL CHECK(Purpose IN(N'verify',N'reset')),Email nvarchar(254) NOT NULL,CodeHash nvarchar(255) NOT NULL,RequestedAt datetime2 NOT NULL DEFAULT SYSDATETIME(),ExpiresAt datetime2 NOT NULL,AttemptsRemaining int NOT NULL DEFAULT 5 CHECK(AttemptsRemaining BETWEEN 0 AND 5),UsedAt datetime2 NULL);
CREATE INDEX IX_EmailCodes_UserPurpose ON EmailCodes(UserId,Purpose,RequestedAt DESC,Id DESC);
CREATE TABLE AuditLog (
    Id bigint IDENTITY PRIMARY KEY, OccurredAt datetime2 NOT NULL DEFAULT SYSDATETIME(),
    UserId int NULL REFERENCES Users(Id), Actor nvarchar(150) NOT NULL,
    Action nvarchar(100) NOT NULL, Details nvarchar(500) NOT NULL);
CREATE INDEX IX_AuditLog_Time ON AuditLog(OccurredAt DESC,Id DESC);
CREATE TABLE ParkingSpots (
    Id int IDENTITY PRIMARY KEY, Number nvarchar(10) NOT NULL UNIQUE, SpotType nvarchar(50) NOT NULL,
    Status nvarchar(20) NOT NULL DEFAULT N'Свободно' CHECK (Status IN(N'Свободно',N'Занято',N'Зарезервировано')), Zone nvarchar(50) NULL);
CREATE TABLE Clients (
    Id int IDENTITY PRIMARY KEY, FullName nvarchar(150) NOT NULL, Phone nvarchar(20) NULL,
    Discount int NOT NULL DEFAULT 0 CHECK(Discount BETWEEN 0 AND 100));
CREATE TABLE Vehicles (
    Id int IDENTITY PRIMARY KEY, ClientId int NOT NULL REFERENCES Clients(Id),
    PlateNumber nvarchar(20) NOT NULL UNIQUE, Brand nvarchar(50) NULL, Model nvarchar(50) NULL);
CREATE TABLE Tariffs (
    Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL, HourPrice decimal(10,2) NOT NULL CHECK(HourPrice>=0),
    DayPrice decimal(10,2) NOT NULL CHECK(DayPrice>=0), GraceMinutes int NOT NULL DEFAULT 0 CHECK(GraceMinutes>=0));
CREATE TABLE ParkingSessions (
    Id int IDENTITY PRIMARY KEY, SpotId int NOT NULL REFERENCES ParkingSpots(Id),
    VehicleId int NOT NULL REFERENCES Vehicles(Id), TariffId int NOT NULL REFERENCES Tariffs(Id),
    UserId int NOT NULL REFERENCES Users(Id), TimeIn datetime NOT NULL, TimeOut datetime NULL,
    GuestUserId int NULL REFERENCES Users(Id), ExpectedEnd datetime2 NULL,
    TotalSum decimal(10,2) NOT NULL DEFAULT 0 CHECK(TotalSum>=0),
    Status nvarchar(20) NOT NULL DEFAULT N'Активна' CHECK(Status IN(N'Активна',N'Закрыта')),
    CHECK(TimeOut IS NULL OR TimeOut>=TimeIn));
CREATE UNIQUE INDEX UX_Sessions_Spot ON ParkingSessions(SpotId) WHERE Status=N'Активна';
CREATE UNIQUE INDEX UX_Sessions_Vehicle ON ParkingSessions(VehicleId) WHERE Status=N'Активна';
CREATE TABLE Payments (
    Id int IDENTITY PRIMARY KEY, SessionId int NOT NULL UNIQUE REFERENCES ParkingSessions(Id),
    PayDate datetime NOT NULL, Amount decimal(10,2) NOT NULL CHECK(Amount>=0),
    PayMethod nvarchar(50) NOT NULL, Status nvarchar(20) NOT NULL DEFAULT N'Оплачено');
CREATE TABLE BookingRequests (
    Id int IDENTITY PRIMARY KEY, SpotId int NOT NULL REFERENCES ParkingSpots(Id),
    PlateNumber nvarchar(20) NOT NULL, Phone nvarchar(20) NOT NULL,
    RequestDate datetime NOT NULL DEFAULT GETDATE(), GuestUserId int NULL REFERENCES Users(Id),
    PlannedMinutes int NOT NULL DEFAULT 120 CHECK(PlannedMinutes BETWEEN 15 AND 1440),
    Status nvarchar(20) NOT NULL DEFAULT N'Ожидает' CHECK(Status IN(N'Ожидает',N'Одобрено',N'Отклонено',N'Отменено',N'Выполнено')));
CREATE UNIQUE INDEX UX_Request_PendingSpot ON BookingRequests(SpotId) WHERE Status=N'Ожидает';
CREATE UNIQUE INDEX UX_Request_PendingPlate ON BookingRequests(PlateNumber) WHERE Status=N'Ожидает';
CREATE TABLE SessionNotifications(SessionId int NOT NULL REFERENCES ParkingSessions(Id), UserId int NOT NULL REFERENCES Users(Id), Kind nvarchar(10) NOT NULL CHECK(Kind IN(N'due',N'closed')), EventTime datetime2 NOT NULL, ReadAt datetime2 NULL, PRIMARY KEY(SessionId,UserId,Kind));
CREATE TABLE BackupNotificationReads(AuditId bigint NOT NULL REFERENCES AuditLog(Id),UserId int NOT NULL REFERENCES Users(Id),ReadAt datetime2 NOT NULL DEFAULT SYSDATETIME(),PRIMARY KEY(AuditId,UserId));
INSERT Roles(Id,Name) VALUES (1,N'Администратор'),(2,N'Оператор'),(3,N'Гость');
INSERT Tariffs(Name,HourPrice,DayPrice,GraceMinutes) VALUES
    (N'Дневной стандарт',100,800,15),(N'Ночной стандарт',150,1000,0),(N'VIP тариф',250,1500,30);
INSERT ParkingSpots(Number,SpotType,Zone) VALUES
    (N'A01',N'Стандарт',N'A'),(N'A02',N'Стандарт',N'A'),(N'A03',N'Стандарт',N'A'),(N'A04',N'VIP',N'A'),
    (N'B01',N'Стандарт',N'B'),(N'B02',N'Стандарт',N'B');
COMMIT;
