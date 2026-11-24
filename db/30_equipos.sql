-- =============================================================================
-- DigLab 2.0 - Migracion: el estado de cada equipo y quitar el kiosco por laboratorio
-- =============================================================================
-- Pedido del 2026-11-16 (DigLab 1.3.5):
--   - "Sondeo de las maquinas de acuerdo a su version. Ver cual esta prendida y que
--     version estan": cada equipo del laboratorio (su servicio DigLab.Vigilante, que ya
--     se conecta cada minuto para ver las ordenes) deja aqui su renglon: version,
--     si esta libre o en uso, como va su actualizacion y la ultima orden que cumplio.
--     La administracion lo ve en Laboratorios > Mantenimiento. Un renglon por
--     equipo (su nombre de Windows): se reescribe, no crece.
--   - "Agregar modo de quitar el kiosko desde admin para todas las pcs de un
--     laboratorio": con sin_kiosco = 1, los kioscos de ese laboratorio abren el
--     escritorio sin pedir bitacora; al volver a 0, los que esten libres se reinician
--     (con aviso) y vuelven al inicio de sesion. Va en la base y no en Windows: con
--     Deep Freeze, un cambio en el equipo se perderia al reiniciar.
--   - 2026-11-23: "que se suspendan solamente" en lugar de reiniciarse al terminar
--     cada clase, por laboratorio (al_terminar: reiniciar o suspender). Con
--     suspender, al terminar la clase se cierra la sesion del estudiante y el equipo
--     se suspende. Las bases que ya tenian esta migracion reciben la columna al
--     aplicarla otra vez.
--
-- PERMISOS:
--   digbit_admin (db/07): ya puede todo en la base.
--   digbit_equipo (db/07): LEER laboratorios_kiosco; LEER, INSERTAR y ACTUALIZAR
--     equipos_estado (solo su renglon tiene sentido; si un estudiante con sus
--     credenciales escribiera otro, solo cambiaria lo que se ve en "Sus equipos").
--   digbit_consulta (db/18): leer las dos (la persona responsable ve los equipos).
--   Se dan aqui si quien ejecuta esto puede dar permisos (root); si no, sale un AVISO.
--
-- ORDEN: da igual. Sin ella DigLab funciona como antes: Mantenimiento y
-- "Quitar el kiosco" avisan que falta esta migracion. Crea dos tablas nuevas y no
-- toca ninguna otra: se puede aplicar en horario de clase.
--
-- MariaDB 5.5 (la de la escuela): las fechas no llevan DEFAULT; las pone DigLab
-- con NOW() del servidor, en la zona de DigLab (-06:00), como las demas.
--
-- Repetible: lo que ya esta, lo deja como esta.
--
-- Uso:
--   mysql -u root -p < db/30_equipos.sql
-- =============================================================================

USE teschi_otru;

