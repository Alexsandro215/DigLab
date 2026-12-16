<#
.SYNOPSIS
    Prueba los cambios de horario de la 1.4.3 contra una base de DESARROLLO
    (MySQL 8 o MariaDB 5.5): cancelar en otros laboratorios lo que choca, la
    regla de los grupos (opcion A) y mover, alargar o acortar una clase un dia.

.DESCRIPTION
    Carga DigLab.exe por reflexion y recorre HorariosDatos:
      - AplicarExcepcion con cancelarEnOtros: sin el, lo de la misma persona
        docente en otro laboratorio sigue sin dejar; con el, se cancela alla solo
        ese dia (entera, o solo lo que se cruza), tambien lo del mismo grupo y
        las sesiones extra; si una extra ya tiene bitacoras, no se toca nada;
      - CrucesEnOtrosLaboratorios (lo que avisa la pantalla antes) dice lo mismo
        que despues se cancela;
      - la opcion A: con una cuenta de un grupo, lo de un laboratorio de otro
        grupo no se cancela, ni un dia ni todas las semanas, y no queda nada a
        medias; la cuenta master si puede, tambien dentro de un grupo;
      - MoverUnDia: otra hora, otro dia, alargar y acortar; que el resto de las
        semanas no cambie; el dia de origen que no es el suyo, otro laboratorio,
        una fecha que ya paso, y una clase que ya tiene bitacoras (solo se puede
        alargar o acortar);
      - con la clase en curso (solo si el servidor esta entre las 04:00 y las
        19:00): alargarla con bitacoras ya registradas deja una sola asistencia
        por estudiante, deja entrar a quien falta con el mismo codigo, y despues
        no sale en Faltas ni en Alertas como si no se hubiera dado;
      - ponerle otra clase encima avisa cuantas bitacoras tiene, en el mismo
        laboratorio y en otro, tambien si antes se alargo o se recorto (1.4.4).

    Todo lo que crea va en laboratorios, docentes, grupos y clases propios
    ('PRUEBA UD ...', 'TSTUD...') y se BORRA al terminar. Necesita db/20, db/21,
    db/25 y db/31. MODIFICA la base: nunca contra la de la escuela.

.EXAMPLE
    .\probar_cambios_de_un_dia.ps1 -CadenaConexion 'Database=diglab_local;Server=127.0.0.1;Port=3307;User Id=root;Password=' -Exe C:\prueba\DigLab.exe
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$CadenaConexion,

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',

    # Otro DigLab.exe; por defecto, el de DigLab\bin\<Configuration>.
    [string]$Exe
)

$ErrorActionPreference = 'Stop'
if ($CadenaConexion -match 'teschi\.edu\.mx') { throw 'Esta prueba escribe en la base: nunca contra la de la escuela.' }
if (-not $Exe) { $Exe = Join-Path $PSScriptRoot "..\DigLab\bin\$Configuration\DigLab.exe" }
$Exe = (Resolve-Path $Exe).Path
$script:carpeta = Split-Path $Exe

