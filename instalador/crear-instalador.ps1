# Genera publish\instalador\OroControl-Setup-<versión>.exe
#   1. Publica la app autocontenida (no necesita .NET instalado en la PC de destino).
#   2. Compila el instalador con Inno Setup 6 (winget install JRSoftware.InnoSetup).
# Uso, desde la raíz del repositorio:  powershell -ExecutionPolicy Bypass -File instalador\crear-instalador.ps1

$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$app = Join-Path $raiz 'publish\instalador-app'

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'No se encontró Inno Setup 6. Instalar con: winget install JRSoftware.InnoSetup' }

if (Test-Path $app) { Remove-Item $app -Recurse -Force }
dotnet publish (Join-Path $raiz 'src\01-Presentacion\OroControl.Escritorio\OroControl.Escritorio.csproj') `
    -c Release -r win-x64 --self-contained true -o $app
if ($LASTEXITCODE -ne 0) { throw 'Falló dotnet publish' }

& $iscc /Q (Join-Path $PSScriptRoot 'OroControl.iss')
if ($LASTEXITCODE -ne 0) { throw 'Falló Inno Setup' }

Get-ChildItem (Join-Path $raiz 'publish\instalador') -Filter *.exe | Select-Object Name, @{ n = 'MB'; e = { [Math]::Round($_.Length / 1MB, 1) } }