CREATE TABLE IF NOT EXISTS equipos_estado (
    -- El nombre de Windows del equipo (Environment.MachineName): uno por equipo.
    nombre_windows       VARCHAR(64)   NOT NULL,
    laboratorios_idlaboratorios INT    NULL,
    -- El numero de maquina con que se instalo ("12", "PC-07"), o NULL.
    equipo               VARCHAR(40)   NULL,
    -- La version de DigLab instalada: "1.3.5.0".
    version              VARCHAR(20)   NOT NULL,
    -- libre, en_uso, emergencia, sin_kiosco, escritorio o apagando.
    estado               VARCHAR(20)   NOT NULL,
    -- Hasta cuando lo usa quien registro su bitacora (con estado en_uso), o NULL.
    en_uso_hasta         DATETIME      NULL,
    -- Como va su actualizacion, en palabras: "Descargando la 1.3.5: 45 %".
    actualizacion        VARCHAR(200)  NULL,
    orden_cumplida       INT           NULL,
    orden_cumplida_en    DATETIME      NULL,
    encendido_desde      DATETIME      NULL,
    visto_en             DATETIME      NOT NULL,
    PRIMARY KEY (nombre_windows),
    KEY idx_equipos_estado_laboratorio (laboratorios_idlaboratorios, visto_en)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;

CREATE TABLE IF NOT EXISTS laboratorios_kiosco (
    laboratorios_idlaboratorios INT    NOT NULL,
    -- 1: los kioscos de ese laboratorio abren el escritorio sin bitacora.
    sin_kiosco           TINYINT(1)    NOT NULL DEFAULT 0,
    cambiado_en          DATETIME      NOT NULL,
    cambiado_por         INT           NULL,
    -- Al terminar cada clase: 'reiniciar' (Deep Freeze deja el equipo limpio) o
    -- 'suspender' (se cierra la sesion del estudiante y se suspende).
    al_terminar          VARCHAR(12)   NOT NULL DEFAULT 'reiniciar',
    PRIMARY KEY (laboratorios_idlaboratorios)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;

-- La columna al_terminar, en una base que ya tenia la tabla (MariaDB 5.5 no tiene
-- ADD COLUMN IF NOT EXISTS).
SET @falta := (SELECT COUNT(*) = 0 FROM information_schema.columns
               WHERE table_schema = DATABASE() AND table_name = 'laboratorios_kiosco' AND column_name = 'al_terminar');
SET @sql := IF(@falta,
    'ALTER TABLE laboratorios_kiosco ADD COLUMN al_terminar VARCHAR(12) NOT NULL DEFAULT ''reiniciar''',
    'SELECT 1 FROM DUAL WHERE 1 = 0');
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;

-- Permisos. Nunca se escribe a mano el origen de una cuenta: en MariaDB 5.5, un
-- GRANT a un 'usuario'@'origen' que no existe la crearia SIN contrasena (igual
-- que en db/13, db/19, db/21 y db/25 a db/29).
SET @equipo := (SELECT GRANTEE FROM information_schema.USER_PRIVILEGES
                WHERE GRANTEE LIKE '''digbit\_equipo''@%' LIMIT 1);
SET @consulta := (SELECT GRANTEE FROM information_schema.USER_PRIVILEGES
                  WHERE GRANTEE LIKE '''digbit\_consulta''@%' LIMIT 1);
SET @yo := CONCAT('''', SUBSTRING_INDEX(CURRENT_USER(), '@', 1), '''@''', SUBSTRING_INDEX(CURRENT_USER(), '@', -1), '''');
SET @ve_cuentas := (SELECT COUNT(*) FROM information_schema.USER_PRIVILEGES WHERE GRANTEE <> @yo) > 0;
SET @puede_dar := (SELECT COUNT(*) FROM information_schema.USER_PRIVILEGES WHERE GRANTEE = @yo AND IS_GRANTABLE = 'YES')
                + (SELECT COUNT(*) FROM information_schema.SCHEMA_PRIVILEGES
                   WHERE GRANTEE = @yo AND TABLE_SCHEMA = DATABASE() AND IS_GRANTABLE = 'YES') > 0;
SET @nada := 'SELECT 1 FROM DUAL WHERE 1 = 0';

SET @sql := IF(@equipo IS NOT NULL AND @puede_dar,
    CONCAT('GRANT SELECT, INSERT, UPDATE ON `', DATABASE(), '`.equipos_estado TO ', @equipo), @nada);
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;
SET @sql := IF(@equipo IS NOT NULL AND @puede_dar,
    CONCAT('GRANT SELECT ON `', DATABASE(), '`.laboratorios_kiosco TO ', @equipo), @nada);
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;
SET @sql := IF(@consulta IS NOT NULL AND @puede_dar,
    CONCAT('GRANT SELECT ON `', DATABASE(), '`.equipos_estado TO ', @consulta), @nada);
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;
SET @sql := IF(@consulta IS NOT NULL AND @puede_dar,
    CONCAT('GRANT SELECT ON `', DATABASE(), '`.laboratorios_kiosco TO ', @consulta), @nada);
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;

SET @sql := CASE
    WHEN @equipo IS NOT NULL AND @puede_dar THEN
        'SELECT ''permisos de equipos_estado: digbit_equipo lee y escribe su estado, y lee laboratorios_kiosco'' AS resultado'
    WHEN @equipo IS NOT NULL THEN
        'SELECT ''AVISO: este usuario no puede dar permisos. Pide a root que aplique esta misma migracion (db/30). Sin eso, los equipos que usan digbit_equipo no dejan su estado ni ven si se quito el kiosco.'' AS resultado'
    WHEN @ve_cuentas THEN
        'SELECT ''No hay usuario digbit_equipo: no hace falta darle permiso'' AS resultado'
    ELSE
        'SELECT ''AVISO: este usuario no ve las cuentas de MySQL. Si los equipos entran con digbit_equipo (db/07), pide a root que aplique esta misma migracion (db/30). Si entran con un usuario que ya puede todo en la base, no hace falta.'' AS resultado'
END;
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;

SELECT 'equipos lista' AS resultado,
       (SELECT COUNT(*) FROM equipos_estado) AS equipos,
       (SELECT COUNT(*) FROM laboratorios_kiosco WHERE sin_kiosco = 1) AS laboratorios_sin_kiosco,
       (SELECT COUNT(*) FROM laboratorios_kiosco WHERE al_terminar = 'suspender') AS laboratorios_que_suspenden;
