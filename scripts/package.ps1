param(
    [string]$Version = "0.2.0",
    [string]$Runtime = "win-x64",
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$publishScript = Join-Path $projectRoot "scripts\publish.ps1"
$publishDirectory = Join-Path $projectRoot "release\publish\$Runtime"
$zipPath = Join-Path $projectRoot "release\Tesselware-FocusGuard-$Version-$Runtime.zip"

$publishArguments = @{
    Configuration = "Release"
    Runtime = $Runtime
}
if ($SelfContained.IsPresent) {
    $publishArguments.SelfContained = $true
}

& $publishScript @publishArguments
if ($LASTEXITCODE -ne 0) {
    throw "Publish step failed with exit code $LASTEXITCODE"
}

if (-not (Test-Path -LiteralPath $publishDirectory)) {
    throw "Publish directory not found: $publishDirectory"
}

Compress-Archive -Path (Join-Path $publishDirectory "*") -DestinationPath $zipPath -Force
Write-Host "Portable ZIP created at $zipPath"

