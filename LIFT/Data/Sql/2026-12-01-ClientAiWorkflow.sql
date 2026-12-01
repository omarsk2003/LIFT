IF OBJECT_ID(N'dbo.ClientAiSessions', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.ClientAiSessions (
  ClientId uniqueidentifier NOT NULL PRIMARY KEY REFERENCES dbo.ClientProfiles(UserId),
  StateJson nvarchar(max) NOT NULL,
  Version rowversion NOT NULL
 );
END;
IF OBJECT_ID(N'dbo.ClientFoodEntries', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.ClientFoodEntries (
  Id uniqueidentifier NOT NULL PRIMARY KEY,
  ClientId uniqueidentifier NOT NULL REFERENCES dbo.ClientProfiles(UserId),
  Day date NOT NULL,
  Description nvarchar(2000) NOT NULL,
  Protein decimal(8,2) NULL, Carbs decimal(8,2) NULL, Fat decimal(8,2) NULL,
  Calories int NULL, CreatedAt datetimeoffset NOT NULL
 );
 CREATE INDEX IX_ClientFoodEntries_ClientDay ON dbo.ClientFoodEntries(ClientId, Day);
END;
