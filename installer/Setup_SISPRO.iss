#ifndef TargetArch
  #define TargetArch "win-x64"
#endif

#if TargetArch == "win-x64"
  #define ArchLabel "64 bits (x64)"
  #define ArchSuffix "win-x64"
  #define AppGuid "{D9C6A34B-7A42-4B9E-8F14-3A61E8C02B19}"
#else
  #define ArchLabel "32 bits (x86)"
  #define ArchSuffix "win-x86"
  #define AppGuid "{D9C6A34B-7A42-4B9E-8F14-3A61E8C02B1A}"
#endif

#define MyAppName "SISPRO — Gestión de Proveedores y Órdenes de Trabajo"
#define MyAppShortName "SISPRO"
#define MyAppVersion "4.8.0"
#define MyAppPublisher "Cambiaso Hnos S.A.C."
#define MyAppExeName "SISPRO.exe"
#define MyAppURL "https://github.com/barriagada666-collab/SISPRO-Proveedores"

[Setup]
AppId={{#AppGuid}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppShortName} {#MyAppVersion} ({#ArchLabel})
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
AppCopyright=Copyright © 2026 {#MyAppPublisher} — Departamento Mantención
AppComments=Sistema corporativo Zero Dependencias de gestión de proveedores (SQLite y Access Directo .mdb), órdenes de trabajo, activos y usuarios (.NET 10 — {#ArchLabel}).
DefaultDirName=C:\temp\
DisableDirPage=no
DirExistsWarning=no
UsePreviousAppDir=yes
DefaultGroupName=Cambiaso\SISPRO
AllowNoIcons=yes
LicenseFile=Assets\LICENCIA_SISPRO_ES.txt
InfoBeforeFile=Assets\INFO_INSTALADOR_ES.txt
OutputDir=Output
OutputBaseFilename=SISPRO_Setup_v{#MyAppVersion}_{#ArchSuffix}
SetupIconFile=..\src\Sispro.UI\Assets\sispro.ico
WizardImageFile=Assets\wizard_banner.bmp
WizardSmallImageFile=Assets\wizard_small.bmp
WizardImageStretch=yes
UninstallDisplayName={#MyAppShortName} {#MyAppVersion} ({#ArchLabel}) — {#MyAppPublisher}
UninstallDisplayIcon={app}\Assets\sispro.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
#if TargetArch == "win-x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#else
ArchitecturesAllowed=x86compatible x64compatible
#endif
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyAppShortName}
VersionInfoDescription=Instalador Corporativo Zero Dependencias de SISPRO v{#MyAppVersion} ({#ArchLabel})
VersionInfoCopyright=Copyright © 2026 {#MyAppPublisher} — Departamento Mantención

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Messages]
WelcomeLabel1=Bienvenido al Asistente de Instalación de [name]
WelcomeLabel2=Este asistente instalará [name/ver] ({#ArchLabel}) en su equipo.%n%nDesarrollado para Cambiaso Hnos S.A.C. — Departamento Mantención.%nRuta predeterminada: C:\temp\ (modificable y validada automáticamente durante la instalación).%n%nPaquete autocontenido Zero Dependencias (.NET 10 + puente nativo x86 Access): no requiere descargas adicionales ni componentes externos.%n%nLas actualizaciones preservan íntegramente su base de datos Data\sispro.db.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Dirs]
Name: "{app}\Data"
Name: "{app}\Logs"

[Files]
Source: "..\publish\{#ArchSuffix}\*"; DestDir: "{app}"; Excludes: "Data\sispro.db,portable.mode,*.pdb,*.xml"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\publish\{#ArchSuffix}\Data\sispro.db"; DestDir: "{app}\Data"; Flags: onlyifdoesntexist uninsneveruninstall

[Icons]
Name: "{group}\{#MyAppShortName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\Assets\sispro.ico"; Comment: "Abrir SISPRO — Cambiaso Hnos S.A.C."
Name: "{group}\{cm:UninstallProgram,{#MyAppShortName}}"; Filename: "{uninstallexe}"; IconFilename: "{app}\Assets\sispro.ico"
Name: "{autodesktop}\{#MyAppShortName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\Assets\sispro.ico"; Comment: "SISPRO — Gestión de Proveedores y Órdenes de Trabajo"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppShortName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
function NextButtonClick(CurPageID: Integer): Boolean;
var
  TargetDir: String;
  ProbeFile: String;
begin
  Result := True;
  if CurPageID = wpSelectDir then
  begin
    TargetDir := RemoveBackslashUnlessRoot(WizardDirValue);
    if not ForceDirectories(TargetDir) then
    begin
      MsgBox('No se pudo crear la carpeta de instalación seleccionada:' + #13#10 + TargetDir + #13#10#13#10 + 'Seleccione otra carpeta con permisos de escritura.', mbError, MB_OK);
      Result := False;
      Exit;
    end;

    ProbeFile := AddBackslash(TargetDir) + '.sispro_write_probe.tmp';
    if not SaveStringToFile(ProbeFile, 'ok', False) then
    begin
      MsgBox('La carpeta seleccionada no tiene permisos de escritura:' + #13#10 + TargetDir + #13#10#13#10 + 'Seleccione una carpeta accesible (ej. C:\temp\) antes de continuar.', mbError, MB_OK);
      Result := False;
      Exit;
    end;
    DeleteFile(ProbeFile);
  end;
end;
