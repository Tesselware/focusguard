$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$installer = Join-Path $projectRoot "release\installer\Tesselware-FocusGuard-0.2.0-setup.exe"
$target = Join-Path $projectRoot "release\installer-smoke"

if (-not (Test-Path -LiteralPath $installer)) {
    throw "Installer EXE not found. Run scripts/build-installer.ps1 first."
}

$oldTarget = $env:FOCUSGUARD_INSTALL_DIRECTORY
$oldSilent = $env:FOCUSGUARD_INSTALLER_NO_UI
$oldLaunch = $env:FOCUSGUARD_INSTALLER_NO_LAUNCH
$env:FOCUSGUARD_INSTALL_DIRECTORY = $target
$env:FOCUSGUARD_INSTALLER_NO_UI = "1"
$env:FOCUSGUARD_INSTALLER_NO_LAUNCH = "1"
try {
    $process = Start-Process -FilePath $installer -Wait -PassThru
    if ($process.ExitCode -ne 0) {
        throw "Installer returned exit code $($process.ExitCode)."
    }

    $installedExe = Join-Path $target "Tesselware.FocusGuard.exe"
    $installedData = Join-Path $target "Data\today.json"
    if (-not (Test-Path -LiteralPath $installedExe) -or -not (Test-Path -LiteralPath $installedData)) {
        throw "Installer payload is incomplete."
    }

    Write-Host "Installer smoke passed. Installed payload is in $target"
}
finally {
    foreach($name in @('FOCUSGUARD_INSTALL_DIRECTORY','FOCUSGUARD_INSTALLER_NO_UI','FOCUSGUARD_INSTALLER_NO_LAUNCH')) {
        Remove-Item "Env:$name" -ErrorAction SilentlyContinue
    }
    if($null -ne $oldTarget){$env:FOCUSGUARD_INSTALL_DIRECTORY=$oldTarget}
    if($null -ne $oldSilent){$env:FOCUSGUARD_INSTALLER_NO_UI=$oldSilent}
    if($null -ne $oldLaunch){$env:FOCUSGUARD_INSTALLER_NO_LAUNCH=$oldLaunch}
}
