param([int]$Readers=8,[int]$ReadsPerWorker=25,[switch]$Prepared)
$ErrorActionPreference='Stop'
$usePrepared=$Prepared
if($Readers -lt 1 -or $Readers -gt 12 -or $ReadsPerWorker -lt 1 -or $ReadsPerWorker -gt 50){throw 'Use a bounded local test (up to 12 readers x 50 requests).'}
. "$PSScriptRoot/http-current.ps1" -Packages @()
if($Prefix -notmatch '^releasecheck\.\d{8}\.resume\.$'){throw 'Use a fresh extended resume fixture namespace.'}
$prepared=@()
foreach($code in @('premium_load1','premium_load2','premium_load3')){
 $session=Login $code
 $page=Invoke-WebRequest "$BaseUrl/Client/AiAssistant?newChat=true" -WebSession $session
 $fields=Fields $page.Content
 if(!$usePrepared){
 $page=Invoke-WebRequest "$BaseUrl/Client/AiChat" -WebSession $session -Method Post -Body @{
  Message='Create a daily nutrition plan. I am male, an adult, healthy without a condition requiring a medical diet, and not pregnant or breastfeeding.'
  __RequestVerificationToken=$fields.__RequestVerificationToken
 }
 $fields=Fields $page.Content
 }
 if(!$fields.DraftId){throw "Preparation failed for $code"}
 $prepared+=@{Code=$code;Session=$session;Body=@{DraftId=$fields.DraftId;ConversationId=$fields.ConversationId;ConfirmProfile='true';__RequestVerificationToken=$fields.__RequestVerificationToken}}
}
$probe=Login 'free'
$target=$BaseUrl
$before=Invoke-WebRequest "$target/Account/Login"
$start=[DateTimeOffset]::UtcNow
$applicationProcessId=(Get-NetTCPConnection -LocalPort 7253 -State Listen | Select-Object -First 1).OwningProcess
$initialProcess=Get-Process -Id $applicationProcessId
$initialCpu=$initialProcess.CPU
$aiJob=$prepared | ForEach-Object -Parallel {
 $sample=$_
 $clock=[Diagnostics.Stopwatch]::StartNew()
 try {
  $r=Invoke-WebRequest "$using:target/Client/AiConfirm" -WebSession $sample.Session -Method Post -Body $sample.Body -TimeoutSec 330 -SkipHttpErrorCheck
  [pscustomobject]@{Client=$sample.Code;Status=[int]$r.StatusCode;Seconds=[Math]::Round($clock.Elapsed.TotalSeconds,3);Success=($r.StatusCode -eq 200 -and $r.Content.Contains('pending review'));Error=$null}
 }catch{[pscustomobject]@{Client=$sample.Code;Status=0;Seconds=[Math]::Round($clock.Elapsed.TotalSeconds,3);Success=$false;Error=$_.Exception.Message}}
} -ThrottleLimit 3 -AsJob
$readJob=1..$Readers | ForEach-Object -Parallel {
 $worker=$_; $session=$using:probe; $url=$using:target
 for($i=0;$i -lt $using:ReadsPerWorker;$i++){
  $route=@('/Client','/Client/FoodHistory','/Client/Workout')[($worker+$i)%3]
  $watch=[Diagnostics.Stopwatch]::StartNew()
  try {
   $r=Invoke-WebRequest ($url+$route) -WebSession $session -TimeoutSec 30 -SkipHttpErrorCheck
   [pscustomobject]@{Worker=$worker;Path=$route;Status=[int]$r.StatusCode;Authenticated=$r.Content.Contains('Sign out');Ms=[Math]::Round($watch.Elapsed.TotalMilliseconds,2)}
  }catch{[pscustomobject]@{Worker=$worker;Path=$route;Status=0;Authenticated=$false;Ms=[Math]::Round($watch.Elapsed.TotalMilliseconds,2)}}
 }
} -ThrottleLimit $Readers -AsJob
$health=[Collections.Generic.List[object]]::new()
try{
 while($aiJob.State -in @('Running','NotStarted') -or $readJob.State -in @('Running','NotStarted')){
  $watch=[Diagnostics.Stopwatch]::StartNew()
  try{$r=Invoke-WebRequest "$target/Account/Login" -TimeoutSec 15 -SkipHttpErrorCheck; $status=[int]$r.StatusCode}catch{$status=0}
  $process=Get-Process -Id $applicationProcessId
  $health.Add([pscustomobject]@{ElapsedSeconds=[Math]::Round(([DateTimeOffset]::UtcNow-$start).TotalSeconds,2);Status=$status;Ms=[Math]::Round($watch.Elapsed.TotalMilliseconds,2);AppMemoryMB=[Math]::Round($process.WorkingSet64/1MB,1);AppCpuSeconds=[Math]::Round($process.CPU-$initialCpu,2)})
  Start-Sleep -Seconds 2
 }
 $ai=@(Receive-Job $aiJob -Wait); $reads=@(Receive-Job $readJob -Wait)
 function Percentile($values,[double]$fraction){$ordered=@($values | Sort-Object); if(!$ordered.Count){return $null}; return $ordered[[Math]::Ceiling($fraction*$ordered.Count)-1]}
 $report=[ordered]@{StartedUtc=$start;FinishedUtc=[DateTimeOffset]::UtcNow;AiConcurrency=3;ReadConcurrency=$Readers;Ai=$ai
  AiTask='Daily Premium bundle generation (workout and nutrition)';Preparation=$(if($usePrepared){'Synthetic inputs prepared through PlanGenerationService'}else{'Authenticated chat preparation'});ReaderAccount='One shared synthetic free-account session'
  ReadCount=$reads.Count;ReadFailures=@($reads | Where-Object {$_.Status -ne 200 -or !$_.Authenticated}).Count;ReadP50Ms=(Percentile $reads.Ms .5)
  ReadP95Ms=(Percentile $reads.Ms .95);ReadMaxMs=($reads.Ms | Measure-Object -Maximum).Maximum
  HealthChecks=$health.Count;HealthFailures=@($health | Where-Object Status -ne 200).Count;HealthP95Ms=(Percentile $health.Ms .95)
  AppPeakSampledMemoryMB=($health.AppMemoryMB | Measure-Object -Maximum).Maximum
  ReadDetails=$reads;Health=$health}
 $report | ConvertTo-Json -Depth 8 | Set-Content artifacts/phase6-resume-checks/load-results.json -Encoding utf8
 [pscustomobject]$report | Select-Object AiConcurrency,ReadConcurrency,ReadCount,ReadFailures,ReadP95Ms,ReadMaxMs,HealthChecks,HealthFailures,HealthP95Ms | Format-List
 $ai | Format-Table
 if($reads.Count -ne $Readers*$ReadsPerWorker -or $report.ReadFailures -or $report.HealthFailures -or @($ai | Where-Object {!$_.Success}).Count){throw 'Load test found failures; inspect load-results.json before repeating.'}
}finally{
 foreach($job in @($aiJob,$readJob)){if($job.State -in @('Running','NotStarted')){Stop-Job $job}; Remove-Job $job -Force}
}
