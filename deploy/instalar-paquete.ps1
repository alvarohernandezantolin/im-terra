# Instala IM-Terra en el usuario actual como paquete de carga automatica de AutoCAD.
# Instala el contenido de la carpeta IMTerra.bundle que hay junto a este script (o en -Origen):
#   powershell -ExecutionPolicy Bypass -File instalar-paquete.ps1
# No necesita permisos de administrador. Con AutoCAD abierto tambien funciona: los ficheros en uso se
# renombran y la version nueva se carga la proxima vez que se abra AutoCAD.

param([string]$Origen = $PSScriptRoot, [switch]$Silencioso)

$ErrorActionPreference = 'Stop'
$srcBundle = Join-Path $Origen 'IMTerra.bundle'
if (-not (Test-Path (Join-Path $srcBundle 'PackageContents.xml'))) {
    throw "No se encuentra IMTerra.bundle junto al instalador ($Origen). Si esta dentro de un .zip, extraiga primero todo el contenido."
}
$plugins = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'
$dstBundle = Join-Path $plugins 'IMTerra.bundle'
New-Item -ItemType Directory -Force $plugins | Out-Null

if (Get-Process acad -ErrorAction SilentlyContinue) {
    Write-Host 'AutoCAD esta abierto: la nueva version se cargara cuando lo cierre y lo vuelva a abrir.'
}

$stamp = Get-Date -Format 'yyyyMMddHHmmss'
$pending = $false
$files = Get-ChildItem $srcBundle -Recurse -File | Where-Object { $_.Name -ne 'PackageContents.xml' -or $_.DirectoryName -ne $srcBundle }
# PackageContents.xml el ultimo: una instalacion interrumpida no anuncia la version nueva
$files = @($files | Where-Object { $_.Name -ne 'PackageContents.xml' }) + @(Get-Item (Join-Path $srcBundle 'PackageContents.xml'))
foreach ($f in $files) {
    $rel = $f.FullName.Substring($srcBundle.Length).TrimStart('\')
    $dst = Join-Path $dstBundle $rel
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    try { Copy-Item $f.FullName $dst -Force }
    catch {
        # En uso por AutoCAD: se renombra el actual y se copia el nuevo
        try { Rename-Item $dst ($dst + '.old' + $stamp) -ErrorAction Stop; Copy-Item $f.FullName $dst -Force; $pending = $true }
        catch { Write-Host "Se mantiene $rel (en uso)" }
    }
}
# Restos de actualizaciones anteriores
Get-ChildItem $dstBundle -Recurse -Filter '*.old*' -ErrorAction SilentlyContinue | ForEach-Object { try { Remove-Item $_.FullName -Force } catch { } }
Get-ChildItem $dstBundle -Recurse -Filter '*.new' -ErrorAction SilentlyContinue | ForEach-Object { try { Remove-Item $_.FullName -Force } catch { } }

# Paquetes con nombres anteriores (INGEMISUR Terra / INGEMISUR ref): se retiran para que no se carguen dos versiones
foreach ($old in 'IngemisurTerra.bundle', 'IngemisurTcp.bundle') {
    $ob = Join-Path $plugins $old
    if (-not (Test-Path $ob)) { continue }
    try {
        Remove-Item $ob -Recurse -Force -ErrorAction Stop
        Write-Host "Retirado el paquete anterior $old"
    }
    catch {
        # Su DLL esta en uso: sin PackageContents.xml AutoCAD ya no lo carga; la carpeta se borra en la proxima instalacion
        Remove-Item (Join-Path $ob 'PackageContents.xml') -Force -ErrorAction SilentlyContinue
        Write-Host "El paquete anterior $old esta en uso: queda desactivado y se borrara en la proxima instalacion"
        $pending = $true
    }
}

Write-Host "Instalado en $dstBundle"
if ($pending) {
    Write-Host 'Cierre y vuelva a abrir AutoCAD para cargar la nueva version.'
} else {
    Write-Host 'Abra AutoCAD: aparecera la pestana IM-Terra en la cinta. Comando ITAYUDA para la lista de comandos.'
}
