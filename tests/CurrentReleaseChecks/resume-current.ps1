param([switch]$Seeded,[ValidateRange(5,120)][int]$Minutes=20)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/http-current.ps1" -Packages @()
$client=Login 'premium_load1'
$initialHistory=Invoke-WebRequest "$BaseUrl/Client/FoodHistory" -WebSession $client
$initialComplete=([regex]::Matches($initialHistory.Content,'Completed AI workout')).Count
$initialPartial=([regex]::Matches($initialHistory.Content,'Partial AI workout')).Count
function SessionPage($session){return Invoke-WebRequest "$BaseUrl/Client/Workout" -WebSession $session}
function Save($session,$fields,$steps,[bool]$finish=$false){
 $body='token='+[Uri]::EscapeDataString($fields.token)+'&__RequestVerificationToken='+[Uri]::EscapeDataString($fields.__RequestVerificationToken)
 foreach($step in $steps){$body+='&completed='+$step}
 if($finish){$body+='&finish=true'}
 return Invoke-WebRequest "$BaseUrl/Client/SaveTimedWorkout" -WebSession $session -Method Post -Body $body -ContentType 'application/x-www-form-urlencoded'
}
$page=SessionPage $client
$fields=Fields $page.Content
if(!$Seeded){
$page=Invoke-WebRequest "$BaseUrl/Client/GenerateTimedWorkout" -WebSession $client -Method Post -TimeoutSec 300 -Body @{
 minutes=$Minutes;equipment='bodyweight';__RequestVerificationToken=$fields.__RequestVerificationToken
}
}
$fields=Fields $page.Content
$steps=@([regex]::Matches($page.Content,'name="completed" value="(\d+)"') | ForEach-Object {$_.Groups[1].Value})
Check (!!$fields.token -and $steps.Count -ge 2) 'saved session offers multiple exercises for resume test'
$page=Save $client $fields @()
Check ($page.Content.Contains('Progress saved.') -and $page.Content.Contains('0 / '+$steps.Count+' exercises saved')) 'pause before first exercise persists session without invented progress'
$page=Save $client $fields @($steps[0])
Check ($page.Content.Contains('1 / '+$steps.Count+' exercises saved')) 'first exercise progress persists'
$fresh=Login 'premium_load1'
$loaded=SessionPage $fresh
Check ($loaded.Content.Contains('Resume workout') -and $loaded.Content.Contains('1 / '+$steps.Count+' exercises saved')) 'new login and page visit resume the saved session'
$freshFields=Fields $loaded.Content
$before=Invoke-WebRequest "$BaseUrl/Client/FoodHistory" -WebSession $fresh
$partialCount=([regex]::Matches($before.Content,'Partial AI workout')).Count
Check ($partialCount -eq $initialPartial+1) 'paused workout creates one partial calendar entry'
$other=Login 'premium_load2'
$otherFields=Fields (SessionPage $other).Content
$foreign=$fields.Clone();$foreign.__RequestVerificationToken=$otherFields.__RequestVerificationToken
$denied=Save $other $foreign @($steps[1])
Check ($denied.Content.Contains('This workout is unavailable.')) 'another paid client cannot resume the protected session'
$csrf=Invoke-WebRequest "$BaseUrl/Client/SaveTimedWorkout" -WebSession $fresh -Method Post -Body @{token=$fields.token;completed=0} -SkipHttpErrorCheck
Check ($csrf.StatusCode -eq 400) 'resume progress still requires CSRF'
$stale=Save $fresh $freshFields @()
Check ($stale.Content.Contains('1 / '+$steps.Count+' exercises saved')) 'stale empty form cannot erase previously saved progress'
$done=Save $fresh $freshFields $steps
Check ($done.Content.Contains('Workout finished.') -and !$done.Content.Contains('Resume workout') -and $done.Content.Contains('Generate workout')) 'completed session closes and permits the next workout'
$replayed=Save $fresh $freshFields @($steps[0])
$history=Invoke-WebRequest "$BaseUrl/Client/FoodHistory" -WebSession $fresh
Check (([regex]::Matches($history.Content,'Completed AI workout')).Count -eq $initialComplete+1 -and
 ([regex]::Matches($history.Content,'Partial AI workout')).Count -eq $initialPartial) 'completion and stale replay update one calendar entry without downgrade'
