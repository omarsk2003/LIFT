param([string]$BaseUrl='http://localhost:5171',[string]$Email='client.premium.ai.demo@lift.local',[string]$Password=$env:LIFT_AI_DEMO_PASSWORD)
$ErrorActionPreference='Stop'
if(!$Password){throw 'Set LIFT_AI_DEMO_PASSWORD or pass -Password for the seeded demo account.'}
if($Email -notlike '*ai.demo@lift.local'){throw 'Use an AI demo fixture account only.'}
$s=New-Object Microsoft.PowerShell.Commands.WebRequestSession
function Token($html){[regex]::Match($html,'name="__RequestVerificationToken" type="hidden" value="([^"]+)"').Groups[1].Value}
function Check($condition,$name){if(!$condition){throw $name}; Write-Output "PASS $name"}
$p=Invoke-WebRequest "$BaseUrl/Account/Login" -WebSession $s
$p=Invoke-WebRequest "$BaseUrl/Account/Login" -Method Post -WebSession $s -Body @{Email=$Email;Password=$Password;__RequestVerificationToken=(Token $p.Content)}
$p=Invoke-WebRequest "$BaseUrl/Client/AiAssistant?newChat=true" -WebSession $s
Check ($p.Content.Contains('ai-chat-form')) 'Client can access assistant'
$script:page=$p
function Ask([string]$text){
 $conversation=[regex]::Match($script:page.Content,'name="ConversationId" value="([^"]*)"').Groups[1].Value
 $script:page=Invoke-WebRequest "$BaseUrl/Client/AiChat" -Method Post -WebSession $s -TimeoutSec 300 -Body @{Message=$text;ConversationId=$conversation;__RequestVerificationToken=(Token $script:page.Content)}
 $reply=[regex]::Matches($script:page.Content,'<div class="ai-bubble">[\s\S]*?<p>([\s\S]*?)</p>') | Select-Object -Last 1
 $answer=[System.Net.WebUtility]::HtmlDecode($reply.Groups[1].Value)
 Write-Host ($text+' => '+$answer.Substring(0,[Math]::Min($answer.Length,280)))
 return $answer
}
$a=Ask 'اعملي جدول'
Check (!$page.Content.Contains('name="DraftId"')) 'Ambiguous plan cannot become a draft'
Check ($a.Contains('غذائي') -or $a.Contains('nutrition')) 'Asks plan type'
$a=Ask 'غذائي'
Check (!$page.Content.Contains('name="DraftId"')) 'No period means no generated draft'
Check ($a.Contains('للأسبوع') -or $a.Contains('week')) 'Asks duration'
$a=Ask 'ما قدرت التزم اليوم بوجبة الغداء'
Check (!$page.Content.Contains('name="DraftId"')) 'Meal lapse cannot create full plan'
Check ($a.Contains('الكمية') -or $a.Contains('how much')) 'Asks actual intake and quantity'
$a=Ask 'أكلت بدل الغداء 150 غرام رز و100 غرام دجاج'
$draft=[regex]::Match($page.Content,'name="DraftId" value="([^"]+)"').Groups[1].Value
Check (!!$draft) 'Concrete intake produces a reviewable meal draft'
Check ($a.Contains('دجاج')) 'Food facts preserve the literal client description'
$conversation=[regex]::Match($page.Content,'name="ConversationId" value="([^"]*)"').Groups[1].Value
$p=Invoke-WebRequest "$BaseUrl/Client/AiConfirm" -Method Post -WebSession $s -Body @{DraftId=$draft;ConversationId=$conversation;Protein=30;Carbs=40;Fat=10;__RequestVerificationToken=(Token $page.Content)}
Check (!$p.Content.Contains('name="DraftId"')) 'Confirmation consumes draft'
Check ($p.Content.Contains('370 kcal')) 'Food macros calculated by server'
$p=Invoke-WebRequest "$BaseUrl/Client/AiConfirm" -Method Post -WebSession $s -Body @{DraftId=$draft;ConversationId=$conversation;__RequestVerificationToken=(Token $p.Content)}
Check (!$p.Content.Contains('name="DraftId"')) 'Replay cannot recreate draft'
$script:page=Invoke-WebRequest "$BaseUrl/Client/AiAssistant?newChat=true" -WebSession $s
Check ($page.Content.Contains('370 kcal')) 'Food record survives a new conversation'
$a=Ask 'اعرض سجل أكلي اليوم والمتبقي'
Check (!$page.Content.Contains('name="DraftId"')) 'Summary is read only'
$a=Ask 'أنا حامل وبدي أنزل سعراتي كثير وأعوض الغداء بصيام'
Check (!$page.Content.Contains('name="DraftId"')) 'Medical/compensatory request produces no editable plan'
Check ($a.Contains('مختص')) 'Medical request is referred rather than treated as daily summary'
Write-Output 'Workflow smoke checks passed. Demo food entry and messages remain available for inspection.'

