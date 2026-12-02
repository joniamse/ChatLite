; Instalador completo de ChatLite (Inno Setup 6).
; Sirve para la primera instalación y también para actualizar: instalado encima conserva las cuentas.
; Se compila con build.ps1.

#define HasTasks
#include "common.iss"

[Setup]
OutputBaseFilename=ChatLite-Setup-{#AppVersion}

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"
Name: "startup"; Description: "Iniciar ChatLite con Windows (en la bandeja del sistema)"; GroupDescription: "Opciones:"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\{#AppExe}"" --tray"; Tasks: startup; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "Abrir ChatLite"; Flags: nowait postinstall skipifsilent
