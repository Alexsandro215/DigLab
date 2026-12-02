<#
.SYNOPSIS
    Compila DigLab.Api y la abre en IIS Express, en esta computadora, con la página de Swagger.

.DESCRIPTION
    Corre la API igual que en el servidor (ASP.NET 4 con canalización integrada), en
    http://localhost:<Puerto>. Abre el navegador en /swagger/. Para detenerla, cierra esta ventana
    o pulsa Q.

    Con -Local usa la base de prueba de esta computadora (base_local.ps1, la arranca o la crea si
    hace falta): datos inventados, y ahí sí se prueba lo que escribe. No pide contraseña.

    Con -ConBase pide la contraseña de teschi_otru y se la pasa a la API en la variable
    DIGLAB_API_BD_CONTRASENA: solo vive en la memoria de esta ventana y nunca se escribe en un
    archivo. Contra teschi_otru SOLO se prueba lo que lee: lo que ESCRIBE va con -Local.

    Sin ninguno de los dos, /v1/salud responde que la base rechazó la contraseña (1045), lo que
    también sirve para probar las rutas y los errores.

.EXAMPLE
    .\probar_local.ps1 -Local
    .\probar_local.ps1 -ConBase
    .\probar_local.ps1
#>
[CmdletBinding()]
param(
    [int]$Puerto = 5080,
    [switch]$Local,
    [switch]$ConBase,
    [switch]$SinNavegador
)
if ($Local -and $ConBase) { throw 'Usa -Local o -ConBase, no los dos.' }

$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$sitio = Join-Path $raiz 'src\DigLab.Api'
$proyecto = Join-Path $sitio 'DigLab.Api.csproj'

$iis = Join-Path $env:ProgramFiles 'IIS Express\iisexpress.exe'
if (-not (Test-Path $iis)) { throw 'No está IIS Express. Instálalo (IIS 10.0 Express, de Microsoft) y vuelve a correr esto.' }

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'No se encontró MSBuild (Build Tools de Visual Studio 2022).' }

Write-Host '== Compilar' -ForegroundColor Cyan
& $msbuild $proyecto -restore -p:Configuration=Debug -v:minimal -nologo
if ($LASTEXITCODE -ne 0) { throw "La compilación falló ($LASTEXITCODE)." }
& (Join-Path $PSScriptRoot 'redirecciones.ps1') -Sitio $sitio

$conexiones = Join-Path $sitio 'connections.config'
if (-not (Test-Path $conexiones)) {
    Copy-Item (Join-Path $sitio 'connections.config.example') $conexiones
    Write-Host '   Se creó connections.config desde el ejemplo (sin contraseña).' -ForegroundColor DarkGray
}

$base = "http://localhost:$Puerto"
if (Get-NetTCPConnection -LocalPort $Puerto -State Listen -ErrorAction SilentlyContinue) {
    throw "El puerto $Puerto ya está ocupado (¿otra prueba abierta?). Ciérrala o usa -Puerto."
}

