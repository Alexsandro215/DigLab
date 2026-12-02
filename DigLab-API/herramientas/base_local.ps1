<#
.SYNOPSIS
    La base de PRUEBA de esta computadora: para probar la API (y DigLab) sin la base de la escuela.

.DESCRIPTION
    MariaDB 5.5.68, la misma versión que la escuela, en el puerto 3307 y solo para esta computadora
    (bind-address 127.0.0.1). Sus datos van en C:\DigLab-pruebas\mariadb, fuera del repositorio.

    La base diglab_local se arma como la de la escuela, pero con datos inventados:
      1. db\01_schema.sql y db\02_seed.sql (los datos de ejemplo del repositorio), con su nombre
         cambiado de teschi_otru a diglab_local.
      2. Las migraciones de la 03 a la 31, con deploy\migrar_bd.ps1 (respalda antes, en
         C:\DigLab-pruebas\mariadb\respaldos).
      3. herramientas\datos_de_prueba.sql: un caso por laboratorio (con clase ahora, sin kiosco,
         sin códigos, deshabilitado), ajustes y una memoria de emergencia.
      4. Un administrador con contraseña PBKDF2 y la versión de instalador\DigLab-Setup.exe
         publicada por él, partida en trozos como lo hace DigLab.

    Cuentas, SOLO de esta base local:
      - Base: diglab_local / diglab_local (la que usa la API con probar_local.ps1 -Local).
      - DigLab: ADMINPRUEBA / prueba-local (PBKDF2, el master, como MASTER01 en la escuela) y
        ADMIN001 / admin123 (MD5, de db\02_seed.sql; administrador del grupo Sistemas Computacionales).

    Todo va a 127.0.0.1 con --no-defaults: nunca toca sql.teschi.edu.mx.

.EXAMPLE
    .\base_local.ps1             # la arranca; si no existe, la crea
    .\base_local.ps1 -Rehacer    # la borra y la crea desde cero
    .\base_local.ps1 -Detener
#>
[CmdletBinding()]
param(
    [int]$Puerto = 3307,
    [string]$Carpeta = 'C:\DigLab-pruebas\mariadb',
    [string]$MariaDB = (Join-Path $env:LOCALAPPDATA 'Programs\MariaDB\mariadb-5.5.68-winx64'),
    [string]$Instalador,
    [string]$VersionInstalador = '1.4.2.0',
    [switch]$Rehacer,
    [switch]$Detener
)

$ErrorActionPreference = 'Stop'
$Base = 'diglab_local'
$api = Split-Path $PSScriptRoot -Parent
$repo = Split-Path $api -Parent
if (-not $Instalador) { $Instalador = Join-Path $repo 'instalador\DigLab-Setup.exe' }

$mysqld = Join-Path $MariaDB 'bin\mysqld.exe'
$mysql = Join-Path $MariaDB 'bin\mysql.exe'
$mysqladmin = Join-Path $MariaDB 'bin\mysqladmin.exe'
foreach ($exe in $mysqld, $mysql, $mysqladmin) {
    if (-not (Test-Path $exe)) { throw "No está $exe. Hace falta el zip de MariaDB 5.5.68 (mariadb.org) en $MariaDB." }
}

$datos = Join-Path $Carpeta 'data'
$ini = Join-Path $Carpeta 'my.ini'
$trabajo = Join-Path $Carpeta 'trabajo'
# Siempre 127.0.0.1 y --no-defaults: ningún archivo de opciones puede mandar esto a otro servidor.
$conexion = @('--no-defaults', '-h', '127.0.0.1', '-P', "$Puerto", '-u', 'root', '--default-character-set=utf8mb4')

function Paso([string]$t) { Write-Host ''; Write-Host "== $t" -ForegroundColor Cyan }

function Escuchando {
    return [bool](Get-NetTCPConnection -LocalPort $Puerto -State Listen -ErrorAction SilentlyContinue)
}

# Un .exe que escribe en stderr no debe tumbar el guion: se decide por su código de salida.
function Nativo([scriptblock]$bloque) {
    $previo = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $bloque } finally { $ErrorActionPreference = $previo }
}

