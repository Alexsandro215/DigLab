-- =============================================================================
-- DigLab en SQL Server 2019: roles, permisos y el disparador que protege las
-- cuentas de administracion. Es lo que en MySQL hacian db/07, 13, 15, 17, 18,
-- 19, 21 a 31 con GRANT y el disparador de db/07.
--
-- Se corre en la base de DigLab despues de 01_esquema.sql, con una cuenta que
-- pueda dar permisos (db_owner o sysadmin). Repetible: lo que ya esta no cambia.
-- No crea inicios de sesion ni pone contrasenas: eso va al final, comentado,
-- para que lo haga quien administra el servidor.
-- =============================================================================
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

-- -----------------------------------------------------------------------------
-- 1) Los cuatro roles. A cada inicio de sesion se le pone UNO.
-- -----------------------------------------------------------------------------
--   rol_diglab_admin    las computadoras de la administracion (y el master): todo
--                       lo de DigLab, leer y escribir; no cambia tablas.
--   rol_diglab_equipo   las computadoras de los laboratorios (kiosco, docentes):
--                       lo justo para el inicio de sesion, las bitacoras y el panel
--                       del docente.
--   rol_diglab_consulta las personas responsables de laboratorio (solo consulta):
--                       solo leer.
--   rol_diglab_api      la API de recuperacion de contrasena por correo (api/):
--                       solo lo de recuperar.
IF DATABASE_PRINCIPAL_ID(N'rol_diglab_admin') IS NULL CREATE ROLE rol_diglab_admin;
IF DATABASE_PRINCIPAL_ID(N'rol_diglab_equipo') IS NULL CREATE ROLE rol_diglab_equipo;
IF DATABASE_PRINCIPAL_ID(N'rol_diglab_consulta') IS NULL CREATE ROLE rol_diglab_consulta;
IF DATABASE_PRINCIPAL_ID(N'rol_diglab_api') IS NULL CREATE ROLE rol_diglab_api;
GO

-- -----------------------------------------------------------------------------
-- 2) Administracion: leer y escribir en todas las tablas.
-- -----------------------------------------------------------------------------
ALTER ROLE db_datareader ADD MEMBER rol_diglab_admin;
ALTER ROLE db_datawriter ADD MEMBER rol_diglab_admin;
GO

-- -----------------------------------------------------------------------------
-- 3) Equipos de los laboratorios (lo de digbit_equipo en MySQL)
-- -----------------------------------------------------------------------------
-- Catalogos, horario, ajustes y lo que el equipo solo consulta.
GRANT SELECT ON dbo.carreras TO rol_diglab_equipo;
GRANT SELECT ON dbo.grupos TO rol_diglab_equipo;
GRANT SELECT ON dbo.semestres TO rol_diglab_equipo;
GRANT SELECT ON dbo.materias TO rol_diglab_equipo;
GRANT SELECT ON dbo.laboratorios TO rol_diglab_equipo;
GRANT SELECT ON dbo.clases TO rol_diglab_equipo;
GRANT SELECT ON dbo.horarios TO rol_diglab_equipo;
GRANT SELECT ON dbo.horario_excepciones TO rol_diglab_equipo;
-- configuracion: solo leer. Nunca INSERT ni UPDATE: un estudiante cambiaria la
-- direccion de "Olvidaste tu contrasena?" por la de una pagina suya.
GRANT SELECT ON dbo.configuracion TO rol_diglab_equipo;
GRANT SELECT ON dbo.fallas_resueltas TO rol_diglab_equipo;
GRANT SELECT ON dbo.suspensiones TO rol_diglab_equipo;
GRANT SELECT ON dbo.memorias_emergencia TO rol_diglab_equipo;
GRANT SELECT ON dbo.actualizaciones TO rol_diglab_equipo;
GRANT SELECT ON dbo.actualizaciones_trozos TO rol_diglab_equipo;
GRANT SELECT ON dbo.ordenes_equipos TO rol_diglab_equipo;
GRANT SELECT ON dbo.laboratorios_kiosco TO rol_diglab_equipo;
GRANT SELECT ON dbo.laboratorios_grupo TO rol_diglab_equipo;

-- Sesiones y bitacoras: leer y anadir. Sin UPDATE ni DELETE: una bitacora
-- entregada no se retoca desde un equipo.
GRANT SELECT, INSERT ON dbo.codigos_accesos TO rol_diglab_equipo;
GRANT SELECT, INSERT ON dbo.registros_bitacoras TO rol_diglab_equipo;
GRANT SELECT, INSERT ON dbo.reportes_profesor TO rol_diglab_equipo;
GRANT SELECT, INSERT ON dbo.asistencias_dadas TO rol_diglab_equipo;
GRANT UPDATE ON dbo.asistencias_dadas (activa, anulada_en, anulada_por) TO rol_diglab_equipo;
GRANT SELECT, INSERT, DELETE ON dbo.asistencias_retiradas TO rol_diglab_equipo;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.personalizacion_clases TO rol_diglab_equipo;
GRANT SELECT, INSERT ON dbo.siia_solicitudes TO rol_diglab_equipo;
GRANT UPDATE ON dbo.siia_solicitudes (nombre, apellido_paterno, apellido_materno, nombre_completo, correo, tipo_siia,
                                      ultimo_intento, intentos, estado) TO rol_diglab_equipo;
