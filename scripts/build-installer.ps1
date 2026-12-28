param(
    [switch]$Package,
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$installerProject = Join-Path $projectRoot "src\FocusGuard.Installer\FocusGuard.Installer.csproj"
$publishDirectory = Join-Path $projectRoot "release\publish\$Runtime"
$payloadPath = Join-Path $projectRoot "src\FocusGuard.Installer\Assets\payload.zip"
$installerOutput = Join-Path $projectRoot "release\installer"
$stagingDirectory = Join-Path $projectRoot "release\installer-staging"
$installerExe = Join-Path $installerOutput "Tesselware-FocusGuard-0.2.0-setup.exe"

if ($Package -or -not (Test-Path -LiteralPath (Join-Path $publishDirectory "Tesselware.FocusGuard.exe"))) {
    & (Join-Path $projectRoot "scripts\package.ps1") -Runtime $Runtime
    if ($LASTEXITCODE -ne 0) {
        throw "Package step failed with exit code $LASTEXITCODE"
    }
}

New-Item -ItemType Directory -Force -Path $installerOutput | Out-Null
New-Item -ItemType Directory -Force -Path $stagingDirectory | Out-Null
Compress-Archive -Path (Join-Path $publishDirectory "*") -DestinationPath $payloadPath -Force

& dotnet publish $installerProject `
    --configuration Release `
    --runtime $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    --output $stagingDirectory

if ($LASTEXITCODE -ne 0) {
    throw "Installer project publish failed with exit code $LASTEXITCODE"
}

$builtInstaller = Join-Path $stagingDirectory "Tesselware.FocusGuard.Installer.exe"
if (-not (Test-Path -LiteralPath $builtInstaller)) {
    throw "Installer executable was not produced."
}
Copy-Item -LiteralPath $builtInstaller -Destination $installerExe -Force
Write-Host "Per-user installer EXE created at $installerExe"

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

if ($compilerPath) {
    & $compilerPath (Join-Path $projectRoot "installer\FocusGuard.iss")
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup failed with exit code $LASTEXITCODE"
    }
}
else {
    Write-Warning "Inno Setup compiler is not installed. The built-in per-user installer remains available and the .iss source remains at installer\FocusGuard.iss."
}
