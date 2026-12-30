param([string]$BaseUrl='http://127.0.0.1:5186',[switch]$PrepareBrowser,[switch]$SmokePages,[string]$CleanupEmail)
$ErrorActionPreference='Stop'
if($BaseUrl -ne 'http://127.0.0.1:5186'){throw 'Only the isolated local language-check server is supported.'}
$session=[Microsoft.PowerShell.Commands.WebRequestSession]::new()
$email='languagecheck.'+[guid]::NewGuid().ToString('N')+'@workflow.test'
if($CleanupEmail){
 if($CleanupEmail -notmatch '^languagecheck\.[a-f0-9]{32}@workflow\.test$'){throw 'Not a disposable language-check account.'}
 $email=$CleanupEmail
}
$password=[guid]::NewGuid().ToString('N')+'aA9!'
$connection=[System.Data.SqlClient.SqlConnection]::new('Server=localhost;Database=LIFT;Trusted_Connection=True;TrustServerCertificate=True')
$connection.Open()
function Sql([string]$query){
 $command=$connection.CreateCommand();$command.CommandText=$query
 [void]$command.Parameters.AddWithValue('@email',$email)
 return $command
}
function Token([string]$html){
 $input=[regex]::Match($html,'<input\b[^>]*name="__RequestVerificationToken"[^>]*>').Value
 return [Net.WebUtility]::HtmlDecode([regex]::Match($input,'value="([^"]+)"').Groups[1].Value)
}
$results=[Collections.Generic.List[object]]::new()
try {
 if($CleanupEmail){return}
 $page=Invoke-WebRequest "$BaseUrl/Account/Register" -WebSession $session
 $page=Invoke-WebRequest "$BaseUrl/Account/Register" -WebSession $session -Method Post -Body @{
  FullName='Synthetic language check';Email=$email;Password=$password;ConfirmPassword=$password;Terms='true';__RequestVerificationToken=(Token $page.Content)}
 $command=Sql "UPDATE ClientProfiles SET Goal='general_fitness', FitnessLevel='beginner', ActivityLevel='moderate', TrainingLocation='home', SessionMinutes=25, ProfileCompletedAt=SYSDATETIMEOFFSET(), UpdatedAt=SYSDATETIMEOFFSET() WHERE UserId=(SELECT Id FROM Users WHERE Email=@email AND FullName='Synthetic language check')"
 if($command.ExecuteNonQuery() -ne 1){throw 'Disposable registration/profile setup failed.'}
 if($SmokePages){
  $pages=@('/Public/Landing','/Public/About','/Public/HowItWorks','/Public/Contact','/Account/Login','/Account/Register','/Account/ForgotPassword','/Client','/Client/Profile','/Client/Workout','/Client/Nutrition','/Client/FoodHistory','/Client/Progress','/Client/AiAssistant','/Client/Messages','/Client/Meetings','/Client/Notifications','/Client/Subscription','/Client/Billing')
  $checks=0
  foreach($language in @('ar','en')){
   $session.Cookies.Add([uri]$BaseUrl,[Net.Cookie]::new('LIFT.Language',$language,'/'))
   foreach($path in $pages){
    $page=Invoke-WebRequest ($BaseUrl+$path) -WebSession $session
    if($page.StatusCode -ne 200 -or $page.Content -notmatch ('<html[^>]*lang="'+$language+'"') -or $page.Content -notmatch 'language.js\?v=2'){throw "Page language smoke check failed: $path ($language)"}
    $checks++
   }
  }
  $command=Sql "INSERT INTO SpecialistProfiles (UserId,Specialty,Capacity,AcceptingNewClients) SELECT Id,'Synthetic language check',1,0 FROM Users WHERE Email=@email AND FullName='Synthetic language check'"
  [void]$command.ExecuteNonQuery()
  $rolePages=@{
   coach=@('/Coach','/Coach/MyClients','/Coach/Guidance','/Coach/Messages','/Coach/Meetings','/Coach/Profile','/Coach/Earnings')
   nutritionist=@('/Nutritionist','/Nutritionist/MyClients','/Nutritionist/Guidance','/Nutritionist/Messages','/Nutritionist/Meetings','/Nutritionist/Profile','/Nutritionist/Earnings')
   admin=@('/Admin','/Admin/Clients','/Admin/Specialists','/Admin/AdminChanges','/Admin/AdminAccounts','/Admin/Profile','/Admin/Subscriptions','/Admin/Finance','/Admin/Support','/Admin/SiteAppearance','/Admin/AiAssistant')
  }
  foreach($role in @('coach','nutritionist','admin')){
   $command=Sql "UPDATE Users SET Role=@role WHERE Email=@email AND FullName='Synthetic language check'"
   [void]$command.Parameters.AddWithValue('@role',$role)
   if($command.ExecuteNonQuery() -ne 1){throw 'Synthetic role setup failed.'}
   $session=[Microsoft.PowerShell.Commands.WebRequestSession]::new()
   $page=Invoke-WebRequest "$BaseUrl/Account/Login" -WebSession $session
   $page=Invoke-WebRequest "$BaseUrl/Account/Login" -WebSession $session -Method Post -Body @{Email=$email;Password=$password;__RequestVerificationToken=(Token $page.Content)}
   foreach($language in @('ar','en')){
    $session.Cookies.Add([uri]$BaseUrl,[Net.Cookie]::new('LIFT.Language',$language,'/'))
    foreach($path in $rolePages[$role]){
     $page=Invoke-WebRequest ($BaseUrl+$path) -WebSession $session
     if($page.StatusCode -ne 200 -or $page.Content -notmatch ('<html[^>]*lang="'+$language+'"') -or $page.Content -notmatch 'language.js\?v=2'){throw "Role page language smoke check failed: $path ($language)"}
     if($page.BaseResponse.RequestMessage.RequestUri.AbsolutePath -eq '/Account/Login'){throw "Synthetic role could not access $path"}
     $checks++
    }
   }
  }
  Write-Output "PASS $checks rendered page checks across public, account, client, coach, nutritionist and admin pages in Arabic and English."
  return
 }
 if($PrepareBrowser){
  Write-Output ([pscustomobject]@{Email=$email;Password=$password}|ConvertTo-Json -Compress)
  return
 }
 $conversation=$null
 $questions=@(
  @{Question='شو فائدة الإحماء قبل التمرين؟ جاوبني بجملتين.';Arabic=$true;Ui='en'},
  @{Question='What is a simple warm-up before walking? Use two short sentences.';Arabic=$false;Ui='ar'},
  @{Question='شو يعني بروتين وليش بنحتاجه؟ جاوبني بجملتين.';Arabic=$true;Ui='en'},
  @{Question='How can I remember to drink enough water during the day? Use two short sentences.';Arabic=$false;Ui='ar'}
 )
 foreach($test in $questions){
  $session.Cookies.Add([uri]$BaseUrl,[Net.Cookie]::new('LIFT.Language',$test.Ui,'/'))
  $url="$BaseUrl/Client/AiAssistant"+$(if($conversation){'?conversationId='+$conversation}else{'?newChat=true'})
  $page=Invoke-WebRequest $url -WebSession $session
  if($page.Content -notmatch 'language.js\?v=2'){throw 'Language assets missing from rendered MVC document.'}
  if($page.Content -notmatch ('lang="'+$test.Ui+'"')){throw 'Server document language did not follow the saved preference.'}
  $body=@{Message=$test.Question;__RequestVerificationToken=(Token $page.Content)}
  if($conversation){$body.ConversationId=$conversation}
  $timer=[Diagnostics.Stopwatch]::StartNew()
  $page=Invoke-WebRequest "$BaseUrl/Client/AiChat" -WebSession $session -Method Post -Body $body -TimeoutSec 300
  $uri=$page.BaseResponse.RequestMessage.RequestUri
  $conversation=[regex]::Match($uri.Query,'conversationId=([^&]+)').Groups[1].Value
  if(!$conversation){throw 'Chat failed to produce a conversation.'}
  $messages=[regex]::Matches($page.Content,'<article class="ai-message ai-message-assistant">.*?<p dir="auto">(.*?)</p>',[Text.RegularExpressions.RegexOptions]::Singleline)
  if(!$messages.Count){throw 'No assistant reply in the rendered conversation.'}
  $answer=[Net.WebUtility]::HtmlDecode($messages[$messages.Count-1].Groups[1].Value)
  $arabic=[regex]::Matches($answer,'[\p{IsArabic}]').Count
  $latin=[regex]::Matches($answer,'[A-Za-z]').Count
  $pass=if($test.Arabic){$arabic -gt $latin}else{$arabic -eq 0 -and $latin -gt 10}
  $results.Add([pscustomobject]@{Question=$test.Question;ExpectedLanguage=$(if($test.Arabic){'ar'}else{'en'});UiLanguage=$test.Ui;Answer=$answer;Passed=$pass;Seconds=[math]::Round($timer.Elapsed.TotalSeconds,1)})
  Write-Output "$(if($pass){'PASS'}else{'FAIL'}) actual site chat: $($test.Question)"
  if(!$pass){throw 'AI reply did not use the current question language.'}
 }
 $folder=Join-Path $PSScriptRoot '../../artifacts/localization'
 New-Item -ItemType Directory -Path $folder -Force | Out-Null
 $results | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $folder 'live-ai-results.json') -Encoding utf8
 Write-Output "PASS $($results.Count) real model replies in one conversation, with the UI language deliberately opposite to the question."
} finally {
 # Remove only the unique account created by this check, never existing data.
 $command=Sql @'
DECLARE @id uniqueidentifier=(SELECT Id FROM Users WHERE Email=@email AND FullName='Synthetic language check');
IF @id IS NOT NULL BEGIN
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID('dbo.ClientPageGuideVisits','U') IS NOT NULL DELETE FROM dbo.ClientPageGuideVisits WHERE ClientId=@id;
DELETE FROM ClientAiSessions WHERE ClientId=@id;
DELETE FROM AiMessages WHERE ConversationId IN (SELECT Id FROM AiConversations WHERE ClientId=@id);
DELETE FROM AiConversations WHERE ClientId=@id;
DELETE FROM Notifications WHERE UserId=@id;
DELETE FROM SpecialistProfiles WHERE UserId=@id;
DELETE FROM Subscriptions WHERE ClientId=@id;
DELETE FROM ClientProfiles WHERE UserId=@id;
DELETE FROM Users WHERE Id=@id;
COMMIT;
END
'@
 if(!$PrepareBrowser){try{[void]$command.ExecuteNonQuery()}catch{$connection.Close();throw "Disposable fixture cleanup failed: $($_.Exception.Message)"}}
 $connection.Close()
}
