-- =============================================================================
-- DigLab 2.0 - Migracion: grupos de laboratorios con sus administradores
-- =============================================================================
-- Pedido del 2026-11-23: "se repartiran administradores para administrar distintos
-- laboratorios". Queda asi:
--   Master (la administracion general) -> grupos de laboratorios -> administradores
--   y personas responsables de cada grupo.
--   - Cada laboratorio esta en un grupo como mucho (laboratorios_grupo).
--   - Cada administrador (tipo 3) o persona responsable (tipo 4) esta en un grupo
--     como mucho (usuarios_grupo). Los administradores de un mismo grupo ven y
--     cambian lo mismo; no ven nada de los otros grupos.
--   - Un administrador SIN grupo es master: ve y hace todo, como hasta ahora. Por eso
--     los administradores de hoy no cambian nada hasta que el master cree grupos.
--   - Una persona responsable sin grupo ve todos los laboratorios, como hasta ahora.
--
-- PERMISOS:
--   digbit_admin (db/07): ya puede todo en la base.
--   digbit_consulta (db/18): leer las tres (la persona responsable de un grupo solo ve
--     sus laboratorios: sin este permiso, los veria todos).
--   digbit_equipo (db/07): leer laboratorios_grupo (la suspension de un estudiante
--     vale solo en los laboratorios del grupo que la puso).
--   Se dan aqui si quien ejecuta esto puede dar permisos (root); si no, sale un AVISO.
--
-- ORDEN: da igual. Sin ella DigLab funciona como antes (todos los administradores
-- son master). Crea tres tablas nuevas y agrega una columna (que empieza vacia) a
-- suspensiones y otra a ciclos_preliminares; no cambia ningun dato: se puede aplicar
-- en horario de clase.
--
-- MariaDB 5.5 (la de la escuela): las fechas no llevan DEFAULT; las pone DigLab
-- con NOW() del servidor, en la zona de DigLab (-06:00), como las demas.
--
-- Repetible: lo que ya esta, lo deja como esta.
--
-- Uso:
--   mysql -u root -p < db/31_grupos.sql
-- =============================================================================

USE teschi_otru;

