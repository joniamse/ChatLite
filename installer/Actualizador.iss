; Actualizador de ChatLite (Inno Setup 6).
; Solo funciona si ChatLite ya está instalado: reemplaza el programa por la versión nueva,
; conserva las cuentas vinculadas y la configuración, y vuelve a abrir la app.
; Se compila con build.ps1.

#include "common.iss"

[Setup]
OutputBaseFilename=ChatLite-Actualizar-{#AppVersion}
DisableWelcomePage=yes
DisableReadyPage=yes
DisableFinishedPage=yes
UsePreviousTasks=yes

[Run]
Filename: "{app}\{#AppExe}"; Flags: nowait skipifsilent

[Messages]
SetupWindowTitle=Actualizar ChatLite a la versión {#AppVersion}

[Code]
function InitializeSetup(): Boolean;
var
  Installed: String;
begin
  // Se reconoce la instalación por el registro de Windows o, si faltara, por el programa instalado.
  Result := RegQueryStringValue(HKCU,
    'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#AppGuid}}_is1',
    'DisplayVersion', Installed);
  if not Result then
  begin
    Result := FileExists(ExpandConstant('{localappdata}\Programs\{#AppName}\{#AppExe}'));
    if Result and not GetVersionNumbersString(ExpandConstant('{localappdata}\Programs\{#AppName}\{#AppExe}'), Installed) then
      Installed := 'anterior';
  end;
  // Instalación de cuando la app se llamaba WhatsLite.
  if not Result then
  begin
    Result := FileExists(LegacyDir() + '\{#LegacyExe}');
    if Result and not GetVersionNumbersString(LegacyDir() + '\{#LegacyExe}', Installed) then
      Installed := 'anterior';
  end;
  if not Result then
  begin
    SuppressibleMsgBox('ChatLite no está instalado en esta computadora.' + #13#10 + #13#10 +
      'Para instalarlo por primera vez usá el archivo ChatLite-Setup.',
      mbInformation, MB_OK, IDOK);
    Exit;
  end;
  if (not WizardSilent()) and (SuppressibleMsgBox(
      'Se va a actualizar ChatLite (antes WhatsLite) de la versión ' + Installed + ' a la {#AppVersion}.' + #13#10 + #13#10 +
      'Tus cuentas vinculadas se conservan. Si la app está abierta, se cerrará y se volverá a abrir sola.' + #13#10 + #13#10 +
      '¿Continuar?', mbConfirmation, MB_YESNO, IDYES) <> IDYES) then
    Result := False;
end;
