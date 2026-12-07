; Instalador de OroControl (Inno Setup 6).
; No se compila a mano: usar instalador\crear-instalador.ps1, que primero publica la app.

#define AppNombre "OroControl"
#define AppVersion "1.0.0"
#define AppAutor "Guido Quispe Quispe"
#define AppExe "OroControl.exe"
#define Origen "..\publish\instalador-app"

[Setup]
AppId={{6F2B8C1E-4D7A-4E3B-9A51-0C8D2E7F4B19}
AppName={#AppNombre}
AppVersion={#AppVersion}
AppVerName={#AppNombre} {#AppVersion}
AppPublisher={#AppAutor}
; Se instala para el usuario actual: no pide permisos de administrador y usa la
; misma variable OROCONTROL_CONEXION (de usuario) que ya tiene la conexión a la base.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppNombre}
DefaultGroupName={#AppNombre}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppNombre}
SetupIconFile=..\src\01-Presentacion\OroControl.Escritorio\Recursos\OroControl.ico
OutputDir=..\publish\instalador
OutputBaseFilename=OroControl-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Al actualizar, cierra OroControl si está abierto.
CloseApplications=yes

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "escritorio"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"

[Files]
; appsettings.json no se reemplaza al actualizar, por si se editó a mano en esta PC.
Source: "{#Origen}\*"; DestDir: "{app}"; Excludes: "appsettings.json,*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Origen}\appsettings.json"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall

[Icons]
Name: "{group}\{#AppNombre}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Desinstalar {#AppNombre}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppNombre}"; Filename: "{app}\{#AppExe}"; Tasks: escritorio

[Run]
Filename: "{app}\{#AppExe}"; Description: "Abrir {#AppNombre}"; Flags: nowait postinstall skipifsilent
