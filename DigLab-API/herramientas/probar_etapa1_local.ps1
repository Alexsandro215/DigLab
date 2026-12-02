<#
.SYNOPSIS
    Prueba la etapa 1 de la API completa, también lo que escribe, contra la base LOCAL.

.DESCRIPTION
    Arranca la base de prueba de esta computadora (base_local.ps1) y la API en IIS Express
    (puerto 5081, en segundo plano) apuntando a ella, y comprueba cada endpoint de Equipos y
    Versiones:
      - la situación de cada tipo de laboratorio (con clase, sin kiosco, sin códigos, deshabilitado);
      - el latido: que guarda el estado del equipo, y qué órdenes recibe cada equipo según cuándo
        se encendió;
      - la copia sin conexión, con suspensiones de toda la escuela y de un grupo de laboratorios;
      - el acceso de emergencia (PBKDF2, MD5, un estudiante, un administrador dado de baja) y que
        la contraseña no quede en el registro;
      - el instalador armado desde los trozos de la base, completo y desde la mitad;
      - 100 equipos mandando su latido a la vez, y cuántas conexiones abrió la API.

    Cambia datos de la base local y los deja como estaban al terminar. Solo usa 127.0.0.1: nunca la
    base de la escuela.

.EXAMPLE
    .\probar_etapa1_local.ps1
    .\probar_etapa1_local.ps1 -SinCompilar
#>
[CmdletBinding()]
param(
    [int]$Puerto = 5081,
    [switch]$SinCompilar,
    # Otra carpeta que servir en lugar de src\DigLab.Api: un paquete descomprimido (crear_paquete.ps1),
    # para probar exactamente lo que se entrega. Con ella no se compila.
    [string]$Sitio
)

$ErrorActionPreference = 'Stop'
$api = Split-Path $PSScriptRoot -Parent
$sitio = if ($Sitio) { (Resolve-Path $Sitio).Path } else { Join-Path $api 'src\DigLab.Api' }
if ($Sitio) { $SinCompilar = $true }
$base = "http://localhost:$Puerto"
# 0.2.2: la clave de los equipos de esta prueba (la API la recibe en DIGLAB_API_CLAVE_EQUIPOS).
$script:Clave = 'clave-de-prueba-local-' + [Guid]::NewGuid().ToString('N')
$mysql = Join-Path $env:LOCALAPPDATA 'Programs\MariaDB\mariadb-5.5.68-winx64\bin\mysql.exe'
$conexion = @('--no-defaults', '-h', '127.0.0.1', '-P', '3307', '-u', 'root', '--default-character-set=utf8mb4', '-D', 'diglab_local', '-N', '-B')

$script:bien = 0
$script:mal = 0

function Paso([string]$t) { Write-Host ''; Write-Host "== $t" -ForegroundColor Cyan }

function Comprobar([string]$que, [bool]$ok, [string]$detalle = '') {
    if ($ok) { $script:bien++; Write-Host "   ok   $que" -ForegroundColor Green }
    else { $script:mal++; Write-Host "   MAL  $que  $detalle" -ForegroundColor Red }
}

function Sql([string]$consulta) {
    $previo = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $salida = & $mysql @conexion -e $consulta 2>&1 } finally { $ErrorActionPreference = $previo }
    if ($LASTEXITCODE -ne 0) { throw "mysql falló con: $consulta`n$($salida -join "`n")" }
    return $salida
}

# Una fila de mysql -B: sus columnas. Con la coma, PowerShell no convierte un arreglo de una
# columna en un texto suelto (y [0] daría su primera letra).
function Fila([string]$consulta) {
    $r = @(Sql $consulta)
    if ($r.Count -eq 0) { return , @() }
    return , ("$($r[0])".Split("`t"))
}

function Pedir([string]$metodo, [string]$ruta, $cuerpo = $null, [hashtable]$cabeceras = @{}, [string]$guardarEn = $null) {
    $p = [Net.HttpWebRequest]::Create("$base$ruta")
    $p.Method = $metodo
    $p.Timeout = 300000
    $p.ReadWriteTimeout = 300000
    # 0.2.2: la clave de los equipos va siempre, salvo que la prueba mande otra o la quite (con '').
    if (-not $cabeceras.ContainsKey('X-DigLab-Clave')) { $p.Headers.Add('X-DigLab-Clave', $script:Clave) }
    foreach ($k in $cabeceras.Keys) {
        if ($k -eq 'X-DigLab-Clave' -and -not $cabeceras[$k]) { continue }
        if ($k -eq 'Range') { $p.AddRange([long]$cabeceras[$k]) } else { $p.Headers.Add($k, $cabeceras[$k]) }
    }
    if ($metodo -eq 'POST') {
        $texto = if ($cuerpo -is [string]) { $cuerpo } else { $cuerpo | ConvertTo-Json -Depth 5 -Compress }
        $bytes = [Text.Encoding]::UTF8.GetBytes($texto)
        $p.ContentType = 'application/json; charset=utf-8'
        $p.ContentLength = $bytes.Length
        $s = $p.GetRequestStream(); $s.Write($bytes, 0, $bytes.Length); $s.Close()
    }
    $reloj = [Diagnostics.Stopwatch]::StartNew()
    try { $r = $p.GetResponse() } catch [Net.WebException] { $r = $_.Exception.Response; if (-not $r) { throw } }
    try {
        $resultado = [ordered]@{ Estado = [int]$r.StatusCode; ETag = $r.Headers['ETag']; Rango = $r.Headers['Content-Range']; Espera = $r.Headers['Retry-After']; Json = $null }
        if ($guardarEn) {
            $f = [IO.File]::Create($guardarEn); try { $r.GetResponseStream().CopyTo($f) } finally { $f.Close() }
            $resultado.Bytes = (Get-Item $guardarEn).Length
        }
        else {
            $texto = (New-Object IO.StreamReader($r.GetResponseStream(), [Text.Encoding]::UTF8)).ReadToEnd()
            $resultado.Bytes = $texto.Length
            if ($texto -and $r.ContentType -like 'application/json*') { $resultado.Json = $texto | ConvertFrom-Json }
        }
        $resultado.Ms = $reloj.ElapsedMilliseconds
        return [pscustomobject]$resultado
    }
    finally { $r.Close() }
}