# IIS Express en esta misma consola (se ven sus peticiones). La ruta va entre comillas: tiene espacios.
function Arrancar {
    $proceso = Start-Process $iis -ArgumentList "/path:`"$sitio`"", "/port:$Puerto", '/clr:v4.0', '/systray:false' -NoNewWindow -PassThru
    for ($i = 0; $i -lt 30 -and -not (Get-NetTCPConnection -LocalPort $Puerto -State Listen -ErrorAction SilentlyContinue); $i++) {
        if ($proceso.HasExited) { throw "IIS Express se cerró al arrancar (código $($proceso.ExitCode))." }
        Start-Sleep -Milliseconds 500
    }
    return $proceso
}

# GET /v1/salud: el JSON que devuelve, también con 503.
function Salud {
    $peticion = [Net.HttpWebRequest]::Create("$base/v1/salud")
    $peticion.Timeout = 60000
    try { $respuesta = $peticion.GetResponse() } catch [Net.WebException] { $respuesta = $_.Exception.Response }
    if (-not $respuesta) { return $null }
    try { return (New-Object IO.StreamReader($respuesta.GetResponseStream())).ReadToEnd() | ConvertFrom-Json }
    finally { $respuesta.Close() }
}

$proceso = $null
# 0.2.2: una clave de los equipos solo para esta prueba (Swagger › Authorize › X-DigLab-Clave).
$claveDePrueba = 'clave-de-prueba-local-' + [Guid]::NewGuid().ToString('N')
$env:DIGLAB_API_CLAVE_EQUIPOS = $claveDePrueba
try {
    if ($Local) {
        & (Join-Path $PSScriptRoot 'base_local.ps1')
        # Solo la base de esta computadora (ver base_local.ps1): la cuenta no sirve en otro lado.
        $env:DIGLAB_API_BD_CADENA = 'Server=127.0.0.1;Port=3307;Database=diglab_local;Uid=diglab_local;Pwd=diglab_local;'
        $proceso = Arrancar
        $salud = Salud
        if ($salud -and $salud.baseDeDatos.conectada) {
            Write-Host ("   Conectada a la base LOCAL: {0}, en {1} ms." -f $salud.baseDeDatos.servidor, $salud.baseDeDatos.milisegundos) -ForegroundColor Green
        }
        else {
            $causa = if ($salud) { $salud.baseDeDatos.error } else { 'sin respuesta de la API' }
            Write-Host "   La API no llegó a la base local (error $causa). Se queda abierta para revisarla." -ForegroundColor Yellow
        }
    }
    elseif ($ConBase) {
        # Hasta 3 intentos: si la base la rechaza (1045), se dice aquí mismo y se vuelve a pedir.
        for ($intento = 1; $intento -le 3; $intento++) {
            Write-Host ''
            Write-Host 'Contraseña de la BASE (teschi_otru). Solo vive en la memoria de esta ventana.' -ForegroundColor Cyan
            $seguro = Read-Host "Contraseña de teschi_otru (intento $intento de 3)" -AsSecureString
            $b = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($seguro)
            try { $env:DIGLAB_API_BD_CONTRASENA = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($b) }
            finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($b) }

            $proceso = Arrancar
            $salud = Salud
            if ($salud -and $salud.baseDeDatos.conectada) {
                Write-Host ("   Conectada a la base: {0}, en {1} ms." -f $salud.baseDeDatos.servidor, $salud.baseDeDatos.milisegundos) -ForegroundColor Green
                break
            }

            $causa = if ($salud) { $salud.baseDeDatos.error } else { 'sin respuesta de la API' }
            if ($causa -ne '1045') {
                Write-Host "   La API no llegó a la base (error $causa). Se queda abierta para revisarla." -ForegroundColor Yellow
                break
            }

            Write-Host '   La base rechazó esa contraseña (1045).' -ForegroundColor Red
            Stop-Process -Id $proceso.Id -Force
            $proceso = $null
            if ($intento -eq 3) { throw 'La base rechazó la contraseña 3 veces.' }
        }
    }
    else {
        $proceso = Arrancar
    }

    Write-Host ''
    Write-Host "== DigLab.Api en $base" -ForegroundColor Green
    Write-Host "   Swagger:  $base/swagger/"
    Write-Host "   Salud:    $base/v1/salud"
    Write-Host "   Contrato: $base/contrato"
    Write-Host "   Clave de los equipos de esta prueba (en Swagger, Authorize): $claveDePrueba"
    Write-Host '   Para detenerla: cierra esta ventana.' -ForegroundColor DarkGray
    Write-Host ''
    if (-not $SinNavegador) { Start-Process "$base/swagger/" }
    Wait-Process -Id $proceso.Id
}
finally {
    if ($proceso -and -not $proceso.HasExited) { Stop-Process -Id $proceso.Id -Force -ErrorAction SilentlyContinue }
    Remove-Item Env:DIGLAB_API_BD_CONTRASENA -ErrorAction SilentlyContinue
    Remove-Item Env:DIGLAB_API_BD_CADENA -ErrorAction SilentlyContinue
    Remove-Item Env:DIGLAB_API_CLAVE_EQUIPOS -ErrorAction SilentlyContinue
}
