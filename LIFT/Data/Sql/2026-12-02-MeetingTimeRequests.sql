IF OBJECT_ID(N'dbo.MeetingTimeRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MeetingTimeRequests (
        MeetingId uniqueidentifier NOT NULL CONSTRAINT PK_MeetingTimeRequests PRIMARY KEY,
        ProposedStartsAt datetimeoffset NOT NULL,
        Note nvarchar(1000) NOT NULL,
        Status varchar(20) NOT NULL,
        CONSTRAINT FK_MeetingTimeRequests_Meetings FOREIGN KEY (MeetingId) REFERENCES dbo.Meetings(Id)
    );
END;
