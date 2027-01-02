; The installer for Windows x64: iscc /DVersion=1.0.0 /DSource=<published folder> /O<folder of the packages> openmodbus.iss
#ifndef Version
  #error Version is missing
#endif
#ifndef Source
  #error Source is missing
#endif
; The check of an update builds one that nobody downloads, and may be larger.
#ifndef Compression
  #define Compression "lzma2/max"
#endif

[Setup]
; It identifies the application for an update, so it never changes.
AppId={{6B0E5E2B-6C0B-4B6B-9C1E-3F0B6E0D7A51}
AppName=OpenModbus
AppVersion={#Version}
AppVerName=OpenModbus {#Version}
AppPublisher=OpenModbus
AppPublisherURL=https://github.com/MarcosPaul0/open-modbus
VersionInfoVersion={#Version}
OutputBaseFilename=OpenModbus-{#Version}-x64-setup
; For the current user, without administrator.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\OpenModbus
DisableDirPage=yes
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; The application creates it, see InstanceGuard. Nothing changes while it exists.
AppMutex=OpenModbusRunning
CloseApplications=no
SetupIconFile=..\..\src\OpenModbus.Desktop\Shell\Background\openmodbus.ico
UninstallDisplayIcon={app}\OpenModbus.Desktop.exe
UninstallDisplayName=OpenModbus
Compression={#Compression}
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[InstallDelete]
; What the older version had and this one does not.
Type: files; Name: "{app}\*.dll"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{userprograms}\OpenModbus"; Filename: "{app}\OpenModbus.Desktop.exe"

[Registry]
; The application writes these when the user asks for the start with the system. Only the removal is ours.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "OpenModbus"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueType: none; ValueName: "OpenModbus"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\OpenModbus.Desktop.exe"; Description: "{cm:LaunchProgram,OpenModbus}"; Flags: nowait postinstall skipifsilent