$env:DIGLAB_CONNECTION_STRING = $CadenaConexion
$env:DIGLAB_CARPETA_DATOS = Join-Path $env:TEMP ('diglab_probar_un_dia_' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force $env:DIGLAB_CARPETA_DATOS | Out-Null

[AppDomain]::CurrentDomain.add_AssemblyResolve({
    param($origen, $pedido)
    $ruta = Join-Path $script:carpeta ((New-Object Reflection.AssemblyName($pedido.Name)).Name + '.dll')
    if (Test-Path $ruta) { return [Reflection.Assembly]::LoadFrom($ruta) }
    return $null
})
$app = [Reflection.Assembly]::LoadFrom($Exe)
$null = [Reflection.Assembly]::LoadFrom((Join-Path $script:carpeta 'MySql.Data.dll'))
$bf = [Reflection.BindingFlags]'Public,NonPublic,Instance,Static'
function T([string]$n) { $app.GetType($n, $true) }
$tH = T 'DigLab.conexion.HorariosDatos'
$tUsuario = T 'DigLab.conexion.Datos_User'
$tAlcance = T 'DigLab.Infraestructura.AlcanceDeSesion'
$tAsistencia = T 'DigLab.conexion.AsistenciaDatos'
$h = [Activator]::CreateInstance($tH, $true)
$asistencia = [Activator]::CreateInstance($tAsistencia, $true)

$script:total = 0
$script:malos = 0
function Ver([string]$que, [bool]$bien, [string]$detalle = '') {
    $script:total++
    if (-not $bien) { $script:malos++ }
    $texto = $(if ($bien) { '[OK ] ' } else { '[FALLO] ' }) + $que + $(if ($detalle) { ' (' + $detalle + ')' } else { '' })
    Write-Host $texto -ForegroundColor $(if ($bien) { 'Gray' } else { 'Red' })
}

function Sql([string]$texto) {
    $c = New-Object MySql.Data.MySqlClient.MySqlConnection($CadenaConexion)
    $c.Open()
    try {
        $z = $c.CreateCommand(); $z.CommandText = "SET time_zone = '-06:00'"; $null = $z.ExecuteNonQuery()
        $cmd = $c.CreateCommand(); $cmd.CommandText = $texto
        $t = New-Object System.Data.DataTable
        $r = $cmd.ExecuteReader(); $t.Load($r); $r.Close()
        return ,$t
    } finally { $c.Close() }
}
function Uno([string]$texto) {
    $t = Sql $texto
    if ($t.Rows.Count -eq 0 -or $t.Rows[0][0] -is [DBNull]) { return $null }
    return $t.Rows[0][0]
}
function Insertar([string]$texto) { [int](Uno "$texto; SELECT LAST_INSERT_ID()") }

function Desnudos([object[]]$valores) {
    $limpios = New-Object 'object[]' $valores.Count
    for ($i = 0; $i -lt $valores.Count; $i++) {
        $v = $valores[$i]
        if ($null -ne $v) { $v = $v.psobject.BaseObject }
        $limpios[$i] = $v
    }
    return ,$limpios
}
$nDate = [Nullable[DateTime]]; $nInt = [Nullable[int]]; $ts = [TimeSpan]
function Llamar([string]$metodo, [Type[]]$tipos, [object[]]$argumentos) {
    $m = $tH.GetMethod($metodo, $tipos)
    if ($m -eq $null) { throw "No encuentro HorariosDatos.$metodo" }
    try { return @{ Ok = $true; Valor = $m.Invoke($script:h, (Desnudos $argumentos)) } }
    catch {
        $e = $_.Exception
        while (($e -is [Management.Automation.MethodInvocationException] -or $e -is [Reflection.TargetInvocationException]) -and $e.InnerException) { $e = $e.InnerException }
        return @{ Ok = $false; Error = $e }
    }
}
function Bien([string]$que, $r) {
    Ver $que $r.Ok $(if (-not $r.Ok) { $r.Error.GetType().Name + ': ' + $r.Error.Message } else { '' })
    return $r.Ok
}
# Tiene que negarse con ese texto, y sin dejar nada a medias en la base.
function Falla([string]$que, $r, [string]$patron, [string]$antes) {
    if ($r.Ok) { Ver $que $false 'no fallo'; return }
    Ver $que ($r.Error.GetType().Name -eq 'InvalidOperationException' -and $r.Error.Message -match $patron) ($r.Error.GetType().Name + ': ' + $r.Error.Message)
    if ($antes) { Ver '... y no cambio nada' ((Foto) -eq $antes) }
}

function Extra([int]$lab, [DateTime]$fecha, [string]$ini, [string]$fin, [object]$clase, [bool]$enOtros) {
    Llamar 'AplicarExcepcion' @([int], [DateTime], $ts, $ts, $nInt, [string], [int], [bool]) @($lab, $fecha, [TimeSpan]$ini, [TimeSpan]$fin, $clase, 'PRUEBA UD', 0, $enOtros)
}
function Cruces([int]$lab, [DateTime]$fecha, [string]$ini, [string]$fin, [int]$clase) {
    Llamar 'CrucesEnOtrosLaboratorios' @([int], [DateTime], $ts, $ts, [int]) @($lab, $fecha, [TimeSpan]$ini, [TimeSpan]$fin, $clase)
}
function Ocupado([int]$lab, [DateTime]$fecha, [string]$ini, [string]$fin) {
    $r = Llamar 'OcupadoEseDia' @([int], [DateTime], $ts, $ts, [int]) @($lab, $fecha, [TimeSpan]$ini, [TimeSpan]$fin, 0)
    if ($r.Ok) { return (@($r.Valor) -join ' / ') } else { return 'ERROR: ' + $r.Error.Message }
}
# Lo registrado en la sesion de una franja, como lo lee el resumen del cambio de un dia: "2 y 0".
function Registrado([int]$lab, [int]$franja, [DateTime]$fecha) {
    $r = Llamar 'ObtenerRegistrosDeFranjas' @([DateTime], [DateTime], [int]) @($fecha.AddDays(-3), $fecha.AddDays(3), $lab)
    if (-not $r.Ok) { return 'ERROR: ' + $r.Error.Message }
    return (@($r.Valor | Where-Object { $_.FranjaId -eq $franja -and $_.Fecha -eq $fecha } | ForEach-Object { "$($_.Bitacoras) y $($_.Dadas)" }) -join ' / ')
}
function Mover([int]$lab, [int]$franja, [DateTime]$de, [DateTime]$a, [string]$ini, [string]$fin, [bool]$enOtros = $false) {
    Llamar 'MoverUnDia' @([int], [int], [DateTime], [DateTime], $ts, $ts, [int], [bool]) @($lab, $franja, $de, $a, [TimeSpan]$ini, [TimeSpan]$fin, 0, $enOtros)
}

function Limpiar() {
    $clases = "SELECT idclases FROM clases WHERE codigo LIKE 'TSTUD%'"
    $labs = "SELECT idlaboratorios FROM laboratorios WHERE nombre_laboratorio LIKE 'PRUEBA UD %'"
    $null = Sql "DELETE rb FROM registros_bitacoras rb JOIN codigos_accesos ca ON ca.idcodigos_accesos = rb.fk_codigo_accesos WHERE ca.laboratorios_idlaboratorios IN ($labs)"
    $null = Sql "DELETE ad FROM asistencias_dadas ad JOIN codigos_accesos ca ON ca.idcodigos_accesos = ad.fk_codigo_accesos WHERE ca.laboratorios_idlaboratorios IN ($labs)"
    $null = Sql "DELETE FROM codigos_accesos WHERE laboratorios_idlaboratorios IN ($labs)"
    $null = Sql "DELETE FROM horas_por_asignar WHERE clases_idclases IN ($clases)"
    $null = Sql "DELETE FROM historial_cambios WHERE laboratorio_id IN ($labs) OR (tabla = 'horas_por_asignar' AND descripcion LIKE '%PRUEBA UD%')"
    $null = Sql "DELETE FROM horario_excepciones WHERE horarios_idhorarios IN (SELECT idhorarios FROM horarios WHERE clases_idclases IN ($clases)) OR clases_idclases IN ($clases)"
    $null = Sql "DELETE FROM horarios WHERE clases_idclases IN ($clases)"
    $null = Sql "DELETE FROM clases WHERE codigo LIKE 'TSTUD%'"
    $null = Sql "DELETE FROM laboratorios_grupo WHERE laboratorios_idlaboratorios IN ($labs)"
    $null = Sql "DELETE FROM laboratorios WHERE nombre_laboratorio LIKE 'PRUEBA UD %'"
    $null = Sql "DELETE FROM usuarios_grupo WHERE usuarios_idusuarios IN (SELECT idusuarios FROM usuarios WHERE numero_identificador LIKE 'TSTUD%')"
    $null = Sql "DELETE FROM grupos_laboratorios WHERE nombre LIKE 'PRUEBA UD %'"
    $null = Sql "DELETE FROM usuarios WHERE numero_identificador LIKE 'TSTUD%'"
    $null = Sql "DELETE FROM grupos WHERE nombre_grupo LIKE 'TSTUD%'"
}

# Todo lo que las pruebas pueden cambiar, en un texto: igual antes y despues = no cambio nada.
function Foto() {
    $propias = "SELECT idclases FROM clases WHERE codigo LIKE 'TSTUD%'"
    $f = Sql "SELECT CONCAT_WS('|', idhorarios, clases_idclases, laboratorios_idlaboratorios, dia_semana, hora_inicio, hora_fin, IFNULL(vigente_desde, '-'), IFNULL(vigente_hasta, '-')) FROM horarios WHERE clases_idclases IN ($propias) ORDER BY idhorarios"
    $x = Sql ("SELECT CONCAT_WS('|', idhorario_excepciones, tipo, fecha, IFNULL(horarios_idhorarios, '-'), IFNULL(clases_idclases, '-'), IFNULL(laboratorios_idlaboratorios, '-'), IFNULL(hora_inicio, '-'), IFNULL(hora_fin, '-')) " +
        "FROM horario_excepciones WHERE clases_idclases IN ($propias) OR horarios_idhorarios IN (SELECT idhorarios FROM horarios WHERE clases_idclases IN ($propias)) ORDER BY idhorario_excepciones")
    $p = Uno "SELECT COUNT(*) FROM horas_por_asignar WHERE clases_idclases IN ($propias)"
    $hc = Uno 'SELECT IFNULL(MAX(idhistorial_cambios), 0) FROM historial_cambios'
    return ((@($f.Rows | ForEach-Object { "$($_[0])" }) + @($x.Rows | ForEach-Object { "$($_[0])" }) + "p=$p" + "h=$hc") -join "`n")
}
# Lo que de verdad se da de una clase ese dia: "PRUEBA UD 1 08:00-10:00; ..." (franjas sin cancelar y extras).
function SeDa([int]$clase, [DateTime]$fecha) {
    $d = $fecha.ToString('yyyy-MM-dd')
    $t = Sql ("SELECT l.nombre_laboratorio AS l, TIME_FORMAT(h.hora_inicio, '%H:%i') AS a, TIME_FORMAT(h.hora_fin, '%H:%i') AS b FROM horarios h JOIN laboratorios l ON l.idlaboratorios = h.laboratorios_idlaboratorios " +
        "WHERE h.clases_idclases = $clase AND h.dia_semana = WEEKDAY('$d') + 1 AND NOT EXISTS (SELECT 1 FROM horario_excepciones y WHERE y.tipo = 'cancelada' AND y.horarios_idhorarios = h.idhorarios AND y.fecha = '$d') " +
        "UNION ALL SELECT l.nombre_laboratorio, TIME_FORMAT(x.hora_inicio, '%H:%i'), TIME_FORMAT(x.hora_fin, '%H:%i') FROM horario_excepciones x JOIN laboratorios l ON l.idlaboratorios = x.laboratorios_idlaboratorios " +
        "WHERE x.tipo = 'extra' AND x.clases_idclases = $clase AND x.fecha = '$d' ORDER BY a, l")
    return (@($t.Rows | ForEach-Object { "$($_[0]) $($_[1])-$($_[2])" }) -join '; ')
}
# Sin excepciones ni historial de lo anterior: cada bloque empieza con el horario limpio.
function Empezar([string]$titulo) {
    Write-Host "`n== $titulo ==" -ForegroundColor Cyan
    $propias = "SELECT idclases FROM clases WHERE codigo LIKE 'TSTUD%'"
    $null = Sql "DELETE rb FROM registros_bitacoras rb JOIN codigos_accesos ca ON ca.idcodigos_accesos = rb.fk_codigo_accesos WHERE ca.laboratorios_idlaboratorios IN ($lab1, $lab2, $lab3)"
    $null = Sql "DELETE ad FROM asistencias_dadas ad JOIN codigos_accesos ca ON ca.idcodigos_accesos = ad.fk_codigo_accesos WHERE ca.laboratorios_idlaboratorios IN ($lab1, $lab2, $lab3)"
    $null = Sql "DELETE FROM codigos_accesos WHERE laboratorios_idlaboratorios IN ($lab1, $lab2, $lab3)"
    $null = Sql "DELETE FROM horario_excepciones WHERE clases_idclases IN ($propias) OR horarios_idhorarios IN (SELECT idhorarios FROM horarios WHERE clases_idclases IN ($propias))"
    $null = Sql "DELETE FROM horarios WHERE clases_idclases IN ($propias)"
    $null = Sql "DELETE FROM horas_por_asignar WHERE clases_idclases IN ($propias)"
}
function Franja([int]$clase, [int]$lab, [int]$dia, [string]$ini, [string]$fin) {
    Insertar "INSERT INTO horarios (clases_idclases, laboratorios_idlaboratorios, dia_semana, hora_inicio, hora_fin) VALUES ($clase, $lab, $dia, '$ini', '$fin')"
}
# Una sesion (de una franja o de una extra) con tantas bitacoras de los estudiantes de prueba.
function Sesion([int]$clase, [int]$lab, [DateTime]$fecha, [string]$ini, [string]$fin, [object]$franja, [object]$excepcion, [int[]]$alumnos) {
    $c = (Sql "SELECT codigo, usuarios_idusuarios AS d, grupos_idgrupos AS g, materias_id_materia AS m FROM clases WHERE idclases = $clase").Rows[0]
    $id = Insertar ("INSERT INTO codigos_accesos (codigo, hora_registro, fecha, hora_entrada, hora_salida, materias_id_materia, grupos_idgrupos, laboratorios_idlaboratorios, usuarios_idusuarios, horarios_idhorarios, horario_excepciones_id) " +
        "VALUES ('$($c['codigo'])', NOW(), '$($fecha.ToString('yyyy-MM-dd'))', '$ini', '$fin', $($c['m']), $($c['g']), $lab, $($c['d']), $(if ($franja) { $franja } else { 'NULL' }), $(if ($excepcion) { $excepcion } else { 'NULL' }))")
    foreach ($a in $alumnos) { $null = Sql "INSERT INTO registros_bitacoras (fk_codigo_accesos, fk_usuario, numero_computadora, registrado_en) VALUES ($id, $a, 'PC-01', NOW())" }
    return $id
}
function ComoMaster() { $tAlcance.GetMethod('Cargar').Invoke($null, [object[]]@('TSTUD_MASTER')) | Out-Null }
function ComoDelGrupo() { $tAlcance.GetMethod('Cargar').Invoke($null, [object[]]@('TSTUD_ADMIN')) | Out-Null }

Limpiar
$mastersAntes = Uno "SELECT valor FROM configuracion WHERE clave = 'cuentas_master'"
$conFechaAntes = Uno "SELECT valor FROM configuracion WHERE clave = 'franjas_con_fecha'"
try {
    function Cuenta([string]$numero, [int]$tipo) { Insertar "INSERT INTO usuarios (numero_identificador, nombre, apellido_paterno, apellido_materno, password, fk_tipo_usuario) VALUES ('$numero', 'Prueba', '$numero', '', 'x', $tipo)" }
    $master = Cuenta 'TSTUD_MASTER' 3; $adminGrupo = Cuenta 'TSTUD_ADMIN' 3
    $d1 = Cuenta 'TSTUD_D1' 2; $d2 = Cuenta 'TSTUD_D2' 2; $d3 = Cuenta 'TSTUD_D3' 2
    $al1 = Cuenta 'TSTUD_A1' 1; $al2 = Cuenta 'TSTUD_A2' 1; $al3 = Cuenta 'TSTUD_A3' 1
    $g1, $g2, $g3 = 1..3 | ForEach-Object { Insertar "INSERT INTO grupos (nombre_grupo) VALUES ('TSTUD G$_')" }
    $lab1, $lab2, $lab3 = 1..3 | ForEach-Object { Insertar "INSERT INTO laboratorios (nombre_laboratorio) VALUES ('PRUEBA UD $_')" }
    $suyo = Insertar "INSERT INTO grupos_laboratorios (nombre, creado_en) VALUES ('PRUEBA UD Propio', NOW())"
    $ajeno = Insertar "INSERT INTO grupos_laboratorios (nombre, creado_en) VALUES ('PRUEBA UD Ajeno', NOW())"
    $null = Sql "INSERT INTO laboratorios_grupo (laboratorios_idlaboratorios, grupos_idgrupos) VALUES ($lab1, $suyo), ($lab2, $suyo), ($lab3, $ajeno)"
    $null = Sql "INSERT INTO usuarios_grupo (usuarios_idusuarios, grupos_idgrupos) VALUES ($adminGrupo, $suyo)"
    $null = Sql "DELETE FROM configuracion WHERE clave IN ('cuentas_master', 'franjas_con_fecha')"
    $null = Sql "INSERT INTO configuracion (clave, valor) VALUES ('cuentas_master', '$master'), ('franjas_con_fecha', '1')"
    $materia = [int](Uno 'SELECT MIN(id_materia) FROM materias')
    function Clase([string]$codigo, [int]$docente, [int]$grupo) {
        Insertar ("INSERT INTO clases (usuarios_idusuarios, grupos_idgrupos, materias_id_materia, codigo, vigente_desde, vigente_hasta, activa, creada_en) " +
            "VALUES ($docente, $grupo, $materia, '$codigo', CURDATE() - INTERVAL 60 DAY, CURDATE() + INTERVAL 120 DAY, 1, NOW())")
    }
    $cA = Clase 'TSTUD_A' $d1 $g1   # la que entra o se mueve
    $cB = Clase 'TSTUD_B' $d1 $g2   # la misma persona docente que A
    $cC = Clase 'TSTUD_C' $d2 $g1   # el mismo grupo que A
    $cD = Clase 'TSTUD_D' $d3 $g3   # nada en comun con A
    $tUsuario.GetMethod('SetUser').Invoke($null, [object[]]@('TSTUD_MASTER')) | Out-Null
    $tUsuario.GetProperty('TipoUsuario', $bf).SetValue($null, 3)
    ComoMaster
    $ahora = [DateTime](Uno 'SELECT NOW()'); $hoy = $ahora.Date
    $lunes = $hoy.AddDays(7 - (([int]$hoy.DayOfWeek + 6) % 7))   # el lunes de la semana que viene
    $martes = $lunes.AddDays(1)
    Write-Host "Servidor: $($ahora.ToString('yyyy-MM-dd HH:mm')); laboratorios $lab1 y $lab2 (grupo propio) y $lab3 (otro grupo); clases A=$cA B=$cB C=$cC D=$cD"

    Empezar 'Sesion extra: la misma persona docente en otro laboratorio'
    $fb = Franja $cB $lab2 1 '08:00' '10:00'
    $antes = Foto
    Falla 'sin cancelar en otros, no deja (choque)' (Extra $lab1 $lunes '08:00' '10:00' $cA $false) 'misma persona docente' $antes
    $r = Cruces $lab1 $lunes '08:00' '10:00' $cA
    if (Bien 'CrucesEnOtrosLaboratorios lo avisa antes' $r) { Ver "... '$(@($r.Valor) -join ' / ')'" (@($r.Valor).Count -eq 1 -and @($r.Valor)[0] -match '^PRUEBA UD 2: TSTUD_B .*08:00-10:00\)$') }
    Ver '... y preguntar no cambia nada' ((Foto) -eq $antes)
    $r = Extra $lab1 $lunes '08:00' '10:00' $cA $true
    if (Bien 'con cancelar en otros, entra' $r) { Ver '... una cancelada' ($r.Valor.Canceladas -eq 1 -and $r.Valor.ExtraCreada) (@($r.Valor.Lineas) -join ' / ') }
    Ver '... A se da en el 1 y B no se da ese dia' ((SeDa $cA $lunes) -eq 'PRUEBA UD 1 08:00-10:00' -and (SeDa $cB $lunes) -eq '') "A: $(SeDa $cA $lunes) / B: $(SeDa $cB $lunes)"
    Ver '... la semana siguiente B sigue igual y A no' ((SeDa $cB $lunes.AddDays(7)) -eq 'PRUEBA UD 2 08:00-10:00' -and (SeDa $cA $lunes.AddDays(7)) -eq '')
    Ver '... la cancelacion queda en el historial de SU laboratorio' ([int](Uno "SELECT COUNT(*) FROM historial_cambios WHERE tipo = 'cancelacion' AND laboratorio_id = $lab2") -eq 1)

    Empezar 'Solo lo que se cruza, el mismo grupo y lo que no tiene que ver'
    $fb = Franja $cB $lab2 1 '08:00' '12:00'
    $fc = Franja $cC $lab2 1 '13:00' '15:00'
    $fd = Franja $cD $lab2 1 '15:00' '17:00'
    $r = Extra $lab1 $lunes '09:00' '10:00' $cA $true
    if (Bien 'A de 09:00 a 10:00, con B de 08:00 a 12:00 en el otro' $r) { Ver '... una recortada, ninguna cancelada' ($r.Valor.Recortadas -eq 1 -and $r.Valor.Canceladas -eq 0) (@($r.Valor.Lineas) -join ' / ') }
    Ver '... B se queda en su laboratorio con lo de antes y lo de despues' ((SeDa $cB $lunes) -eq 'PRUEBA UD 2 08:00-09:00; PRUEBA UD 2 10:00-12:00') (SeDa $cB $lunes)
    $r = Extra $lab1 $lunes '13:00' '17:00' $cA $true
    Bien 'A de 13:00 a 17:00, con C (mismo grupo) y D (nada en comun) en el otro' $r | Out-Null
    Ver '... C se cancela y D se queda' ((SeDa $cC $lunes) -eq '' -and (SeDa $cD $lunes) -eq 'PRUEBA UD 2 15:00-17:00') "C: $(SeDa $cC $lunes) / D: $(SeDa $cD $lunes)"

    Empezar 'Una sesion extra en el otro laboratorio'
    $null = Extra $lab2 $lunes '08:00' '10:00' $cB $false
    $x = [int](Uno "SELECT idhorario_excepciones FROM horario_excepciones WHERE clases_idclases = $cB")
    $s = Sesion $cB $lab2 $lunes '08:00' '10:00' $null $x @($al1)
    $antes = Foto
    Falla 'con bitacoras, no se toca' (Extra $lab1 $lunes '08:00' '10:00' $cA $true) 'ya tiene bit.coras.*no se puede recortar' $antes
    $null = Sql "DELETE FROM registros_bitacoras WHERE fk_codigo_accesos = $s"
    Bien 'sin bitacoras, se quita' (Extra $lab1 $lunes '08:00' '10:00' $cA $true) | Out-Null
    Ver '... y A entra' ((SeDa $cB $lunes) -eq '' -and (SeDa $cA $lunes) -eq 'PRUEBA UD 1 08:00-10:00')

    Empezar 'Opcion A: el laboratorio de otro grupo'
    $fb = Franja $cB $lab3 1 '08:00' '10:00'
    $antes = Foto
    $tUsuario.GetMethod('SetUser').Invoke($null, [object[]]@('TSTUD_ADMIN')) | Out-Null
    ComoDelGrupo
    $aviso = 'en PRUEBA UD 3, del grupo .PRUEBA UD Ajeno.\. Desde aqu. no se puede cancelar'
    Falla 'la pantalla lo dice antes (CrucesEnOtrosLaboratorios)' (Cruces $lab1 $lunes '08:00' '10:00' $cA) $aviso $antes
    Falla 'un dia: no se cancela' (Extra $lab1 $lunes '08:00' '10:00' $cA $true) $aviso $antes
    $plan = Llamar 'PlanDeReemplazo' @($nInt, [int], [int], [int], $ts, $ts, $nDate) @($null, $cA, $lab1, 1, [TimeSpan]'08:00', [TimeSpan]'10:00', $lunes)
    Ver 'todas las semanas: la vista previa lo dice' ($plan.Ok -and "$($plan.Valor.Bloqueo)" -match $aviso) "$($plan.Valor.Bloqueo)"
    Falla 'todas las semanas: no se quita' (Llamar 'PonerClaseReemplazando' @([int], [int], [int], $ts, $ts, $nDate) @($cA, $lab1, 1, [TimeSpan]'08:00', [TimeSpan]'10:00', $lunes)) $aviso $antes
    $fa = Franja $cA $lab1 1 '12:00' '14:00'
    $antes = Foto
    Falla 'mover un dia encima de lo ajeno: tampoco' (Mover $lab1 $fa $lunes $lunes '08:00' '10:00' $true) $aviso $antes
    # En los laboratorios de su grupo, si.
    $fc = Franja $cC $lab2 1 '16:00' '18:00'
    Bien 'en otro laboratorio de SU grupo si se cancela' (Extra $lab1 $lunes '16:00' '18:00' $cA $true) | Out-Null
    Ver '... C no se da ese dia' ((SeDa $cC $lunes) -eq '')
    # El master, tambien dentro de un grupo.
    $tUsuario.GetMethod('SetUser').Invoke($null, [object[]]@('TSTUD_MASTER')) | Out-Null
    ComoMaster
    $tAlcance.GetMethod('EntrarAlGrupo').Invoke($null, [object[]]@($suyo, 'PRUEBA UD Propio', [int[]]@($lab1, $lab2))) | Out-Null
    Ver 'el master dentro del grupo no ve el laboratorio ajeno...' (-not $tAlcance.GetMethod('Ve').Invoke($null, [object[]]@($lab3)))
    Bien '... pero si puede cancelar ahi' (Extra $lab1 $lunes '08:00' '10:00' $cA $true) | Out-Null
    Ver '... B no se da ese dia' ((SeDa $cB $lunes) -eq '')
    $tAlcance.GetMethod('SalirDelGrupo').Invoke($null, @()) | Out-Null
    ComoMaster

    Empezar 'Mover, alargar y acortar un dia'
    $fa = Franja $cA $lab1 1 '08:00' '10:00'
    $fd = Franja $cD $lab1 1 '12:00' '14:00'
    $r = Mover $lab1 $fa $lunes $lunes '11:00' '13:00'
    if (Bien 'a otra hora, encima de una parte de D' $r) { Ver '... lo cuenta' (@($r.Valor.Lineas).Count -eq 3) (@($r.Valor.Lineas) -join ' / ') }
    Ver '... A se da una sola vez, de 11:00 a 13:00' ((SeDa $cA $lunes) -eq 'PRUEBA UD 1 11:00-13:00') (SeDa $cA $lunes)
    Ver '... a D le queda 13:00-14:00' ((SeDa $cD $lunes) -eq 'PRUEBA UD 1 13:00-14:00') (SeDa $cD $lunes)
    Ver '... la semana siguiente, las dos como siempre' ((SeDa $cA $lunes.AddDays(7)) -eq 'PRUEBA UD 1 08:00-10:00' -and (SeDa $cD $lunes.AddDays(7)) -eq 'PRUEBA UD 1 12:00-14:00')
    Ver '... la cancelacion dice adonde fue' ("$(Uno "SELECT motivo FROM horario_excepciones WHERE tipo = 'cancelada' AND horarios_idhorarios = $fa")" -match '^Se movi. a las 11:00-13:00$') "$(Uno "SELECT motivo FROM horario_excepciones WHERE tipo = 'cancelada' AND horarios_idhorarios = $fa")"
    Empezar 'A otro dia'
    $fa = Franja $cA $lab1 1 '08:00' '10:00'
    Bien 'del lunes al martes de 09:00 a 11:00' (Mover $lab1 $fa $lunes $martes '09:00' '11:00') | Out-Null
    Ver '... ya no el lunes, si el martes' ((SeDa $cA $lunes) -eq '' -and (SeDa $cA $martes) -eq 'PRUEBA UD 1 09:00-11:00')
    Empezar 'Alargar y acortar'
    $fa = Franja $cA $lab1 1 '08:00' '10:00'
    Bien 'alargarla a 12:00' (Mover $lab1 $fa $lunes $lunes '08:00' '12:00') | Out-Null
    Ver '... una sola sesion de 08:00 a 12:00' ((SeDa $cA $lunes) -eq 'PRUEBA UD 1 08:00-12:00') (SeDa $cA $lunes)
    Bien 'acortarla la semana siguiente a 09:00' (Mover $lab1 $fa $lunes.AddDays(7) $lunes.AddDays(7) '08:00' '09:00') | Out-Null
    Ver '... de 08:00 a 09:00' ((SeDa $cA $lunes.AddDays(7)) -eq 'PRUEBA UD 1 08:00-09:00') (SeDa $cA $lunes.AddDays(7))

    Empezar 'Lo que no deja mover'
    $fa = Franja $cA $lab1 1 '08:00' '10:00'
    $fb = Franja $cB $lab2 1 '15:00' '17:00'
    $antes = Foto
    Falla 'un dia en que no se da' (Mover $lab1 $fa $martes $martes '11:00' '13:00') 'no se da el .* no hay nada que mover' $antes
    Falla 'de otro laboratorio' (Mover $lab2 $fa $lunes $lunes '11:00' '13:00') 'ya no est. en este laboratorio' $antes
    Falla 'a una fecha que ya paso' (Mover $lab1 $fa $lunes $lunes.AddDays(-14) '11:00' '13:00') 'ya pas.' $antes
    Falla 'el fin antes del inicio' (Mover $lab1 $fa $lunes $lunes '13:00' '11:00') 'posterior a la de inicio' $antes
    Falla 'fuera de la vigencia de la clase' (Mover $lab1 $fa $lunes $lunes.AddDays(210) '11:00' '13:00') 'solo es vigente' $antes
    Falla 'encima de su docente en otro laboratorio, sin cancelar alla' (Mover $lab1 $fa $lunes $lunes '15:00' '17:00' $false) 'misma persona docente' $antes
    Bien '... con cancelar alla, si' (Mover $lab1 $fa $lunes $lunes '15:00' '17:00' $true) | Out-Null
    Ver '... y B no se da ese dia' ((SeDa $cB $lunes) -eq '' -and (SeDa $cA $lunes) -eq 'PRUEBA UD 1 15:00-17:00')

    Write-Host "`n== El panel del docente: la franja cancelada no se pinta debajo de lo que la continua ==" -ForegroundColor Cyan
    $tSesion = T 'DigLab.conexion.SesionAgenda'
    $tapada = (T 'DigLab.TarjetaTresDias').GetMethod('TapadaPorSusRestos', $bf)
    function Tapada([string]$ini, [string]$fin) {
        $lista = [Activator]::CreateInstance([Collections.Generic.List`1].MakeGenericType($tSesion))
        $f = [Activator]::CreateInstance($tSesion); $f.ClaseId = 7; $f.LaboratorioId = 1; $f.Inicio = [TimeSpan]'08:00'; $f.Fin = [TimeSpan]'10:00'; $f.Cancelada = $true
        $x = [Activator]::CreateInstance($tSesion); $x.ClaseId = 7; $x.LaboratorioId = 1; $x.Inicio = [TimeSpan]$ini; $x.Fin = [TimeSpan]$fin; $x.EsExtra = $true
        $lista.Add($f); $lista.Add($x)
        return [bool]$tapada.Invoke($null, [object[]]@($f, $lista))
    }
    Ver 'recortada (08:00-09:00)' (Tapada '08:00' '09:00')
    Ver 'alargada (08:00-12:00)' (Tapada '08:00' '12:00')
    Ver 'movida a otra hora (11:00-13:00): se ven las dos' (-not (Tapada '11:00' '13:00'))

    $hora = $ahora.Hour
    if ($hora -lt 4 -or $hora -gt 18) {
        Write-Host "`n(La clase en curso se salta: el servidor tiene que estar entre las 04:00 y las 19:00.)" -ForegroundColor Yellow
    }
    else {
        $dow = (([int]$hoy.DayOfWeek + 6) % 7) + 1
        $ini = '{0:00}:00' -f ($hora - 1); $fin = '{0:00}:00' -f ($hora + 1); $masTarde = '{0:00}:00' -f ($hora + 3)

        Empezar "Con la clase en curso ($ini-$fin) y bitacoras ya registradas"
        $fa = Franja $cA $lab1 $dow $ini $fin
        $s1 = Sesion $cA $lab1 $hoy $ini $fin $fa $null @($al1, $al2)
        $antes = Foto
        Falla 'moverla a otra hora no deja: quedarian en una cancelada' (Mover $lab1 $fa $hoy $hoy $masTarde ('{0:00}:00' -f ($hora + 5))) 'ya tiene bit.coras o asistencias' $antes
        Falla 'ni a otro dia' (Mover $lab1 $fa $hoy $hoy.AddDays(1) $ini $fin) 'ya tiene bit.coras o asistencias' $antes
        Bien "alargarla hasta las $masTarde si deja" (Mover $lab1 $fa $hoy $hoy $ini $masTarde) | Out-Null
        Ver '... una sola sesion con las horas nuevas' ((SeDa $cA $hoy) -eq "PRUEBA UD 1 $ini-$masTarde") (SeDa $cA $hoy)
        Ver '... las 2 bitacoras siguen' ([int](Uno "SELECT COUNT(*) FROM registros_bitacoras WHERE fk_codigo_accesos = $s1") -eq 2)
        $alertas = [Activator]::CreateInstance((T 'DigLab.conexion.AlertasDatos'), $true)
        $suyas = @($alertas.GetType().GetMethod('Leer', [Type[]]@([int])).Invoke($alertas, [object[]]@(1)).Alertas | Where-Object { $_.LaboratorioId -eq $lab1 -and "$($_.Tipo)" -match 'SinBitacoras' })
        Ver 'Alertas no dice que nadie ha registrado' ($suyas.Count -eq 0) (($suyas | ForEach-Object { "$($_.Tipo) $($_.Inicio)-$($_.Fin)" }) -join ' / ')
        $r = Llamar 'ResolverCodigo' @([string], [int], [int], [string]) @('TSTUD_A', $lab1, $al3, 'TSTUD_A3')
        Ver 'quien falta entra con el mismo codigo, hasta la hora nueva' ($r.Ok -and $r.Valor.Aceptado -and $r.Valor.Ventana.Fin.ToString('HH:mm') -eq $masTarde) "$($r.Valor.Motivo) $($r.Valor.Mensaje) $(if ($r.Valor.Ventana) { $r.Valor.Ventana.Fin.ToString('HH:mm') })"
        $null = Sql "INSERT INTO registros_bitacoras (fk_codigo_accesos, fk_usuario, numero_computadora, registrado_en) VALUES ($($r.Valor.Ventana.IdCodigo), $al3, 'PC-02', NOW())"
        $lista = $tAsistencia.GetMethod('DeLaClase').Invoke($asistencia, [object[]]@($cA, $null, $null))
        $presentes = @($lista.Alumnos | Where-Object { $_.Presente.Contains($hoy) }).Count
        Ver 'la lista del docente: un solo dia y los 3 presentes' (@($lista.Dias).Count -eq 1 -and @($lista.Alumnos).Count -eq 3 -and $presentes -eq 3) "dias=$(@($lista.Dias).Count) alumnos=$(@($lista.Alumnos).Count) presentes=$presentes"

        # Nadie mas registro despues de alargarla: como se ve cuando ya paso (todo una semana atras).
        Empezar 'Alargada con todos ya registrados: como queda en Faltas'
        $fa = Franja $cA $lab1 $dow $ini $fin
        $s1 = Sesion $cA $lab1 $hoy $ini $fin $fa $null @($al1, $al2, $al3)
        Bien 'alargarla' (Mover $lab1 $fa $hoy $hoy $ini $masTarde) | Out-Null
        $pasada = $hoy.AddDays(-7).ToString('yyyy-MM-dd')
        $null = Sql "UPDATE codigos_accesos SET fecha = '$pasada', hora_registro = hora_registro - INTERVAL 7 DAY WHERE laboratorios_idlaboratorios = $lab1"
        $null = Sql "UPDATE registros_bitacoras SET registrado_en = registrado_en - INTERVAL 7 DAY WHERE fk_codigo_accesos = $s1"
        $null = Sql "UPDATE horario_excepciones SET fecha = '$pasada', creada_en = creada_en - INTERVAL 7 DAY WHERE clases_idclases = $cA OR horarios_idhorarios = $fa"
        $cal = (Llamar 'LeerCalendario' @([DateTime], [DateTime], [bool]) @($hoy.AddDays(-7), $hoy.AddDays(-7), $true)).Valor
        $deA = @($cal.Clases | Where-Object { $_.ClaseId -eq $cA })
        $comoQueda = ($deA | ForEach-Object { "$($_.Inicio.ToString('hh\:mm'))-$($_.Fin.ToString('hh\:mm')) $($_.Estado)$(if ($_.EsExtra) { ' (extra)' }) bitacoras=$($_.Bitacoras) en otra=$($_.BitacorasEnOtra)" }) -join ' / '
        Ver 'no sale en rojo: hubo 3 bitacoras' (@($deA | Where-Object { $_.Falta }).Count -eq 0) $comoQueda

        Empezar 'Otra clase encima de una EN CURSO que ya tiene bitacoras: se avisa antes'
        $fb = Franja $cB $lab2 $dow $ini $fin
        $dice = (Cruces $lab1 $hoy $ini $fin $cA).Valor -join ' / '
        Ver 'sin bitacoras, el aviso de siempre' ($dice -match '^PRUEBA UD 2: TSTUD_B .*\)$' -and $dice -notmatch 'bit.cora' -and (Registrado $lab2 $fb $hoy) -eq '') $dice
        $s2 = Sesion $cB $lab2 $hoy $ini $fin $fb $null @($al1)
        $dice = (Cruces $lab1 $hoy $ini $fin $cA).Valor -join ' / '
        Ver 'con una, desde otro laboratorio' ($dice -match '^PRUEBA UD 2: TSTUD_B .*\), que ya tiene 1 bit.cora \(no se borra\)$') $dice
        $null = Sql "INSERT INTO registros_bitacoras (fk_codigo_accesos, fk_usuario, numero_computadora, registrado_en) VALUES ($s2, $al2, 'PC-02', NOW())"
        $dice = (Cruces $lab1 $hoy $ini $fin $cA).Valor -join ' / '
        Ver 'con dos, desde otro laboratorio' ($dice -match ', que ya tiene 2 bit.coras \(no se borran\)$') $dice
        $dice = Ocupado $lab2 $hoy $ini $fin
        Ver '... y en el mismo laboratorio' ($dice -match '^TSTUD_B .*, que ya tiene 2 bit.coras \(no se borran\)$') $dice
        Ver '... y en el resumen del cambio de un dia' ((Registrado $lab2 $fb $hoy) -eq '2 y 0') (Registrado $lab2 $fb $hoy)
        $dice = (Cruces $lab1 $hoy.AddDays(7) $ini $fin $cA).Valor -join ' / '
        Ver 'la semana que viene no tiene: no lo dice' ($dice -match '\)$' -and $dice -notmatch 'bit.cora') $dice
        $null = Sql "INSERT INTO asistencias_dadas (fk_clase, fecha, fk_alumno, fk_codigo_accesos, fk_profesor, dada_en, motivo, activa) VALUES ($cB, '$($hoy.ToString('yyyy-MM-dd'))', $al3, $s2, $d1, NOW(), 'equipo', NULL)"
        Ver 'una asistencia anulada no cuenta' ((Registrado $lab2 $fb $hoy) -eq '2 y 0') (Registrado $lab2 $fb $hoy)
        $null = Sql "UPDATE asistencias_dadas SET activa = 1 WHERE fk_codigo_accesos = $s2"
        $dice = Ocupado $lab2 $hoy $ini $fin
        Ver 'con una asistencia que dio su docente' ($dice -match 'ya tiene 2 bit.coras y asistencias que dio su docente \(no se borran\)$') $dice
        $null = Sql "DELETE FROM asistencias_dadas WHERE fk_codigo_accesos = $s2"
        $r = Extra $lab1 $hoy $ini $fin $cA $true
        if (Bien 'se puede hacer, ya avisado' $r) { Ver '... y las bitacoras no se pierden' ([int](Uno "SELECT COUNT(*) FROM registros_bitacoras WHERE fk_codigo_accesos = $s2") -eq 2) (@($r.Valor.Lineas) -join ' / ') }

        Empezar 'Lo mismo, si antes se alargo o se recorto con sus bitacoras ya registradas'
        $fb = Franja $cB $lab2 $dow $ini $fin
        $s2 = Sesion $cB $lab2 $hoy $ini $fin $fb $null @($al1, $al2)
        $null = Mover $lab2 $fb $hoy $hoy $ini $masTarde
        $dice = Ocupado $lab2 $hoy $ini $fin
        Ver 'alargada: sus bitacoras estan en la de antes' ($dice -match '^sesi.n extra de TSTUD_B .*, que ya tiene 2 bit.coras') $dice
        $dice = (Cruces $lab1 $hoy $ini $fin $cA).Valor -join ' / '
        Ver '... tambien desde otro laboratorio' ($dice -match 'sesi.n extra de TSTUD_B .*, que ya tiene 2 bit.coras') $dice
        Empezar 'Recortada'
        $fb = Franja $cB $lab2 $dow $ini $masTarde
        $s2 = Sesion $cB $lab2 $hoy $ini $masTarde $fb $null @($al1, $al2)
        $null = Mover $lab2 $fb $hoy $hoy $ini $fin
        $dice = Ocupado $lab2 $hoy $ini $fin
        Ver 'recortada: igual' ($dice -match '^sesi.n extra de TSTUD_B .*, que ya tiene 2 bit.coras') $dice
    }
}
finally {
    $tAlcance.GetMethod('Limpiar').Invoke($null, @()) | Out-Null
    $tUsuario.GetProperty('TipoUsuario', $bf).SetValue($null, 0)
    Limpiar
    $null = Sql "DELETE FROM configuracion WHERE clave IN ('cuentas_master', 'franjas_con_fecha')"
    if ($mastersAntes -ne $null) { $null = Sql "INSERT INTO configuracion (clave, valor) VALUES ('cuentas_master', '$mastersAntes')" }
    if ($conFechaAntes -ne $null) { $null = Sql "INSERT INTO configuracion (clave, valor) VALUES ('franjas_con_fecha', '$conFechaAntes')" }
    Ver 'no quedan datos de la prueba' ("$(Uno "SELECT COUNT(*) FROM clases WHERE codigo LIKE 'TSTUD%'")" -eq '0' -and "$(Uno "SELECT COUNT(*) FROM laboratorios WHERE nombre_laboratorio LIKE 'PRUEBA UD %'")" -eq '0')
    Remove-Item -Recurse -Force $env:DIGLAB_CARPETA_DATOS -ErrorAction SilentlyContinue
}

Write-Host "`nResultado: $($script:total - $script:malos)/$($script:total) correctas" -ForegroundColor $(if ($script:malos -eq 0) { 'Green' } else { 'Red' })
if ($script:malos -gt 0) { exit 1 }
