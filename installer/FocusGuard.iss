#define MyAppName "FocusGuard"
#ifndef MyAppVersion
#define MyAppVersion "0.2.0"
#endif
#define MyAppPublisher "Tesselware Labs"
#define MyAppExeName "Tesselware.FocusGuard.exe"

[Setup]
AppId={{A7A1CB0B-3327-4F03-B6C9-6C7AB0DAF010}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\Tesselware\FocusGuard
DefaultGroupName=Tesselware\FocusGuard
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64
OutputDir=..\release\installer
OutputBaseFilename=Tesselware-FocusGuard-{#MyAppVersion}-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные ярлыки:"

[Files]
Source: "..\release\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Tesselware\FocusGuard"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\FocusGuard"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Запустить FocusGuard"; Flags: nowait postinstall skipifsilent



