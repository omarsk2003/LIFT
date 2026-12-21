IF OBJECT_ID(N'dbo.GoogleLogins', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.GoogleLogins
    (
        Subject varchar(255) COLLATE Latin1_General_100_BIN2 NOT NULL,
        UserId uniqueidentifier NOT NULL,
        CONSTRAINT PK_GoogleLogins PRIMARY KEY (Subject),
        CONSTRAINT UQ_GoogleLogins_UserId UNIQUE (UserId),
        CONSTRAINT FK_GoogleLogins_Users FOREIGN KEY (UserId) REFERENCES dbo.Users(Id) ON DELETE CASCADE
    );
END;
