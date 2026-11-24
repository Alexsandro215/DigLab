<?php
// DigLab - API de recuperacion de contrasena: lo comun (configuracion, base de
// datos, respuestas, contrasenas). Ver ../LEEME.md. PHP 7.2 o posterior.

if (!defined('DIGLAB_API')) {
    http_response_code(403);
    exit;
}

// La fecha del correo, en la hora de la escuela.
date_default_timezone_set('America/Mexico_City');

/** Sin mbstring: cada caracter UTF-8 cuenta uno (los bytes de continuacion no cuentan). */
function utf8_decode_seguro($texto)
{
    return preg_replace('/[\x80-\xBF]/', '', $texto);
}

/**
 * El largo de un texto como lo cuenta DigLab (string.Length de .NET, en
 * ReglasCuenta): en unidades UTF-16, asi que un emoji cuenta 2. Con esto la
 * API acepta y rechaza las mismas contrasenas que DigLab.
 */
function largo_como_diglab($texto)
{
    if (function_exists('mb_convert_encoding')) {
        return intdiv(strlen(mb_convert_encoding((string)$texto, 'UTF-16LE', 'UTF-8')), 2);
    }

    // Sin mbstring: uno por caracter y dos por los de 4 bytes (los que .NET parte en dos).
    return strlen(utf8_decode_seguro((string)$texto)) + preg_match_all('/[\xF0-\xF7]/', (string)$texto);
}

/**
 * Si el texto es solo espacios (o esta vacio), como string.IsNullOrWhiteSpace
 * de .NET: U+0009 a U+000D (tabulador, saltos...), los separadores de Unicode
 * (Z: espacio, espacio duro, de ancho fijo...) y U+0085. La clase va escrita y
 * no con \s: con /u, \s de PCRE tambien toma U+180E, que .NET no cuenta.
 */
function solo_espacios($texto)
{
    return preg_match('/\A[\x{9}-\x{D}\x{85}\p{Z}]*\z/u', (string)$texto) === 1;
}

/**
 * La configuracion: config.php junto a recuperar.php, o la ruta de la variable
 * DIGLAB_API_CONFIG (para guardarlo fuera de la carpeta publica, con SetEnv en
 * el .htaccess, y para las pruebas).
 */
function cfg()
{
    static $c = null;
    if ($c === null) {
        $ruta = getenv('DIGLAB_API_CONFIG')
            ?: (isset($_SERVER['DIGLAB_API_CONFIG']) ? (string)$_SERVER['DIGLAB_API_CONFIG'] : '')
            ?: (isset($_SERVER['REDIRECT_DIGLAB_API_CONFIG']) ? (string)$_SERVER['REDIRECT_DIGLAB_API_CONFIG'] : '')
            ?: __DIR__ . '/../config.php';
        if (!is_file($ruta)) {
            error_log('DigLab API: falta config.php');
            responder(500, false, 'El servicio de recuperación no está configurado. Avisa a la persona responsable del laboratorio.');
        }

        $c = require $ruta;
    }

    return $c;
}

/** Responde en JSON y termina. */
function responder($http, $ok, $mensaje, array $extra = array())
{
    http_response_code($http);
    header('Content-Type: application/json; charset=utf-8');
    header('Cache-Control: no-store');
    header('X-Content-Type-Options: nosniff');
    echo json_encode(array_merge(array('ok' => $ok, 'mensaje' => $mensaje), $extra), JSON_UNESCAPED_UNICODE);
    exit;
}

/**
 * La fecha y hora del centro de Mexico (UTC-6 todo el ano) con el reloj del servidor de SQL
 * Server, aunque este vaya en UTC: la misma que usa DigLab (Bd.Ahora). Va dentro del texto
 * de las consultas.
 */
const AHORA = "CAST(SWITCHOFFSET(SYSDATETIMEOFFSET(), '-06:00') AS DATETIME2(0))";

/**
 * Conexion a la base de DigLab en SQL Server. bd_driver en config.php dice con que la
 * abre PHP, segun lo que tenga el hosting: 'sqlsrv' (el controlador de Microsoft,
 * pdo_sqlsrv; Windows y Linux), 'dblib' (FreeTDS, pdo_dblib; muchos hostings Linux) u
 * 'odbc' (pdo_odbc con "ODBC Driver 17/18 for SQL Server"). Cifrada, aceptando el
 * certificado que tenga el servidor (como DigLab).
 */
