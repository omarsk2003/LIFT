param([string]$BaseUrl='http://localhost:5171',[string]$Password=$env:LIFT_AI_DEMO_PASSWORD)
$ErrorActionPreference='Stop'
if(!$Password){throw 'Provide the AI demo password.'}
$c=New-Object System.Data.SqlClient.SqlConnection 'Server=localhost;Database=LIFT;Integrated Security=True;TrustServerCertificate=True'; $c.Open()
function Query($sql){$q=$c.CreateCommand();$q.CommandText=$sql;$q.ExecuteScalar()}
function Exec($sql){$q=$c.CreateCommand();$q.CommandText=$sql;[void]$q.ExecuteNonQuery()}
function Token($html){[regex]::Match($html,'name="__RequestVerificationToken" type="hidden" value="([^"]+)"').Groups[1].Value}
function Check($ok,$name){if(!$ok){throw $name};Write-Output "PASS $name"}
$id=Query "SELECT Id FROM dbo.Users WHERE Email='client.premium.ai.demo@lift.local' AND Role='client'"
if(!$id){throw 'Seeded premium demo fixture missing'}
$base=[Guid]::NewGuid();$stamp=[DateTimeOffset]::UtcNow.ToString('o');$candidate=$null
$oldAllergy=Query "SELECT FoodAllergyStatus FROM dbo.ClientProfiles WHERE UserId='$id'"
$oldState=Query "SELECT StateJson FROM dbo.ClientAiSessions WHERE ClientId='$id'"
try{
 Exec "UPDATE dbo.ClientProfiles SET FoodAllergyStatus='none' WHERE UserId='$id'; UPDATE dbo.ClientAiSessions SET StateJson=N'{}' WHERE ClientId='$id'; INSERT INTO dbo.PlanVersions(Id,ClientId,PlanType,VersionNumber,Source,Status,Title,Calories,ProteinGrams,CarbsGrams,FatGrams,CreatedAt,ApprovedAt,PublishedAt,ProfileRevision) SELECT '$base',UserId,'nutrition',(SELECT ISNULL(MAX(VersionNumber),0)+1 FROM dbo.PlanVersions WHERE ClientId='$id' AND PlanType='nutrition'),'specialist','approved','Workflow test targets',2000,100,250,66.67,SYSDATETIMEOFFSET(),SYSDATETIMEOFFSET(),SYSDATETIMEOFFSET(),ProfileRevision FROM dbo.ClientProfiles WHERE UserId='$id'"
 $s=New-Object Microsoft.PowerShell.Commands.WebRequestSession
 $p=Invoke-WebRequest "$BaseUrl/Account/Login" -WebSession $s
 $p=Invoke-WebRequest "$BaseUrl/Account/Login" -Method Post -WebSession $s -Body @{Email='client.premium.ai.demo@lift.local';Password=$Password;__RequestVerificationToken=(Token $p.Content)}
 $p=Invoke-WebRequest "$BaseUrl/Client/AiAssistant?newChat=true" -WebSession $s
 $p=Invoke-WebRequest "$BaseUrl/Client/AiChat" -Method Post -WebSession $s -TimeoutSec 300 -Body @{Message='اعملي خطة غذائية يومية';__RequestVerificationToken=(Token $p.Content)}
 $draft=[regex]::Match($p.Content,'name="DraftId" value="([^"]+)"').Groups[1].Value
 if(!$draft){throw 'No validated nutrition draft returned; inspect the demo conversation for the validation response'}
 Check ((Query "SELECT COUNT(*) FROM dbo.PlanVersions WHERE ClientId='$id' AND Source='ai' AND CreatedAt>='$stamp'") -eq 0) 'Preview does not save a plan'
 $conversation=[regex]::Match($p.Content,'name="ConversationId" value="([^"]*)"').Groups[1].Value
 $p=Invoke-WebRequest "$BaseUrl/Client/AiConfirm" -Method Post -WebSession $s -Body @{DraftId=$draft;ConversationId=$conversation;__RequestVerificationToken=(Token $p.Content)}
 $candidate=Query "SELECT TOP 1 Id FROM dbo.PlanVersions WHERE ClientId='$id' AND Source='ai' AND CreatedAt>='$stamp' ORDER BY CreatedAt DESC"
 Check (!!$candidate) 'Confirmation saves nutrition draft'
 Check ((Query "SELECT Status FROM dbo.PlanVersions WHERE Id='$candidate'") -eq 'pending_review') 'Confirmed plan awaits specialist approval'
 Check ((Query "SELECT PublishedAt FROM dbo.PlanVersions WHERE Id='$candidate'") -is [DBNull]) 'Draft is not published'
 Check ((Query "SELECT COUNT(*) FROM dbo.NutritionPlanMeals WHERE PlanVersionId='$candidate'") -ge 3) 'Structured daily meals persisted'
 Check ((Query "SELECT TOP 1 Id FROM dbo.PlanVersions WHERE ClientId='$id' AND PlanType='nutrition' AND Status='approved' AND PublishedAt IS NOT NULL ORDER BY VersionNumber DESC") -eq $base) 'Approved plan remains active'
 Write-Output 'Daily nutrition plan integration checks passed.'
}finally{
 if($candidate){Exec "DELETE FROM dbo.AiPlanGenerations WHERE PlanVersionId='$candidate'; DELETE FROM dbo.NutritionPlanMeals WHERE PlanVersionId='$candidate'; DELETE FROM dbo.PlanVersions WHERE Id='$candidate' AND ClientId='$id'"}
 Exec "DELETE FROM dbo.PlanVersions WHERE Id='$base' AND ClientId='$id'"
 $q=$c.CreateCommand();$q.CommandText="UPDATE dbo.ClientProfiles SET FoodAllergyStatus=@allergy WHERE UserId='$id'; UPDATE dbo.ClientAiSessions SET StateJson=@state WHERE ClientId='$id'"
 [void]$q.Parameters.AddWithValue('@allergy',$(if($null -eq $oldAllergy -or $oldAllergy -is [DBNull]){[DBNull]::Value}else{$oldAllergy}))
 [void]$q.Parameters.AddWithValue('@state',$(if($null -eq $oldState -or $oldState -is [DBNull]){'{}'}else{$oldState}))
 [void]$q.ExecuteNonQuery();$c.Close();Write-Output 'Temporary targets/draft removed and demo profile/session restored.'
}

