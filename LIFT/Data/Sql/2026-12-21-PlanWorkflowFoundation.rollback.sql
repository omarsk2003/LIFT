-- Run only with a verified backup and the new workflow disabled.
-- Refuse rollback once any non-legacy workflow data exists. Existing plan/account tables are never dropped.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
EXEC sys.sp_getapplock @Resource=N'LIFT.PlanWorkflowFoundation.v1', @LockMode='Exclusive', @LockOwner='Transaction';
IF OBJECT_ID('dbo.PlanRequests','U') IS NOT NULL
    EXEC(N'IF EXISTS (SELECT 1 FROM dbo.PlanRequests WHERE IsLegacy=0)
        THROW 51001, ''Rollback refused: new workflow requests exist. Restore through a reviewed recovery plan.'', 1;');
IF OBJECT_ID('dbo.PlanProfileConfirmations','U') IS NOT NULL
    EXEC(N'IF EXISTS (SELECT 1 FROM dbo.PlanProfileConfirmations)
        THROW 51002, ''Rollback refused: profile confirmation history exists.'', 1;');
IF OBJECT_ID('dbo.PlanReviewDecisions','U') IS NOT NULL
    EXEC(N'IF EXISTS (SELECT 1 FROM dbo.PlanReviewDecisions)
        THROW 51003, ''Rollback refused: specialist review history exists.'', 1;');
DROP TABLE IF EXISTS dbo.PlanWorkflowEvents;
DROP TABLE IF EXISTS dbo.PlanChangeRequests;
DROP TABLE IF EXISTS dbo.PlanActivations;
DROP TABLE IF EXISTS dbo.PlanRequestComponents;
DROP TABLE IF EXISTS dbo.PlanReviewDecisions;
DROP TABLE IF EXISTS dbo.PlanRequests;
DROP TABLE IF EXISTS dbo.PlanProfileConfirmations;
IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id=OBJECT_ID('dbo.PlanVersions') AND name='AK_PlanVersions_Id_ClientId_PlanType')
    ALTER TABLE dbo.PlanVersions DROP CONSTRAINT AK_PlanVersions_Id_ClientId_PlanType;
IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id=OBJECT_ID('dbo.Subscriptions') AND name='AK_Subscriptions_Id_ClientId')
    ALTER TABLE dbo.Subscriptions DROP CONSTRAINT AK_Subscriptions_Id_ClientId;
COMMIT TRANSACTION;
