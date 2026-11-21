# Instala IM-Terra en BricsCAD para el usuario actual, de forma REVERSIBLE (spec 015, RF-5 y RF-6).
#   powershell -ExecutionPolicy Bypass -File deploy\bricscad\instalar-bricscad.ps1 [-Origen <carpeta con IMTerra.dll>] [-SoloMostrar]
#
# Que hace (y lo unico que toca):
#   1. Copia IMTerra.dll y sus dependencias a una carpeta PROPIA y NUEVA por instalacion:
#        %LOCALAPPDATA%\IMTerra\BricsCAD\<version>-<fecha>\   (nunca sobrescribe una DLL que BricsCAD pueda tener cargada)
#   2. Anade un bloque delimitado a on_start.lsp de la carpeta Support del usuario de BricsCAD
#        %APPDATA%\Bricsys\BricsCAD\<Vnn>x64\<idioma>\Support\on_start.lsp
#      (si el fichero no existe lo crea; si existe, solo anade o sustituye su bloque y respeta el resto). BricsCAD ejecuta on_start.lsp
#      una vez por arranque y el bloque hace NETLOAD de la DLL. Medido en BricsCAD V25: no cargan solos un .NET ni la clave
#      "Applications", ni un paquete ApplicationPlugins, ni la lista de inicio de APPLOAD.
#   3. Escribe el registro de lo hecho: %APPDATA%\IMTerra\instalacion-bricscad.json (lo usa desinstalar-bricscad.ps1).
# No toca el registro de Windows, ni Program Files, ni los .cui, ni ninguna otra cosa de BricsCAD. (El menu "IM-Terra" de la barra
# NO lo crea este script: lo crea IM-Terra al cargarse, en %LOCALAPPDATA%\IMTerra\menu, y BricsCAD lo anota en su interfaz activa;
# lo retira desinstalar-bricscad.ps1. Spec 033.)
# Con BricsCAD abierto tambien funciona: la DLL nueva se carga al REINICIARLO (un ensamblado .NET cargado no se puede sustituir).

param(
    [string]$Origen,
    [string]$Version = 'V25x64',
    [string]$Idioma = 'en_US',
    [switch]$SoloMostrar
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Origen) { $Origen = Join-Path $root 'src\IMTerra.BricsCad\bin\Release\net48' }
$Origen = (Resolve-Path $Origen).Path
if (-not (Test-Path (Join-Path $Origen 'IMTerra.dll'))) { throw "No hay IMTerra.dll en $Origen. Compile antes con: dotnet build src\IMTerra.BricsCad -c Release -p:BricsDir=... -p:BricsTarget=net48 -p:Etapa=Completa" }

$support = Join-Path $env:APPDATA "Bricsys\BricsCAD\$Version\$Idioma\Support"
if (-not (Test-Path $support)) { throw "No existe la carpeta de BricsCAD $support (version $Version, idioma $Idioma). Abra BricsCAD una vez o indique -Version y -Idioma." }
$onStart = Join-Path $support 'on_start.lsp'
$regFile = Join-Path $env:APPDATA 'IMTerra\instalacion-bricscad.json'
$ini = ';; >>> IM-Terra (bloque automatico; no editar: lo gestiona instalar-bricscad.ps1) >>>'
$fin = ';; <<< IM-Terra <<<'

$ver = (Get-Item (Join-Path $Origen 'IMTerra.dll')).VersionInfo.FileVersion
if (-not $ver) { $ver = '0' }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$destino = Join-Path $env:LOCALAPPDATA "IMTerra\BricsCAD\$ver-$stamp"
$dll = Join-Path $destino 'IMTerra.dll'
$abierto = [bool](Get-Process -Name bricscad -ErrorAction SilentlyContinue)

$previo = $null
if (Test-Path $regFile) { $previo = Get-Content $regFile -Raw | ConvertFrom-Json }
$existiaOnStart = Test-Path $onStart
$creadoPorNosotros = if ($previo) { [bool]$previo.on_start_creado_por_imterra } else { -not $existiaOnStart }

Write-Host "IM-Terra para BricsCAD: lo que se va a hacer"
Write-Host "  1. Copiar $Origen"
Write-Host "       a $destino"
Write-Host "  2. $(if ($existiaOnStart) { 'Anadir/sustituir el bloque de IM-Terra en' } else { 'Crear' }) $onStart"
Write-Host "  3. Escribir el registro $regFile"
if ($abierto) { Write-Host "  (BricsCAD esta abierto: la DLL nueva se cargara al reiniciarlo)" }
if ($SoloMostrar) { return }

New-Item -ItemType Directory -Force $destino | Out-Null
Copy-Item (Join-Path $Origen '*') $destino -Recurse -Force

$lspDll = $dll.Replace('\', '/')
$bloque = @(
    $ini,
    "(if (findfile `"$lspDll`")",
    "  (progn",
    "    (setq imterra_fd (getvar `"FILEDIA`"))",
    "    (setvar `"FILEDIA`" 0)",
    "    (command `"_.NETLOAD`" `"$lspDll`")",
    "    (setvar `"FILEDIA`" imterra_fd)",
    "  )",
    "  (princ `"\nIM-Terra: no se encuentra la DLL instalada (ejecute desinstalar-bricscad.ps1).`")",
    ")",
    $fin
) -join "`r`n"

$actual = ''
if ($existiaOnStart) { $actual = [IO.File]::ReadAllText($onStart, [Text.Encoding]::Default) }
$i = $actual.IndexOf($ini)
if ($i -ge 0) {
    $j = $actual.IndexOf($fin, $i)
    if ($j -lt 0) { throw "El bloque de IM-Terra de $onStart esta incompleto (falta el marcador final). Corrijalo a mano o borre el bloque." }
    $nuevo = $actual.Substring(0, $i) + $bloque + $actual.Substring($j + $fin.Length)
} else {
    $sep = if ($actual.Length -gt 0 -and -not $actual.EndsWith("`n")) { "`r`n" } else { '' }
    $nuevo = $actual + $sep + $bloque + "`r`n"
}
[IO.File]::WriteAllText($onStart, $nuevo, [Text.Encoding]::Default)

$antiguas = @()
if ($previo -and $previo.carpetas) { $antiguas = @($previo.carpetas) }
# Carpetas de instalaciones anteriores: se retiran las que no estan en uso (si BricsCAD tiene cargada una, queda y se retira la proxima vez)
$quedan = @()
foreach ($c in $antiguas) {
    if (Test-Path $c) { try { Remove-Item $c -Recurse -Force -ErrorAction Stop } catch { $quedan += $c } }
}
$reg = [ordered]@{
    version = $ver
    fecha = (Get-Date).ToString('s')
    bricscad = "$Version/$Idioma"
    support = $support
    on_start = $onStart
    on_start_creado_por_imterra = $creadoPorNosotros
    carpetas = @($quedan + $destino)
    dll = $dll
}
New-Item -ItemType Directory -Force (Split-Path $regFile) | Out-Null
($reg | ConvertTo-Json) | Set-Content $regFile -Encoding UTF8

Write-Host "Hecho. IM-Terra $ver instalado para $Version/$Idioma."
Write-Host $(if ($abierto) { "Reinicie BricsCAD para cargar la version nueva." } else { "Abra BricsCAD: IM-Terra se carga solo (pestana IM-Terra en la cinta)." })
