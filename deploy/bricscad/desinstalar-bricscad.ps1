# Retira lo que instalo instalar-bricscad.ps1, leyendo su registro, y el menu "IM-Terra" de la barra (spec 015, RF-5; spec 033, RF-6). Idempotente.
#   powershell -ExecutionPolicy Bypass -File deploy\bricscad\desinstalar-bricscad.ps1 [-SoloMostrar] [-Version V25x64] [-Idioma en_US]
#
# El menu de la barra lo crea IM-Terra al cargarse (no este instalador): un .cui parcial propio en %LOCALAPPDATA%\IMTerra\menu que
# BricsCAD anota en su interfaz activa (una linea PartialMenuFile y una entrada WSPop por espacio de trabajo) y que, por eso, sale
# solo al reiniciar. Aqui se retira todo eso, pero la interfaz de BricsCAD (los .cui de su carpeta Support) solo se toca con
# BricsCAD CERRADO (lo reescribe al cerrar) y haciendo antes una copia de cada .cui que se modifique.
param(
    [switch]$SoloMostrar,
    [string]$Version = 'V25x64',
    [string]$Idioma = 'en_US'
)
$ErrorActionPreference = 'Stop'
$regFile = Join-Path $env:APPDATA 'IMTerra\instalacion-bricscad.json'
$reg = $null
if (Test-Path $regFile) { $reg = Get-Content $regFile -Raw | ConvertFrom-Json }
$ini = ';; >>> IM-Terra (bloque automatico; no editar: lo gestiona instalar-bricscad.ps1) >>>'
$fin = ';; <<< IM-Terra <<<'
$abierto = [bool](Get-Process -Name bricscad -ErrorAction SilentlyContinue)

# --- Menu de la barra: ficheros .cui de la carpeta Support que lo anotan, y la carpeta propia del .cui generado
$support = if ($reg -and $reg.support) { $reg.support } else { Join-Path $env:APPDATA "Bricsys\BricsCAD\$Version\$Idioma\Support" }
$menuDir = Join-Path $env:LOCALAPPDATA 'IMTerra\menu'
$rxParcial = '<PartialMenuFile>[^<]*IMTerra[\\/]menu[\\/]imterra\.cui</PartialMenuFile>'
$rxPop = '<WSPop\s[^>]*MenuGroup="IMTERRA"[^>]*/>'
$cuis = @()
if (Test-Path $support) {
    foreach ($f in Get-ChildItem $support -Filter *.cui -File -ErrorAction SilentlyContinue) {
        $t = [IO.File]::ReadAllText($f.FullName)
        if ($t -match $rxParcial -or $t -match $rxPop) { $cuis += $f.FullName }
    }
}
$hayMenu = ($cuis.Count -gt 0) -or (Test-Path $menuDir)

if (-not $reg -and -not $hayMenu) { Write-Host 'No hay instalacion de IM-Terra para BricsCAD ni menu de IM-Terra que retirar.'; return }

Write-Host 'IM-Terra para BricsCAD: lo que se va a retirar'
if ($reg) {
    Write-Host "  1. El bloque de IM-Terra de $($reg.on_start)$(if ($reg.on_start_creado_por_imterra) { ' (y el fichero si queda vacio, porque lo creo IM-Terra)' })"
    foreach ($c in @($reg.carpetas)) { Write-Host "  2. La carpeta $c" }
    Write-Host "  3. El registro $regFile"
}
if ($hayMenu) {
    foreach ($c in $cuis) { Write-Host "  4. En $c : la linea PartialMenuFile de IM-Terra y sus entradas WSPop del grupo IMTERRA (antes se guarda una copia)" }
    if (Test-Path $menuDir) { Write-Host "  5. La carpeta del menu $menuDir" }
    if ($abierto) { Write-Host '  (BricsCAD esta abierto: el menu no se puede retirar de su interfaz hasta cerrarlo; en BricsCAD tambien vale CUIUNLOAD y elegir IMTERRA)' }
}
if ($SoloMostrar) { return }

