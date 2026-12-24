param([string]$BaseUrl='https://localhost:7253',[string[]]$Packages=@('ai_coach','ai_nutritionist','premium'),[switch]$VerifyExisting,
 [ValidateSet('daily','weekly')][string]$Period='daily',[string]$Prefix=$env:LIFT_RELEASE_CHECK_PREFIX,
 [string]$ResultsPath='artifacts/phase6-current-checks/http-results.json',[switch]$Prepared)
$ErrorActionPreference='Stop'
if($BaseUrl -ne 'https://localhost:7253'){throw 'Only the current local release is supported.'}
$password=$env:LIFT_RELEASE_CHECK_PASSWORD
if(!$password){throw 'Set the disposable fixture password in LIFT_RELEASE_CHECK_PASSWORD.'}
if(!$Prefix){$Prefix='releasecheck.20261221.'}
$results=[Collections.Generic.List[object]]::new()
function Check($condition,$name){if(!$condition){throw $name}; Write-Output "PASS $name"}
function Fields([string]$html){
 $values=@{}
 foreach($input in [regex]::Matches($html,'<input\b[^>]*>')){
  $name=[regex]::Match($input.Value,'name="([^"]+)"').Groups[1].Value
  $value=[regex]::Match($input.Value,'value="([^"]*)"').Groups[1].Value
  if($name){$values[$name]=[Net.WebUtility]::HtmlDecode($value)}
 }
 return $values
}
function Login($code){
 $session=[Microsoft.PowerShell.Commands.WebRequestSession]::new()
 $page=Invoke-WebRequest "$BaseUrl/Account/Login" -WebSession $session
 $fields=Fields $page.Content

 $page=Invoke-WebRequest "$BaseUrl/Account/Login" -WebSession $session -Method Post -Body @{
  Email="$Prefix$code@workflow.test";Password=$password;__RequestVerificationToken=$fields.__RequestVerificationToken}
 if($page.Content -notmatch 'Sign out'){throw "Fixture login failed: $code"}
 return $session
}
foreach($code in $Packages){
 Write-Output "START real Ollama workflow: $code"
 $client=Login $code
 $page=Invoke-WebRequest "$BaseUrl/Client/AiAssistant?newChat=true" -WebSession $client
 $fields=Fields $page.Content
 if($VerifyExisting){
  Check ($page.Content -match 'active ·') "$code previously activated request remains active"
  if($code -ne 'ai_coach'){
   $nutrition=Invoke-WebRequest "$BaseUrl/Client/Nutrition" -WebSession $client
   Check ($nutrition.Content -match 'Log meal today') "$code accepted meals appear in executable nutrition page"
  }
  if($code -in @('ai_coach','premium')){
   $workout=Invoke-WebRequest "$BaseUrl/Client/Workout" -WebSession $client
   Check ($workout.Content -match 'Mark complete today') "$code accepted exercises remain executable"
  }
  $fields=Fields $page.Content
  $csrf=Invoke-WebRequest "$BaseUrl/ClientPlans/Accept" -WebSession $client -Method Post -Body @{id=$fields.id;version=$fields.version} -SkipHttpErrorCheck
  Check ($csrf.StatusCode -eq 400) "$code acceptance rejects missing CSRF token"
  continue
 }
 $watch=[Diagnostics.Stopwatch]::StartNew()
 if(!$Prepared){
 $page=Invoke-WebRequest "$BaseUrl/Client/AiChat" -WebSession $client -Method Post -TimeoutSec 300 -Body @{
  Message=$(if($code -eq 'ai_coach'){"Create a $Period workout plan. I am male."}else{"Create a $Period nutrition plan. I am male."}) + ' I am an adult, healthy, without a condition requiring a medical diet, and not pregnant or breastfeeding.';
  __RequestVerificationToken=$fields.__RequestVerificationToken}
 $fields=Fields $page.Content
 }
 if(!$fields.DraftId){throw "No confirmation generated for $code"}
 $page=Invoke-WebRequest "$BaseUrl/Client/AiConfirm" -WebSession $client -Method Post -TimeoutSec 300 -Body @{
  DraftId=$fields.DraftId;ConversationId=$fields.ConversationId;ConfirmProfile='true';__RequestVerificationToken=$fields.__RequestVerificationToken}
 $watch.Stop(); $generationSeconds=[Math]::Round($watch.Elapsed.TotalSeconds,2)
 Check ($page.Content -match 'pending review') "$code generated validated drafts before publication"
 $roles=if($code -eq 'premium'){@('coach','nutritionist')}elseif($code -eq 'ai_coach'){@('coach')}else{@('nutritionist')}
 foreach($role in $roles){
  $reviewer=Login $role; $controller=if($role -eq 'coach'){'Coach'}else{'Nutritionist'}
  $directory=Invoke-WebRequest "$BaseUrl/$controller/MyClients" -WebSession $reviewer
 $row=[regex]::Matches($directory.Content,'<tr>[\s\S]*?</tr>') | Where-Object {$_.Value.Contains("$Prefix$code@workflow.test")} | Select-Object -First 1
  $url=[regex]::Match($row.Value,'href="(/'+$controller+'/Client/[^"]+)"').Groups[1].Value
  if(!$url){throw "Assigned fixture not listed for $role"}
  $detail=Invoke-WebRequest "$BaseUrl$url" -WebSession $reviewer
  $form=[regex]::Matches($detail.Content,'<form\b[^>]*>[\s\S]*?</form>') | Where-Object {$_.Value -match 'action="/'+$controller+'/ReviewAiPlan"'} | Select-Object -First 1
  $fields=Fields $form.Value
  $response=Invoke-WebRequest "$BaseUrl/$controller/ReviewAiPlan" -WebSession $reviewer -Method Post -Body @{
   PlanId=$fields.PlanId;Version=$fields.Version;Reason='';Decision='approve';__RequestVerificationToken=$fields.__RequestVerificationToken}
  Check ($response.Content -match 'Review saved') "$code $role approval accepts an empty optional reason"
 }
 $page=Invoke-WebRequest "$BaseUrl/Client/AiAssistant" -WebSession $client
 $previewPath=[regex]::Match($page.Content,'href="(/ClientPlans/Preview/[^"]+)"').Groups[1].Value
 Check (!!$previewPath) "$code becomes ready after required reviews"
 $preview=Invoke-WebRequest "$BaseUrl$previewPath" -WebSession $client
 Check ($preview.Content -match 'Accept and activate') "$code preview renders acceptance form"
 $fields=Fields $preview.Content
 $response=Invoke-WebRequest "$BaseUrl/ClientPlans/Accept" -WebSession $client -Method Post -Body @{
  id=$fields.id;version=$fields.version;__RequestVerificationToken=$fields.__RequestVerificationToken}
 Check ($response.Content -match 'Plan accepted and activated') "$code activates via normal authenticated POST"
 if($code -ne 'ai_coach'){
 $nutrition=Invoke-WebRequest "$BaseUrl/Client/Nutrition" -WebSession $client
 Check ($nutrition.Content -match 'Log meal today') "$code accepted meals appear in executable nutrition page"
 }
 if($code -in @('premium','ai_coach')){
  $workout=Invoke-WebRequest "$BaseUrl/Client/Workout" -WebSession $client
  Check ($workout.Content -match 'Mark complete today') "$code accepted exercises appear too"
 }
 # Server must reject a state-changing request without the anti-forgery token.
 $csrf=Invoke-WebRequest "$BaseUrl/ClientPlans/Accept" -WebSession $client -Method Post -Body @{id=$fields.id;version=$fields.version} -SkipHttpErrorCheck
 Check ($csrf.StatusCode -eq 400) "$code acceptance rejects missing CSRF token"
 $other=Login 'free'
 $unauthorized=Invoke-WebRequest "$BaseUrl$previewPath" -WebSession $other -SkipHttpErrorCheck
 Check ($unauthorized.StatusCode -eq 404) 'another client cannot read the plan preview'
 $results.Add([pscustomobject]@{Package=$code;Period=$Period;TimingScope=$(if($Prepared){'Confirmation and generation; service-prepared fixture'}else{'Chat preparation, confirmation and generation'});GenerationAndPreparationSeconds=$generationSeconds;Result='Passed'})
}
if($results.Count){$results | ConvertTo-Json | Set-Content $ResultsPath -Encoding utf8}
$results | Format-Table