function bd()
{
    static $pdo = null;
    if ($pdo === null) {
        $c = cfg();
        $servidor = $c['bd_servidor'] . (isset($c['bd_puerto']) && (int)$c['bd_puerto'] > 0 ? ',' . (int)$c['bd_puerto'] : '');
        $driver = isset($c['bd_driver']) ? (string)$c['bd_driver'] : 'sqlsrv';
        $opciones = array(
            PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
            PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        );
        if ($driver === 'dblib') {
            $dsn = 'dblib:host=' . str_replace(',', ':', $servidor) . ';dbname=' . $c['bd_nombre'] . ';charset=UTF-8';
            $opciones[PDO::ATTR_TIMEOUT] = 10;
        } elseif ($driver === 'odbc') {
            $controlador = isset($c['bd_odbc']) ? (string)$c['bd_odbc'] : 'ODBC Driver 17 for SQL Server';
            $dsn = 'odbc:Driver={' . $controlador . '};Server=' . $servidor . ';Database=' . $c['bd_nombre']
                . ';Encrypt=yes;TrustServerCertificate=yes';
        } else {
            $dsn = 'sqlsrv:Server=' . $servidor . ';Database=' . $c['bd_nombre'] . ';LoginTimeout=10;Encrypt=1;TrustServerCertificate=1';
        }

        $pdo = new PDO($dsn, $c['bd_usuario'], $c['bd_contrasena'], $opciones);
    }

    return $pdo;
}

/** Una fila (o null). */
function fila($sql, array $parametros = array())
{
    $consulta = bd()->prepare($sql);
    $consulta->execute($parametros);
    $resultado = $consulta->fetch();
    return $resultado === false ? null : $resultado;
}

/** Un valor (o null). */
function valor($sql, array $parametros = array())
{
    $consulta = bd()->prepare($sql);
    $consulta->execute($parametros);
    $resultado = $consulta->fetchColumn();
    return $resultado === false ? null : $resultado;
}

function ejecutar($sql, array $parametros = array())
{
    $consulta = bd()->prepare($sql);
    $consulta->execute($parametros);
    return $consulta->rowCount();
}

/** El numero de error de SQL Server (18456, 229, 208...) de una excepcion de PDO, o 0. */
function codigo_bd(PDOException $e)
{
    if (is_array($e->errorInfo) && !empty($e->errorInfo[1])) {
        return (int)$e->errorInfo[1];
    }

    // Al conectar a veces no hay errorInfo: el numero va en el mensaje ("SQLSTATE[28000]: [...] Login failed ... (18456)").
    if (preg_match('/\b(18456|4060|916|229|230|208|207)\b/', $e->getMessage(), $m)) {
        return (int)$m[1];
    }

    return 0;
}

/** El SQLSTATE de una excepcion de PDO ("08001", "42S02"...). */
function estado_bd(PDOException $e)
{
    if (is_array($e->errorInfo) && !empty($e->errorInfo[0])) {
        return (string)$e->errorInfo[0];
    }

    return preg_match('/SQLSTATE\[(\w{5})\]/', $e->getMessage(), $m) ? $m[1] : (string)$e->getCode();
}

/**
 * Que le pasa a la base, con la causa y que revisar, para quien prueba la API
 * (Probar, en los Ajustes de DigLab, y probar_correo.php).
 */
function problema_de_base(PDOException $e)
{
    $n = codigo_bd($e);
    $estado = estado_bd($e);
    if ($n === 208 || $estado === '42S02') {
        return 'a la base le faltan las tablas de DigLab (db/sqlserver/01_esquema.sql).';
    }

    if ($n === 207 || $estado === '42S22') {
        return 'a la tabla de códigos le faltan columnas de esta versión (db/sqlserver/01_esquema.sql).';
    }

    if ($n === 229 || $n === 230) {
        return 'al usuario de la base le faltan permisos: ponlo en el rol rol_diglab_api (db/sqlserver/02_seguridad.sql; '
            . 'el usuario de los equipos, diglab_equipo, no sirve para esto).';
    }

    if ($n === 18456) {
        return 'el usuario o la contraseña no son correctos (bd_usuario y bd_contrasena en su config.php).';
    }

    if ($n === 4060 || $n === 916) {
        return 'ese usuario no puede entrar en la base ' . cfg()['bd_nombre'] . ' (bd_nombre en su config.php).';
    }

    if (in_array($estado, array('08001', '08S01', 'HYT00', '08004'), true)) {
        return 'no llega al servidor de la base (bd_servidor y bd_puerto en su config.php). '
            . 'Si la base solo admite ciertas direcciones, hay que permitir la del hosting.';
    }

    if ($e->getMessage() !== '' && stripos($e->getMessage(), 'could not find driver') !== false) {
        return 'PHP no tiene el controlador de SQL Server de bd_driver en su config.php (pdo_sqlsrv, pdo_dblib o pdo_odbc).';
    }

    return 'revisa los datos de la base en su config.php (error ' . $n . ', ' . $estado . ').';
}

