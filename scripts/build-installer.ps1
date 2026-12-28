param(
    [string]$Version = "0.2.0",
    [switch]$Package,
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$installerScript = Join-Path $projectRoot "installer\FocusGuard.iss"

if ($Package.IsPresent) {
    & (Join-Path $projectRoot "scripts\package.ps1") -Runtime $Runtime
    if ($LASTEXITCODE -ne 0) {
        throw "Package step failed with exit code $LASTEXITCODE"
    }
}

$compiler = Get-Command iscc.exe -ErrorAction SilentlyContinue
if (-not $compiler) {
    $knownPaths = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) }
    if ($knownPaths.Count -gt 0) {
        $compilerPath = $knownPaths[0]
    }
}
else {
    $compilerPath = $compiler.Source
}

if (-not $compilerPath) {
    Write-Warning "Inno Setup compiler is not installed. The source script remains at $installerScript."
    exit 0
}

& $compilerPath $installerScript
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup failed with exit code $LASTEXITCODE"
}

Write-Host "Installer created in $(Join-Path $projectRoot 'release\installer')"

