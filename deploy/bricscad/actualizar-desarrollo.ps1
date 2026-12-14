# Compila la version en desarrollo de IM-Terra para BricsCAD y la deja como la que BricsCAD carga al arrancar.
#   powershell -ExecutionPolicy Bypass -File deploy\bricscad\actualizar-desarrollo.ps1
#
# Usa instalar-bricscad.ps1 (copia a una carpeta nueva y apunta on_start.lsp a ella), asi que funciona con BricsCAD abierto: la version
# nueva se carga al REINICIARLO. No se ejecuta sola: hay que lanzarlo despues de cambiar el codigo. Para quitarlo todo:
# desinstalar-bricscad.ps1.
param(
    [string]$BricsDir = 'C:\Program Files\Bricsys\BricsCAD V25 en_US',
    [string]$Version = 'V25x64',
    [string]$Idioma = 'en_US'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not (Test-Path (Join-Path $BricsDir 'BrxMgd.dll'))) { throw "No hay BricsCAD en $BricsDir (use -BricsDir)." }
$log = Join-Path $env:LOCALAPPDATA 'IMTerra\actualizar.log'
New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
$salida = Join-Path $env:LOCALAPPDATA 'IMTerra\compilacion'

$commit = (git -C $root log -1 --format="%h %s")
"[$((Get-Date).ToString('s'))] compilando $commit" | Set-Content $log -Encoding UTF8
$r = & dotnet build (Join-Path $root 'src\IMTerra.BricsCad') -c Release "-p:BricsDir=$BricsDir" -p:BricsTarget=net48 -p:Etapa=Completa -o $salida 2>&1
$r | Add-Content $log -Encoding UTF8
if ($LASTEXITCODE -ne 0) { throw "La compilacion ha fallado: BricsCAD sigue con la version anterior. Detalle en $log" }

& (Join-Path $PSScriptRoot 'instalar-bricscad.ps1') -Origen $salida -Version $Version -Idioma $Idioma
"[$((Get-Date).ToString('s'))] instalada $commit" | Add-Content $log -Encoding UTF8
Write-Host "BricsCAD cargara esta version al arrancar: $commit"
