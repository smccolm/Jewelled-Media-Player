#ifndef PlayerVersion
  #define PlayerVersion "0.1.20"
#endif
[Setup]
AppId={{B6E87413-C408-492E-AB27-1E184FAA8D46}
AppName=Jewelled Media Player
AppVersion={#PlayerVersion}
AppPublisher=Jewelled
DefaultDirName={localappdata}\Programs\Jewelled Media Player
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
OutputDir=artifacts
OutputBaseFilename=Jewelled-Setup-{#PlayerVersion}-x64
SetupIconFile=Player\Emerald.ico
UninstallDisplayIcon={app}\Emerald.exe
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
Uninstallable=not ExtractOnly
CreateUninstallRegKey=not ExtractOnly
[Files]
Source: "artifacts\Release-{#PlayerVersion}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "artifacts\inventory.csv"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\Jewelled Media Player"; Filename: "{app}\Emerald.exe"; Check: not ExtractOnly
[Run]
Filename: "{app}\Emerald.exe"; Description: "Open Jewelled Media Player"; Flags: nowait postinstall skipifsilent
[Code]
function ExtractOnly: Boolean;
begin
  Result := ExpandConstant('{param:ExtractOnly|0}') = '1';
end;
