<#
.SYNOPSIS
    Copia los datos de DigLab de MySQL/MariaDB (la base de antes) a SQL Server (la base nueva, ya creada
    con 01_esquema.sql y 02_seguridad.sql).

.DESCRIPTION
    Tabla por tabla: lee todo de MySQL y lo escribe con SqlBulkCopy, conservando los ids y los NULL.
    Mientras copia, las llaves foraneas de SQL Server se apagan; al final se vuelven a revisar todas
    (WITH CHECK) y, si algun dato no cuadra, lo dice. En MySQL no cambia nada: solo lee.

    Lo que no es igual en las dos bases se resuelve asi, y se dice al final:
      - Tablas de la base de antes que DigLab ya no usa (pregunta_seguridad, reportess, tipo_usuarios...):
        no se copian.
      - Columnas que solo estan en la base de antes: no se copian. Las que solo estan en la nueva quedan
        con su valor por defecto o NULL.
      - Horas guardadas como texto (en la escuela, codigos_accesos.hora_salida): se pasan a TIME. "24:00"
        queda en 23:59:59 (TIME no llega a 24:00). Una que no se entiende queda en NULL y se cuenta.
      - Fechas en ceros de MySQL (0000-00-00): NULL.
      - Por omision no se copian las versiones de DigLab publicadas (actualizaciones, sus trozos y las
        ordenes de los equipos): son instaladores de DigLab 1.x para MySQL, que no sirven con SQL Server.

    Si una tabla de SQL Server ya tiene filas, no se toca (salvo con -Vaciar, que antes la vacia).
    La excepcion es configuracion, que se junta: las claves que ya estan en SQL Server (consulta_usuario
    y consulta_clave, si ya se pusieron) se respetan y las demas se copian.
    La contrasena de MySQL se pide en pantalla (no va en la linea de comandos ni en ningun archivo).

.PARAMETER MySql
    La cadena de la base de antes SIN contrasena, p. ej.
    'Server=sql.teschi.edu.mx;Port=3306;Database=teschi_otru;User Id=teschi_otru'.
.PARAMETER SqlServer
    La cadena de la base nueva, p. ej. 'Server=SERVIDOR;Database=teschi_otru;Integrated Security=true'.
    Una cuenta que pueda escribir en todas las tablas y apagar/encender sus llaves (db_owner).
.PARAMETER BinDigLab
    Una carpeta con MySql.Data.dll y sus dependencias: la de un equipo con DigLab 1.4 instalado
    (C:\Program Files\DigLab o donde se haya instalado).

