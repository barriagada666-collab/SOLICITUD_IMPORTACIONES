; Script de empaquetado Inno Setup 7 — Solicitud de Importaciones (Cambiaso Hnos. S.A.C.)
; Zero Dependencias (.NET 11 WinForms x64 Self-Contained + SQLite WAL v3)

#ifndef AppVersion
  #define AppVersion "1.3.3"
#endif

#ifndef PublishDir
  #define PublishDir "..\publish\win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\Instalador"
#endif

#define AppName "Solicitud de Importaciones"
#define AppPublisher "Cambiaso Hnos. S.A.C."
#define AppURL "https://github.com/barriagada666-collab/SOLICITUD_IMPORTACIONES"
#define AppExeName "SolicitudImportaciones.exe"

[Setup]
AppId={{8D6E3B7B-65D9-4E33-B9F5-611A7F3E2026}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} v{#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases
DefaultDirName=C:\Temp\SolicitudImportaciones
DisableDirPage=no
UsePreviousAppDir=no
AlwaysShowDirOnReadyPage=yes
DefaultGroupName=Cambiaso\Solicitud de Importaciones
AllowNoIcons=yes
LicenseFile=..\LICENSE
InfoBeforeFile=InfoSoftware.rtf
OutputDir={#OutputDir}
OutputBaseFilename=SolicitudImportaciones_Setup_v{#AppVersion}_x64_SelfContained
SetupIconFile=assets\app_icon.ico
UninstallDisplayIcon={app}\{#AppExeName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
WizardStyle=modern dynamic
WizardImageFile=assets\wizard_banner.bmp
WizardImageFileDynamicDark=assets\wizard_banner_2x.bmp
WizardSmallImageFile=assets\wizard_small.bmp
WizardSmallImageFileDynamicDark=assets\wizard_small_2x.bmp
Compression=lzma2/max
SolidCompression=yes
MinVersion=10.0.17763
DisableProgramGroupPage=yes
AppMutex=SolicitudImportaciones_Cambiaso_SingleInstance

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "portable.flag,*.pdb,Data\*,Config\*,Logs\*"
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\CHANGELOG.md"; DestDir: "{app}"; Flags: ignoreversion

[Dirs]
Name: "{app}\Logs"; Permissions: users-modify; Flags: uninsneveruninstall

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
