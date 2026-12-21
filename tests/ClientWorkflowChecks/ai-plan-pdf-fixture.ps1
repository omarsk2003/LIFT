param([ValidateSet('Install','Remove','Capture')][string]$Action = 'Install')
$ErrorActionPreference = 'Stop'
$statePath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../tmp/pdfs/ai-plan-profile-backup.json'))
$capturePath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../tmp/pdfs/live-generated-plan-state.json'))
$connection = New-Object System.Data.SqlClient.SqlConnection 'Server=localhost;Database=LIFT;Integrated Security=True;TrustServerCertificate=True'
$connection.Open()
$transaction = $connection.BeginTransaction()
function Run([string]$sql, [hashtable]$values) {
    $command = $connection.CreateCommand(); $command.Transaction=$transaction; $command.CommandText=$sql
    foreach ($name in $values.Keys) { [void]$command.Parameters.AddWithValue('@'+$name, $(if ($null -eq $values[$name]) {[DBNull]::Value} else {$values[$name]})) }
    try { $command.ExecuteScalar() } finally { $command.Dispose() }
}
try {
    $client = Run "SELECT Id FROM dbo.Users WHERE Email='client.premium.ai.demo@lift.local' AND Role='client' AND Status='active'" @{}
    if (!$client) { throw 'Only the active local premium AI demo account can be used.' }
    if ($Action -eq 'Install') {
        if (Test-Path -LiteralPath $statePath) { throw 'Restore the existing backup before starting another test.' }
        $profile = Run 'SELECT BirthDate,HeightCm,StartingWeightKg,ActivityLevel,FoodAllergyStatus,HealthNotes,HealthInstructions FROM dbo.ClientProfiles WHERE UserId=@id FOR JSON PATH,INCLUDE_NULL_VALUES,WITHOUT_ARRAY_WRAPPER' @{id=[Guid]$client}
        $session = Run 'SELECT StateJson FROM dbo.ClientAiSessions WHERE ClientId=@id' @{id=[Guid]$client}
        $exists = Run 'SELECT COUNT(*) FROM dbo.ClientAiSessions WHERE ClientId=@id' @{id=[Guid]$client}
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $statePath) | Out-Null
        @{ClientId=$client.ToString(); Profile=($profile | ConvertFrom-Json); HadSession=($exists -eq 1); Session=$(if ($session -is [DBNull]) {$null} else {$session})} |
            ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $statePath
        [void](Run @'
UPDATE dbo.ClientProfiles SET BirthDate='1996-12-01',HeightCm=180,StartingWeightKg=80,ActivityLevel='moderate',FoodAllergyStatus='none',HealthNotes=NULL,HealthInstructions=NULL WHERE UserId=@id;
UPDATE dbo.ClientAiSessions SET StateJson=N'{}' WHERE ClientId=@id;
'@ @{id=[Guid]$client})
        $transaction.Commit()
        Write-Output 'Backed up demo profile/session and installed healthy-adult test inputs. No meal or nutrition plan was inserted.'
    } elseif ($Action -eq 'Capture') {
        $session = Run 'SELECT StateJson FROM dbo.ClientAiSessions WHERE ClientId=@id' @{id=[Guid]$client}
        if (!$session -or $session -is [DBNull]) { throw 'No generated state exists.' }
        $session | Set-Content -LiteralPath $capturePath
        $parsed = $session | ConvertFrom-Json
        $transaction.Commit()
        Write-Output ("Captured workflow: intent={0}, plan={1}, meals={2}, draft={3}" -f $parsed.Intent,$parsed.PlanType,$parsed.Meals.Count,[bool]$parsed.DraftId)
    } else {
        if (!(Test-Path -LiteralPath $statePath)) { throw 'No profile backup exists.' }
        $backup = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
        if ([Guid]$backup.ClientId -ne [Guid]$client) { throw 'Backup is not owned by the demo account.' }
        $values = @{id=[Guid]$client}
        foreach ($field in @('BirthDate','HeightCm','StartingWeightKg','ActivityLevel','FoodAllergyStatus','HealthNotes','HealthInstructions')) { $values[$field]=$backup.Profile.$field }
        [void](Run @'
UPDATE dbo.ClientProfiles SET BirthDate=@BirthDate,HeightCm=@HeightCm,StartingWeightKg=@StartingWeightKg,ActivityLevel=@ActivityLevel,FoodAllergyStatus=@FoodAllergyStatus,HealthNotes=@HealthNotes,HealthInstructions=@HealthInstructions WHERE UserId=@id;
'@ $values)
        if ($backup.HadSession) {
            [void](Run 'UPDATE dbo.ClientAiSessions SET StateJson=@state WHERE ClientId=@id' @{id=[Guid]$client; state=$backup.Session})
        } else { [void](Run 'DELETE FROM dbo.ClientAiSessions WHERE ClientId=@id' @{id=[Guid]$client}) }
        $transaction.Commit()
        Remove-Item -LiteralPath $statePath
        Write-Output 'Original demo profile and workflow state restored. Generated chat/PDF evidence remains; no plan was approved or published.'
    }
} catch { try {$transaction.Rollback()} catch {}; throw }
finally {$transaction.Dispose(); $connection.Dispose()}
