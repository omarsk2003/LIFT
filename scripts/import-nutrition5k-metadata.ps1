param([string]$InputDirectory = "tmp/arabic-knowledge-inspection", [string]$OutputDirectory = "LIFT/App_Data/Knowledge")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName Microsoft.VisualBasic
function Read-Rows($path) {
    $parser = [Microsoft.VisualBasic.FileIO.TextFieldParser]::new((Resolve-Path $path).Path)
    $parser.SetDelimiters(',')
    try { while (!$parser.EndOfData) { ,$parser.ReadFields() } } finally { $parser.Dispose() }
}
function Read-Number($value) {
    $number = 0.0
    if (!( [double]::TryParse($value, [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$number)) -or ![double]::IsFinite($number) -or $number -lt 0) {
        throw "Invalid nonnegative numeric value: $value"
    }
    [math]::Round($number, 5)
}
function Read-Name($name) {
    if ([string]::IsNullOrWhiteSpace($name)) { return "unknown ingredient" }
    if ($name -notmatch '^[\p{L}\p{N}][\p{L}\p{N} ,.&()''/+-]{0,119}$') { throw "Invalid ingredient name: $name" }
    $name
}
$files = @('dish_metadata_cafe1.csv','dish_metadata_cafe2.csv','ingredients_metadata.csv')
$manifest = foreach ($file in $files) {
    $path = Join-Path $InputDirectory $file
    $bytes = [IO.File]::ReadAllBytes((Resolve-Path $path).Path)
    if ($bytes.Where({ $_ -lt 32 -and $_ -notin 9,10,13 }, 'First').Count) { throw "Unexpected control bytes: $file" }
    [ordered]@{ name=$file; bytes=$bytes.Length; sha256=(Get-FileHash $path).Hash; url="https://storage.googleapis.com/nutrition5k_dataset/nutrition5k_dataset/metadata/$file" }
}
$ids = [System.Collections.Generic.HashSet[string]]::new()
$dishes = foreach ($file in $files[0..1]) {
    foreach ($row in Read-Rows (Join-Path $InputDirectory $file)) {
        if ($row.Count -lt 13 -or ($row.Count-6)%7 -ne 0 -or $row[0] -notmatch '^dish_\d+$' -or !$ids.Add($row[0])) { throw "Invalid dish record: $($row[0])" }
        $values = @(1..5 | ForEach-Object { Read-Number $row[$_] })
        if ($values[1] -le 0) { throw "Invalid dish mass $($row[0])" }
        $ingredients = for ($i=6; $i -lt $row.Count; $i+=7) {
            if ($row[$i] -notmatch '^ingr_\d+$') { throw "Invalid ingredient id" }
            $nums = @(2..6 | ForEach-Object { Read-Number $row[$i+$_] })
            [ordered]@{ id=$row[$i]; name=(Read-Name $row[$i+1]); grams=$nums[0]; kcal=$nums[1]; fat=$nums[2]; carbs=$nums[3]; protein=$nums[4] }
        }
        [ordered]@{ id=$row[0]; kcal=$values[0]; grams=$values[1]; fat=$values[2]; carbs=$values[3]; protein=$values[4]; ingredients=@($ingredients) }
    }
}
$ingredientRows = @(Read-Rows (Join-Path $InputDirectory $files[2]))
if (($ingredientRows[0] -join ',') -ne 'ingr,id,cal/g,fat(g),carb(g),protein(g)') { throw "Unexpected ingredient header" }
$ingredientIds = [System.Collections.Generic.HashSet[string]]::new()
$ingredients = foreach ($row in ($ingredientRows | Select-Object -Skip 1)) {
    if ($row.Count -ne 6 -or $row[1] -notmatch '^\d+$' -or !$ingredientIds.Add($row[1])) { throw 'Invalid ingredient metadata' }
    [ordered]@{ name=(Read-Name $row[0]); id=$row[1]; kcalPer100g=(Read-Number $row[2])*100; fatPer100g=(Read-Number $row[3])*100; carbsPer100g=(Read-Number $row[4])*100; proteinPer100g=(Read-Number $row[5])*100 }
}
$null = New-Item -ItemType Directory -Force $OutputDirectory
ConvertTo-Json -InputObject @($dishes) -Depth 8 -Compress | Set-Content (Join-Path $OutputDirectory 'nutrition5k-dishes.json') -Encoding utf8
ConvertTo-Json -InputObject @($ingredients) -Depth 6 -Compress | Set-Content (Join-Path $OutputDirectory 'nutrition5k-ingredients.json') -Encoding utf8
[ordered]@{ source='Nutrition5k, Google Research'; license='CC BY 4.0'; attribution='https://github.com/google-research-datasets/Nutrition5k'; files=@($manifest); dishes=$dishes.Count; ingredients=$ingredients.Count } | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $OutputDirectory 'nutrition5k-sources.json') -Encoding utf8
Write-Output "Validated $($dishes.Count) dishes and $($ingredients.Count) ingredients."

