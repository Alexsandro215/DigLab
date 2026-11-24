<#
.SYNOPSIS
    Crea (o pone al dia) las cuatro cuentas con las que DigLab 2.0 entra a SQL Server, cada una en su
    rol. Es el paso 2 de LEEME.md sin editar ningun archivo.

.DESCRIPTION
    Va despues de instalar_bd.ps1, y antes o despues de copiar_datos.ps1. Para cada cuenta pide la
    contrasena en pantalla (dos veces) y:
      - crea el inicio de sesion en el servidor, o le cambia la contrasena si ya existe (Enter sin
        escribir nada la deja como esta);
      - crea su usuario en la base y lo mete en su rol (rol_diglab_...);
      - para diglab_consulta, guarda usuario y contrasena en la tabla configuracion, de donde DigLab los
        toma en las sesiones de las personas responsables de laboratorio.
    Al final entra con cada cuenta para comprobar que funciona y que esta en su rol.

    Las contrasenas no se escriben en ningun archivo ni en la pantalla. Anotalas en un lugar seguro: se
    teclean al instalar DigLab en cada equipo (diglab_admin y diglab_equipo) y en el config.php de la
    API (diglab_api). La de diglab_consulta no se teclea en ningun equipo.
    Repetible.

.PARAMETER Servidor
    El servidor de SQL Server ("SERVIDOR", "SERVIDOR\INSTANCIA" o "SERVIDOR,PUERTO").
.PARAMETER Base
    El nombre de la base (por omision teschi_otru).
.PARAMETER Usuario
    Un inicio de sesion de SQL Server que pueda crear inicios de sesion y usuarios (sysadmin, o
    securityadmin y db_owner de la base); su contrasena se pide en pantalla. Sin el, entra con la
    cuenta de Windows de quien lo corre.
.PARAMETER Contrasenas
    Solo para automatizarlo: @{ diglab_admin = <SecureString>; ... }. La cuenta que falte y ya exista se
    deja como esta. Sin este parametro, las contrasenas se piden en pantalla.

.EXAMPLE
    .\crear_cuentas.ps1 -Servidor SERVIDOR
.EXAMPLE
    .\crear_cuentas.ps1 -Servidor 'sql.ejemplo.edu.mx,1433' -Usuario sa_diglab
#>
param(
    [Parameter(Mandatory)] [string]$Servidor,
    [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]*$')] [string]$Base = 'teschi_otru',
    [string]$Usuario,
    [hashtable]$Contrasenas
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data

$cuentas = [ordered]@{
    diglab_admin    = 'las computadoras de la administracion (y el master)'
    diglab_equipo   = 'las computadoras de los laboratorios'
    diglab_consulta = 'las personas responsables de laboratorio; no se teclea en ningun equipo'
    diglab_api      = 'la API de recuperacion de contrasena (config.php)'
}

# La contrasena en texto solo mientras se usa.
function Texto([Security.SecureString]$s) {
    $b = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($s)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($b) } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($b) }
}
function SoloLectura([Security.SecureString]$s) { $c = $s.Copy(); $c.MakeReadOnly(); $c }

$credencial = $null
if ($Usuario) { $credencial = New-Object System.Data.SqlClient.SqlCredential($Usuario, (SoloLectura (Read-Host "Contrasena de $Usuario" -AsSecureString))) }

function Abrir([string]$baseDatos, [System.Data.SqlClient.SqlCredential]$cred = $credencial) {
    $cadena = "Server=$Servidor;Database=$baseDatos;Encrypt=true;TrustServerCertificate=true;Connect Timeout=10;Application Name=DigLab crear_cuentas"
    if (-not $cred) { $cadena += ';Integrated Security=true' }
    $c = New-Object System.Data.SqlClient.SqlConnection($cadena)
    if ($cred) { $c.Credential = $cred }
    $c.Open(); $c
}
function Ejecutar($conexion, [string]$sql, [hashtable]$parametros = @{}) {
    $cmd = $conexion.CreateCommand(); $cmd.CommandText = $sql
    foreach ($k in $parametros.Keys) { $null = $cmd.Parameters.AddWithValue($k, $parametros[$k]) }
    $cmd.ExecuteScalar()
}

