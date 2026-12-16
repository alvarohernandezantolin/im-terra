# Prepara el paquete de IM-Terra (carpeta dist\IMTerra-x.y.z y .zip) y, opcionalmente, lo publica en una carpeta de red.
#   powershell -ExecutionPolicy Bypass -File deploy\empaquetar.ps1
#   powershell -ExecutionPolicy Bypass -File deploy\empaquetar.ps1 -Publicar \\servidor\IM-Terra -Notas "Novedades..."
# El .zip contiene IMTerra.bundle (lo que se copia a AutoCAD), "Instalar IM-Terra.cmd" para los companeros y, con -Publicar,
# se deja junto a latest.json en la carpeta de red; ese es el origen que consultan los AutoCAD al iniciarse.
# Para GitHub: suba el .zip como asset de una release con etiqueta vX.Y.Z (vea docs\GITHUB.md).
# El paquete lleva tres compilaciones (spec 013): Contents (AutoCAD 2018-2024, .NET Framework), Contents\2025 (AutoCAD
# 2025-2026, .NET 8) y Contents\2027 (AutoCAD 2027, .NET 10). Para la de 2027 hace falta el SDK de .NET 10.

param(
    [switch]$NoBuild,
    [switch]$SinZip,
    [string]$Publicar = '',
    [string]$Notas = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root 'src\IMTerra\IMTerra.csproj'
$bin = Join-Path $root 'src\IMTerra\bin\Release'
$projNew = Join-Path $root 'src\IMTerra.AutoCad\IMTerra.AutoCad.csproj'
$series = '2025', '2027'   # subcarpetas de Contents y valores de -p:Serie
$props = Join-Path $root 'src\Directory.Build.props'
$version = ([regex]::Match((Get-Content $props -Raw), '<Version>([^<]+)</Version>')).Groups[1].Value
if (-not $version) { throw 'No se encuentra <Version> en src\Directory.Build.props' }

if (-not $NoBuild) {
    if (-not ((& dotnet --list-sdks) -match '^(1[0-9])\.')) {
        throw 'Falta el SDK de .NET 10 (o posterior), necesario para la compilacion de AutoCAD 2027. Instalelo con: winget install Microsoft.DotNet.SDK.10'
    }
    Write-Host "Compilando IM-Terra $version (AutoCAD 2018-2024) ..."
    & dotnet build $proj -c Release | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Error de compilacion' }
    foreach ($s in $series) {
        Write-Host "Compilando IM-Terra $version (serie $s) ..."
        & dotnet build $projNew -c Release "-p:Serie=$s" | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "Error de compilacion (serie $s)" }
    }
}

$dist = Join-Path $root 'dist'
$stage = Join-Path $dist "IMTerra-$version"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$contents = Join-Path $stage 'IMTerra.bundle\Contents'
New-Item -ItemType Directory -Force $contents | Out-Null
New-Item -ItemType Directory -Force (Join-Path $contents 'Resources') | Out-Null

$dlls = 'IMTerra.dll', 'IMTerra.Core.dll', 'BitMiracle.LibTiff.NET.dll'
foreach ($n in $dlls) { Copy-Item (Join-Path $bin $n) $contents }
foreach ($s in $series) {
    $sbin = Join-Path $root "src\IMTerra.AutoCad\bin\Release\$s"
    $sdst = Join-Path $contents $s
    New-Item -ItemType Directory -Force $sdst | Out-Null
    foreach ($n in $dlls) {
        $f = Join-Path $sbin $n
        if (-not (Test-Path $f)) { throw "Falta $f. Compile sin -NoBuild (necesita el SDK de .NET 10)." }
        Copy-Item $f $sdst
    }
}
Get-ChildItem (Join-Path $bin 'Resources') -File | ForEach-Object { Copy-Item $_.FullName (Join-Path $contents 'Resources') }
Copy-Item (Join-Path $PSScriptRoot 'actualizacion.json') $contents
$pc = (Get-Content (Join-Path $PSScriptRoot 'PackageContents.xml') -Raw -Encoding UTF8) -replace 'AppVersion="[^"]*"', "AppVersion=`"$version`""
[IO.File]::WriteAllText((Join-Path $stage 'IMTerra.bundle\PackageContents.xml'), $pc, (New-Object Text.UTF8Encoding($true)))
foreach ($n in 'instalar-paquete.ps1', 'Instalar IM-Terra.cmd', 'LEEME.txt') { Copy-Item (Join-Path $PSScriptRoot $n) $stage }
Write-Host "Paquete preparado: $stage"
if ($SinZip) { return }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $dist "IMTerra-$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
$sha = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$latest = [ordered]@{ version = $version; file = "IMTerra-$version.zip"; sha256 = $sha; date = (Get-Date -Format 'yyyy-MM-dd'); notes = $Notas }
$json = $latest | ConvertTo-Json
[IO.File]::WriteAllText((Join-Path $dist 'latest.json'), $json, (New-Object Text.UTF8Encoding($false)))
Write-Host "Zip: $zip"
Write-Host "SHA-256: $sha"

if ($Publicar) {
    New-Item -ItemType Directory -Force $Publicar | Out-Null
    $prev = Join-Path $Publicar 'latest.json'
    if (Test-Path $prev) {
        $pv = [version](((Get-Content $prev -Raw | ConvertFrom-Json).version) -replace '^v', '')
        if ($pv -gt [version]$version) { throw "En $Publicar ya hay una version mas nueva ($pv). Suba <Version> en el csproj." }
    }
    Copy-Item $zip $Publicar -Force
    Copy-Item (Join-Path $dist 'latest.json') $prev -Force   # el indice va el ultimo: nadie ve la version antes de que exista el zip
    Write-Host "Publicada la version $version en $Publicar"
}
