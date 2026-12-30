; Emlak Portföy kurulum sihirbazı (Inno Setup 6+). Elle derlemek gerekmez: yayinla.ps1 bunu kendisi çağırır.
#define Ad "Emlak Portföy"
#define Exe "EmlakPortfoy.exe"
#ifndef Surum
  #define Surum "1.0.0"
#endif

[Setup]
; AppId sabit kalmalı: yeni sürüm eskisinin üzerine kurulur ve tek kaldırma kaydı olur.
AppId={{6F4C2B1E-9A53-4E7D-B1C8-3D5A7E90F214}
AppName={#Ad}
AppVersion={#Surum}
DefaultDirName={autopf}\EmlakPortfoy
DefaultGroupName={#Ad}
DisableProgramGroupPage=yes
DisableDirPage=no
; Yönetici izni istemeden, kullanıcının kendi hesabına kurulur.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\yayin
OutputBaseFilename=EmlakPortfoyKurulum
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName={#Ad}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "turkce"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\yayin\{#Exe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#Ad}"; Filename: "{app}\{#Exe}"
Name: "{autodesktop}\{#Ad}"; Filename: "{app}\{#Exe}"; Tasks: masaustu

[Run]
Filename: "{app}\{#Exe}"; Description: "{cm:LaunchProgram,{#Ad}}"; Flags: nowait postinstall skipifsilent
