-- Apply once to the existing LIFT SQL Server database before using coach video guides.
IF OBJECT_ID(N'dbo.CoachVideoGuides', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CoachVideoGuides (
        Id uniqueidentifier NOT NULL PRIMARY KEY,
        CoachId uniqueidentifier NOT NULL,
        ShareWithAll bit NOT NULL,
        Exercise nvarchar(160) NOT NULL,
        Steps nvarchar(1000) NOT NULL,
        Cues nvarchar(600) NOT NULL,
        Mistakes nvarchar(600) NOT NULL,
        FileName nvarchar(100) NOT NULL,
        ContentType varchar(32) NOT NULL,
        CreatedAt datetimeoffset NOT NULL,
        CONSTRAINT FK_CoachVideoGuides_SpecialistProfiles FOREIGN KEY (CoachId) REFERENCES dbo.SpecialistProfiles(UserId)
    );
    CREATE INDEX IX_CoachVideoGuides_CoachId_CreatedAt
        ON dbo.CoachVideoGuides(CoachId, CreatedAt);
    CREATE TABLE dbo.CoachVideoGuideClients (
        GuideId uniqueidentifier NOT NULL,
        ClientId uniqueidentifier NOT NULL,
        CONSTRAINT PK_CoachVideoGuideClients PRIMARY KEY (GuideId, ClientId),
        CONSTRAINT FK_CoachVideoGuideClients_Guides FOREIGN KEY (GuideId) REFERENCES dbo.CoachVideoGuides(Id) ON DELETE CASCADE,
        CONSTRAINT FK_CoachVideoGuideClients_Clients FOREIGN KEY (ClientId) REFERENCES dbo.ClientProfiles(UserId)
    );
    CREATE INDEX IX_CoachVideoGuideClients_ClientId ON dbo.CoachVideoGuideClients(ClientId);
END;
IF COL_LENGTH(N'dbo.CoachVideoGuides', N'YouTubeUrl') IS NULL
    ALTER TABLE dbo.CoachVideoGuides ADD YouTubeUrl nvarchar(300) NULL;