GRANT INSERT ON dbo.historial_cambios TO rol_diglab_equipo;
GRANT SELECT, INSERT, UPDATE ON dbo.carrera_grupo_semestre TO rol_diglab_equipo;
GRANT SELECT, INSERT, UPDATE ON dbo.equipos_estado TO rol_diglab_equipo;

-- Usuarios: leer (el inicio de sesion) y cambiar SOLO estas columnas: la
-- contrasena (migracion a PBKDF2 y cambio de contrasena) y el perfil. Sin
-- fk_tipo_usuario: nadie se vuelve administrador desde un equipo.
GRANT SELECT ON dbo.usuarios TO rol_diglab_equipo;
GRANT UPDATE ON dbo.usuarios (password, nombre, apellido_paterno, apellido_materno, correo) TO rol_diglab_equipo;
-- Alta de estudiantes al entrar con la cuenta del SIIA. SQL Server no da INSERT
-- por columna (MySQL si): lo que en MySQL hacia el permiso por columna (solo se
-- crean estudiantes) lo hace el disparador del punto 6.
GRANT INSERT ON dbo.usuarios TO rol_diglab_equipo;
GO

-- -----------------------------------------------------------------------------
-- 4) Responsables de laboratorio: solo leer (lo de digbit_consulta, db/18).
-- -----------------------------------------------------------------------------
-- Todas las tablas de DigLab. No db_datareader: asi una tabla que se agregue
-- despues no se lee sin que alguien lo decida. DigLab comprueba al entrar que
-- esta cuenta no tenga ningun permiso que escriba (CuentaDeConsulta).
GRANT SELECT ON dbo.carreras TO rol_diglab_consulta;
GRANT SELECT ON dbo.grupos TO rol_diglab_consulta;
GRANT SELECT ON dbo.semestres TO rol_diglab_consulta;
GRANT SELECT ON dbo.materias TO rol_diglab_consulta;
GRANT SELECT ON dbo.laboratorios TO rol_diglab_consulta;
GRANT SELECT ON dbo.clases TO rol_diglab_consulta;
GRANT SELECT ON dbo.horarios TO rol_diglab_consulta;
GRANT SELECT ON dbo.horario_excepciones TO rol_diglab_consulta;
GRANT SELECT ON dbo.codigos_accesos TO rol_diglab_consulta;
GRANT SELECT ON dbo.registros_bitacoras TO rol_diglab_consulta;
GRANT SELECT ON dbo.usuarios TO rol_diglab_consulta;
GRANT SELECT ON dbo.carrera_grupo_semestre TO rol_diglab_consulta;
GRANT SELECT ON dbo.configuracion TO rol_diglab_consulta;
GRANT SELECT ON dbo.reportes_profesor TO rol_diglab_consulta;
GRANT SELECT ON dbo.asistencias_retiradas TO rol_diglab_consulta;
GRANT SELECT ON dbo.historial_cambios TO rol_diglab_consulta;
GRANT SELECT ON dbo.asistencias_dadas TO rol_diglab_consulta;
GRANT SELECT ON dbo.ciclos_preliminares TO rol_diglab_consulta;
GRANT SELECT ON dbo.ciclo_profesores TO rol_diglab_consulta;
GRANT SELECT ON dbo.ciclo_cargas TO rol_diglab_consulta;
GRANT SELECT ON dbo.ciclo_franjas TO rol_diglab_consulta;
GRANT SELECT ON dbo.ciclo_recortes TO rol_diglab_consulta;
GRANT SELECT ON dbo.siia_solicitudes TO rol_diglab_consulta;
GRANT SELECT ON dbo.horas_por_asignar TO rol_diglab_consulta;
GRANT SELECT ON dbo.fallas_resueltas TO rol_diglab_consulta;
GRANT SELECT ON dbo.suspensiones TO rol_diglab_consulta;
GRANT SELECT ON dbo.equipos_estado TO rol_diglab_consulta;
GRANT SELECT ON dbo.laboratorios_kiosco TO rol_diglab_consulta;
GRANT SELECT ON dbo.grupos_laboratorios TO rol_diglab_consulta;
GRANT SELECT ON dbo.laboratorios_grupo TO rol_diglab_consulta;
GRANT SELECT ON dbo.usuarios_grupo TO rol_diglab_consulta;
GO

-- -----------------------------------------------------------------------------
-- 5) La API de recuperacion por correo (lo de digbit_api, db/13)
-- -----------------------------------------------------------------------------
-- Cambia la contrasena de un estudiante o docente (es su trabajo), pero no lee
-- las contrasenas guardadas ni toca otras tablas, ni a un administrador (el
-- disparador). Puede borrar las solicitudes de mas de 30 dias.
GRANT SELECT ON dbo.usuarios (idusuarios, numero_identificador, nombre, correo, fk_tipo_usuario, activo) TO rol_diglab_api;
GRANT UPDATE ON dbo.usuarios (password) TO rol_diglab_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.recuperacion_contrasena TO rol_diglab_api;
-- configuracion no: guarda la contrasena de la cuenta de solo consulta y la API no la lee
-- (se quita por si una version anterior de este archivo la dio).
REVOKE SELECT ON dbo.configuracion FROM rol_diglab_api;
GO

