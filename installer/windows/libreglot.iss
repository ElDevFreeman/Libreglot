; Windows installer of Libreglot (Inno Setup 6). One .exe that installs for the current user only: no admin rights,
; everything in %LOCALAPPDATA%\Programs\Libreglot. The progress (SQLite) lives in the app's data folder and is kept on
; updates and uninstall.
; Build: iscc /DAppVersion=1.0.5 /DSourceDir=<publish folder> /DOutputDir=<folder> installer\windows\libreglot.iss

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\..\out\windows"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\out"
#endif

[Setup]
; Keep this AppId forever: it's how Windows knows a new installer updates the same app.
AppId={{6F1F3E3A-8C1B-4B57-9C2E-4A8B1D7E2C10}
AppName=Libreglot
AppVersion={#AppVersion}
AppVerName=Libreglot {#AppVersion}
AppPublisher=Libreglot
AppPublisherURL=https://github.com/ElDevFreeman/Libreglot
AppSupportURL=https://github.com/ElDevFreeman/Libreglot/issues
AppUpdatesURL=https://github.com/ElDevFreeman/Libreglot/releases
DefaultDirName={localappdata}\Programs\Libreglot
DefaultGroupName=Libreglot
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputDir}
OutputBaseFilename=Libreglot-Setup
SetupIconFile=libreglot.ico
UninstallDisplayIcon={app}\Libreglot.exe
UninstallDisplayName=Libreglot
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
LicenseFile=..\..\LICENSE

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; An update replaces the old files completely (deleted .dlls must not stay behind).
Type: filesandordirs; Name: "{app}\*"

[Icons]
Name: "{userprograms}\Libreglot"; Filename: "{app}\Libreglot.exe"
Name: "{userdesktop}\Libreglot"; Filename: "{app}\Libreglot.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Libreglot.exe"; Description: "{cm:LaunchProgram,Libreglot}"; Flags: nowait postinstall skipifsilent