$srv = Abrir 'master'
$db = $null
$probar = [ordered]@{}
try {
    if ([int](Ejecutar $srv "SELECT CAST(SERVERPROPERTY('IsIntegratedSecurityOnly') AS INT)") -eq 1) {
        throw ('El servidor solo acepta cuentas de Windows y DigLab entra con inicios de sesion de SQL Server. ' +
               'Activa el modo mixto (Management Studio > propiedades del servidor > Seguridad > "Modo de autenticacion ' +
               'de SQL Server y Windows"), reinicia el servicio de SQL Server y vuelve a correr esto.')
    }
    if ((Ejecutar $srv 'SELECT DB_ID(@b)' @{ '@b' = $Base }) -is [DBNull]) { throw "No existe la base $Base. Primero corre instalar_bd.ps1." }
    $db = Abrir $Base
    if ([int](Ejecutar $db "SELECT COUNT(*) FROM sys.database_principals WHERE type = 'R' AND name LIKE N'rol[_]diglab[_]%'") -lt 4) {
        throw "La base $Base no tiene los roles de DigLab. Primero corre instalar_bd.ps1."
    }

    foreach ($login in $cuentas.Keys) {
        $rol = 'rol_' + $login
        $existe = [int](Ejecutar $srv "SELECT COUNT(*) FROM sys.server_principals WHERE name = @n AND type = 'S'" @{ '@n' = $login }) -eq 1
        ''
        "== $login ($($cuentas[$login]))" + $(if ($existe) { ': ya existe' } else { '' })

        # 1) El inicio de sesion, con su contrasena.
        $clave = $null
        while ($true) {
            if ($Contrasenas) { $seg = $Contrasenas[$login] }
            else { $seg = Read-Host $(if ($existe) { 'Contrasena nueva (Enter = dejar la que tiene)' } else { 'Contrasena' }) -AsSecureString }
            if (-not $seg -or $seg.Length -eq 0) {
                if ($existe) { '  se deja la contrasena que ya tenia'; break }
                if ($Contrasenas) { throw "Falta la contrasena de $login." }
                '  Hace falta una contrasena: la cuenta todavia no existe.'; continue
            }
            # Windows no siempre exige un largo (en un equipo sin dominio acepta "abc"): lo exige esto.
            if ($seg.Length -lt 12) {
                if ($Contrasenas) { throw "${login}: la contrasena debe tener al menos 12 caracteres." }
                '  Muy corta: que tenga al menos 12 caracteres.'; continue
            }
            if (-not $Contrasenas -and (Texto $seg) -cne (Texto (Read-Host 'Otra vez' -AsSecureString))) { '  No coinciden; otra vez.'; continue }
            $p = Texto $seg
            try {
                # CREATE/ALTER LOGIN no aceptan parametros: se arma la orden con la contrasena entre comillas.
                $orden = if ($existe) {
                    "DECLARE @s NVARCHAR(MAX) = N'ALTER LOGIN ' + QUOTENAME(@n) + N' WITH PASSWORD = N''' + REPLACE(@p, N'''', N'''''') + N''', CHECK_POLICY = ON'; EXEC (@s);"
                } else {
                    "DECLARE @s NVARCHAR(MAX) = N'CREATE LOGIN ' + QUOTENAME(@n) + N' WITH PASSWORD = N''' + REPLACE(@p, N'''', N'''''') + N''', CHECK_POLICY = ON, DEFAULT_DATABASE = ' + QUOTENAME(@b); EXEC (@s);"
                }
                $null = Ejecutar $srv $orden @{ '@n' = $login; '@p' = $p; '@b' = $Base }
                '  ' + $(if ($existe) { 'contrasena cambiada' } else { 'inicio de sesion creado' })
                $clave = SoloLectura $seg
                break
            } catch {
                $m = $_.Exception.GetBaseException().Message
                if ($Contrasenas) { throw "${login}: SQL Server no acepto la contrasena: $m" }
                "  SQL Server no la acepto: $m"
                '  Escribe otra (Windows pide largo y mezcla de mayusculas, minusculas, numeros o simbolos).'
            } finally { $p = $null }
        }

        # 2) Su usuario en la base, en su rol. Si el usuario ya estaba pero de otro inicio de sesion
        #    (una base restaurada de otro servidor), se vuelve a enlazar.
        $null = Ejecutar $db @"
DECLARE @s NVARCHAR(MAX);
IF DATABASE_PRINCIPAL_ID(@n) IS NULL
    SET @s = N'CREATE USER ' + QUOTENAME(@n) + N' FOR LOGIN ' + QUOTENAME(@n);
ELSE IF NOT EXISTS (SELECT 1 FROM sys.database_principals d JOIN sys.server_principals s ON s.sid = d.sid WHERE d.name = @n AND s.name = @n)
    SET @s = N'ALTER USER ' + QUOTENAME(@n) + N' WITH LOGIN = ' + QUOTENAME(@n);
IF @s IS NOT NULL EXEC (@s);
IF NOT EXISTS (SELECT 1 FROM sys.database_role_members rm
               JOIN sys.database_principals r ON r.principal_id = rm.role_principal_id
               JOIN sys.database_principals m ON m.principal_id = rm.member_principal_id
               WHERE r.name = @r AND m.name = @n)
BEGIN
    SET @s = N'ALTER ROLE ' + QUOTENAME(@r) + N' ADD MEMBER ' + QUOTENAME(@n);
    EXEC (@s);
END
"@ @{ '@n' = $login; '@r' = $rol }
        "  usuario en la base $Base, en el rol $rol"
        $otros = Ejecutar $db @"
SELECT STRING_AGG(r.name, N', ') FROM sys.database_role_members rm
JOIN sys.database_principals r ON r.principal_id = rm.role_principal_id
JOIN sys.database_principals m ON m.principal_id = rm.member_principal_id
WHERE m.name = @n AND r.name <> @r
"@ @{ '@n' = $login; '@r' = $rol }
        if ($otros -isnot [DBNull] -and $otros) { "  AVISO: tambien esta en $otros. Quitala de ahi para que solo pueda lo justo." }

        # 3) La de las personas responsables: DigLab la toma de configuracion.
        if ($login -eq 'diglab_consulta') {
            if ($clave) {
                $p = Texto $clave
                try {
                    $null = Ejecutar $db @"
MERGE configuracion AS d USING (VALUES (N'consulta_usuario', @n), (N'consulta_clave', @p)) AS o (clave, valor)
    ON d.clave = o.clave
WHEN MATCHED THEN UPDATE SET valor = o.valor
WHEN NOT MATCHED THEN INSERT (clave, valor) VALUES (o.clave, o.valor);
"@ @{ '@n' = $login; '@p' = $p }
                } finally { $p = $null }
                '  guardada en configuracion (consulta_usuario y consulta_clave)'
            } elseif ([string](Ejecutar $db "SELECT valor FROM configuracion WHERE clave = N'consulta_usuario'") -ne $login -or
                      (Ejecutar $db "SELECT COUNT(*) FROM configuracion WHERE clave = N'consulta_clave' AND valor IS NOT NULL AND valor <> N''") -eq 0) {
                '  AVISO: configuracion no tiene esta cuenta con su contrasena. Vuelve a correr esto y escribe la contrasena de diglab_consulta.'
            }
        }
        if ($clave) { $probar[$login] = $clave }
    }

    # 4) Comprobacion: entrar con cada cuenta a la que se le puso contrasena.
    ''
    '== Comprobacion'
    $fallos = 0
    foreach ($login in $cuentas.Keys) {
        if (-not $probar.Contains($login)) { "  ${login}: no se probo (se dejo su contrasena)"; continue }
        try {
            $c = Abrir $Base (New-Object System.Data.SqlClient.SqlCredential($login, $probar[$login]))
            try { $enRol = [int](Ejecutar $c 'SELECT IS_ROLEMEMBER(@r)' @{ '@r' = 'rol_' + $login }) } finally { $c.Dispose() }
            if ($enRol -eq 1) { "  ${login}: entra bien y esta en su rol" } else { "  ${login}: entra, pero NO esta en rol_$login"; $fallos++ }
        } catch { "  ${login}: NO entra: $($_.Exception.GetBaseException().Message)"; $fallos++ }
    }
    ''
    if ($fallos) { "Hubo $fallos problema(s): revisa los mensajes de arriba." }
    else {
        'Listo. Para instalar DigLab 2.0 en cada equipo:'
        "  Servidor: $Servidor    Base: $Base"
        '  Administracion: usuario diglab_admin    Laboratorios: usuario diglab_equipo'
        '  En el config.php de la API: bd_usuario = diglab_api'
        'Las contrasenas no quedaron en ningun archivo: anotalas en un lugar seguro.'
    }
}
finally {
    if ($db) { $db.Dispose() }
    $srv.Dispose()
    $probar.Clear()
    # Que no queden sesiones abiertas con estas cuentas en este PowerShell.
    [System.Data.SqlClient.SqlConnection]::ClearAllPools()
}
