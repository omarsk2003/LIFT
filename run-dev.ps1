$ErrorActionPreference = 'Stop'
$projectPath = Join-Path $PSScriptRoot 'LIFT\LIFT.csproj'

# Rebuild on save, including changes that require restarting the development app.
$previousRestart = $env:DOTNET_WATCH_RESTART_ON_RUDE_EDIT
try {
    $env:DOTNET_WATCH_RESTART_ON_RUDE_EDIT = '1'
    & dotnet watch --project $projectPath --non-interactive run --launch-profile https
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally {
    $env:DOTNET_WATCH_RESTART_ON_RUDE_EDIT = $previousRestart
}
