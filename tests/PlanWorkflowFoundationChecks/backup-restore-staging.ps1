param([Parameter(Mandatory)][string]$Database)
$ErrorActionPreference='Stop'
if($Database -notmatch '^LIFT_PlanWorkflowChecks_[0-9a-f]{32}$'){throw 'Only generated disposable workflow databases are accepted.'}
$restore='LIFT_Phase6Restore_'+[Guid]::NewGuid().ToString('N')
$sql=@"
SET NOCOUNT ON;
DECLARE @source sysname=N'$Database', @target sysname=N'$restore';
DECLARE @backup nvarchar(500)=CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(400))+N'\$restore.bak';
DECLARE @data nvarchar(500)=CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(400))+N'$restore.mdf';
DECLARE @log nvarchar(500)=CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(400))+N'${restore}_log.ldf';
IF DB_ID(@source) IS NULL OR DB_ID(@target) IS NOT NULL THROW 51000,'Invalid disposable database state',1;
BACKUP DATABASE @source TO DISK=@backup WITH COPY_ONLY,CHECKSUM;
RESTORE VERIFYONLY FROM DISK=@backup WITH CHECKSUM;
RESTORE DATABASE @target FROM DISK=@backup WITH MOVE N'$Database' TO @data, MOVE N'${Database}_log' TO @log;
DBCC CHECKDB (@target) WITH NO_INFOMSGS;
IF EXISTS(SELECT Id,ClientId,Status,OperationKey FROM [$Database].dbo.PlanRequests
    EXCEPT SELECT Id,ClientId,Status,OperationKey FROM [$restore].dbo.PlanRequests)
    THROW 51001,'Restored request records differ',1;
IF EXISTS(SELECT * FROM [$Database].dbo.PlanActivations EXCEPT SELECT * FROM [$restore].dbo.PlanActivations)
    THROW 51002,'Restored acceptance history differs',1;
IF (SELECT COUNT(*) FROM [$Database].dbo.Users)<>(SELECT COUNT(*) FROM [$restore].dbo.Users)
    THROW 51003,'Restored account counts differ',1;
IF (SELECT COUNT(*) FROM [$Database].dbo.PlanVersions)<>(SELECT COUNT(*) FROM [$restore].dbo.PlanVersions)
    THROW 51004,'Restored plan counts differ',1;
IF EXISTS(SELECT Id,PlanVersionId,SpecialistId,Decision,ContentJson FROM [$Database].dbo.PlanReviewDecisions
    EXCEPT SELECT Id,PlanVersionId,SpecialistId,Decision,ContentJson FROM [$restore].dbo.PlanReviewDecisions)
    THROW 51005,'Restored approvals differ',1;
SELECT N'PASS backup, VERIFYONLY, actual RESTORE, CHECKDB, account/plan counts and workflow history' AS Result;
ALTER DATABASE [$restore] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
DROP DATABASE [$restore];
SELECT @backup AS SyntheticBackupFile;
"@
$sql | & sqlcmd -S localhost -E -C -b
if($LASTEXITCODE -ne 0){throw 'Backup/restore verification failed; inspect any remaining named test restore database.'}