-- -----------------------------------------------------------------------------
-- 6) Las cuentas de administracion, fuera del alcance de los equipos y la API
-- -----------------------------------------------------------------------------
-- Los equipos necesitan cambiar contrasenas (la suya y la migracion a PBKDF2) y
-- SQL Server no deja limitarlo a la fila de quien entro. Sin esto, quien leyera
-- la conexion de un equipo podria copiar a una cuenta de administracion un hash
-- cuya contrasena conoce. Con el disparador, los roles de los equipos y de la API
-- no modifican ninguna fila de tipo 3, y solo dan de alta estudiantes (tipo 1).
-- Es el de db/07 (MySQL), con el numero de error 51000 (ErroresBd.DelDisparador).
CREATE OR ALTER TRIGGER dbo.trg_usuarios_admin_protegido ON dbo.usuarios
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF IS_ROLEMEMBER(N'rol_diglab_equipo') = 1 OR IS_ROLEMEMBER(N'rol_diglab_api') = 1
    BEGIN
        IF EXISTS (SELECT 1 FROM deleted WHERE fk_tipo_usuario = 3)
            THROW 51000, N'Las cuentas de administrador no se modifican desde los equipos del laboratorio', 1;
        IF NOT EXISTS (SELECT 1 FROM deleted) AND EXISTS (SELECT 1 FROM inserted WHERE fk_tipo_usuario IS NULL OR fk_tipo_usuario <> 1)
            THROW 51000, N'Desde los equipos del laboratorio solo se dan de alta estudiantes', 1;
    END
END
GO

-- -----------------------------------------------------------------------------
-- 7) Comprobacion
-- -----------------------------------------------------------------------------
SELECT r.name AS rol, COUNT(p.permission_name) AS permisos
FROM sys.database_principals r
LEFT JOIN sys.database_permissions p ON p.grantee_principal_id = r.principal_id
WHERE r.name LIKE N'rol[_]diglab[_]%'
GROUP BY r.name
ORDER BY r.name;
SELECT name AS disparador, is_disabled FROM sys.triggers WHERE name = N'trg_usuarios_admin_protegido';
GO

-- =============================================================================
-- 8) Los inicios de sesion (lo hace quien administra el servidor)
-- =============================================================================
-- Lo mas facil es crear_cuentas.ps1, que hace todo esto pidiendo las contrasenas.
-- A mano: uno por rol, con contrasena propia y larga. El servidor necesita el modo de
-- autenticacion mixto (SQL Server y Windows). Cambia CONTRASENA_... y quita los
-- "-- ". Las contrasenas no van a ningun archivo del repositorio.
--
-- USE master;
-- CREATE LOGIN diglab_admin    WITH PASSWORD = N'CONTRASENA_ADMIN',    CHECK_POLICY = ON, DEFAULT_DATABASE = teschi_otru;
-- CREATE LOGIN diglab_equipo   WITH PASSWORD = N'CONTRASENA_EQUIPO',   CHECK_POLICY = ON, DEFAULT_DATABASE = teschi_otru;
-- CREATE LOGIN diglab_consulta WITH PASSWORD = N'CONTRASENA_CONSULTA', CHECK_POLICY = ON, DEFAULT_DATABASE = teschi_otru;
-- CREATE LOGIN diglab_api      WITH PASSWORD = N'CONTRASENA_API',      CHECK_POLICY = ON, DEFAULT_DATABASE = teschi_otru;
--
-- USE teschi_otru;
-- CREATE USER diglab_admin    FOR LOGIN diglab_admin;    ALTER ROLE rol_diglab_admin    ADD MEMBER diglab_admin;
-- CREATE USER diglab_equipo   FOR LOGIN diglab_equipo;   ALTER ROLE rol_diglab_equipo   ADD MEMBER diglab_equipo;
-- CREATE USER diglab_consulta FOR LOGIN diglab_consulta; ALTER ROLE rol_diglab_consulta ADD MEMBER diglab_consulta;
-- CREATE USER diglab_api      FOR LOGIN diglab_api;      ALTER ROLE rol_diglab_api      ADD MEMBER diglab_api;
--
-- Las responsables de laboratorio entran con diglab_consulta desde cualquier
-- equipo: DigLab lee su usuario y su contrasena de configuracion (como en db/18).
-- Sirve antes o despues de copiar_datos.ps1 (la copia respeta estas dos claves, y
-- esto reemplaza las de la base de antes si ya se copiaron).
-- MERGE configuracion AS d USING (VALUES (N'consulta_usuario', N'diglab_consulta'), (N'consulta_clave', N'CONTRASENA_CONSULTA')) AS o (clave, valor)
--   ON d.clave = o.clave WHEN MATCHED THEN UPDATE SET valor = o.valor WHEN NOT MATCHED THEN INSERT (clave, valor) VALUES (o.clave, o.valor);
