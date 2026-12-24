$ErrorActionPreference='Stop'
. "$PSScriptRoot/http-current.ps1" -Packages @()
foreach($code in @('premium_load1','premium_load2','premium_load3')){
 $session=Login $code
 $page=Invoke-WebRequest "$BaseUrl/Client/AiAssistant" -WebSession $session
 $forms=@([regex]::Matches($page.Content,'<form\b[^>]*>[\s\S]*?</form>') | Where-Object {$_.Value.Contains('action="/Client/AiCancelPlanRequest"')})
 foreach($form in $forms){
  $fields=Fields $form.Value
  $page=Invoke-WebRequest "$BaseUrl/Client/AiCancelPlanRequest" -WebSession $session -Method Post -Body @{
   RequestId=$fields.RequestId;Version=$fields.Version;__RequestVerificationToken=$fields.__RequestVerificationToken
  }
  Check ($page.Content -match 'cancelled') "$code cancelled the prior synthetic pressure request through the ordinary form"
 }
}
