# Compilar ChatLite

Guía técnica para quien quiera compilar ChatLite o colaborar con el código.

## Requisitos

- Windows 10/11 de 64 bits
- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php), solo para generar el instalador (`winget install JRSoftware.InnoSetup`)
- El runtime de WebView2 (viene con Windows 11 y con las versiones actuales de Windows 10)

## Compilar y probar

```powershell
dotnet build -c Debug
.\bin\Debug\net10.0-windows\ChatLite.exe
```

### Probar sin tocar tu instalación real

ChatLite guarda sus datos en `%LOCALAPPDATA%\ChatLite`. Para probar sin tocar tus cuentas reales, usá otra carpeta con la variable `CHATLITE_DATA`. Esa instancia queda completamente separada: datos, ventana única y señales de cierre propias, y no toca el inicio con Windows.

```powershell
$env:CHATLITE_DATA = "$env:TEMP\chatlite-pruebas"
.\bin\Debug\net10.0-windows\ChatLite.exe
```

Otras variables útiles **solo en compilaciones Debug**:

| Variable | Efecto |
|---|---|
| `CHATLITE_DEMO_SUGGESTIONS=1` | Abre el panel de sugerencias con respuestas de ejemplo |
| `CHATLITE_DEMO_URL` | Carga una página local en vez de WhatsApp Web (para maquetas) |
| `CHATLITE_DEMO_CHAT` / `CHATLITE_DEMO_REPLIES` | Chat y respuestas de ejemplo (separadas por `\|`) |
| `CHATLITE_UPDATE_CHECK=1` | Busca actualizaciones también en una instancia de prueba |

Para cerrar una instancia en orden (como hace el instalador): `ChatLite.exe --exit`.

## Generar el instalador y el actualizador

1. Cambiá `<Version>` en `ChatLite.csproj`.
2. Ejecutá:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Quedan en `dist\`:
- `ChatLite-Setup-x.y.z.exe`: instalación completa, también sirve para actualizar.
- `ChatLite-Actualizar-x.y.z.exe`: solo actualiza una instalación existente.

## Publicar una versión

1. Creá un release en GitHub con la etiqueta `vX.Y.Z` (por ejemplo `v1.3.0`).
2. Adjuntá los dos `.exe` de `dist\` **sin cambiarles el nombre**.

La app busca el último release público una vez por día. Si encuentra una versión mayor, ofrece descargar `ChatLite-Actualizar-*.exe` (o, si no está, `ChatLite-Setup-*.exe`), y solo acepta archivos de los releases de este repositorio.

## Cómo está organizado

| Archivo | Qué hace |
|---|---|
| `Program.cs` | Instancia única, `--tray` (inicio en la bandeja) y `--exit` (cierre ordenado) |
| `MainForm.cs` | Ventana principal: cuentas, bandeja, notificaciones, consumo, sugerencias y actualizaciones |
| `AppSettings.cs` | Configuración, carpeta de datos, clave de IA cifrada (DPAPI) y recuperación de cuentas |
| `AiService.cs` | Pedido de sugerencias a Claude (SDK oficial de Anthropic) |
| `AiUI.cs` | Ventana de configuración de IA, instrucciones por cuenta y panel de sugerencias |
| `WhatsAppDom.cs` | Lee el chat abierto y pega texto en WhatsApp Web, sin enviar nunca |
| `UpdateChecker.cs` | Busca y descarga versiones nuevas desde los releases de GitHub |
| `ResourceMonitor.cs` | Mide CPU y RAM de la app y de sus procesos de WebView2 |
| `TrayBalloon.cs` | Notificaciones sin sonido cuando la app está silenciada |
| `UI.cs` | Tema, íconos y botones de la barra lateral |
| `installer\` | Scripts de Inno Setup (instalador, actualizador y configuración común) |
| `tools\make-icon.ps1` | Genera `app.ico` |

### Decisiones importantes

- **Cada cuenta es un perfil de WebView2** dentro de un único entorno compartido. Eso permite tener muchas cuentas sin multiplicar los procesos del navegador.
- **Sin GPU** (`--disable-gpu`). Las cuentas ocultas pasan a `MemoryUsageTargetLevel.Low`.
- **Cierre ordenado:** antes de terminar, la app cierra los WebView2 y espera al proceso del navegador. Matar ese proceso a mitad de una escritura puede desvincular cuentas de WhatsApp. Por eso el instalador primero usa `--exit` y solo fuerza el cierre en modo silencioso.
- **Los selectores de WhatsApp Web** (para leer el chat y pegar texto) están todos en `WhatsAppDom.cs`. Si WhatsApp cambia su página, se ajustan ahí.
- **Compatibilidad con WhatsLite** (el nombre anterior): si existe `%LOCALAPPDATA%\WhatsLite`, se sigue usando esa carpeta de datos, y el instalador reemplaza la instalación vieja. El valor con el que se cifra la clave de IA conserva el nombre viejo a propósito.