function Sql([string]$consulta, [string]$enLaBase) {
    $argumentos = $conexion + @('-N', '-B')
    if ($enLaBase) { $argumentos += @('-D', $enLaBase) }
    $salida = Nativo { & $mysql @argumentos -e $consulta 2>&1 }
    if ($LASTEXITCODE -ne 0) { throw "mysql falló ($LASTEXITCODE) con: $consulta`n$($salida -join "`n")" }
    return $salida
}

# Corre un archivo .sql con «source» (mysql lee los bytes tal cual: los acentos llegan bien).
function Fuente([string]$archivo) {
    $salida = Nativo { & $mysql @conexion -e "source $($archivo.Replace('\', '/'))" 2>&1 }
    if ($LASTEXITCODE -ne 0) { throw "mysql falló ($LASTEXITCODE) con $archivo`n$($salida -join "`n")" }
}

# Un .sql de db\ con teschi_otru cambiado por diglab_local, en la carpeta de trabajo (sin espacios).
function Copiar([string]$archivo) {
    $texto = [IO.File]::ReadAllText($archivo) -replace 'teschi_otru', $Base
    $destino = Join-Path $trabajo (Split-Path $archivo -Leaf)
    [IO.File]::WriteAllText($destino, $texto, (New-Object Text.UTF8Encoding($false)))
    return $destino
}

function ProcesosDelServidor {
    return @(Get-Process mysqld -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $mysqld })
}

function DetenerServidor {
    if (Escuchando) {
        Nativo { & $mysqladmin @conexion shutdown 2>&1 } | Out-Null
    }
    # Suelta el puerto antes de cerrar sus archivos: se espera a que el proceso termine.
    for ($i = 0; $i -lt 120 -and ((Escuchando) -or (ProcesosDelServidor).Count -gt 0); $i++) { Start-Sleep -Milliseconds 500 }
    if ((Escuchando) -or (ProcesosDelServidor).Count -gt 0) { throw "La base local no se detuvo (puerto $Puerto)." }
    Write-Host "   Base local detenida." -ForegroundColor Green
}

# --- Detener / rehacer ------------------------------------------------------------
if ($Detener) {
    Paso 'Detener la base local'
    DetenerServidor
    return
}

if ($Rehacer) {
    Paso 'Borrar la base local'
    DetenerServidor
    if (Test-Path $datos) { Remove-Item $datos -Recurse -Force }
    Write-Host "   Borrada: $datos" -ForegroundColor Green
}

