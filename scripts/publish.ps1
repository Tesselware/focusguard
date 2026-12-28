param(
    [string]$Version = "0.2.0",
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $projectRoot "src\FocusGuard\FocusGuard.csproj"
$publishDirectory = Join-Path $projectRoot "release\publish\$Runtime"
$selfContainedValue = if ($SelfContained.IsPresent) { "true" } else { "false" }

if (-not (Test-Path -LiteralPath $project)) {
    throw "Project file not found: $project"
}

New-Item -ItemType Directory -Force -Path $publishDirectory | Out-Null

Write-Host "Publishing Tesselware FocusGuard $Version for $Runtime"
& dotnet publish $project `
    --configuration $Configuration `
    --runtime $Runtime `
    --self-contained $selfContainedValue `
    --output $publishDirectory

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

@"
Tesselware FocusGuard
Version: $Version
Runtime: $Runtime
Configuration: $Configuration
Self-contained: $selfContainedValue
"@ | Set-Content -Encoding UTF8 (Join-Path $publishDirectory "BUILD-INFO.txt")

Write-Host "Published files are in $publishDirectory"

