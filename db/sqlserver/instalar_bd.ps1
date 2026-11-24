<#
.SYNOPSIS
    Crea la base de DigLab en SQL Server 2019 (o la completa si ya existe): la base, sus tablas
    (01_esquema.sql) y sus roles, permisos y disparador (02_seguridad.sql).

.DESCRIPTION
    Necesita sqlcmd (viene con SQL Server; o "Microsoft Command Line Utilities for SQL Server") y una
    cuenta que pueda crear bases o, si la base ya existe, que sea db_owner de ella.
    Repetible: lo que ya esta no se cambia ni se borra.
    No crea los inicios de sesion ni pone contrasenas: eso esta al final de 02_seguridad.sql, para que lo
    haga quien administra el servidor.

.PARAMETER Servidor
    El servidor de SQL Server ("SERVIDOR", "SERVIDOR\INSTANCIA" o "SERVIDOR,PUERTO").
.PARAMETER Base
    El nombre de la base (por omision teschi_otru, el de siempre).
.PARAMETER Usuario
    Un inicio de sesion de SQL Server; sin el, entra con la cuenta de Windows de quien lo corre.
    La contrasena se pide en pantalla.

.EXAMPLE
    .\instalar_bd.ps1 -Servidor SERVIDOR
.EXAMPLE
    .\instalar_bd.ps1 -Servidor 'sql.ejemplo.edu.mx,1433' -Usuario sa_diglab
#>
param(
    [Parameter(Mandatory)] [string]$Servidor,
    [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]*$')] [string]$Base = 'teschi_otru',
    [string]$Usuario,
    [string]$Sqlcmd
)
$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Sqlcmd) {
    $Sqlcmd = (Get-Command sqlcmd -ErrorAction SilentlyContinue).Source
    if (-not $Sqlcmd) {
        $Sqlcmd = @(Get-ChildItem "${env:ProgramFiles}\Microsoft SQL Server\Client SDK\ODBC\*\Tools\Binn\SQLCMD.EXE" -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1).FullName
    }
}
if (-not $Sqlcmd) { throw 'No encuentro sqlcmd. Instala las herramientas de linea de comandos de SQL Server o pasa -Sqlcmd con su ruta.' }

$autenticacion = @('-E')
if ($Usuario) {
    $segura = Read-Host "Contrasena de $Usuario" -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($segura)
    try { $env:SQLCMDPASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
    $autenticacion = @('-U', $Usuario)
}

function Correr([string]$base, [string[]]$resto) {
    & $Sqlcmd -S $Servidor @autenticacion -d $base -b -f 65001 -W @resto
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd termino con $LASTEXITCODE." }
}

try {
    # 1) La base: si no existe, con el orden del espanol que no distingue mayusculas ni acentos (como
    #    las comparaciones de MySQL) y con versiones de las filas, para que leer no espere a quien escribe.
    Correr 'master' @('-Q', @"
SET NOCOUNT ON;
IF DB_ID(N'$Base') IS NULL
BEGIN
    CREATE DATABASE [$Base] COLLATE Modern_Spanish_CI_AI;
    PRINT 'Base $Base creada.';
END
ELSE PRINT 'La base $Base ya existe: se completa.';
IF (SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = N'$Base') = 0
    ALTER DATABASE [$Base] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
"@)

    # 2) Las tablas, sus indices y sus llaves.
    Correr $Base @('-i', (Join-Path $aqui '01_esquema.sql'))
    # 3) Roles, permisos y el disparador.
    Correr $Base @('-i', (Join-Path $aqui '02_seguridad.sql'))

    # 4) Comprobacion.
    Correr $Base @('-Q', @"
SET NOCOUNT ON;
SELECT (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0) AS tablas,
       (SELECT COUNT(*) FROM sys.foreign_keys) AS llaves_foraneas,
       (SELECT COUNT(*) FROM sys.database_principals WHERE name LIKE N'rol[_]diglab[_]%') AS roles,
       (SELECT COUNT(*) FROM sys.triggers WHERE name = N'trg_usuarios_admin_protegido') AS disparador,
       DATABASEPROPERTYEX(DB_NAME(), 'Collation') AS orden;
"@)
    'Listo. Siguen los inicios de sesion (final de 02_seguridad.sql) y, si hay datos de antes, copiar_datos.ps1.'
}
finally {
    Remove-Item Env:\SQLCMDPASSWORD -ErrorAction SilentlyContinue
}
