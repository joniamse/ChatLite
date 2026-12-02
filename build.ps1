# Compila ChatLite y genera en dist\ el instalador y el actualizador.
# Uso: powershell -ExecutionPolicy Bypass -File build.ps1
# Para una versión nueva, cambiá solo <Version> en ChatLite.csproj.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$version = ([xml](Get-Content ChatLite.csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "No se encontró <Version> en ChatLite.csproj" }
Write-Host "Versión $version" -ForegroundColor Cyan

dotnet publish -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
if ($LASTEXITCODE -ne 0) { throw "Falló la compilación" }

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "No se encontró Inno Setup 6 (winget install JRSoftware.InnoSetup)" }

# Se genera en una carpeta temporal y después se mueve a dist\: escribir directo en dist\
# a veces falla porque el antivirus bloquea el archivo mientras Inno Setup lo termina.
# Inno Setup necesita los scripts en UTF-8 con BOM para leer bien los acentos.
foreach ($iss in Get-ChildItem installer -Filter *.iss) {
    $text = [IO.File]::ReadAllText($iss.FullName, [Text.Encoding]::UTF8)
    [IO.File]::WriteAllText($iss.FullName, $text, (New-Object Text.UTF8Encoding $true))
}

$tmpOut = Join-Path $env:TEMP "ChatLite-build"
New-Item -ItemType Directory -Force $tmpOut, dist | Out-Null
foreach ($script in 'ChatLite.iss', 'Actualizador.iss') {
    & $iscc /Q "/DAppVersion=$version" "/O$tmpOut" "installer\$script"
    if ($LASTEXITCODE -ne 0) { throw "Falló $script" }
}
Get-ChildItem $tmpOut -Filter "*$version.exe" | Move-Item -Destination dist -Force
Get-ChildItem dist -Filter "*$version*" | Select-Object Name, @{n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