# --- 1. Bloque de on_start.lsp (solo si hay registro)
if ($reg -and (Test-Path $reg.on_start)) {
    $t = [IO.File]::ReadAllText($reg.on_start, [Text.Encoding]::Default)
    $i = $t.IndexOf($ini)
    if ($i -ge 0) {
        $j = $t.IndexOf($fin, $i)
        if ($j -lt 0) { throw "El bloque de IM-Terra de $($reg.on_start) esta incompleto; no se toca el fichero. Borre el bloque a mano." }
        $resto = ($t.Substring(0, $i) + $t.Substring($j + $fin.Length)).TrimEnd()
        if ($resto.Length -eq 0 -and $reg.on_start_creado_por_imterra) { Remove-Item $reg.on_start -Force }
        else { [IO.File]::WriteAllText($reg.on_start, $(if ($resto.Length -gt 0) { $resto + "`r`n" } else { '' }), [Text.Encoding]::Default) }
    }
}

# --- 4 y 5. Menu de la barra
$menuPendiente = $false
if ($hayMenu) {
    if ($abierto) { $menuPendiente = $true }
    else {
        $copias = Join-Path $env:APPDATA 'IMTerra\copias-cui'
        foreach ($c in $cuis) {
            $bytes = [IO.File]::ReadAllBytes($c)
            $bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
            $t = [IO.File]::ReadAllText($c)
            New-Item -ItemType Directory -Force $copias | Out-Null
            $copia = Join-Path $copias ((Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + (Split-Path $c -Leaf))
            Copy-Item $c $copia -Force
            # La anotacion puede ocupar una linea entera o ir pegada a otra etiqueta: primero la linea completa y luego el resto
            $t = [regex]::Replace($t, '(?im)^[ \t]*' + $rxParcial + '[ \t]*\r?\n', '')
            $t = [regex]::Replace($t, '(?i)' + $rxParcial, '')
            $t = [regex]::Replace($t, '(?im)^[ \t]*' + $rxPop + '[ \t]*\r?\n', '')
            $t = [regex]::Replace($t, '(?i)' + $rxPop, '')
            [IO.File]::WriteAllText($c, $t, (New-Object Text.UTF8Encoding($bom)))
            Write-Host "Menu de IM-Terra retirado de $c (copia de seguridad: $copia)"
        }
        if (Test-Path $menuDir) { Remove-Item $menuDir -Recurse -Force }
        $dirIm = Join-Path $env:LOCALAPPDATA 'IMTerra'
        if ((Test-Path $dirIm) -and -not (Get-ChildItem $dirIm -Force)) { Remove-Item $dirIm -Force }
    }
}

# --- 2. Carpetas de la DLL (solo si hay registro)
$pendientes = @()
if ($reg) {
    foreach ($c in @($reg.carpetas)) {
        if (Test-Path $c) { try { Remove-Item $c -Recurse -Force -ErrorAction Stop } catch { $pendientes += $c } }
    }
}
if ($pendientes.Count -gt 0 -or $menuPendiente) {
    if (-not $reg) { Write-Host 'El menu de IM-Terra sigue en la interfaz de BricsCAD: cierre BricsCAD y vuelva a ejecutar este script (o, en BricsCAD, escriba CUIUNLOAD y elija IMTERRA).'; return }
    # Se conserva el registro (solo con lo pendiente) para terminar la retirada al volver a ejecutar este script con BricsCAD cerrado
    $reg.carpetas = $pendientes
    $reg.on_start_creado_por_imterra = $false
    ($reg | ConvertTo-Json) | Set-Content $regFile -Encoding UTF8
    if ($pendientes.Count -gt 0) {
        Write-Host 'El bloque de arranque ya esta retirado, pero BricsCAD tiene en uso estas carpetas:'
        $pendientes | ForEach-Object { Write-Host "  $_" }
    }
    if ($menuPendiente) { Write-Host 'El menu de IM-Terra sigue en la interfaz de BricsCAD (esta abierto): no se toca hasta cerrarlo.' }
    Write-Host 'Cierre BricsCAD y vuelva a ejecutar este script para terminar.'
    return
}
if ($reg) {
    Remove-Item $regFile -Force
    $dirReg = Split-Path $regFile
    if ((Test-Path $dirReg) -and -not (Get-ChildItem $dirReg -Force)) { Remove-Item $dirReg -Force }
    $dirIm = Join-Path $env:LOCALAPPDATA 'IMTerra\BricsCAD'
    if ((Test-Path $dirIm) -and -not (Get-ChildItem $dirIm -Force)) { Remove-Item $dirIm -Force }
}
Write-Host 'Hecho. IM-Terra ya no se carga solo en BricsCAD y su menu de la barra esta retirado (reinicie BricsCAD si estaba abierto).'