.EXAMPLE
    .\copiar_datos.ps1 -MySql 'Server=sql.teschi.edu.mx;Port=3306;Database=teschi_otru;User Id=teschi_otru' `
        -SqlServer 'Server=SERVIDOR;Database=teschi_otru;Integrated Security=true' -BinDigLab 'C:\Program Files\DigLab' -PedirContrasenaMySql
#>
param(
    [Parameter(Mandatory)] [string]$MySql,
    [Parameter(Mandatory)] [string]$SqlServer,
    [Parameter(Mandatory)] [string]$BinDigLab,
    [switch]$PedirContrasenaMySql,
    [switch]$Vaciar,
    [string[]]$Omitir = @('actualizaciones', 'actualizaciones_trozos', 'ordenes_equipos')
)
$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture
if (-not ('ResolvedorCopia' -as [type])) {
    Add-Type -TypeDefinition @"
using System; using System.IO; using System.Reflection;
public static class ResolvedorCopia {
    private static string carpeta;
    public static void Activar(string c) {
        carpeta = c;
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e) {
            string ruta = Path.Combine(carpeta, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(ruta) ? Assembly.LoadFrom(ruta) : null;
        };
    }
}
"@
}
[ResolvedorCopia]::Activar($BinDigLab)
$null = [Reflection.Assembly]::LoadFrom((Join-Path $BinDigLab 'MySql.Data.dll'))
Add-Type -AssemblyName System.Data

$cadenaMy = $MySql + ';TreatTinyAsBoolean=false;ConvertZeroDateTime=true;AllowZeroDateTime=false;AllowPublicKeyRetrieval=true;Default Command Timeout=600'
if ($PedirContrasenaMySql) {
    $segura = Read-Host 'Contrasena de MySQL' -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($segura)
    try { $cadenaMy += ';Password=' + [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}

# Una hora en texto ("9:30", "09:30:00", "24:00") como TimeSpan de TIME; $null si no se entiende.
function Hora([string]$texto) {
    $t = $texto.Trim()
    if ($t.Length -eq 0) { return $null }
    $h = [TimeSpan]::Zero
    if ([TimeSpan]::TryParse($t, $inv, [ref]$h)) {
        if ($h -ge [TimeSpan]::FromDays(1)) { $script:avisos['horas de 24:00 o mas que quedaron en 23:59:59']++; return [TimeSpan]'23:59:59' }
        if ($h -lt [TimeSpan]::Zero) { return $null }
        return $h
    }
    $d = [datetime]::MinValue
    if ([datetime]::TryParse($t, $inv, [Globalization.DateTimeStyles]::None, [ref]$d)) { return $d.TimeOfDay }
    return $null
}

$my = New-Object MySql.Data.MySqlClient.MySqlConnection($cadenaMy)
$sq = New-Object System.Data.SqlClient.SqlConnection($SqlServer)
$my.Open(); $sq.Open()
$script:avisos = @{}
try {
    $tablas = New-Object System.Collections.Generic.List[string]
    $c = $sq.CreateCommand(); $c.CommandTimeout = 600
    $c.CommandText = "SELECT name FROM sys.tables WHERE is_ms_shipped = 0 ORDER BY name"
    $r = $c.ExecuteReader(); while ($r.Read()) { $tablas.Add($r.GetString(0)) }; $r.Close()

    $deMySql = New-Object System.Collections.Generic.List[string]
    $m = $my.CreateCommand(); $m.CommandText = 'SHOW TABLES'
    $r = $m.ExecuteReader(); while ($r.Read()) { $deMySql.Add($r.GetString(0)) }; $r.Close()
    $sinCopiar = @($deMySql | Where-Object { $tablas -notcontains $_ })
    if ($sinCopiar.Count -gt 0) { "Tablas de la base de antes que no se copian (DigLab ya no las usa): " + ($sinCopiar -join ', ') }

    $c.CommandText = "EXEC sp_MSforeachtable 'ALTER TABLE ? NOCHECK CONSTRAINT ALL'"; $null = $c.ExecuteNonQuery()
    $total = 0
    foreach ($t in $tablas) {
        if ($Omitir -contains $t) { "  $t : no se copia (-Omitir)"; continue }
        if ($deMySql -notcontains $t) { "  $t : no esta en la base de antes, queda vacia"; continue }
        # configuracion se junta (aun con -Vaciar): las claves que ya estan en SQL Server, como las de la
        # cuenta de solo consulta del paso 2, se respetan; las demas (modo de los codigos, SIIA, correo...)
        # vienen de la base de antes.
        $yaEstan = $null; $respetadas = @()
        if ($t -eq 'configuracion') {
            $yaEstan = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
            $c.CommandText = 'SELECT clave FROM dbo.configuracion'
            $r = $c.ExecuteReader(); while ($r.Read()) { $null = $yaEstan.Add($r.GetString(0)) }; $r.Close()
        } else {
            $c.CommandText = "SELECT COUNT(*) FROM dbo.[$t]"
            $ya = [int]$c.ExecuteScalar()
            if ($ya -gt 0) {
                if (-not $Vaciar) { "  $t : ya tiene $ya filas en SQL Server, se deja"; continue }
                $c.CommandText = "DELETE FROM dbo.[$t]"; $null = $c.ExecuteNonQuery()
            }
        }

        # Las columnas y tipos de SQL Server mandan.
        $c.CommandText = "SELECT TOP 0 * FROM dbo.[$t]"
        $destino = New-Object System.Data.DataTable
        $r = $c.ExecuteReader(); $destino.Load($r); $r.Close()
        $nulas = @{}
        $c.CommandText = "SELECT name, is_nullable FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.$t')"
        $r = $c.ExecuteReader(); while ($r.Read()) { $nulas[$r.GetString(0)] = $r.GetBoolean(1) }; $r.Close()

        $m = $my.CreateCommand(); $m.CommandTimeout = 600; $m.CommandText = "SELECT * FROM ``$t``"
        $lector = $m.ExecuteReader()
        $nombres = @(); for ($i = 0; $i -lt $lector.FieldCount; $i++) { $nombres += $lector.GetName($i) }
        $sobran = @($nombres | Where-Object { -not $destino.Columns.Contains($_) })
        if ($sobran.Count -gt 0) { "  $t : columnas de la base de antes que no se copian: " + ($sobran -join ', ') }
        $fila = 0
        while ($lector.Read()) {
            $fila++
            if ($yaEstan) {
                $clave = [string]$lector.GetValue([Array]::IndexOf($nombres, 'clave'))
                if ($yaEstan.Contains($clave)) { $respetadas += $clave; continue }
            }
            $nueva = $destino.NewRow()
            foreach ($col in $destino.Columns) {
                $idx = [Array]::IndexOf($nombres, $col.ColumnName)
                if ($idx -lt 0) { continue }
                $v = $lector.GetValue($idx)
                if ($v -is [DBNull] -or $null -eq $v) { $nueva[$col] = [DBNull]::Value; continue }
                try {
                    if ($col.DataType -eq [TimeSpan]) {
                        if ($v -is [TimeSpan]) { $h = $v } else { $h = Hora ([string]$v) }
                        if ($null -eq $h) { $script:avisos["$t.$($col.ColumnName): horas que no se entienden (NULL)"]++; $nueva[$col] = [DBNull]::Value }
                        else { $nueva[$col] = $h }
                        continue
                    }
                    if ($col.DataType -eq [DateTime] -and $v -is [DateTime] -and $v -eq [DateTime]::MinValue -and $nulas[$col.ColumnName]) { $nueva[$col] = [DBNull]::Value; continue }
                    if ($col.DataType -eq [byte[]]) { $nueva[$col] = [byte[]]$v; continue }
                    if ($col.DataType -eq [string] -and $v -isnot [string]) { $nueva[$col] = [Convert]::ToString($v, $inv); continue }
                    $nueva[$col] = [Convert]::ChangeType($v, $col.DataType, $inv)
                } catch {
                    throw "No se pudo pasar $t.$($col.ColumnName) (fila $fila, de $($v.GetType().Name) a $($col.DataType.Name)): $($_.Exception.Message)"
                }
            }
            $destino.Rows.Add($nueva)
        }
        $lector.Close()

        $bulk = New-Object System.Data.SqlClient.SqlBulkCopy($sq, ([System.Data.SqlClient.SqlBulkCopyOptions]::KeepIdentity -bor [System.Data.SqlClient.SqlBulkCopyOptions]::KeepNulls), $null)
        $bulk.DestinationTableName = "dbo.[$t]"
        $bulk.BulkCopyTimeout = 600
        foreach ($col in $destino.Columns) { $null = $bulk.ColumnMappings.Add($col.ColumnName, $col.ColumnName) }
        $bulk.WriteToServer($destino)
        "  $t : $($destino.Rows.Count) filas" + $(if ($respetadas.Count) { " (se respetan las que ya estaban en SQL Server: $($respetadas -join ', '))" } else { '' })
        $total += $destino.Rows.Count
    }

    # De vuelta las llaves, revisando lo copiado.
    $problemas = 0
    foreach ($t in $tablas) {
        $c.CommandText = "ALTER TABLE dbo.[$t] WITH CHECK CHECK CONSTRAINT ALL"
        try { $null = $c.ExecuteNonQuery() } catch { "  LLAVE QUE NO CUADRA en ${t}: $($_.Exception.GetBaseException().Message)"; $problemas++ }
    }
    foreach ($k in $script:avisos.Keys) { "  AVISO: $k : $($script:avisos[$k])" }
    "Copiadas $total filas; llaves con problemas: $problemas"
} finally { $my.Close(); $sq.Close() }
