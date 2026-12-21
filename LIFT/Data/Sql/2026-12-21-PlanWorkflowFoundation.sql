-- Phase 2 additive expansion only. Explicit deployment; no changes to authentication or packages.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
EXEC sys.sp_getapplock @Resource=N'LIFT.PlanWorkflowFoundation.v1', @LockMode='Exclusive', @LockOwner='Transaction';

IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE name='AK_PlanVersions_Id_ClientId_PlanType')
    ALTER TABLE dbo.PlanVersions ADD CONSTRAINT AK_PlanVersions_Id_ClientId_PlanType UNIQUE (Id,ClientId,PlanType);
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE name='AK_Subscriptions_Id_ClientId')
    ALTER TABLE dbo.Subscriptions ADD CONSTRAINT AK_Subscriptions_Id_ClientId UNIQUE (Id,ClientId);

IF OBJECT_ID('dbo.PlanProfileConfirmations','U') IS NULL
CREATE TABLE dbo.PlanProfileConfirmations (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_PlanProfileConfirmations PRIMARY KEY,
    ClientId uniqueidentifier NOT NULL REFERENCES dbo.ClientProfiles(UserId),
    ProfileRevision int NOT NULL CHECK (ProfileRevision >= 0),
    SnapshotJson nvarchar(max) NOT NULL CHECK (ISJSON(SnapshotJson)=1),
    WorkoutContextJson nvarchar(max) NOT NULL CHECK (ISJSON(WorkoutContextJson)=1),
    NutritionContextJson nvarchar(max) NOT NULL CHECK (ISJSON(NutritionContextJson)=1),
    ConfirmedAt datetimeoffset NOT NULL,
    CONSTRAINT AK_PlanProfileConfirmations_Id_ClientId UNIQUE (Id,ClientId)
);
IF OBJECT_ID('dbo.PlanRequests','U') IS NULL
CREATE TABLE dbo.PlanRequests (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_PlanRequests PRIMARY KEY,
    ClientId uniqueidentifier NOT NULL REFERENCES dbo.ClientProfiles(UserId),
    ProfileConfirmationId uniqueidentifier NULL,
    SubscriptionId uniqueidentifier NULL,
    PreviousRequestId uniqueidentifier NULL,
    PlanCode varchar(20) NOT NULL,
    Period varchar(10) NULL CHECK (Period IS NULL OR Period IN ('daily','weekly')),
    RequiresWorkout bit NOT NULL, RequiresNutrition bit NOT NULL,
    Status varchar(32) NOT NULL,
    OperationKey varchar(100) NOT NULL CHECK (LEN(OperationKey)>0),
    IsLegacy bit NOT NULL,
    CreatedAt datetimeoffset NOT NULL, UpdatedAt datetimeoffset NOT NULL,
    Version rowversion NOT NULL,
    CONSTRAINT AK_PlanRequests_Id_ClientId UNIQUE (Id,ClientId),
    CONSTRAINT FK_PlanRequests_Confirmation FOREIGN KEY (ProfileConfirmationId,ClientId) REFERENCES dbo.PlanProfileConfirmations(Id,ClientId),
    CONSTRAINT FK_PlanRequests_Subscription FOREIGN KEY (SubscriptionId,ClientId) REFERENCES dbo.Subscriptions(Id,ClientId),
    CONSTRAINT FK_PlanRequests_Previous FOREIGN KEY (PreviousRequestId,ClientId) REFERENCES dbo.PlanRequests(Id,ClientId),
    CONSTRAINT CK_PlanRequests_Required CHECK (RequiresWorkout=1 OR RequiresNutrition=1),
    CONSTRAINT CK_PlanRequests_Origin CHECK ((IsLegacy=1 AND ProfileConfirmationId IS NULL) OR
        (IsLegacy=0 AND ProfileConfirmationId IS NOT NULL AND SubscriptionId IS NOT NULL AND Period IS NOT NULL AND
         ((PlanCode='ai_coach' AND RequiresWorkout=1 AND RequiresNutrition=0) OR
          (PlanCode='ai_nutritionist' AND RequiresWorkout=0 AND RequiresNutrition=1) OR
          (PlanCode='premium' AND RequiresWorkout=1 AND RequiresNutrition=1)))),
    CONSTRAINT CK_PlanRequests_Status CHECK (Status IN ('generating','generation_failed','pending_review',
        'awaiting_information','changes_required','ready_for_acceptance','active','needs_review','rejected','cancelled','superseded'))
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.PlanRequests') AND name='IX_PlanRequests_ClientId_OperationKey')
CREATE UNIQUE INDEX IX_PlanRequests_ClientId_OperationKey ON dbo.PlanRequests(ClientId,OperationKey);

IF OBJECT_ID('dbo.PlanReviewDecisions','U') IS NULL
CREATE TABLE dbo.PlanReviewDecisions (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_PlanReviewDecisions PRIMARY KEY,
    ClientId uniqueidentifier NOT NULL, PlanVersionId uniqueidentifier NOT NULL,
    Domain varchar(20) NOT NULL CHECK (Domain IN ('workout','nutrition')),
    SpecialistId uniqueidentifier NOT NULL REFERENCES dbo.SpecialistProfiles(UserId),
    Decision varchar(32) NOT NULL CHECK (Decision IN ('approve','reject','request_information','request_changes')),
    Reason nvarchar(1000) NOT NULL,
    ContentJson nvarchar(max) NOT NULL CHECK (ISJSON(ContentJson)=1),
    ProfileContextJson nvarchar(max) NOT NULL CHECK (ISJSON(ProfileContextJson)=1),
    DecidedAt datetimeoffset NOT NULL,
    CONSTRAINT CK_PlanReviewDecisions_Reason CHECK (Decision='approve' OR LEN(LTRIM(RTRIM(Reason)))>0),
    CONSTRAINT FK_PlanReviewDecisions_Plan FOREIGN KEY (PlanVersionId,ClientId,Domain) REFERENCES dbo.PlanVersions(Id,ClientId,PlanType),
    CONSTRAINT AK_PlanReviewDecisions_Id_PlanVersionId_ClientId_Domain UNIQUE (Id,PlanVersionId,ClientId,Domain)
);
IF OBJECT_ID('dbo.PlanRequestComponents','U') IS NULL
CREATE TABLE dbo.PlanRequestComponents (
    RequestId uniqueidentifier NOT NULL, ClientId uniqueidentifier NOT NULL,
    Domain varchar(20) NOT NULL CHECK (Domain IN ('workout','nutrition')),
    PlanVersionId uniqueidentifier NOT NULL,
    ContentJson nvarchar(max) NOT NULL CHECK (ISJSON(ContentJson)=1),
    ProfileContextJson nvarchar(max) NOT NULL CHECK (ISJSON(ProfileContextJson)=1),
    ValidatedAt datetimeoffset NULL, ApprovalId uniqueidentifier NULL, Version rowversion NOT NULL,
    CONSTRAINT PK_PlanRequestComponents PRIMARY KEY (RequestId,Domain),
    CONSTRAINT FK_PlanRequestComponents_Request FOREIGN KEY (RequestId,ClientId) REFERENCES dbo.PlanRequests(Id,ClientId),
    CONSTRAINT FK_PlanRequestComponents_Plan FOREIGN KEY (PlanVersionId,ClientId,Domain) REFERENCES dbo.PlanVersions(Id,ClientId,PlanType),
    CONSTRAINT FK_PlanRequestComponents_Approval FOREIGN KEY (ApprovalId,PlanVersionId,ClientId,Domain)
        REFERENCES dbo.PlanReviewDecisions(Id,PlanVersionId,ClientId,Domain)
);
IF OBJECT_ID('dbo.PlanActivations','U') IS NULL
CREATE TABLE dbo.PlanActivations (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_PlanActivations PRIMARY KEY,
    ClientId uniqueidentifier NOT NULL, RequestId uniqueidentifier NOT NULL,
    AcceptedAt datetimeoffset NULL, IsLegacy bit NOT NULL,
    ActiveFrom datetimeoffset NOT NULL, ActiveTo datetimeoffset NULL,
    CONSTRAINT FK_PlanActivations_Request FOREIGN KEY (RequestId,ClientId) REFERENCES dbo.PlanRequests(Id,ClientId),
    CONSTRAINT CK_PlanActivations_Acceptance CHECK ((IsLegacy=1 AND AcceptedAt IS NULL) OR (IsLegacy=0 AND AcceptedAt IS NOT NULL AND AcceptedAt=ActiveFrom)),
    CONSTRAINT CK_PlanActivations_Time CHECK (ActiveTo IS NULL OR ActiveTo>=ActiveFrom)
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.PlanActivations') AND name='IX_PlanActivations_ClientId')
CREATE UNIQUE INDEX IX_PlanActivations_ClientId ON dbo.PlanActivations(ClientId) WHERE ActiveTo IS NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.PlanActivations') AND name='IX_PlanActivations_RequestId')
CREATE UNIQUE INDEX IX_PlanActivations_RequestId ON dbo.PlanActivations(RequestId);

IF OBJECT_ID('dbo.PlanChangeRequests','U') IS NULL
CREATE TABLE dbo.PlanChangeRequests (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_PlanChangeRequests PRIMARY KEY,
    ClientId uniqueidentifier NOT NULL, RequestId uniqueidentifier NOT NULL, ReplacementRequestId uniqueidentifier NULL,
    Scope varchar(20) NOT NULL CHECK (Scope IN ('workout','nutrition','all')),
    Reason nvarchar(1000) NOT NULL CHECK (LEN(LTRIM(RTRIM(Reason)))>0), RequestedAt datetimeoffset NOT NULL,
    CONSTRAINT FK_PlanChangeRequests_Request FOREIGN KEY (RequestId,ClientId) REFERENCES dbo.PlanRequests(Id,ClientId),
    CONSTRAINT FK_PlanChangeRequests_Replacement FOREIGN KEY (ReplacementRequestId,ClientId) REFERENCES dbo.PlanRequests(Id,ClientId)
);
IF OBJECT_ID('dbo.PlanWorkflowEvents','U') IS NULL
CREATE TABLE dbo.PlanWorkflowEvents (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_PlanWorkflowEvents PRIMARY KEY,
    RequestId uniqueidentifier NOT NULL REFERENCES dbo.PlanRequests(Id),
    ActorId uniqueidentifier NULL REFERENCES dbo.Users(Id),
    FromStatus varchar(32) NOT NULL, ToStatus varchar(32) NOT NULL,
    OperationKey varchar(100) NOT NULL CHECK (LEN(OperationKey)>0), OccurredAt datetimeoffset NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.PlanWorkflowEvents') AND name='IX_PlanWorkflowEvents_RequestId_OperationKey')
CREATE UNIQUE INDEX IX_PlanWorkflowEvents_RequestId_OperationKey ON dbo.PlanWorkflowEvents(RequestId,OperationKey);
EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_PlanProfileConfirmations_Immutable ON dbo.PlanProfileConfirmations
INSTEAD OF UPDATE, DELETE AS BEGIN THROW 51010, ''Confirmed profile history is immutable.'', 1; END');
EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_PlanReviewDecisions_Immutable ON dbo.PlanReviewDecisions
INSTEAD OF UPDATE, DELETE AS BEGIN THROW 51011, ''Specialist review history is immutable.'', 1; END');
EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_PlanWorkflowEvents_Immutable ON dbo.PlanWorkflowEvents
INSTEAD OF UPDATE, DELETE AS BEGIN THROW 51012, ''Workflow event history is immutable.'', 1; END');
COMMIT TRANSACTION;
