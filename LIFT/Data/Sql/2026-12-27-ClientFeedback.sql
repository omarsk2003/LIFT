IF OBJECT_ID(N'dbo.ClientFeedback', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClientFeedback (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_ClientFeedback PRIMARY KEY,
        ClientId uniqueidentifier NOT NULL REFERENCES dbo.Users(Id),
        DisplayName nvarchar(120) NOT NULL,
        Body nvarchar(1200) NOT NULL,
        Rating tinyint NOT NULL CHECK (Rating BETWEEN 1 AND 5),
        PublicationConsent bit NOT NULL,
        IsPublished bit NOT NULL DEFAULT 0,
        SubmittedAt datetimeoffset NOT NULL,
        ReviewedAt datetimeoffset NULL,
        ReviewedBy uniqueidentifier NULL REFERENCES dbo.Users(Id),
        CONSTRAINT UQ_ClientFeedback_Client UNIQUE (ClientId),
        CONSTRAINT CK_ClientFeedback_Consent CHECK (IsPublished = 0 OR PublicationConsent = 1)
    );
END;