function Situacion([string]$laboratorio, [string]$etiqueta = $null) {
    $cabeceras = @{}
    if ($etiqueta) { $cabeceras['If-None-Match'] = $etiqueta }
    return Pedir GET "/v1/equipos/PRUEBA-KIOSCO/situacion?laboratorio=$([Uri]::EscapeDataString($laboratorio))" $null $cabeceras
}

function Latido([string]$equipo, [string]$laboratorio, [string]$estado, [long]$segundosEncendido, [hashtable]$mas = @{}) {
    $cuerpo = @{ laboratorio = $laboratorio; version = '1.4.2.0'; estado = $estado; segundosEncendido = $segundosEncendido }
    foreach ($k in $mas.Keys) { $cuerpo[$k] = $mas[$k] }
    return Pedir POST "/v1/equipos/$equipo/latido" $cuerpo
}

# La situación de cada laboratorio se guarda 15 s en la API: para ver un cambio hay que esperar.
function EsperarCache { Write-Host '   (esperando 16 s a que la API vuelva a leer la base...)' -ForegroundColor DarkGray; Start-Sleep -Seconds 16 }

# Lo que la prueba cambia, como estaba: se corre al empezar y al terminar.
function Limpiar {
    Sql @"
DELETE FROM equipos_estado WHERE nombre_windows LIKE 'PRUEBA-%';
DELETE FROM ordenes_equipos;
UPDATE laboratorios_kiosco SET sin_kiosco = 0 WHERE laboratorios_idlaboratorios = 1;
UPDATE actualizaciones SET retirada_en = NULL;
UPDATE usuarios SET activo = 1 WHERE numero_identificador = 'ADMINPRUEBA';
DELETE FROM suspensiones WHERE razon LIKE 'Prueba API%';
DELETE lg FROM laboratorios_grupo lg INNER JOIN grupos_laboratorios g ON g.idgrupos_laboratorios = lg.grupos_idgrupos WHERE g.nombre = 'Grupo de prueba API';
DELETE FROM grupos_laboratorios WHERE nombre = 'Grupo de prueba API';
"@ | Out-Null
}

$proceso = $null
try {
    Paso 'Base local y API'
    & (Join-Path $PSScriptRoot 'base_local.ps1') | Out-Null
    if (-not $SinCompilar) {
        $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
        $msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        & $msbuild (Join-Path $sitio 'DigLab.Api.csproj') -restore -p:Configuration=Debug -v:quiet -nologo | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "La compilación falló ($LASTEXITCODE)." }
        & (Join-Path $PSScriptRoot 'redirecciones.ps1') -Sitio $sitio | Out-Null
    }
    if (Get-NetTCPConnection -LocalPort $Puerto -State Listen -ErrorAction SilentlyContinue) { throw "El puerto $Puerto ya está ocupado." }

    Limpiar
    # Lo que la prueba necesita encontrar:
    # - una clase AHORA en el laboratorio 1 (si la de base_local.ps1 ya pasó);
    # - un estudiante suspendido en toda la escuela y otro solo en un grupo con el laboratorio 4
    #   (el que datos_de_prueba.sql deja sin grupo).
    Sql @"
INSERT INTO horarios (clases_idclases, laboratorios_idlaboratorios, dia_semana, hora_inicio, hora_fin)
SELECT 1, 1, WEEKDAY(CURDATE()) + 1, SEC_TO_TIME(FLOOR(TIME_TO_SEC(CURTIME()) / 3600) * 3600),
       SEC_TO_TIME(LEAST(FLOOR(TIME_TO_SEC(CURTIME()) / 3600) * 3600 + 7200, 86340))
FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM horarios h WHERE h.laboratorios_idlaboratorios = 1 AND h.clases_idclases = 1
    AND h.dia_semana = WEEKDAY(CURDATE()) + 1 AND CURTIME() BETWEEN SUBTIME(h.hora_inicio, '00:15:00') AND h.hora_fin);
