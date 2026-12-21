param([ValidateSet('Install','Remove')][string]$Action = 'Install')
$ErrorActionPreference = 'Stop'
$statePath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../tmp/pdfs/live-totals-fixture.json'))
$connection = New-Object System.Data.SqlClient.SqlConnection 'Server=localhost;Database=LIFT;Integrated Security=True;TrustServerCertificate=True'
$connection.Open()
$transaction = $connection.BeginTransaction()
function Run([string]$sql, [hashtable]$values) {
    $command = $connection.CreateCommand()
    $command.Transaction = $transaction
    $command.CommandText = $sql
    foreach ($name in $values.Keys) { [void]$command.Parameters.AddWithValue('@' + $name, $values[$name]) }
    try { $command.ExecuteScalar() } finally { $command.Dispose() }
}
try {
    $client = Run "SELECT Id FROM dbo.Users WHERE Email='client.premium.ai.demo@lift.local' AND Role='client' AND Status='active'" @{}
    if (!$client) { throw 'The active premium AI demo account is required. No real customer account can be used.' }
    $title = 'PDF arithmetic test fixture (synthetic)'
    if ($Action -eq 'Remove') {
        if (!(Test-Path -LiteralPath $statePath)) { throw 'No owned fixture state file exists.' }
        $state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
        if ([Guid]$state.ClientId -ne [Guid]$client) { throw 'Fixture owner does not match the demo account.' }
        $values = @{ id=[Guid]$state.PlanId; client=[Guid]$client; title=$title }
        $matches = Run "SELECT COUNT(*) FROM dbo.PlanVersions WHERE Id=@id AND ClientId=@client AND Title=@title AND Source='specialist'" $values
        if ($matches -ne 1) { throw 'The exact synthetic test plan could not be verified. No data was removed.' }
        [void](Run "DELETE m FROM dbo.NutritionPlanMeals m INNER JOIN dbo.PlanVersions p ON p.Id=m.PlanVersionId WHERE p.Id=@id AND p.ClientId=@client AND p.Title=@title; DELETE FROM dbo.PlanVersions WHERE Id=@id AND ClientId=@client AND Title=@title;" $values)
        $transaction.Commit()
        Remove-Item -LiteralPath $statePath
        Write-Output 'Temporary synthetic plan removed; original plans were not edited.'
    } else {
        if (Test-Path -LiteralPath $statePath) { throw 'A fixture already exists. Remove it before installing another.' }
        $plan = [Guid]::NewGuid()
        $values = @{ id=$plan; client=[Guid]$client; title=$title }
        [void](Run @'
INSERT INTO dbo.PlanVersions(Id,ClientId,PlanType,VersionNumber,Source,Status,Title,Notes,Calories,ProteinGrams,CarbsGrams,FatGrams,CreatedAt,ApprovedAt,PublishedAt,ProfileRevision)
SELECT @id,UserId,'nutrition',(SELECT ISNULL(MAX(VersionNumber),0)+1 FROM dbo.PlanVersions WHERE ClientId=@client AND PlanType='nutrition'),
'specialist','approved',@title,N'SYNTHETIC TEST DATA ONLY. Exercises export arithmetic, not ingredient nutrition or dietary advice.',1650,100,200,50,
SYSDATETIMEOFFSET(),SYSDATETIMEOFFSET(),SYSDATETIMEOFFSET(),ProfileRevision FROM dbo.ClientProfiles WHERE UserId=@client;
'@ $values)
        $rows = @(
            @{ name='Breakfast / الفطور'; calories=450; protein=25; carbs=65; fat=10 },
            @{ name='Lunch / الغداء'; calories=660; protein=45; carbs=75; fat=20 },
            @{ name='Dinner / العشاء'; calories=540; protein=30; carbs=60; fat=20 }
        )
        for ($index=0; $index -lt $rows.Count; $index++) {
            $row = $rows[$index]
            $body = "Synthetic test meal $($index+1) - arithmetic fixture only.`nQuantity: 1 synthetic serving`n$($row.calories) kcal | P $($row.protein)g | C $($row.carbs)g | F $($row.fat)g"
            [void](Run 'INSERT INTO dbo.NutritionPlanMeals(Id,PlanVersionId,SortOrder,MealName,Description) VALUES(@id,@plan,@sort,@name,@body)' @{
                id=[Guid]::NewGuid(); plan=$plan; sort=[int16]($index+1); name=$row.name; body=$body
            })
        }
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $statePath) | Out-Null
        @{ ClientId=$client.ToString(); PlanId=$plan.ToString(); Expected=@{ Calories=1650; Protein=100; Carbs=200; Fat=50 } } |
            ConvertTo-Json -Depth 3 | Set-Content -LiteralPath $statePath
        $transaction.Commit()
        Write-Output 'Installed synthetic demo plan: 450 + 660 + 540 = 1650 kcal; P 100g, C 200g, F 50g.'
    }
} catch {
    try { $transaction.Rollback() } catch { }
    throw
} finally { $transaction.Dispose(); $connection.Dispose() }
