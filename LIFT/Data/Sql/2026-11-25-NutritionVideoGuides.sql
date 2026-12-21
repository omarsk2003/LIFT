-- Apply once to the existing LIFT SQL Server database before using meal videos.
IF OBJECT_ID(N'dbo.NutritionVideoGuides', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NutritionVideoGuides (
        Id uniqueidentifier NOT NULL PRIMARY KEY,
        NutritionistId uniqueidentifier NOT NULL,
        ClientId uniqueidentifier NOT NULL,
        MealName nvarchar(160) NOT NULL,
        Instructions nvarchar(1000) NOT NULL,
        FileName nvarchar(100) NOT NULL,
        ContentType varchar(32) NOT NULL,
        CreatedAt datetimeoffset NOT NULL,
        CONSTRAINT FK_NutritionVideoGuides_SpecialistProfiles FOREIGN KEY (NutritionistId) REFERENCES dbo.SpecialistProfiles(UserId),
        CONSTRAINT FK_NutritionVideoGuides_ClientProfiles FOREIGN KEY (ClientId) REFERENCES dbo.ClientProfiles(UserId)
    );
    CREATE INDEX IX_NutritionVideoGuides_NutritionistId_ClientId_CreatedAt
        ON dbo.NutritionVideoGuides(NutritionistId, ClientId, CreatedAt);
END;
IF COL_LENGTH(N'dbo.NutritionVideoGuides', N'YouTubeUrl') IS NULL
    ALTER TABLE dbo.NutritionVideoGuides ADD YouTubeUrl nvarchar(300) NULL;
