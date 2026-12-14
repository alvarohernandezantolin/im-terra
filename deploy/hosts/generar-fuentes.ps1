# Genera las fuentes de una plataforma a partir de las fuentes compartidas (escritas con los nombres de AutoCAD),
# aplicando un mapa de espacios de nombres. Lo invoca el proyecto de la plataforma antes de compilar.
#   -Fuente   carpeta src\IMTerra (fuentes compartidas)
#   -Plataforma carpeta Platform\ del proyecto de la plataforma (fuentes propias, tambien con nombres de AutoCAD)
#   -Destino  carpeta donde se escriben las copias (obj\gen\...)
#   -Mapa     fichero .map (origen=destino por linea) o la palabra "identidad" (sin cambios)
#   -Etapa    Minima (arranque + ITDIAG) o Completa (todos los comandos)
param(
    [Parameter(Mandatory)][string]$Fuente,
    [Parameter(Mandatory)][string]$Plataforma,
    [Parameter(Mandatory)][string]$Destino,
    [Parameter(Mandatory)][string]$Mapa,
    [ValidateSet('Minima', 'Completa')][string]$Etapa = 'Minima'
)

$ErrorActionPreference = 'Stop'
$Fuente = (Resolve-Path $Fuente).Path
$Plataforma = (Resolve-Path $Plataforma).Path
if (Test-Path $Destino) { Remove-Item $Destino -Recurse -Force }
New-Item -ItemType Directory -Force $Destino | Out-Null

$pares = @()
if ($Mapa -ne 'identidad') {
    foreach ($l in Get-Content $Mapa -Encoding UTF8) {
        $t = $l.Trim()
        if ($t.Length -eq 0 -or $t.StartsWith('#')) { continue }
        $i = $t.IndexOf('=')
        if ($i -lt 1) { throw "Linea no valida en ${Mapa}: $l" }
        $pares += , @($t.Substring(0, $i).Trim(), $t.Substring($i + 1).Trim())
    }
}

# Ficheros compartidos de cada etapa. Los que dependen de la API de la plataforma y se sustituyen aparte se excluyen.
$excluir = @('UI\RibbonHost.cs', 'UI\MenuHost.cs', 'Cad\ImageHost.cs', 'Cad\PointCloudHost.cs', 'Cad\TestCommands.cs', 'Cad\TestLayoutCommands.cs')
if ($Etapa -eq 'Minima') {
    $compartidos = @('Cad\Diagnostics.cs')
} else {
    $compartidos = @('Plugin.cs') + @(Get-ChildItem (Join-Path $Fuente 'Cad'), (Join-Path $Fuente 'Commands'), (Join-Path $Fuente 'UI') -Filter *.cs |
        ForEach-Object { $_.FullName.Substring($Fuente.Length + 1) }) | Where-Object { $excluir -notcontains $_ }
}

$propios = @(Get-ChildItem (Join-Path $Plataforma $Etapa) -Filter *.cs -Recurse -ErrorAction SilentlyContinue)
$trabajo = @()
foreach ($r in $compartidos) { $trabajo += , @((Join-Path $Fuente $r), ('compartido\' + $r)) }
foreach ($f in $propios) { $trabajo += , @($f.FullName, ('plataforma\' + $f.FullName.Substring($Plataforma.Length + 1))) }

$total = 0
foreach ($w in $trabajo) {
    $src = $w[0]; $rel = $w[1]
    $texto = [IO.File]::ReadAllText($src, [Text.Encoding]::UTF8)
    foreach ($p in $pares) { $texto = $texto.Replace($p[0], $p[1]) }
    $dst = Join-Path $Destino $rel
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    # #line: los errores y la depuracion apuntan al fichero original
    $orig = $src.Replace('\', '/')
    [IO.File]::WriteAllText($dst, ('#line 1 "' + $orig + '"' + "`r`n" + $texto), (New-Object Text.UTF8Encoding($true)))
    $total++
}
Write-Host "generar-fuentes: $total ficheros ($Etapa, mapa: $Mapa) en $Destino"