/** Si la base tiene usuarios.activo (db/08): sin ella nadie esta dado de baja. */
function tiene_bajas()
{
    static $tiene = null;
    if ($tiene === null) {
        $tiene = (int)valor("SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'usuarios' AND COLUMN_NAME = 'activo'") > 0;
    }

    return $tiene;
}

/** La IP de quien llama (la del equipo o la de la red de la escuela). */
function ip_cliente()
{
    return substr(isset($_SERVER['REMOTE_ADDR']) ? (string)$_SERVER['REMOTE_ADDR'] : '', 0, 45);
}

function es_https()
{
    if (!empty($_SERVER['HTTPS']) && strtolower((string)$_SERVER['HTTPS']) !== 'off') {
        return true;
    }

    // Detras del proxy del hosting.
    return isset($_SERVER['HTTP_X_FORWARDED_PROTO']) && strtolower((string)$_SERVER['HTTP_X_FORWARDED_PROTO']) === 'https';
}

/** Lo que mando DigLab: formulario (lo normal) o JSON. */
function entrada()
{
    $tipo = isset($_SERVER['CONTENT_TYPE']) ? strtolower((string)$_SERVER['CONTENT_TYPE']) : '';
    if (strpos($tipo, 'application/json') !== false) {
        $datos = json_decode((string)file_get_contents('php://input'), true);
        return is_array($datos) ? $datos : array();
    }

    return $_POST;
}

function texto(array $datos, $clave, $largo)
{
    $valor = isset($datos[$clave]) && is_scalar($datos[$clave]) ? (string)$datos[$clave] : '';
    return mb_substr_seguro($valor, $largo);
}

/** Corta a un largo maximo sin romper un caracter UTF-8 (sin depender de mbstring). */
function mb_substr_seguro($texto, $largo)
{
    if (strlen($texto) <= $largo) {
        return $texto;
    }

    return function_exists('mb_strcut') ? mb_strcut($texto, 0, $largo, 'UTF-8') : substr($texto, 0, $largo);
}

/**
 * La contrasena en el formato que comprueba DigLab (conexion/Contrasenas.cs):
 * pbkdf2-sha256$<iteraciones>$<sal en base64>$<hash en base64>, con 16 bytes de
 * sal, 32 de hash y SHA-256. Rfc2898DeriveBytes de .NET pasa la contrasena a
 * UTF-8, que es como llega aqui.
 */
function hash_contrasena($contrasena)
{
    $iteraciones = 100000;
    $sal = random_bytes(16);
    $hash = hash_pbkdf2('sha256', $contrasena, $sal, $iteraciones, 32, true);
    return 'pbkdf2-sha256$' . $iteraciones . '$' . base64_encode($sal) . '$' . base64_encode($hash);
}

/** El codigo guardado: HMAC con el secreto y atado al usuario (no sirve para otro). */
function hash_codigo($idUsuario, $codigo)
{
    return hash_hmac('sha256', $idUsuario . ':' . $codigo, (string)cfg()['secreto']);
}

/** El correo al que salio un codigo, sin guardarlo en claro: si la cuenta cambia de correo, el codigo deja de valer. */
function hash_correo($correo)
{
    return hash_hmac('sha256', 'correo:' . strtolower(trim((string)$correo)), (string)cfg()['secreto']);
}

/** "a***@teschi.edu.mx": para que sepa a donde le llego, sin ensenarlo entero. */
function ocultar_correo($correo)
{
    $arroba = strrpos($correo, '@');
    if ($arroba === false || $arroba < 1) {
        return '***';
    }

    $local = substr($correo, 0, $arroba);
    $visibles = strlen($local) > 4 ? 2 : 1;
    return substr($local, 0, $visibles) . str_repeat('*', 3) . substr($correo, $arroba);
}
