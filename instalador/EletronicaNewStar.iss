; Instalador do Eletrônica New Star. Gere com:  .\publicar.ps1 -Instalador
; Instala por usuário (sem pedir administrador). Os dados (banco, fotos, backups) ficam em
; %LOCALAPPDATA%\EletronicaNewStar e NÃO são apagados ao desinstalar nem ao atualizar.
#define AppName "Eletrônica New Star"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{6E1B7A52-3C4D-4F0A-9B7E-5E1A57A20001}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Eletrônica New Star
DefaultDirName={autopf}\EletronicaNewStar
DefaultGroupName={#AppName}
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\instalador\saida
OutputBaseFilename=InstalarEletronicaNewStar-{#AppVersion}
SetupIconFile=..\src\NewStar.Desktop\Assets\logo-icone.ico
UninstallDisplayIcon={app}\EletronicaNewStar.exe
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; Flags: checkedonce

[Files]
Source: "..\publicado\EletronicaNewStar.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\EletronicaNewStar.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\EletronicaNewStar.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\EletronicaNewStar.exe"; Description: "Abrir o {#AppName} agora"; Flags: nowait postinstall skipifsilent
