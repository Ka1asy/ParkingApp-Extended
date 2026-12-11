IF OBJECT_ID(N'dbo.CloudSessions',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CloudSessions(
        TokenHash char(64) NOT NULL PRIMARY KEY,
        UserId int NOT NULL REFERENCES dbo.Users(Id) ON DELETE CASCADE,
        PasswordFingerprint char(64) NOT NULL,
        ExpiresAt datetime2 NOT NULL
    );
    CREATE INDEX IX_CloudSessions_ExpiresAt ON dbo.CloudSessions(ExpiresAt);
END;