INSERT INTO grupos_laboratorios (nombre, creado_en) VALUES ('Grupo de prueba API', NOW());
INSERT INTO laboratorios_grupo (laboratorios_idlaboratorios, grupos_idgrupos) VALUES (4, LAST_INSERT_ID());
INSERT INTO suspensiones (usuarios_idusuarios, desde, hasta, razon)
SELECT idusuarios, NOW() - INTERVAL 1 HOUR, NOW() + INTERVAL 1 DAY, 'Prueba API: toda la escuela' FROM usuarios WHERE numero_identificador = '20230001';
INSERT INTO suspensiones (usuarios_idusuarios, desde, hasta, razon, grupos_idgrupos)
SELECT u.idusuarios, NOW() - INTERVAL 1 HOUR, NOW() + INTERVAL 1 DAY, 'Prueba API: solo el grupo', g.idgrupos_laboratorios
FROM usuarios u, grupos_laboratorios g WHERE u.numero_identificador = '20230002' AND g.nombre = 'Grupo de prueba API';
"@ | Out-Null

    $env:DIGLAB_API_BD_CADENA = 'Server=127.0.0.1;Port=3307;Database=diglab_local;Uid=diglab_local;Pwd=diglab_local;'
    $env:DIGLAB_API_CLAVE_EQUIPOS = $script:Clave
    $iis = Join-Path $env:ProgramFiles 'IIS Express\iisexpress.exe'
    $proceso = Start-Process $iis -ArgumentList "/path:`"$sitio`"", "/port:$Puerto", '/clr:v4.0', '/systray:false' -WindowStyle Hidden -PassThru
    for ($i = 0; $i -lt 40 -and -not (Get-NetTCPConnection -LocalPort $Puerto -State Listen -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 }
    $salud = Pedir GET '/v1/salud'
    Comprobar 'la API corre y llega a la base local' ($salud.Estado -eq 200 -and $salud.Json.baseDeDatos.conectada) "$($salud.Estado) $($salud.Json.baseDeDatos.error)"

    # ---------------------------------------------------------------------------------
    Paso 'La clave de los equipos y solo JSON (0.2.2)'
    $ruta1 = '/v1/equipos/PRUEBA-KIOSCO/situacion?laboratorio=' + [Uri]::EscapeDataString('Laboratorio de Computo 1')
    Comprobar 'sin la clave: 403' ((Pedir GET $ruta1 $null @{ 'X-DigLab-Clave' = '' }).Estado -eq 403)
    Comprobar 'con otra clave: 403' ((Pedir GET $ruta1 $null @{ 'X-DigLab-Clave' = 'otra-clave-que-no-es-la-del-servidor-0123456789' }).Estado -eq 403)
    Comprobar 'salud no la pide' ((Pedir GET '/v1/salud' $null @{ 'X-DigLab-Clave' = '' }).Estado -eq 200)
    $p = [Net.HttpWebRequest]::Create("$base/v1/equipos/PRUEBA-FORM/latido")
    $p.Method = 'POST'
    $p.ContentType = 'application/x-www-form-urlencoded'
    $p.Headers.Add('X-DigLab-Clave', $script:Clave)
    $bytes = [Text.Encoding]::UTF8.GetBytes('laboratorio=Laboratorio+de+Computo+1&version=1.4.2.0&estado=libre&segundosEncendido=5')
    $p.ContentLength = $bytes.Length
    $s = $p.GetRequestStream(); $s.Write($bytes, 0, $bytes.Length); $s.Close()
    try { $r = $p.GetResponse() } catch [Net.WebException] { $r = $_.Exception.Response }
    $estadoForm = [int]$r.StatusCode; $r.Close()
    Comprobar 'un formulario web (x-www-form-urlencoded): 415, no se lee' ($estadoForm -eq 415) "$estadoForm"

    # ---------------------------------------------------------------------------------
    Paso 'Situación de cada laboratorio (el kiosco)'
    $s1 = Situacion 'Laboratorio de Computo 1'
    $j = $s1.Json
    Comprobar 'lab 1: 200 con ETag' ($s1.Estado -eq 200 -and $s1.ETag)
    Comprobar 'lab 1: habilitado, con kiosco, reiniciar al terminar' ($j.laboratorio.habilitado -and $j.laboratorio.kioscoPuesto -and $j.laboratorio.alTerminar -eq 'reiniciar')
    Comprobar 'lab 1: la clase de ahora' ($null -ne $j.clase -and $j.clase.inicio -match '^\d\d:\d\d$') "$($j.clase | ConvertTo-Json -Compress)"
    Comprobar 'versión vigente 1.4.2.0, con sus cambios y autores' ($j.version.version -eq '1.4.2.0' -and @($j.version.cambios).Count -eq 2 -and $j.version.autores -eq 'Prueba local') "$($j.version | ConvertTo-Json -Compress)"
    Comprobar 'ajustes: SIIA docentes sí, estudiantes no' ($j.ajustes.siiaDocentes -eq $true -and $j.ajustes.siiaEstudiantes -eq $false)
    Comprobar 'ajustes: el aviso de privacidad unido de sus dos partes' ($j.ajustes.avisoPrivacidadTexto -eq 'Aviso de privacidad de prueba, primera parte. Segunda parte del aviso de prueba.') "«$($j.ajustes.avisoPrivacidadTexto)»"
    Comprobar 'el kiosco no recibe órdenes (no hay)' ($null -eq $j.ordenes.apagar -and $null -eq $j.ordenes.reiniciar -and $null -eq $j.ordenes.actualizar)
    $s2 = Situacion 'Laboratorio de Computo 2'
    Comprobar 'lab 2: sin kiosco' ($s2.Json.laboratorio.kioscoPuesto -eq $false)
    $s3 = Situacion 'laboratorio de computo 3'
    Comprobar 'lab 3 (escrito en minúsculas): sin códigos, uso libre, suspender al terminar' ($s3.Json.laboratorio.modo -eq 'sin_codigo' -and $s3.Json.laboratorio.usoLibre -and $s3.Json.laboratorio.alTerminar -eq 'suspender')
    $s4 = Situacion 'Laboratorio de Redes'
    Comprobar 'lab 4: deshabilitado, sin uso libre ni clase' (-not $s4.Json.laboratorio.habilitado -and -not $s4.Json.laboratorio.usoLibre -and $null -eq $s4.Json.clase)
    Comprobar 'con su ETag: 304 sin cuerpo' ((Situacion 'Laboratorio de Computo 1' $s1.ETag).Estado -eq 304)
    Comprobar 'laboratorio que no existe: 404' ((Situacion 'No existe').Estado -eq 404)

    # ---------------------------------------------------------------------------------
    Paso 'Latido: el estado de cada equipo'
    $l = Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'en_uso' 7200 @{ numeroMaquina = 'PC-01'; enUsoSegundos = 1800 }
    Comprobar 'latido: 200 con la misma situación del laboratorio' ($l.Estado -eq 200 -and $l.Json.laboratorio.id -eq 1 -and $l.Json.version.version -eq '1.4.2.0')
    $f = Fila "SELECT laboratorios_idlaboratorios, IFNULL(equipo, '-'), version, estado, TIMESTAMPDIFF(SECOND, NOW(), en_uso_hasta), TIMESTAMPDIFF(SECOND, encendido_desde, NOW()), TIMESTAMPDIFF(SECOND, visto_en, NOW()) FROM equipos_estado WHERE nombre_windows = 'PRUEBA-01'"
    Comprobar 'guardado: laboratorio 1, PC-01, 1.4.2.0, en uso' ($f[0] -eq '1' -and $f[1] -eq 'PC-01' -and $f[2] -eq '1.4.2.0' -and $f[3] -eq 'en_uso') ($f -join ' | ')
    Comprobar 'guardado: en uso 30 min más, encendido hace 2 h, visto ahora' ([int]$f[4] -ge 1790 -and [int]$f[4] -le 1800 -and [int]$f[5] -ge 7195 -and [int]$f[5] -le 7210 -and [int]$f[6] -le 5) ($f -join ' | ')
    $l = Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'libre' 7260
    $f = Fila "SELECT COUNT(*), MAX(IFNULL(equipo, '-')), MAX(estado), MAX(IFNULL(en_uso_hasta, '-')) FROM equipos_estado WHERE nombre_windows = 'PRUEBA-01'"
    Comprobar 'el siguiente latido reescribe el mismo renglón (libre, sin número ni hora de salida)' ($f[0] -eq '1' -and $f[1] -eq '-' -and $f[2] -eq 'libre' -and $f[3] -eq '-') ($f -join ' | ')
    $l = Latido 'PRUEBA-404' 'No existe' 'libre' 60
    $f = Fila "SELECT COUNT(*), IFNULL(MAX(laboratorios_idlaboratorios), 'sin') FROM equipos_estado WHERE nombre_windows = 'PRUEBA-404'"
    Comprobar 'latido de un laboratorio que no existe: 404, y guarda el equipo sin laboratorio (0.2.2)' ($l.Estado -eq 404 -and $f[0] -eq '1' -and $f[1] -eq 'sin') "$($l.Estado) $($f -join ' | ')"
    $l = Pedir POST '/v1/equipos/PRUEBA-01/latido' '{"laboratorio":"Laboratorio de Computo 1","version":"1.4.2.0","estado":"volando","segundosEncendido":5}'
    $f = Fila "SELECT estado FROM equipos_estado WHERE nombre_windows = 'PRUEBA-01'"
    Comprobar 'un estado que la API no conoce: 200, y se guarda tal cual (0.2.2)' ($l.Estado -eq 200 -and $f[0] -eq 'volando') "$($l.Estado) $($f -join ' | ')"
    $l = Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'libre' 60 @{ actualizacion = ('x' * 300); numeroMaquina = ('9' * 50) }
    $f = Fila "SELECT CHAR_LENGTH(actualizacion), CHAR_LENGTH(equipo) FROM equipos_estado WHERE nombre_windows = 'PRUEBA-01'"
    Comprobar 'textos largos: 200, recortados a 200 y 40 letras (0.2.2)' ($l.Estado -eq 200 -and $f[0] -eq '200' -and $f[1] -eq '40') "$($l.Estado) $($f -join ' | ')"
    $l = Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'libre' 99999999999
    Comprobar 'segundosEncendido absurdo: 400 que dice el campo, no 500 (0.2.2)' ($l.Estado -eq 400 -and $l.Json.campo -eq 'segundosEncendido') "$($l.Estado) $($l.Json.campo)"

    # ---------------------------------------------------------------------------------
    Paso 'Órdenes: apagar, reiniciar, actualizar ya, quitar el kiosco y retirar la versión'
    $etiquetaAntes = (Situacion 'Laboratorio de Computo 1').ETag
    $apagar = (Fila "INSERT INTO ordenes_equipos (tipo, laboratorios_idlaboratorios, creada_en, caduca_en) VALUES ('apagar', 1, NOW() - INTERVAL 10 MINUTE, NOW() + INTERVAL 30 MINUTE); SELECT LAST_INSERT_ID();")[0]
    $reiniciar = (Fila "INSERT INTO ordenes_equipos (tipo, laboratorios_idlaboratorios, creada_en, caduca_en) VALUES ('reiniciar', NULL, NOW() - INTERVAL 10 MINUTE, NOW() + INTERVAL 30 MINUTE); SELECT LAST_INSERT_ID();")[0]
    $actualizar = (Fila "INSERT INTO ordenes_equipos (tipo, laboratorios_idlaboratorios, creada_en, caduca_en) VALUES ('actualizar', 1, NOW(), NOW() + INTERVAL 30 MINUTE); SELECT LAST_INSERT_ID();")[0]
    # 0.2.1 (DigLab 1.4.3): suspender, que vale hasta el final del dia y solo sale sin apagar ni reiniciar.
    $suspender = (Fila "INSERT INTO ordenes_equipos (tipo, laboratorios_idlaboratorios, creada_en, caduca_en) VALUES ('suspender', 1, NOW() - INTERVAL 10 MINUTE, CURDATE() + INTERVAL 1 DAY); SELECT LAST_INSERT_ID();")[0]
    Sql "UPDATE laboratorios_kiosco SET sin_kiosco = 1 WHERE laboratorios_idlaboratorios = 1; UPDATE actualizaciones SET retirada_en = NOW();" | Out-Null
    EsperarCache
    $o = (Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'libre' 7200).Json.ordenes
    Comprobar 'encendido hace 2 h (antes de las órdenes): apagar, sin reiniciar (hay de apagar), y actualizar' ("$($o.apagar)" -eq $apagar -and $null -eq $o.reiniciar -and "$($o.actualizar)" -eq $actualizar) ($o | ConvertTo-Json -Compress)
    Comprobar 'con la de apagar, la de suspender no sale' ($null -eq $o.suspender) ($o | ConvertTo-Json -Compress)
    $o = (Latido 'PRUEBA-02' 'Laboratorio de Computo 1' 'libre' 120).Json.ordenes
    Comprobar 'encendido hace 2 min (después de las órdenes): ni apagar ni reiniciar, sí actualizar' ($null -eq $o.apagar -and $null -eq $o.reiniciar -and "$($o.actualizar)" -eq $actualizar) ($o | ConvertTo-Json -Compress)
    $o = (Latido 'PRUEBA-03' 'Laboratorio de Computo 2' 'libre' 7200).Json.ordenes
    Comprobar 'otro laboratorio: la de reiniciar es para todos; apagar y actualizar no' ($null -eq $o.apagar -and "$($o.reiniciar)" -eq $reiniciar -and $null -eq $o.actualizar) ($o | ConvertTo-Json -Compress)
    $k = Situacion 'Laboratorio de Computo 1'
    Comprobar 'el kiosco: actualizar sí, apagar, reiniciar y suspender nunca' ($null -eq $k.Json.ordenes.apagar -and $null -eq $k.Json.ordenes.reiniciar -and $null -eq $k.Json.ordenes.suspender -and "$($k.Json.ordenes.actualizar)" -eq $actualizar)
    Comprobar 'el kiosco: kiosco quitado y sin versión vigente (retirada)' ($k.Json.laboratorio.kioscoPuesto -eq $false -and $null -eq $k.Json.version)
    Comprobar 'cambió su ETag: el kiosco lo nota' ($k.ETag -and $k.ETag -ne $etiquetaAntes)
    Sql "UPDATE ordenes_equipos SET caduca_en = NOW() - INTERVAL 1 SECOND WHERE idordenes_equipos = $apagar;" | Out-Null
    EsperarCache
    $o = (Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'libre' 7200).Json.ordenes
    Comprobar 'vencida la de apagar: ahora sí la de reiniciar (y la de suspender, todavía no)' ($null -eq $o.apagar -and "$($o.reiniciar)" -eq $reiniciar -and $null -eq $o.suspender) ($o | ConvertTo-Json -Compress)
    $o = (Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'reiniciando' 7200 @{ ordenCumplida = [int]$reiniciar }).Json.ordenes
    Comprobar 'al decir que la cumplió, ya no se la vuelve a mandar (0.2.3)' ($null -eq $o.reiniciar) ($o | ConvertTo-Json -Compress)
    $f = Fila "SELECT estado, orden_cumplida, TIMESTAMPDIFF(SECOND, orden_cumplida_en, NOW()) FROM equipos_estado WHERE nombre_windows = 'PRUEBA-01'"
    Comprobar 'ordenCumplida queda guardada (reiniciando, la orden, ahora)' ($f[0] -eq 'reiniciando' -and $f[1] -eq $reiniciar -and [int]$f[2] -le 5) ($f -join ' | ')
    Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'libre' 30 | Out-Null
    $f = Fila "SELECT orden_cumplida FROM equipos_estado WHERE nombre_windows = 'PRUEBA-01'"
    Comprobar 'un latido sin ordenCumplida no la borra' ($f[0] -eq $reiniciar)
    # 0.2.3: el reinicio doble. Con Deep Freeze el equipo olvida al reiniciarse que ya la cumplió; si la
    # orden cae todavía en su ventana («después de encenderse», con 60 s de margen), antes se reiniciaba
    # otra vez. Ahora lo decide lo guardado en equipos_estado: a él no le sale, a otro equipo sí.
    Sql "UPDATE ordenes_equipos SET creada_en = NOW() - INTERVAL 20 SECOND WHERE idordenes_equipos = $reiniciar;" | Out-Null
    EsperarCache
    $o = (Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'libre' 30).Json.ordenes
    $o2 = (Latido 'PRUEBA-05' 'Laboratorio de Computo 1' 'libre' 30).Json.ordenes
    Comprobar 'reinicio doble: recién encendido tras cumplirla, no le vuelve a salir; a otro equipo sí (0.2.3)' ($null -eq $o.reiniciar -and "$($o2.reiniciar)" -eq $reiniciar) "$($o | ConvertTo-Json -Compress) / $($o2 | ConvertTo-Json -Compress)"
    Sql "UPDATE ordenes_equipos SET caduca_en = NOW() - INTERVAL 1 SECOND WHERE idordenes_equipos = $reiniciar;" | Out-Null
    EsperarCache
    $o = (Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'libre' 7200).Json.ordenes
    Comprobar 'sin apagar ni reiniciar: la de suspender (encendido antes de mandarla)' ($null -eq $o.apagar -and $null -eq $o.reiniciar -and "$($o.suspender)" -eq $suspender) ($o | ConvertTo-Json -Compress)
    $o = (Latido 'PRUEBA-02' 'Laboratorio de Computo 1' 'libre' 120).Json.ordenes
    Comprobar 'encendido después de mandarla: no se suspende' ($null -eq $o.suspender) ($o | ConvertTo-Json -Compress)
    $l = Latido 'PRUEBA-01' 'Laboratorio de Computo 1' 'suspendido' 7210 @{ ordenCumplida = [int]$suspender }
    $f = Fila "SELECT estado, orden_cumplida FROM equipos_estado WHERE nombre_windows = 'PRUEBA-01'"
    Comprobar 'el estado «suspendido» se acepta y queda, con la orden cumplida' ($l.Estado -eq 200 -and $f[0] -eq 'suspendido' -and $f[1] -eq $suspender) "$($l.Estado) $($f -join ' | ')"
    Sql "DELETE FROM ordenes_equipos; UPDATE laboratorios_kiosco SET sin_kiosco = 0 WHERE laboratorios_idlaboratorios = 1; UPDATE actualizaciones SET retirada_en = NULL;" | Out-Null

    # ---------------------------------------------------------------------------------
    Paso 'Copia sin conexión'
    $activos = [int](Fila "SELECT COUNT(*) FROM usuarios WHERE fk_tipo_usuario = 1 AND activo = 1")[0]
    $c1 = Pedir GET '/v1/laboratorios/1/copia-local'
    $cj = $c1.Json
    Comprobar 'lab 1: 200, y su ETag es el de la situación' ($c1.Estado -eq 200 -and $c1.ETag -eq $s1.Json.firmas.copiaLocal) "$($c1.ETag) / $($s1.Json.firmas.copiaLocal)"
    Comprobar 'lab 1: la cancelación y la sesión extra' (@($cj.excepciones | Where-Object { $_.tipo -eq 'cancelada' }).Count -ge 1 -and @($cj.excepciones | Where-Object { $_.tipo -eq 'extra' -and $_.inicio -eq '16:00' }).Count -ge 1)
    Comprobar 'lab 1: franjas con día 1-7 y horas HH:mm' (@($cj.franjas).Count -gt 0 -and -not ($cj.franjas | Where-Object { $_.diaSemana -lt 1 -or $_.diaSemana -gt 7 -or $_.inicio -notmatch '^\d\d:\d\d$' }))
    Comprobar 'lab 1: clases con su código y vigencia (aaaa-mm-dd)' (@($cj.clases).Count -gt 0 -and "$(@($cj.clases)[0].vigenteDesde)" -match '^\d{4}-\d\d-\d\d')  "$(@($cj.clases)[0].vigenteDesde)"
    $deAqui = @(@($cj.franjas | ForEach-Object { $_.claseId }) + @($cj.excepciones | Where-Object { $_.claseId } | ForEach-Object { $_.claseId }))
    $ajenas = @($cj.clases | Where-Object { $deAqui -notcontains $_.id })
    Comprobar 'lab 1: solo las clases que se dan aquí, no las de toda la escuela (0.2.2)' ($ajenas.Count -eq 0) "$($ajenas.Count) de otros laboratorios"
    Comprobar "lab 1: sin el suspendido de toda la escuela ($($activos - 1) de $activos estudiantes)" (@($cj.estudiantes).Count -eq $activos - 1 -and -not ($cj.estudiantes | Where-Object { $_.matricula -eq '20230001' }))
    Comprobar 'los estudiantes solo llevan id y matrícula' (-not (@($cj.estudiantes)[0].PSObject.Properties.Name | Where-Object { $_ -notin 'id', 'matricula' }))
    $c2 = Pedir GET '/v1/laboratorios/4/copia-local'
    Comprobar "lab 4 (de un grupo con su suspension): sin los dos suspendidos ($($activos - 2))" (@($c2.Json.estudiantes).Count -eq $activos - 2 -and -not ($c2.Json.estudiantes | Where-Object { $_.matricula -eq '20230002' }))
    Comprobar 'con su ETag: 304' ((Pedir GET '/v1/laboratorios/1/copia-local' $null @{ 'If-None-Match' = $c1.ETag }).Estado -eq 304)
    Comprobar 'laboratorio que no existe: 404' ((Pedir GET '/v1/laboratorios/999/copia-local').Estado -eq 404)

    # ---------------------------------------------------------------------------------
    Paso 'Acceso de emergencia'
    # La API guarda las huellas 1 minuto, y en las órdenes la versión estuvo retirada (sin quién la
    # publicó): se espera a que se vuelvan a leer con la versión vigente.
    for ($i = 0; $i -lt 15; $i++) {
        $e = Pedir GET '/v1/equipos/PRUEBA-01/emergencia'
        if ($e.Json.administrador) { break }
        if ($i -eq 0) { Write-Host '   (esperando a que la API vuelva a leer las huellas, hasta 75 s...)' -ForegroundColor DarkGray }
        Start-Sleep -Seconds 5
    }
    Comprobar 'huellas: la memoria y el administrador que publicó la versión' (@($e.Json.memorias).Count -eq 1 -and $e.Json.administrador.numero -eq 'ADMINPRUEBA' -and $e.Json.administrador.huella -like 'pbkdf2-sha256$*')
    Comprobar 'su ETag es el de la situación, y con él: 304' ($e.ETag -eq $s1.Json.firmas.emergencia -and (Pedir GET '/v1/equipos/PRUEBA-01/emergencia' $null @{ 'If-None-Match' = $e.ETag }).Estado -eq 304)
    $a = Pedir POST '/v1/equipos/PRUEBA-01/accesos-emergencia' @{ numero = 'ADMINPRUEBA'; contrasena = 'prueba-local' }
    Comprobar 'administrador con PBKDF2 y su contraseña: 204' ($a.Estado -eq 204) "$($a.Estado)"
    $a = Pedir POST '/v1/equipos/PRUEBA-01/accesos-emergencia' @{ numero = 'ADMIN001'; contrasena = 'admin123' }
    Comprobar 'administrador con MD5 (de antes): 204' ($a.Estado -eq 204) "$($a.Estado)"
    $a = Pedir POST '/v1/equipos/PRUEBA-01/accesos-emergencia' @{ numero = 'ADMINPRUEBA'; contrasena = 'otra' }
    Comprobar 'contraseña equivocada: 401, tras un segundo' ($a.Estado -eq 401 -and $a.Ms -ge 1000) "$($a.Estado) en $($a.Ms) ms"
    $a = Pedir POST '/v1/equipos/PRUEBA-01/accesos-emergencia' @{ numero = '20230001'; contrasena = 'alumno123' }
    Comprobar 'un estudiante con su contraseña: 401' ($a.Estado -eq 401)
    Sql "UPDATE usuarios SET activo = 0 WHERE numero_identificador = 'ADMINPRUEBA';" | Out-Null
    $a = Pedir POST '/v1/equipos/PRUEBA-01/accesos-emergencia' @{ numero = 'ADMINPRUEBA'; contrasena = 'prueba-local' }
    Comprobar 'administrador dado de baja: 401' ($a.Estado -eq 401)
    Sql "UPDATE usuarios SET activo = 1 WHERE numero_identificador = 'ADMINPRUEBA';" | Out-Null
    $registro = Get-ChildItem (Join-Path $sitio 'App_Data\registro') -Filter 'api-*.log' | Sort-Object LastWriteTime | Select-Object -Last 1
    $texto = [IO.File]::ReadAllText($registro.FullName)
    Comprobar 'el registro anota los accesos aceptados y rechazados' ($texto -match 'PRUEBA-01 .*«ADMINPRUEBA»: aceptado' -and $texto -match '«ADMINPRUEBA»: rechazado')
    Comprobar 'y nunca la contraseña' ($texto -notmatch 'prueba-local' -and $texto -notmatch 'admin123' -and $texto -notmatch 'alumno123')
    # 0.2.2: van 3 fallos desde esta dirección; con 2 más se bloquea, aunque la contraseña sea buena.
    foreach ($n in 1..2) { $null = Pedir POST '/v1/equipos/PRUEBA-01/accesos-emergencia' @{ numero = 'NOEXISTE'; contrasena = "mal$n" } }
    $a = Pedir POST '/v1/equipos/PRUEBA-01/accesos-emergencia' @{ numero = 'ADMINPRUEBA'; contrasena = 'prueba-local' }
    Comprobar 'tras 5 fallos desde la misma dirección: 429 con Retry-After (0.2.2)' ($a.Estado -eq 429 -and [int]$a.Espera -gt 0) "$($a.Estado) Retry-After $($a.Espera)"

    # ---------------------------------------------------------------------------------
    Paso 'Instalador'
    # De la base y no de la situación: la API puede tener guardada todavía la de cuando estaba retirada.
    $f = Fila 'SELECT idactualizaciones, huella_sha256, tamano FROM actualizaciones WHERE completa = 1 AND retirada_en IS NULL ORDER BY idactualizaciones DESC LIMIT 1'
    $v = [pscustomobject]@{ id = [int]$f[0]; sha256 = $f[1]; tamano = [long]$f[2] }
    Remove-Item (Join-Path $sitio "App_Data\instaladores\$($v.sha256).exe") -ErrorAction SilentlyContinue
    $destino = Join-Path $env:TEMP 'prueba-api-local-instalador.exe'
    $i = Pedir GET "/v1/versiones/$($v.id)/instalador" $null @{} $destino
    $hash = (Get-FileHash $destino -Algorithm SHA256).Hash.ToLowerInvariant()
    Comprobar ("armado desde los trozos de la base: 200, {0:N0} bytes, SHA-256 correcto, en {1} ms" -f $i.Bytes, $i.Ms) ($i.Estado -eq 200 -and $i.Bytes -eq $v.tamano -and $hash -eq $v.sha256 -and $i.ETag -eq "`"$($v.sha256)`"")
    $mitad = [long][math]::Floor($v.tamano / 2)
    $i = Pedir GET "/v1/versiones/$($v.id)/instalador" $null @{ Range = $mitad } $destino
    Comprobar 'desde la mitad: 206 con la parte que falta' ($i.Estado -eq 206 -and $i.Bytes -eq $v.tamano - $mitad -and $i.Rango -eq "bytes $mitad-$($v.tamano - 1)/$($v.tamano)") "$($i.Estado) $($i.Rango)"
    Remove-Item $destino -ErrorAction SilentlyContinue
    Comprobar 'versión que no existe: 404' ((Pedir GET '/v1/versiones/999/instalador').Estado -eq 404)

    # ---------------------------------------------------------------------------------
    Paso '100 equipos mandando su latido a la vez'
    Sql 'FLUSH STATUS;' | Out-Null
    $peticiones = 1..100 | ForEach-Object {
        $p = [Net.HttpWebRequest]::Create("$base/v1/equipos/PRUEBA-C$('{0:000}' -f $_)/latido")
        $p.Method = 'POST'
        $p.ContentType = 'application/json'
        $p.Headers.Add('X-DigLab-Clave', $script:Clave)
        $p.Timeout = 60000
        $bytes = [Text.Encoding]::UTF8.GetBytes("{`"laboratorio`":`"Laboratorio de Computo $((($_ - 1) % 3) + 1)`",`"version`":`"1.4.2.0`",`"estado`":`"libre`",`"segundosEncendido`":3600}")
        $p.ContentLength = $bytes.Length
        $s = $p.GetRequestStream(); $s.Write($bytes, 0, $bytes.Length); $s.Close()
        $p
    }
    $reloj = [Diagnostics.Stopwatch]::StartNew()
    $tareas = $peticiones | ForEach-Object { $_.GetResponseAsync() }
    $con200 = 0
    foreach ($t in $tareas) { try { $r = $t.GetAwaiter().GetResult(); if ([int]$r.StatusCode -eq 200) { $con200++ }; $r.Close() } catch { } }
    $ms = $reloj.ElapsedMilliseconds
    $guardados = [int](Fila "SELECT COUNT(*) FROM equipos_estado WHERE nombre_windows LIKE 'PRUEBA-C%'")[0]
    $maximo = [int]((Fila "SHOW GLOBAL STATUS LIKE 'Max_used_connections'")[1])
    Comprobar "100 latidos: $con200 con 200 y $guardados guardados, en $ms ms" ($con200 -eq 100 -and $guardados -eq 100)
    Comprobar "conexiones a la base: como mucho $maximo a la vez (la API no pasa de 20)" ($maximo -le 22)
}
finally {
    if ($proceso -and -not $proceso.HasExited) { Stop-Process -Id $proceso.Id -Force -ErrorAction SilentlyContinue }
    Remove-Item Env:DIGLAB_API_BD_CADENA -ErrorAction SilentlyContinue
    Remove-Item Env:DIGLAB_API_CLAVE_EQUIPOS -ErrorAction SilentlyContinue
    try { Limpiar } catch { Write-Host "   No se pudo limpiar la base local: $($_.Exception.Message)" -ForegroundColor Yellow }
}

Write-Host ''
$color = if ($script:mal -eq 0) { 'Green' } else { 'Red' }
Write-Host ("== {0} bien, {1} mal" -f $script:bien, $script:mal) -ForegroundColor $color
if ($script:mal -gt 0) { exit 1 }
