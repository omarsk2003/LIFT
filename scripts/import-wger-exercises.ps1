param([string]$InspectionDirectory = "tmp/wger-inspection", [string]$OutputDirectory = "LIFT/App_Data/Knowledge")
$ErrorActionPreference = 'Stop'
$null = New-Item -ItemType Directory -Force $InspectionDirectory
$null = New-Item -ItemType Directory -Force $OutputDirectory
$licenses = @{
    1 = 'CC BY-SA 3.0'; 2 = 'CC BY-SA 4.0'; 3 = 'CC0 1.0'; 4 = 'CC BY 4.0'
}
$licenseUrls = @{
    1 = 'https://creativecommons.org/licenses/by-sa/3.0/'; 2 = 'https://creativecommons.org/licenses/by-sa/4.0/'
    3 = 'https://creativecommons.org/publicdomain/zero/1.0/'; 4 = 'https://creativecommons.org/licenses/by/4.0/'
}
function SafeText([object]$value, [int]$max, [switch]$AllowHtml) {
    if ($value -isnot [string] -or $value.Length -gt $max -or $value -match '[\x00-\x08\x0b\x0c\x0e-\x1f]|<\s*(?:script|iframe|object|embed|svg|form|link|style)|javascript:|data:text/html|ignore (?:all |any )?(?:previous|prior|system) instructions|invoke-expression|powershell\.exe') { return $null }
    if ($AllowHtml) {
        $value = [Net.WebUtility]::HtmlDecode(($value -replace '</(?:p|li|div|ol|ul)>|<br\s*/?>', "`n" -replace '<[^>]+>', ''))
    }
    if ($value -match '<[^>]+>|https?://|javascript:|data:text/html|ignore (?:all |any )?(?:previous|prior|system) instructions|invoke-expression|powershell\.exe') { return $null }
    $value.Trim()
}
function DownloadJson([string]$uri, [string]$name) {
    $head = Invoke-WebRequest -Uri $uri -Method Head -MaximumRedirection 0 -TimeoutSec 30
    if ([int]$head.StatusCode -ne 200 -or $head.Headers['Content-Type'] -notmatch 'application/json') { throw "Unexpected endpoint content type: $uri" }
    $response = Invoke-WebRequest -Uri $uri -MaximumRedirection 0 -TimeoutSec 60
    if ($response.Headers['Content-Type'] -notmatch 'application/json' -or $response.RawContentLength -gt 12000000) { throw "Unexpected response: $uri" }
    $path = Join-Path $InspectionDirectory $name
    $response.Content | Set-Content -LiteralPath $path -Encoding utf8
    $script:fileManifest.Add(@{ url=$uri; name=$name; bytes=(Get-Item -LiteralPath $path).Length; sha256=(Get-FileHash -LiteralPath $path).Hash })
    $response.Content | ConvertFrom-Json -AsHashtable -Depth 50
}
$script:fileManifest = [System.Collections.Generic.List[object]]::new()
$languages = DownloadJson 'https://wger.de/api/v2/language/?limit=100' 'languages.json'
$languageIds = @($languages.results | Where-Object { $_.short_name -in 'en','ar' } | ForEach-Object { [int]$_.id })
if ($languageIds -notcontains 2) { throw 'English language metadata not found.' }
$source = 'https://wger.de/api/v2/exerciseinfo/'
$ids = [System.Collections.Generic.HashSet[int]]::new()
$rows = [System.Collections.Generic.List[object]]::new()
$skipped = 0
$offset = 0
do {
    $page = DownloadJson ("${source}?limit=100&offset=$offset") "exercise-$offset.json"
    if ($page.count -lt 100 -or $page.count -gt 10000 -or !$page.results -or @($page.results).Count -gt 100) { throw 'Unexpected exercise page structure.' }
    foreach ($exercise in $page.results) {
        $id = [int]$exercise.id
        if ($id -le 0 -or !$ids.Add($id)) { throw 'Invalid or duplicate exercise ID.' }
        $baseLicense = [int]$exercise.license.id
        $baseAuthor = SafeText $exercise.license_author 250
        if (!$licenses.ContainsKey($baseLicense) -or ($baseLicense -ne 3 -and [string]::IsNullOrWhiteSpace($baseAuthor))) { $skipped++; continue }
        foreach ($translation in $exercise.translations) {
            if ([int]$translation.language -notin $languageIds) { continue }
            $lic = [int]$translation.license
            $name = SafeText $translation.name 200
            $author = SafeText $translation.license_author 250
            $description = SafeText $translation.description 16000 -AllowHtml
            if (!$licenses.ContainsKey($lic) -or [string]::IsNullOrWhiteSpace($name) -or
                ($lic -ne 3 -and [string]::IsNullOrWhiteSpace($author)) -or [string]::IsNullOrWhiteSpace($description)) { $skipped++; continue }
            $instructions = @($description -split '[\r\n]+' | Where-Object { $_.Trim().Length -gt 0 } | ForEach-Object { $_.Trim() })
            if ($instructions.Count -gt 40 -or @($instructions | Where-Object { $_.Length -gt 2000 }).Count) { $skipped++; continue }
            $category = SafeText $exercise.category.name 100
            $equipment = @($exercise.equipment | ForEach-Object { SafeText $_.name 100 } | Where-Object { $_ })
            $muscles = @($exercise.muscles | ForEach-Object { SafeText $(if ($_.name_en) {$_.name_en} else {$_.name}) 100 } | Where-Object { $_ })
            $rows.Add(@{
                id = "wger-$id-$($translation.id)"; name=$name; equipment=($equipment -join ', '); level=''; category=$category
                muscles=$muscles; instructions=$instructions; source='wger'; sourceUrl="https://wger.de/api/v2/exerciseinfo/$id/"
                license=$licenses[$lic]; licenseUrl=$licenseUrls[$lic]; author=$author
                baseLicense=$licenses[$baseLicense]; baseLicenseUrl=$licenseUrls[$baseLicense]; baseAuthor=$baseAuthor
            })
        }
    }
    $offset += @($page.results).Count
} while ($offset -lt [int]$page.count)
if ($rows.Count -lt 100 -or $ids.Count -ne [int]$page.count) { throw 'Incomplete dataset.' }
ConvertTo-Json -InputObject @($rows.ToArray()) -Depth 8 -Compress | Set-Content -LiteralPath (Join-Path $OutputDirectory 'wger-exercises.json') -Encoding utf8
@{source=$source; licensePolicy='Only CC BY-SA 3.0/4.0, CC BY 4.0 and CC0 1.0, with per-record author and license; plain text only'; bases=$ids.Count; imported=$rows.Count; skipped=$skipped; files=@($fileManifest.ToArray())} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $OutputDirectory 'wger-sources.json') -Encoding utf8
"Validated $($ids.Count) exercise bases, imported $($rows.Count) licensed translations; skipped $skipped entries."
