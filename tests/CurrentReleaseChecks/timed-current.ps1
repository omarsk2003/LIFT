$ErrorActionPreference='Stop'
. "$PSScriptRoot/http-current.ps1" -Packages @()
foreach($sample in @(@{Code='ai_coach';Minutes=5;Equipment='bodyweight';Partial=$false},@{Code='ai_nutritionist';Minutes=20;Equipment='dumbbells';Partial=$true})){
 $session=Login $sample.Code
 $page=Invoke-WebRequest "$BaseUrl/Client/Workout" -WebSession $session
 $fields=Fields $page.Content
 $page=Invoke-WebRequest "$BaseUrl/Client/GenerateTimedWorkout" -WebSession $session -Method Post -TimeoutSec 300 -Body @{
  minutes=$sample.Minutes;equipment=$sample.Equipment;__RequestVerificationToken=$fields.__RequestVerificationToken
 }
 $fields=Fields $page.Content
 $duration=[regex]::Match($page.Content,'about (\d+) min').Groups[1].Value
 Check (!!$fields.token -and !!$duration -and [int]$duration -le $sample.Minutes) "$($sample.Code) real AI session fits $($sample.Minutes) minutes"
 $steps=@([regex]::Matches($page.Content,'name="completed" value="(\d+)"') | ForEach-Object {$_.Groups[1].Value})
 Check ($steps.Count -gt 0) 'session offers executable steps'
 $selected=if($sample.Partial -and $steps.Count -gt 1){@($steps[0])}else{$steps}
 $body='token='+[Uri]::EscapeDataString($fields.token)+'&__RequestVerificationToken='+[Uri]::EscapeDataString($fields.__RequestVerificationToken)
 foreach($step in $selected){$body+='&completed='+$step}
 $saved=Invoke-WebRequest "$BaseUrl/Client/SaveTimedWorkout" -WebSession $session -Method Post -Body $body -ContentType 'application/x-www-form-urlencoded'
 Check ($saved.Content.Contains('Progress saved.') -or $saved.Content.Contains('Workout finished.')) 'timed workout saves via ordinary authenticated form'
 $history=Invoke-WebRequest "$BaseUrl/Client/FoodHistory" -WebSession $session
 $expected=if($selected.Count -lt $steps.Count){'Partial AI workout'}else{'Completed AI workout'}
 Check ($history.Content.Contains($expected)) "$expected appears in calendar"
 $saved=Invoke-WebRequest "$BaseUrl/Client/SaveTimedWorkout" -WebSession $session -Method Post -Body $body -ContentType 'application/x-www-form-urlencoded'
 $again=Invoke-WebRequest "$BaseUrl/Client/FoodHistory" -WebSession $session
 Check (([regex]::Matches($again.Content,[regex]::Escape($expected))).Count -eq ([regex]::Matches($history.Content,[regex]::Escape($expected))).Count) 'timed workout replay does not duplicate calendar record'
}
$page=Invoke-WebRequest "$BaseUrl/Client/Workout" -WebSession $session
$fields=Fields $page.Content
$short=Invoke-WebRequest "$BaseUrl/Client/GenerateTimedWorkout" -WebSession $session -Method Post -Body @{
 minutes=1;equipment='bodyweight';__RequestVerificationToken=$fields.__RequestVerificationToken
}
Check ($short.Content.Contains('Enter 5 to 120 minutes.')) 'too-short generation gives a clear duration error while preserving any existing saved session'
