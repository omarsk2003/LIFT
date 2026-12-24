$ErrorActionPreference='Stop'
. "$PSScriptRoot/http-current.ps1" -Packages @()
$client=Login 'premium'
$other=Login 'free'
$page=Invoke-WebRequest "$BaseUrl/Client/FoodHistory" -WebSession $client
$today=[DateOnly]::Parse((Fields $page.Content).Day)
$yesterday=$today.AddDays(-1).ToString('yyyy-MM-dd')
$todayText=$today.ToString('yyyy-MM-dd')
$marker='HTTP calendar check '+[Guid]::NewGuid().ToString('N')
function Post($session,$action,$body){
 $page=Invoke-WebRequest "$BaseUrl/Client/FoodHistory" -WebSession $session
 $body.__RequestVerificationToken=(Fields $page.Content).__RequestVerificationToken
 return Invoke-WebRequest "$BaseUrl/Client/$action" -WebSession $session -Method Post -Body $body -SkipHttpErrorCheck
}
function Form($html,$action,$marker){
 $forms=[regex]::Matches($html,'<form\b[^>]*>[\s\S]*?</form>')
 return ($forms | Where-Object {$_.Value.Contains("action=`"/Client/$action`"") -and $_.Value.Contains($marker)} | Select-Object -First 1).Value
}
$mealId=$null; $exerciseId=$null
try {
 $page=Post $client 'SaveFoodHistory' @{Day=$yesterday;Description=$marker;Calories=450;Protein=35}
 Check ($page.Content -match 'Food entry saved') 'HTTP adds a backdated meal'
 $mealId=(Fields (Form $page.Content 'SaveFoodHistory' $marker)).Id
 Check (!!$mealId) 'saved meal exposes its editable owner-scoped form'
 $page=Post $other 'SaveFoodHistory' @{Id=$mealId;Day=$yesterday;Description='Unauthorized edit'}
 Check ($page.StatusCode -eq 404) 'HTTP rejects editing another client meal'
 $page=Post $other 'RemoveFoodHistory' @{id=$mealId;day=$yesterday}
 Check ($page.StatusCode -eq 404) 'HTTP rejects removing another client meal'
 $page=Post $client 'SaveFoodHistory' @{Id=$mealId;Day=$yesterday;Description=$marker+' corrected';Calories=350;Protein=30}
 Check ($page.Content.Contains('350 kcal') -and $page.Content.Contains($marker+' corrected')) 'HTTP corrects actual meal quantities'
 $page=Post $client 'SaveWorkoutHistory' @{Day=$yesterday;ExerciseName=$marker;Sets=3;Reps=10;WeightNote='each';WeightKg=12}
 Check ($page.Content -match 'Workout entry saved') 'HTTP records actual workout performance'
 $exerciseId=(Fields (Form $page.Content 'SaveWorkoutHistory' $marker)).Id
 Check (!!$exerciseId) 'saved exercise exposes its editable owner-scoped form'
 $page=Post $other 'SaveWorkoutHistory' @{Id=$exerciseId;Day=$yesterday;ExerciseName=$marker;Sets=4;Reps=10;WeightNote='each';WeightKg=12}
 Check ($page.StatusCode -eq 404) 'HTTP rejects editing another client workout'
 $page=Post $other 'RemoveWorkoutHistory' @{id=$exerciseId;day=$yesterday}
 Check ($page.StatusCode -eq 404) 'HTTP rejects removing another client workout'
 $page=Post $client 'SaveWorkoutHistory' @{Id=$exerciseId;Day=$yesterday;ExerciseName=$marker+' corrected';Sets=4;Reps=8;WeightNote='total';WeightKg=20}
 Check ($page.Content.Contains('4 sets') -and $page.Content.Contains('20 kg') -and $page.Content.Contains($marker+' corrected')) 'HTTP corrects exercise sets, reps and weight'
 $current=Invoke-WebRequest "$BaseUrl/Client/FoodHistory?day=$todayText" -WebSession $client
 Check (!$current.Content.Contains($marker)) 'HTTP selected-day details exclude records from yesterday'
 foreach($action in @('SaveFoodHistory','SaveWorkoutHistory','RemoveFoodHistory','RemoveWorkoutHistory')){
  $result=Invoke-WebRequest "$BaseUrl/Client/$action" -WebSession $client -Method Post -Body @{} -SkipHttpErrorCheck
  Check ($result.StatusCode -eq 400) "$action requires CSRF"
 }
 foreach($day in @($today.AddDays(1).ToString('yyyy-MM-dd'),'1899-12-31','not-a-date')){
  $result=Invoke-WebRequest "$BaseUrl/Client/FoodHistory?day=$day" -WebSession $client -SkipHttpErrorCheck
  Check ($result.StatusCode -eq 400) "calendar rejects unsupported date $day"
 }
 $result=Post $client 'SaveWorkoutHistory' @{Day=$todayText;ExerciseName=$marker+' invalid';Sets=0;Reps=10;WeightNote='bodyweight'}
 Check (!$result.Content.Contains($marker+' invalid') -and $result.Content.Contains('role="alert"')) 'invalid workout does not save'
 $free=Invoke-WebRequest "$BaseUrl/Client/AiAssistant" -WebSession $other
 Check (!$free.Content.Contains('Request a plan') -and $free.Content.Contains('YOUR FREE PLAN')) 'free account has tracking without paid plan request controls'
} finally {
 if($mealId){$removed=Post $client 'RemoveFoodHistory' @{id=$mealId;day=$yesterday}; Check ($removed.Content -match 'Food entry removed') 'HTTP removes own synthetic meal'}
 if($exerciseId){$removed=Post $client 'RemoveWorkoutHistory' @{id=$exerciseId;day=$yesterday}; Check ($removed.Content -match 'Workout entry removed') 'HTTP removes own synthetic exercise'}
}