CREATE TABLE IF NOT EXISTS grupos_laboratorios (
    idgrupos_laboratorios INT          NOT NULL AUTO_INCREMENT,
    nombre                VARCHAR(80)  NOT NULL,
    creado_en             DATETIME     NOT NULL,
    creado_por            INT          NULL,
    PRIMARY KEY (idgrupos_laboratorios),
    UNIQUE KEY uq_grupos_laboratorios_nombre (nombre)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;

-- Un renglon por laboratorio que esta en un grupo; sin renglon, solo lo ve el master.
CREATE TABLE IF NOT EXISTS laboratorios_grupo (
    laboratorios_idlaboratorios INT    NOT NULL,
    grupos_idgrupos             INT    NOT NULL,
    PRIMARY KEY (laboratorios_idlaboratorios),
    KEY idx_laboratorios_grupo_grupo (grupos_idgrupos)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;

-- Un renglon por administrador o persona responsable que esta en un grupo.
CREATE TABLE IF NOT EXISTS usuarios_grupo (
    usuarios_idusuarios         INT    NOT NULL,
    grupos_idgrupos             INT    NOT NULL,
    PRIMARY KEY (usuarios_idusuarios),
    KEY idx_usuarios_grupo_grupo (grupos_idgrupos)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;

-- La suspension de un estudiante vale solo en los laboratorios del grupo que la puso
-- (NULL: la puso la administracion general y vale en todos). Solo si ya esta db/27.
SET @falta := (SELECT COUNT(*) = 0 FROM information_schema.columns
               WHERE table_schema = DATABASE() AND table_name = 'suspensiones' AND column_name = 'grupos_idgrupos');
SET @hay := (SELECT COUNT(*) > 0 FROM information_schema.tables
             WHERE table_schema = DATABASE() AND table_name = 'suspensiones');
SET @sql := IF(@falta AND @hay,
    'ALTER TABLE suspensiones ADD COLUMN grupos_idgrupos INT NULL, ADD KEY idx_suspensiones_grupo (grupos_idgrupos)',
    'SELECT 1 FROM DUAL WHERE 1 = 0');
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;

-- Proximo ciclo por grupo: cada plantilla de horario (guardada, en preparacion o
-- aplicada) es de un grupo, y sus administradores solo ven y aplican las suyas, que solo
-- tocan sus laboratorios. NULL: de los laboratorios sin grupo (las de antes de los grupos
-- quedan ahi, con el master). Solo si ya esta db/16.
SET @falta := (SELECT COUNT(*) = 0 FROM information_schema.columns
               WHERE table_schema = DATABASE() AND table_name = 'ciclos_preliminares' AND column_name = 'grupo_labs');
SET @hay := (SELECT COUNT(*) > 0 FROM information_schema.tables
             WHERE table_schema = DATABASE() AND table_name = 'ciclos_preliminares');
SET @sql := IF(@falta AND @hay,
    'ALTER TABLE ciclos_preliminares ADD COLUMN grupo_labs INT NULL, ADD KEY idx_ciclos_preliminares_grupo (grupo_labs, estado)',
    'SELECT 1 FROM DUAL WHERE 1 = 0');
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;

-- Permisos. Nunca se escribe a mano el origen de una cuenta: en MariaDB 5.5, un
-- GRANT a un 'usuario'@'origen' que no existe la crearia SIN contrasena. Se busca la
-- cuenta que ya existe y solo se le da permiso si quien ejecuta esto puede darlo.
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
    CONCAT('GRANT SELECT ON `', DATABASE(), '`.laboratorios_grupo TO ', @equipo), @nada);
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;
SET @sql := IF(@consulta IS NOT NULL AND @puede_dar,
    CONCAT('GRANT SELECT ON `', DATABASE(), '`.grupos_laboratorios TO ', @consulta), @nada);
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;
SET @sql := IF(@consulta IS NOT NULL AND @puede_dar,
    CONCAT('GRANT SELECT ON `', DATABASE(), '`.laboratorios_grupo TO ', @consulta), @nada);
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;
SET @sql := IF(@consulta IS NOT NULL AND @puede_dar,
    CONCAT('GRANT SELECT ON `', DATABASE(), '`.usuarios_grupo TO ', @consulta), @nada);
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;

SET @sql := CASE
    WHEN (@equipo IS NOT NULL OR @consulta IS NOT NULL) AND @puede_dar THEN
        'SELECT ''permisos de los grupos: digbit_consulta lee los grupos y digbit_equipo lee de que grupo es cada laboratorio'' AS resultado'
    WHEN @equipo IS NOT NULL OR @consulta IS NOT NULL THEN
        'SELECT ''AVISO: este usuario no puede dar permisos. Pide a root que aplique esta misma migracion (db/31). Sin eso, las personas responsables de un grupo ven todos los laboratorios.'' AS resultado'
    WHEN @ve_cuentas THEN
        'SELECT ''No hay usuarios digbit_equipo ni digbit_consulta: no hace falta darles permiso'' AS resultado'
    ELSE
        'SELECT ''AVISO: este usuario no ve las cuentas de MySQL. Si existen digbit_equipo o digbit_consulta, pide a root que aplique esta misma migracion (db/31).'' AS resultado'
END;
PREPARE ejecutar FROM @sql; EXECUTE ejecutar; DEALLOCATE PREPARE ejecutar;

SELECT 'grupos listos' AS resultado,
       (SELECT COUNT(*) FROM grupos_laboratorios) AS grupos,
       (SELECT COUNT(*) FROM laboratorios_grupo) AS laboratorios_en_grupos,
       (SELECT COUNT(*) FROM usuarios_grupo) AS cuentas_en_grupos,
       (SELECT COUNT(*) FROM information_schema.columns
         WHERE table_schema = DATABASE() AND table_name = 'ciclos_preliminares' AND column_name = 'grupo_labs') AS plantillas_por_grupo;
