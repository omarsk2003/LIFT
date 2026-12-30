$ErrorActionPreference = 'Stop'
$env:LIFT_RELEASE_CHECK_PREFIX = 'releasecheck.20261224.clientfixes.'
$env:LIFT_RELEASE_CHECK_PASSWORD = [Guid]::NewGuid().ToString('N') + 'aA!9'
$fixtureTool = 'artifacts/client-http-checks/CurrentReleaseChecks.dll'
$installed = $false
try {
    & dotnet $fixtureTool --install
    if ($LASTEXITCODE -ne 0) { throw 'Fixture installation failed' }
    $installed = $true
    . "$PSScriptRoot/http-current.ps1" -Packages @()
    $client = Login 'premium'
    $page = Invoke-WebRequest "$BaseUrl/Client/Subscription" -WebSession $client
    Check ($page.Content.Contains('name="reason"') -and $page.Content.Contains('id="cancellation-reason"')) 'subscription asks for cancellation reason'
    $fields = Fields $page.Content
    $subscriptionId = $fields.subscriptionId
    $rejected = Invoke-WebRequest "$BaseUrl/Client/CancelSubscription" -WebSession $client -Method Post -Body @{
        subscriptionId=$subscriptionId; reason=' '; __RequestVerificationToken=$fields.__RequestVerificationToken
    }
    Check ($rejected.Content.Contains('Please enter a cancellation reason') -and $rejected.Content.Contains('Cancel my subscription')) 'blank reason rejected without cancelling'
    $workout = Invoke-WebRequest "$BaseUrl/Client/Workout" -WebSession $client
    Check ($workout.Content.Contains('id="timed-workout-form"')) 'workout generation form renders'
    $fields = Fields $workout.Content
    $generated = Invoke-WebRequest "$BaseUrl/Client/GenerateTimedWorkout" -WebSession $client -Method Post -TimeoutSec 300 -Body @{
        minutes=5; equipment='dumbbells'; __RequestVerificationToken=$fields.__RequestVerificationToken
    }
    $fields = Fields $generated.Content
    Check (!!$fields.token -and $generated.Content.Contains('Saved AI workout')) 'real workout generates through authenticated form'
    $resumed = Invoke-WebRequest "$BaseUrl/Client/Workout" -WebSession $client
    Check ($resumed.Content.Contains('Saved AI workout')) 'generated workout persists after page reload'
    $finished = Invoke-WebRequest "$BaseUrl/Client/SaveTimedWorkout" -WebSession $client -Method Post -Body @{
        token=$fields.token; finish='true'; __RequestVerificationToken=$fields.__RequestVerificationToken
    }
    Check ($finished.Content.Contains('Workout finished.')) 'generated session can be finished'
    $billing = Invoke-WebRequest "$BaseUrl/Client/Billing" -WebSession $client
    Check ($billing.Content.Contains('Download full payment report (PDF)')) 'billing displays full report download'
    $reportPath = 'artifacts/client-http-checks/client-history.pdf'
    $pdf = Invoke-WebRequest "$BaseUrl/Client/DownloadPaymentReport" -WebSession $client -OutFile $reportPath -PassThru
    Check ($pdf.Headers['Content-Type'] -match 'application/pdf') 'report endpoint returns PDF'
    Check ([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes((Join-Path (Get-Location) $reportPath)),0,5) -eq '%PDF-') 'downloaded report is a valid PDF document'
    $page = Invoke-WebRequest "$BaseUrl/Client/Subscription" -WebSession $client
    $fields = Fields $page.Content
    $cancelled = Invoke-WebRequest "$BaseUrl/Client/CancelSubscription" -WebSession $client -Method Post -Body @{
        subscriptionId=$subscriptionId; reason='Synthetic verification / اختبار الإلغاء'; __RequestVerificationToken=$fields.__RequestVerificationToken
    }
    Check ($cancelled.Content.Contains('You are now on the Free plan.') -and !$cancelled.Content.Contains('Cancel my subscription')) 'cancellation returns client to Free via authenticated form'
    $page = Invoke-WebRequest "$BaseUrl/Client/Workout" -WebSession $client
    Check (!$page.Content.Contains('id="timed-workout-form"')) 'Free membership no longer exposes paid workout generation'
    $csrf = Invoke-WebRequest "$BaseUrl/Client/CancelSubscription" -WebSession $client -Method Post -Body @{subscriptionId=$subscriptionId;reason='No token'} -SkipHttpErrorCheck
    Check ($csrf.StatusCode -eq 400) 'cancellation requires anti-forgery token'
    Write-Output 'Passed all client requested fixes over authenticated local HTTPS.'
}
finally {
    if ($installed) { & dotnet $fixtureTool --retire }
    Remove-Item Env:LIFT_RELEASE_CHECK_PASSWORD -ErrorAction SilentlyContinue
    Remove-Item Env:LIFT_RELEASE_CHECK_PREFIX -ErrorAction SilentlyContinue
}