# --- Servidor ---------------------------------------------------------------------
if (-not (Test-Path $datos)) {
    Paso "Preparar MariaDB 5.5.68 en $Carpeta"
    New-Item -ItemType Directory -Force $datos, $trabajo | Out-Null
    # Las tablas del sistema (mysql\) vienen en el zip: root sin contraseña, solo desde esta computadora.
    Copy-Item (Join-Path $MariaDB 'data\*') $datos -Recurse
    $barra = { param($r) $r.Replace('\', '/') }
    @(
        '[mysqld]'
        "basedir=$(& $barra $MariaDB)"
        "datadir=$(& $barra $datos)"
        "port=$Puerto"
        'bind-address=127.0.0.1'
        'character-set-server=utf8'
        'collation-server=utf8_general_ci'
        'max_allowed_packet=16M'
        'max_connections=151'
        "log-error=$(& $barra (Join-Path $Carpeta 'error.log'))"
    ) | Set-Content -Path $ini -Encoding Ascii
}
New-Item -ItemType Directory -Force $trabajo | Out-Null

if (-not (Escuchando)) {
    Paso "Arrancar la base local (127.0.0.1:$Puerto)"
    Start-Process -FilePath $mysqld -ArgumentList "--defaults-file=$ini" -WindowStyle Hidden | Out-Null
    for ($i = 0; $i -lt 60 -and -not (Escuchando); $i++) { Start-Sleep -Milliseconds 500 }
    if (-not (Escuchando)) { throw "MariaDB no arrancó. Revisa $(Join-Path $Carpeta 'error.log')." }
    Write-Host '   Arrancada.' -ForegroundColor Green
}

# --- Base -------------------------------------------------------------------------
# La marca se escribe solo al terminar: si una creación se cortó, se vuelve a hacer completa.
$marca = Join-Path $datos 'base-lista.txt'
$existe = @(Sql "SELECT 1 FROM information_schema.schemata WHERE schema_name = '$Base'").Count -gt 0
if (-not $existe -or -not (Test-Path $marca)) {
    if ($existe) {
        Paso "La base $Base quedó a medias: se borra y se vuelve a crear"
        Sql "DROP DATABASE $Base;" | Out-Null
    }

    Paso "1. Esquema y datos de ejemplo ($Base)"
    Fuente (Copiar (Join-Path $repo 'db\01_schema.sql'))
    Fuente (Copiar (Join-Path $repo 'db\02_seed.sql'))
    Write-Host '   01_schema y 02_seed: ok' -ForegroundColor Green

    Paso '2. Cuenta de la base (como teschi_otru en la escuela: todo en su base, sin ser root)'
    Sql "DELETE FROM mysql.user WHERE user = ''; FLUSH PRIVILEGES;" | Out-Null
    foreach ($anfitrion in 'localhost', '127.0.0.1') {
        Sql "GRANT ALL PRIVILEGES ON $Base.* TO 'diglab_local'@'$anfitrion' IDENTIFIED BY 'diglab_local';" | Out-Null
    }
    Write-Host '   diglab_local / diglab_local, solo desde esta computadora.' -ForegroundColor Green

    Paso '3. Migraciones 03 a 31 (deploy\migrar_bd.ps1, con esa cuenta)'
    # Con esa cuenta y no con root, igual que en la escuela: lo que solo puede hacer root (cuentas y
    # permisos de digbit_*) se salta con un AVISO. Con root, la 18 falla aquí: lleva escrito
    # «teschi_otru.carreras» en un GRANT.
    try {
        & (Join-Path $repo 'deploy\migrar_bd.ps1') -Servidor 127.0.0.1 -Puerto $Puerto -Base $Base -Usuario diglab_local -Contrasena diglab_local `
            -ContrasenaAdmin 'admin-local' -BinMysql (Join-Path $MariaDB 'bin') -CarpetaRespaldo (Join-Path $Carpeta 'respaldos')
    }
    finally {
        # migrar_bd.ps1 deja la contraseña en MYSQL_PWD: sin quitarla, root (sin contraseña) ya no entraría.
        Remove-Item Env:MYSQL_PWD -ErrorAction SilentlyContinue
    }

    Paso '4. Datos de prueba'
    # Copiado a la carpeta de trabajo: «source» no quiere rutas con espacios.
    $copia = Join-Path $trabajo 'datos_de_prueba.sql'
    Copy-Item (Join-Path $PSScriptRoot 'datos_de_prueba.sql') $copia
    Fuente $copia
    Write-Host '   datos_de_prueba.sql: ok' -ForegroundColor Green

    Paso '5. Administrador de prueba y versión publicada'
    # La contraseña como la guarda DigLab (Contrasenas.Generar): pbkdf2-sha256$100000$sal$hash.
    $sal = New-Object byte[] 16
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($sal)
    $derivador = New-Object Security.Cryptography.Rfc2898DeriveBytes('prueba-local', $sal, 100000, [Security.Cryptography.HashAlgorithmName]::SHA256)
    $huellaAdmin = 'pbkdf2-sha256$100000$' + [Convert]::ToBase64String($sal) + '$' + [Convert]::ToBase64String($derivador.GetBytes(32))
    $derivador.Dispose()
    Sql ("INSERT INTO usuarios (numero_identificador, nombre, apellido_paterno, apellido_materno, correo, password, fk_tipo_usuario, activo) " +
         "VALUES ('ADMINPRUEBA', 'Administrador', 'De', 'Prueba', 'admin.prueba@ejemplo.invalid', '$huellaAdmin', 3, 1)") $Base | Out-Null
    # El unico master, como MASTER01 en la escuela: ADMIN001 entra a su grupo (datos_de_prueba.sql).
    Sql ("INSERT INTO configuracion (clave, valor) SELECT 'cuentas_master', idusuarios FROM usuarios WHERE numero_identificador = 'ADMINPRUEBA' " +
         "ON DUPLICATE KEY UPDATE valor = VALUES(valor)") $Base | Out-Null
    Write-Host '   ADMINPRUEBA / prueba-local (PBKDF2), el master' -ForegroundColor Green

    if (Test-Path $Instalador) {
        # Como ActualizacionesDatos.Publicar de DigLab: trozos de 512 KB, y completa = 1 al final.
        $bytes = [IO.File]::ReadAllBytes($Instalador)
        $sha = [Security.Cryptography.SHA256]::Create()
        $huella = (($sha.ComputeHash($bytes) | ForEach-Object { $_.ToString('x2') }) -join '')
        $trozo = 512KB
        $trozos = [int][math]::Ceiling($bytes.Length / $trozo)
        $archivoSql = Join-Path $trabajo 'version_de_prueba.sql'
        $escritor = New-Object IO.StreamWriter($archivoSql, $false, (New-Object Text.UTF8Encoding($false)))
        try {
            $escritor.WriteLine("USE $Base;")
            $escritor.WriteLine("SET @admin = (SELECT idusuarios FROM usuarios WHERE numero_identificador = 'ADMINPRUEBA');")
            $escritor.WriteLine("INSERT INTO actualizaciones (version, archivo, tamano, huella_sha256, trozos, notas, completa, publicada_en, publicada_por) " +
                "VALUES ('$VersionInstalador', 'DigLab-Setup.exe', $($bytes.Length), '$huella', $trozos, " +
                "'Versión de prueba en la base local; La misma que instalador\\DigLab-Setup.exe del repositorio`nAutores: Prueba local', 0, NOW(), @admin);")
            $escritor.WriteLine('SET @version = LAST_INSERT_ID();')
            for ($n = 0; $n -lt $trozos; $n++) {
                $largo = [math]::Min($trozo, $bytes.Length - $n * $trozo)
                $hex = [BitConverter]::ToString($bytes, $n * $trozo, $largo).Replace('-', '')
                $escritor.WriteLine("INSERT INTO actualizaciones_trozos (idactualizaciones, numero, datos) VALUES (@version, $n, 0x$hex);")
            }
            $escritor.WriteLine('UPDATE actualizaciones SET completa = 1 WHERE idactualizaciones = @version;')
        }
        finally { $escritor.Close() }
        Fuente $archivoSql
        Remove-Item $archivoSql
        Write-Host ("   Versión {0} publicada por ADMINPRUEBA: {1:N0} bytes en {2} trozos, SHA-256 {3}..." -f $VersionInstalador, $bytes.Length, $trozos, $huella.Substring(0, 12)) -ForegroundColor Green
    }
    else {
        Write-Host "   Sin versión publicada: no está $Instalador." -ForegroundColor Yellow
    }

    Set-Content -Path $marca -Value ("Creada el " + (Get-Date -Format 'yyyy-MM-dd HH:mm')) -Encoding Ascii
}

# --- Resumen ----------------------------------------------------------------------
Paso "Base local lista: 127.0.0.1:$Puerto/$Base"
$conteo = Sql ("SELECT CONCAT((SELECT COUNT(*) FROM laboratorios), ' laboratorios, ', " +
    "(SELECT COUNT(*) FROM usuarios WHERE fk_tipo_usuario = 1), ' estudiantes, ', " +
    "(SELECT COUNT(*) FROM clases WHERE activa = 1), ' clases activas, ', " +
    "(SELECT COUNT(*) FROM actualizaciones WHERE completa = 1 AND retirada_en IS NULL), ' versiones vigentes')") $Base
Write-Host "   $conteo"
Write-Host '   La API la usa con: herramientas\probar_local.ps1 -Local'
Write-Host '   DigLab: ADMINPRUEBA / prueba-local (master), ADMIN001 / admin123 (grupo Sistemas Computacionales)'
Write-Host '   Para detenerla: herramientas\base_local.ps1 -Detener' -ForegroundColor DarkGray
