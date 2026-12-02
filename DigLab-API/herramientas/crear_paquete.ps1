<#
.SYNOPSIS
    Compila DigLab.Api en Release y arma el .zip que se instala en el servidor (IIS).

.DESCRIPTION
    Lleva lo que IIS necesita: bin\, Global.asax, Web.config (con sus redirecciones), swagger\,
    connections.config.example, claves.config.example y las instrucciones de instalación. NUNCA
    lleva connections.config ni claves.config: esas las escribe el servidor con su contraseña y su clave. Las rutas dentro del .zip van con "/", para que
    un panel web lo descomprima bien. Deja el .zip en paquetes\ (fuera del repositorio).

.EXAMPLE
    .\crear_paquete.ps1
#>
[CmdletBinding()]
param(
    [string]$Destino
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$sitio = Join-Path $raiz 'src\DigLab.Api'
$proyecto = Join-Path $sitio 'DigLab.Api.csproj'
if (-not $Destino) { $Destino = Join-Path $raiz 'paquetes' }

function Paso([string]$t) { Write-Host ''; Write-Host "== $t" -ForegroundColor Cyan }

Paso '1. Compilar (Release)'
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'No se encontró MSBuild (Build Tools de Visual Studio 2022).' }
& $msbuild $proyecto -restore -t:Rebuild -p:Configuration=Release -v:minimal -nologo
if ($LASTEXITCODE -ne 0) { throw "La compilación falló ($LASTEXITCODE)." }
$version = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $sitio 'bin\DigLab.Api.dll')).Version.ToString(3)
Write-Host "   DigLab.Api $version"

Paso '2. Preparar lo que va al servidor'
$trabajo = Join-Path ([IO.Path]::GetTempPath()) ('diglab-api-' + [Guid]::NewGuid().ToString('N'))
$carga = Join-Path $trabajo 'DigLabApi'
try {
    New-Item -ItemType Directory -Force (Join-Path $carga 'bin'), (Join-Path $carga 'swagger') | Out-Null
    Get-ChildItem (Join-Path $sitio 'bin') -Filter *.dll | Copy-Item -Destination (Join-Path $carga 'bin')
    Copy-Item (Join-Path $sitio 'swagger\*') (Join-Path $carga 'swagger')
    foreach ($archivo in 'Global.asax', 'Web.config', 'connections.config.example', 'claves.config.example') { Copy-Item (Join-Path $sitio $archivo) $carga }
    Copy-Item (Join-Path $raiz 'docs\instalacion-servidor.md') (Join-Path $carga 'LEEME-instalacion.md')
    & (Join-Path $PSScriptRoot 'redirecciones.ps1') -Sitio $sitio -WebConfig (Join-Path $carga 'Web.config')

    foreach ($secreto in 'connections.config', 'claves.config') {
        if (Get-ChildItem $carga -Recurse -Filter $secreto) { throw "Hay un $secreto dentro del paquete: no se arma." }
    }
    Write-Host ("   {0} archivos" -f @(Get-ChildItem $carga -Recurse -File).Count)

    Paso '3. Armar el .zip'
    if (-not (Test-Path $Destino)) { New-Item -ItemType Directory -Force $Destino | Out-Null }
    $zip = Join-Path $Destino "DigLabApi-$version.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archivoZip = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($archivo in Get-ChildItem $carga -Recurse -File) {
            $nombreEnZip = $archivo.FullName.Substring($carga.Length + 1).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archivoZip, $archivo.FullName, $nombreEnZip, [IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally { $archivoZip.Dispose() }
}
finally {
    Remove-Item $trabajo -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host ''
Write-Host ("Paquete listo: {0} ({1:N1} MB)" -f $zip, ((Get-Item $zip).Length / 1MB)) -ForegroundColor Green
Write-Host "   SHA256 $((Get-FileHash $zip -Algorithm SHA256).Hash)" -ForegroundColor DarkGray
