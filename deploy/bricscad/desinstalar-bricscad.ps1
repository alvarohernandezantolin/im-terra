# Retira lo que instalo instalar-bricscad.ps1, leyendo su registro (spec 015, RF-5). Idempotente.
#   powershell -ExecutionPolicy Bypass -File deploy\bricscad\desinstalar-bricscad.ps1 [-SoloMostrar]
param([switch]$SoloMostrar)
$ErrorActionPreference = 'Stop'
$regFile = Join-Path $env:APPDATA 'IMTerra\instalacion-bricscad.json'
if (-not (Test-Path $regFile)) { Write-Host 'No hay instalacion de IM-Terra para BricsCAD que retirar (no existe el registro).'; return }
$reg = Get-Content $regFile -Raw | ConvertFrom-Json
$ini = ';; >>> IM-Terra (bloque automatico; no editar: lo gestiona instalar-bricscad.ps1) >>>'
$fin = ';; <<< IM-Terra <<<'

Write-Host 'IM-Terra para BricsCAD: lo que se va a retirar'
Write-Host "  1. El bloque de IM-Terra de $($reg.on_start)$(if ($reg.on_start_creado_por_imterra) { ' (y el fichero si queda vacio, porque lo creo IM-Terra)' })"
foreach ($c in @($reg.carpetas)) { Write-Host "  2. La carpeta $c" }
Write-Host "  3. El registro $regFile"
if ($SoloMostrar) { return }

if (Test-Path $reg.on_start) {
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
$pendientes = @()
foreach ($c in @($reg.carpetas)) {
    if (Test-Path $c) { try { Remove-Item $c -Recurse -Force -ErrorAction Stop } catch { $pendientes += $c } }
}
if ($pendientes.Count -gt 0) {
    # Se conserva el registro (solo con las carpetas pendientes) para terminar la retirada al volver a ejecutar este script con BricsCAD cerrado
    $reg.carpetas = $pendientes
    $reg.on_start_creado_por_imterra = $false
    ($reg | ConvertTo-Json) | Set-Content $regFile -Encoding UTF8
    Write-Host 'El bloque de arranque ya esta retirado, pero BricsCAD tiene en uso estas carpetas:'
    $pendientes | ForEach-Object { Write-Host "  $_" }
    Write-Host 'Cierre BricsCAD y vuelva a ejecutar este script para borrarlas.'
    return
}
Remove-Item $regFile -Force
$dirReg = Split-Path $regFile
if ((Test-Path $dirReg) -and -not (Get-ChildItem $dirReg -Force)) { Remove-Item $dirReg -Force }
$dirIm = Join-Path $env:LOCALAPPDATA 'IMTerra\BricsCAD'
if ((Test-Path $dirIm) -and -not (Get-ChildItem $dirIm -Force)) { Remove-Item $dirIm -Force }
Write-Host 'Hecho. IM-Terra ya no se carga solo en BricsCAD (reinicie BricsCAD si estaba abierto).'
