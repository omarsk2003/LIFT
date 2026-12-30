IF OBJECT_ID(N'dbo.ClientPageGuideVisits', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClientPageGuideVisits (
        ClientId uniqueidentifier NOT NULL REFERENCES dbo.Users(Id),
        PageKey varchar(32) NOT NULL,
        FirstShownAt datetimeoffset NOT NULL,
        CONSTRAINT PK_ClientPageGuideVisits PRIMARY KEY (ClientId, PageKey)
    );
END;
