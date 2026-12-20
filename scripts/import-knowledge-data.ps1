param(
    [string] $SourceDirectory = (Join-Path $PSScriptRoot '../tmp/rag-source-inspection'),
    [string] $DestinationDirectory = (Join-Path $PSScriptRoot '../LIFT/App_Data/Knowledge')
)
$ErrorActionPreference = 'Stop'

function SafeText([object] $value, [int] $maximum) {
    if ($value -isnot [string] -or [string]::IsNullOrWhiteSpace($value) -or
        $value.Length -gt $maximum -or
        $value -match '[\x00-\x08\x0b\x0c\x0e-\x1f]|<[/!a-z]|javascript:|data:text/html|https?://|ignore (all |any )?(previous|prior|system) instructions|invoke-expression|powershell\.exe') {
        throw 'Unexpected text in source dataset.'
    }
    return $value.Trim()
}

$foodFile = Join-Path $SourceDirectory 'usda-fndds.zip'
$exerciseFile = Join-Path $SourceDirectory 'exercises.json'
if ((Get-Item -LiteralPath $foodFile).Length -gt 10000000 -or
    (Get-Item -LiteralPath $exerciseFile).Length -gt 5000000) { throw 'Unexpected source file size.' }

# The official FNDDS archive has a single JSON member. Read that member in memory.
$archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $foodFile).Path)
try {
    if ($archive.Entries.Count -ne 1 -or $archive.Entries[0].FullName -cne 'surveyDownload.json' -or
        $archive.Entries[0].Length -gt 100000000) { throw 'Unexpected archive contents.' }
    $reader = [IO.StreamReader]::new($archive.Entries[0].Open())
    try { $food = $reader.ReadToEnd() | ConvertFrom-Json -AsHashtable -Depth 60 }
    finally { $reader.Dispose() }
} finally { $archive.Dispose() }

$foodRows = foreach ($row in $food.SurveyFoods) {
    if ($row.dataType -ne 'Survey (FNDDS)' -or [long]$row.fdcId -le 0) { throw 'Unexpected food record.' }
    $values = @{}
    foreach ($nutrient in $row.foodNutrients) {
        if ($nutrient.nutrient.id -in 1003,1004,1005,1008) {
            $amount = [decimal]$nutrient.amount
            if ($amount -lt 0 -or $amount -gt 1000) { throw 'Invalid nutrient value.' }
            $values[[int]$nutrient.nutrient.id] = [decimal]::Round($amount, 4)
        }
    }
    if (!$values.ContainsKey(1008)) { continue }
    $portions = @(foreach ($portion in $row.foodPortions | Select-Object -First 6) {
        $weight = [decimal]$portion.gramWeight
        if ($weight -le 0 -or $weight -gt 5000 -or $portion.portionDescription -eq 'Quantity not specified') { continue }
        @{measure = (SafeText $portion.portionDescription 160); grams = $weight}
    })
    @{
        id = [long]$row.fdcId; name = (SafeText $row.description 300); kcalPer100g = $values[1008]
        proteinPer100g = $values[1003]; fatPer100g = $values[1004]; carbsPer100g = $values[1005]; portions = $portions
    }
}

$exercises = Get-Content -LiteralPath $exerciseFile -Raw | ConvertFrom-Json -AsHashtable -Depth 20
$exerciseRows = foreach ($row in $exercises) {
    if ($row.id -notmatch '^[A-Za-z0-9_.-]{1,180}$') { throw 'Invalid exercise identifier.' }
    @{
        id = $row.id; name = (SafeText $row.name 180); equipment = $(if ($row.equipment) { SafeText $row.equipment 60 } else { '' })
        level = (SafeText $row.level 40); category = (SafeText $row.category 40)
        muscles = @($row.primaryMuscles | ForEach-Object { SafeText $_ 60 })
        instructions = @($row.instructions | Where-Object { ![string]::IsNullOrWhiteSpace($_) } | ForEach-Object { SafeText $_ 1500 })
    }
}
if (@($foodRows).Count -lt 1000 -or @($exerciseRows).Count -lt 500) { throw 'Unexpected dataset coverage.' }
$destination = New-Item -ItemType Directory -Force -Path $DestinationDirectory
ConvertTo-Json -InputObject @($foodRows) -Depth 8 -Compress | Set-Content -LiteralPath (Join-Path $destination.FullName 'foods.json') -Encoding utf8
ConvertTo-Json -InputObject @($exerciseRows) -Depth 6 -Compress | Set-Content -LiteralPath (Join-Path $destination.FullName 'exercises.json') -Encoding utf8
@{
    food = @{source = 'https://fdc.nal.usda.gov/fdc-datasets/FoodData_Central_survey_food_json_2024-10-31.zip'; sha256 = (Get-FileHash -LiteralPath $foodFile -Algorithm SHA256).Hash; count = @($foodRows).Count}
    exercise = @{source = 'https://raw.githubusercontent.com/yuhonas/free-exercise-db/v1.0.0/dist/exercises.json'; sha256 = (Get-FileHash -LiteralPath $exerciseFile -Algorithm SHA256).Hash; count = @($exerciseRows).Count}
} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $destination.FullName 'sources.json') -Encoding utf8
"Imported $(@($foodRows).Count) foods and $(@($exerciseRows).Count) exercises."
