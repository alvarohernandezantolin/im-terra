# Compila e instala IM-Terra en el usuario actual (para desarrollo). Los companeros usan el paquete: empaquetar.ps1.
#   powershell -ExecutionPolicy Bypass -File deploy\instalar.ps1            # compila e instala
#   powershell -ExecutionPolicy Bypass -File deploy\instalar.ps1 -NoBuild   # solo copia lo ya compilado
# Con AutoCAD abierto tambien funciona: el DLL en uso se renombra y la nueva version se carga al reabrir AutoCAD.

param([switch]$NoBuild)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'empaquetar.ps1') -NoBuild:$NoBuild -SinZip
$props = Join-Path $root 'src\Directory.Build.props'
$version = ([regex]::Match((Get-Content $props -Raw), '<Version>([^<]+)</Version>')).Groups[1].Value
& (Join-Path $PSScriptRoot 'instalar-paquete.ps1') -Origen (Join-Path $root "dist\IMTerra-$version")
