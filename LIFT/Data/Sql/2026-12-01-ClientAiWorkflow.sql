IF OBJECT_ID(N'dbo.TimedWorkoutSessions', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.TimedWorkoutSessions (
  Id uniqueidentifier NOT NULL PRIMARY KEY,
  ClientId uniqueidentifier NOT NULL REFERENCES dbo.ClientProfiles(UserId),
  SessionJson nvarchar(max) NOT NULL CHECK (ISJSON(SessionJson)=1),
  CompletedJson nvarchar(max) NOT NULL CHECK (ISJSON(CompletedJson)=1),
  Equipment nvarchar(20) NOT NULL,
  ProfileRevision int NOT NULL,
  UpdatedAt datetimeoffset NOT NULL,
  ClosedAt datetimeoffset NULL
 );
 CREATE UNIQUE INDEX IX_TimedWorkoutSessions_ClientId ON dbo.TimedWorkoutSessions(ClientId) WHERE ClosedAt IS NULL;
END;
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
IF OBJECT_ID(N'dbo.ClientMealSuggestions', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.ClientMealSuggestions (
  MessageId uniqueidentifier NOT NULL PRIMARY KEY REFERENCES dbo.AiMessages(Id) ON DELETE CASCADE,
  Description nvarchar(2000) NOT NULL,
  ComponentsJson nvarchar(max) NULL,
  LoggedComponentsJson nvarchar(max) NULL,
  Protein decimal(8,2) NULL, Carbs decimal(8,2) NULL, Fat decimal(8,2) NULL,
  Calories int NULL, LoggedAt datetimeoffset NULL
 );
END;
IF COL_LENGTH(N'dbo.ClientMealSuggestions', N'ComponentsJson') IS NULL
 ALTER TABLE dbo.ClientMealSuggestions ADD ComponentsJson nvarchar(max) NULL;
IF COL_LENGTH(N'dbo.ClientMealSuggestions', N'LoggedComponentsJson') IS NULL
 ALTER TABLE dbo.ClientMealSuggestions ADD LoggedComponentsJson nvarchar(max) NULL;
IF OBJECT_ID(N'dbo.ClientWorkoutEntries', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.ClientWorkoutEntries (
  Id uniqueidentifier NOT NULL PRIMARY KEY,
  ClientId uniqueidentifier NOT NULL REFERENCES dbo.ClientProfiles(UserId),
  Day date NOT NULL,
  ExerciseName nvarchar(200) NOT NULL,
  WeightKg decimal(8,2) NULL,
  Sets int NOT NULL,
  Reps int NOT NULL,
  WeightNote nvarchar(40) NOT NULL,
  CreatedAt datetimeoffset NOT NULL
 );
 CREATE INDEX IX_ClientWorkoutEntries_ClientDay ON dbo.ClientWorkoutEntries(ClientId, Day);
END;
IF OBJECT_ID(N'dbo.ClientPersonalDetails', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.ClientPersonalDetails (
  ClientId uniqueidentifier NOT NULL PRIMARY KEY REFERENCES dbo.ClientProfiles(UserId),
  Sex varchar(10) NULL CHECK (Sex IN ('male','female')),
  MedicalDietStatus varchar(10) NULL CHECK (MedicalDietStatus IN ('none','has','unsure')),
  UpdatedAt datetimeoffset NOT NULL
 );
END;
