$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $projectRoot "release\publish\win-x64\Tesselware.FocusGuard.exe"
$qaData = Join-Path $projectRoot "release\qa-data"

if (-not (Test-Path -LiteralPath $exe)) {
    throw "Published executable not found. Run scripts/package.ps1 first."
}

$oldDataDirectory = $env:FOCUSGUARD_DATA_DIRECTORY
$env:FOCUSGUARD_DATA_DIRECTORY = $qaData
try {
    $process = Start-Process -FilePath $exe -PassThru
    Start-Sleep -Milliseconds 1200
    $running = Get-Process -Id $process.Id -ErrorAction Stop
    if (-not $running.Responding -or $running.MainWindowTitle -ne "FocusGuard") {
        throw "FocusGuard did not expose a responsive main window."
    }

    Write-Host "UI smoke passed. PID=$($running.Id), title=$($running.MainWindowTitle)"
}
finally {
    if ($process -and (Get-Process -Id $process.Id -ErrorAction SilentlyContinue)) {
        Stop-Process -Id $process.Id -Force
    }
    if ($null -eq $oldDataDirectory) {
        Remove-Item Env:FOCUSGUARD_DATA_DIRECTORY -ErrorAction SilentlyContinue
    }
    else {
        $env:FOCUSGUARD_DATA_DIRECTORY = $oldDataDirectory
    }
}
