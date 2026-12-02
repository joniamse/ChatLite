; Configuración compartida por el instalador (ChatLite.iss) y el actualizador (Actualizador.iss).
; La versión la pasa build.ps1 leyendo ChatLite.csproj (/DAppVersion=x.y.z).
;
; Hasta la versión 1.2 la app se llamaba WhatsLite. Este instalador reemplaza esa instalación:
; la cierra en orden, borra el programa viejo y sus accesos directos, y pasa el inicio con Windows
; a ChatLite. Los datos (cuentas vinculadas, clave de IA) no se tocan: ChatLite los sigue usando.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#define AppName "ChatLite"
#define AppExe "ChatLite.exe"
#define LegacyName "WhatsLite"
#define LegacyExe "WhatsLite.exe"
; Debe ser siempre el mismo (es el de WhatsLite): así el actualizador reemplaza esa instalación.
#define AppGuid "6C1E8F2A-3B7D-4E59-9A10-5F2C7D8E4B31"

[Setup]
AppId={{{#AppGuid}}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
VersionInfoVersion={#AppVersion}
; Instalación por usuario: no pide permisos de administrador.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppName}
; Siempre en Programs\ChatLite, aunque la instalación anterior estuviera en Programs\WhatsLite.
UsePreviousAppDir=no
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=yes
OutputDir=..\dist
SetupIconFile=..\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; La app se cierra sola antes de reemplazar archivos (ver [Code]).
CloseApplications=no

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "..\publish\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Check: WantDesktopIcon

[Registry]
; Inicio con Windows: lo puede activar el instalador o la propia app; se quita al desinstalar.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "{#AppName}"; Flags: uninsdeletevalue dontcreatekey

[UninstallDelete]
Type: files; Name: "{autodesktop}\{#AppName}.lnk"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

var
  HadDesktopIcon: Boolean;
  HadStartup: Boolean;

function LegacyDir(): String;
begin
  Result := ExpandConstant('{localappdata}\Programs\{#LegacyName}');
end;

function IsRunning(Exe: String): Boolean;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{cmd}'), '/C tasklist /FI "IMAGENAME eq ' + Exe + '" /NH | find /I "' + Exe + '"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := ResultCode = 0;
end;

function AnyRunning(): Boolean;
begin
  Result := IsRunning('{#AppExe}') or IsRunning('{#LegacyExe}');
end;

// Cierra ChatLite (o WhatsLite) si está abierta, SIN cortarla de golpe: un corte a mitad de una
// escritura puede desvincular las cuentas de WhatsApp.
// 1) Le pide a la app que se cierre en orden (--exit espera a que termine de guardar).
// 2) Si sigue abierta, le pide al usuario que la cierre desde la bandeja.
//    Solo en modo silencioso se fuerza el cierre.
// Devuelve False si el usuario canceló.
function CloseApp(Silent: Boolean): Boolean;
var
  ResultCode: Integer;
  Exe: String;
begin
  Result := True;
  if not AnyRunning() then Exit;

  Exe := ExpandConstant('{localappdata}\Programs\{#AppName}\{#AppExe}');
  if IsRunning('{#AppExe}') and FileExists(Exe) then
    Exec(Exe, '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exe := LegacyDir() + '\{#LegacyExe}';
  if IsRunning('{#LegacyExe}') and FileExists(Exe) then
    Exec(Exe, '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

  while AnyRunning() do
  begin
    if Silent then
    begin
      Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe} /IM {#LegacyExe}', '', SW_HIDE,
        ewWaitUntilTerminated, ResultCode);
      Sleep(3000);
      Exit;
    end;
    if MsgBox('ChatLite está abierto.' + #13#10 + #13#10 +
         'Cerralo desde el ícono de la bandeja (clic derecho → Salir), esperá unos segundos ' +
         'y después tocá «Aceptar» para continuar.', mbInformation, MB_OKCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
    Sleep(1500);
  end;
end;

procedure DeleteUninstallers(Dir: String);
var
  I: Integer;
  Base: String;
begin
  for I := 0 to 9 do
  begin
    Base := Dir + '\' + Format('unins%.3d', [I]);
    DeleteFile(Base + '.dat');
    DeleteFile(Base + '.exe');
  end;
end;

function WantDesktopIcon(): Boolean;
begin
  Result := HadDesktopIcon or FileExists(ExpandConstant('{autodesktop}\{#AppName}.lnk'));
#ifdef HasTasks
  Result := Result or WizardIsTaskSelected('desktopicon');
#endif
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Value: String;
begin
  if not CloseApp(WizardSilent()) then
  begin
    Result := 'Se canceló porque ChatLite seguía abierto.';
    Exit;
  end;

  // Las versiones viejas dejaban anotado en el registro de desinstalación que había que borrar
  // las cuentas. Se descarta el desinstalador viejo y se genera uno nuevo, que pregunta antes.
  DeleteUninstallers(ExpandConstant('{app}'));

  // Reemplazo de WhatsLite: programa, desinstalador y accesos directos viejos.
  if FileExists(ExpandConstant('{autodesktop}\{#LegacyName}.lnk')) then
  begin
    HadDesktopIcon := True;
    DeleteFile(ExpandConstant('{autodesktop}\{#LegacyName}.lnk'));
  end;
  DeleteFile(ExpandConstant('{autoprograms}\{#LegacyName}.lnk'));
  if DirExists(LegacyDir()) then
  begin
    DeleteFile(LegacyDir() + '\{#LegacyExe}');
    DeleteUninstallers(LegacyDir());
    RemoveDir(LegacyDir());
  end;
  if RegQueryStringValue(HKCU, RunKey, '{#LegacyName}', Value) then
  begin
    HadStartup := True;
    RegDeleteValue(HKCU, RunKey, '{#LegacyName}');
  end;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and HadStartup then
    RegWriteStringValue(HKCU, RunKey, '{#AppName}', '"' + ExpandConstant('{app}\{#AppExe}') + '" --tray');
end;

function InitializeUninstall(): Boolean;
begin
  Result := CloseApp(UninstallSilent());
end;

// Al desinstalar se pregunta si borrar las cuentas. Por defecto (y en modo silencioso) se conservan,
// así una reinstalación las encuentra intactas.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir, LegacyDataDir: String;
begin
  if CurUninstallStep <> usPostUninstall then Exit;
  DataDir := ExpandConstant('{localappdata}\{#AppName}');
  LegacyDataDir := ExpandConstant('{localappdata}\{#LegacyName}');
  if not DirExists(DataDir) and not DirExists(LegacyDataDir) then Exit;
  if SuppressibleMsgBox('¿Querés borrar también las cuentas vinculadas y sus datos?' + #13#10 + #13#10 +
       'Si elegís «No», se conservan y vas a encontrarlas tal cual si volvés a instalar ChatLite.',
       mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
  begin
    DelTree(DataDir, True, True, True);
    DelTree(LegacyDataDir, True, True, True);
  end;
end;
