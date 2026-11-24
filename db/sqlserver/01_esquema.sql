-- =============================================================================
-- DigLab: esquema completo para SQL Server 2019 (lo que dejan las migraciones db/01 a db/31 en MySQL).
-- Generado con convertir_esquema.py; ver db/sqlserver/LEEME.md. Repetible: no hace nada si la tabla ya existe.
-- =============================================================================
SET NOCOUNT ON;
-- Los indices filtrados (unicos con NULL) los exigen; DigLab (SqlClient) ya los trae encendidos.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

IF OBJECT_ID(N'dbo.actualizaciones', N'U') IS NULL
CREATE TABLE dbo.[actualizaciones] (
    [idactualizaciones] INT IDENTITY(1,1) NOT NULL,
    [version] NVARCHAR(20) NOT NULL,
    [archivo] NVARCHAR(120) NOT NULL,
    [tamano] BIGINT NOT NULL,
    [huella_sha256] NCHAR(64) NOT NULL,
    [trozos] INT NOT NULL,
    [notas] NVARCHAR(500) NULL,
    [completa] TINYINT NOT NULL CONSTRAINT [DF_actualizaciones_completa] DEFAULT 0,
    [publicada_en] DATETIME2(0) NOT NULL,
    [publicada_por] INT NULL,
    [retirada_en] DATETIME2(0) NULL,
    [retirada_por] INT NULL,
    CONSTRAINT [PK_actualizaciones] PRIMARY KEY ([idactualizaciones])
);

IF OBJECT_ID(N'dbo.actualizaciones_trozos', N'U') IS NULL
CREATE TABLE dbo.[actualizaciones_trozos] (
    [idactualizaciones] INT NOT NULL,
    [numero] INT NOT NULL,
    [datos] VARBINARY(MAX) NOT NULL,
    CONSTRAINT [PK_actualizaciones_trozos] PRIMARY KEY ([idactualizaciones], [numero])
);

IF OBJECT_ID(N'dbo.asistencias_dadas', N'U') IS NULL
CREATE TABLE dbo.[asistencias_dadas] (
    [idasistencias_dadas] INT IDENTITY(1,1) NOT NULL,
    [fk_clase] INT NOT NULL,
    [fecha] DATE NOT NULL,
    [fk_alumno] INT NOT NULL,
    [fk_codigo_accesos] INT NOT NULL,
    [fk_profesor] INT NOT NULL,
    [dada_en] DATETIME2(0) NOT NULL,
    [motivo] NVARCHAR(20) NOT NULL,
    [numero_computadora] NVARCHAR(100) NULL,
    [comentario] NVARCHAR(200) NULL,
    [dada_desde] NVARCHAR(120) NULL,
    [activa] TINYINT NULL CONSTRAINT [DF_asistencias_dadas_activa] DEFAULT 1,
    [anulada_en] DATETIME2(0) NULL,
    [anulada_por] INT NULL,
    CONSTRAINT [PK_asistencias_dadas] PRIMARY KEY ([idasistencias_dadas])
);

IF OBJECT_ID(N'dbo.asistencias_retiradas', N'U') IS NULL
CREATE TABLE dbo.[asistencias_retiradas] (
    [fk_bitacora] INT NOT NULL,
    [fk_profesor] INT NOT NULL,
    [retirada_en] DATETIME2(0) NOT NULL,
    CONSTRAINT [PK_asistencias_retiradas] PRIMARY KEY ([fk_bitacora])
);

IF OBJECT_ID(N'dbo.carrera_grupo_semestre', N'U') IS NULL
CREATE TABLE dbo.[carrera_grupo_semestre] (
    [idcarrera_grupo_semestre] INT IDENTITY(1,1) NOT NULL,
    [usuarios_numero_identificador] INT NOT NULL,
    [carreras_idcarreras] INT NULL,
    [grupos_idgrupos] INT NULL,
    [semestres_idsemestres] INT NULL,
    CONSTRAINT [PK_carrera_grupo_semestre] PRIMARY KEY ([idcarrera_grupo_semestre])
);

IF OBJECT_ID(N'dbo.carreras', N'U') IS NULL
CREATE TABLE dbo.[carreras] (
    [idcarreras] INT IDENTITY(1,1) NOT NULL,
    [nombre_carrera] NVARCHAR(120) NOT NULL,
    CONSTRAINT [PK_carreras] PRIMARY KEY ([idcarreras])
);

IF OBJECT_ID(N'dbo.ciclo_cargas', N'U') IS NULL
CREATE TABLE dbo.[ciclo_cargas] (
    [idcarga] INT IDENTITY(1,1) NOT NULL,
    [idciclo] INT NOT NULL,
    [profesor] INT NULL,
    [grupo] INT NOT NULL,
    [materia] INT NOT NULL,
    [quitada] TINYINT NOT NULL CONSTRAINT [DF_ciclo_cargas_quitada] DEFAULT 0,
    [clase_origen] INT NULL,
    [profesor_origen] INT NULL,
    [grupo_origen] INT NULL,
    [materia_origen] INT NULL,
    [horario_origen] NVARCHAR(1000) NULL,
    [clase_publicada] INT NULL,
    [carga_origen] INT NULL,
    CONSTRAINT [PK_ciclo_cargas] PRIMARY KEY ([idcarga])
);

IF OBJECT_ID(N'dbo.ciclo_franjas', N'U') IS NULL
CREATE TABLE dbo.[ciclo_franjas] (
    [idfranja] INT IDENTITY(1,1) NOT NULL,
    [idcarga] INT NOT NULL,
    [laboratorio] INT NOT NULL,
    [dia_semana] TINYINT NOT NULL,
    [hora_inicio] TIME(0) NOT NULL,
    [hora_fin] TIME(0) NOT NULL,
    CONSTRAINT [PK_ciclo_franjas] PRIMARY KEY ([idfranja])
);

IF OBJECT_ID(N'dbo.ciclo_profesores', N'U') IS NULL
CREATE TABLE dbo.[ciclo_profesores] (
    [idciclo] INT NOT NULL,
    [profesor] INT NOT NULL,
    [estado] NVARCHAR(11) NOT NULL CONSTRAINT [DF_ciclo_profesores_estado] DEFAULT N'por_revisar',
    CONSTRAINT [PK_ciclo_profesores] PRIMARY KEY ([idciclo], [profesor]),
    CONSTRAINT [CK_ciclo_profesores_estado] CHECK ([estado] IN (N'por_revisar', N'revisado', N'no_sigue'))
);

IF OBJECT_ID(N'dbo.ciclo_recortes', N'U') IS NULL
CREATE TABLE dbo.[ciclo_recortes] (
    [idciclo] INT NOT NULL,
    [clase] INT NOT NULL,
    [hasta_antes] DATE NOT NULL,
    CONSTRAINT [PK_ciclo_recortes] PRIMARY KEY ([idciclo], [clase])
);

IF OBJECT_ID(N'dbo.ciclos_preliminares', N'U') IS NULL
CREATE TABLE dbo.[ciclos_preliminares] (
    [idciclo] INT IDENTITY(1,1) NOT NULL,
    [nombre] NVARCHAR(60) NOT NULL,
    [desde] DATE NULL,
    [hasta] DATE NULL,
    [copiado_del] DATE NULL,
    [origen_ciclo] INT NULL,
    [estado] NVARCHAR(9) NOT NULL CONSTRAINT [DF_ciclos_preliminares_estado] DEFAULT N'borrador',
    [creado_por] INT NULL,
    [creado_en] DATETIME2(0) NOT NULL,
    [cambiado_en] DATETIME2(0) NULL,
    [cambiado_por] INT NULL,
    [fin_anterior] DATE NULL,
    [publicado_por] INT NULL,
    [publicado_en] DATETIME2(0) NULL,
    [grupo_labs] INT NULL,
    CONSTRAINT [PK_ciclos_preliminares] PRIMARY KEY ([idciclo]),
    CONSTRAINT [CK_ciclos_preliminares_estado] CHECK ([estado] IN (N'borrador', N'publicado', N'guardado'))
);

IF OBJECT_ID(N'dbo.clases', N'U') IS NULL
CREATE TABLE dbo.[clases] (
    [idclases] INT IDENTITY(1,1) NOT NULL,
    [usuarios_idusuarios] INT NOT NULL,
    [grupos_idgrupos] INT NOT NULL,
    [materias_id_materia] INT NOT NULL,
    [codigo] NVARCHAR(16) NOT NULL,
    [vigente_desde] DATE NOT NULL,
    [vigente_hasta] DATE NOT NULL,
    [activa] TINYINT NOT NULL CONSTRAINT [DF_clases_activa] DEFAULT 1,
    [creada_por] INT NULL,
    [creada_en] DATETIME2(0) NOT NULL,
    CONSTRAINT [PK_clases] PRIMARY KEY ([idclases])
);

IF OBJECT_ID(N'dbo.codigos_accesos', N'U') IS NULL
CREATE TABLE dbo.[codigos_accesos] (
    [idcodigos_accesos] INT IDENTITY(1,1) NOT NULL,
    [codigo] NVARCHAR(100) NOT NULL,
    [hora_registro] DATETIME2(0) NOT NULL,
    [fecha] DATE NULL,
    [hora_entrada] TIME(0) NULL,
    [hora_salida] TIME(0) NULL,
    [materias_id_materia] INT NULL,
    [grupos_idgrupos] INT NULL,
    [laboratorios_idlaboratorios] INT NULL,
    [usuarios_idusuarios] INT NULL,
    [horarios_idhorarios] INT NULL,
    [horario_excepciones_id] INT NULL,
    CONSTRAINT [PK_codigos_accesos] PRIMARY KEY ([idcodigos_accesos])
);

IF OBJECT_ID(N'dbo.configuracion', N'U') IS NULL
CREATE TABLE dbo.[configuracion] (
    [clave] NVARCHAR(64) NOT NULL,
    [valor] NVARCHAR(500) NULL,
    CONSTRAINT [PK_configuracion] PRIMARY KEY ([clave])
);

IF OBJECT_ID(N'dbo.equipos_estado', N'U') IS NULL
CREATE TABLE dbo.[equipos_estado] (
    [nombre_windows] NVARCHAR(64) NOT NULL,
    [laboratorios_idlaboratorios] INT NULL,
    [equipo] NVARCHAR(40) NULL,
    [version] NVARCHAR(20) NOT NULL,
    [estado] NVARCHAR(20) NOT NULL,
    [en_uso_hasta] DATETIME2(0) NULL,
    [actualizacion] NVARCHAR(200) NULL,
    [orden_cumplida] INT NULL,
    [orden_cumplida_en] DATETIME2(0) NULL,
    [encendido_desde] DATETIME2(0) NULL,
    [visto_en] DATETIME2(0) NOT NULL,
    CONSTRAINT [PK_equipos_estado] PRIMARY KEY ([nombre_windows])
);

IF OBJECT_ID(N'dbo.fallas_resueltas', N'U') IS NULL
CREATE TABLE dbo.[fallas_resueltas] (
    [idfallas_resueltas] INT IDENTITY(1,1) NOT NULL,
    [origen] NVARCHAR(10) NOT NULL,
    [registro_id] INT NOT NULL,
    [resuelta_en] DATETIME2(0) NOT NULL,
    [resuelta_por] INT NULL,
    [nota] NVARCHAR(200) NULL,
    CONSTRAINT [PK_fallas_resueltas] PRIMARY KEY ([idfallas_resueltas])
);

IF OBJECT_ID(N'dbo.grupos', N'U') IS NULL
CREATE TABLE dbo.[grupos] (
    [idgrupos] INT IDENTITY(1,1) NOT NULL,
    [nombre_grupo] NVARCHAR(100) NOT NULL,
    [Carrera_id] INT NULL,
    CONSTRAINT [PK_grupos] PRIMARY KEY ([idgrupos])
);

IF OBJECT_ID(N'dbo.grupos_laboratorios', N'U') IS NULL
CREATE TABLE dbo.[grupos_laboratorios] (
    [idgrupos_laboratorios] INT IDENTITY(1,1) NOT NULL,
    [nombre] NVARCHAR(80) NOT NULL,
    [creado_en] DATETIME2(0) NOT NULL,
    [creado_por] INT NULL,
    CONSTRAINT [PK_grupos_laboratorios] PRIMARY KEY ([idgrupos_laboratorios])
);

IF OBJECT_ID(N'dbo.historial_cambios', N'U') IS NULL
CREATE TABLE dbo.[historial_cambios] (
    [idhistorial_cambios] INT IDENTITY(1,1) NOT NULL,
    [cuando] DATETIME2(0) NOT NULL,
    [usuario_id] INT NULL,
    [usuario] NVARCHAR(45) NULL,
    [tipo] NVARCHAR(20) NOT NULL,
    [accion] NVARCHAR(20) NOT NULL,
    [tabla] NVARCHAR(40) NOT NULL,
    [registro_id] INT NULL,
    [laboratorio_id] INT NULL,
    [fecha] DATE NULL,
    [descripcion] NVARCHAR(500) NOT NULL,
    [antes] NVARCHAR(MAX) NULL,
    [despues] NVARCHAR(MAX) NULL,
    CONSTRAINT [PK_historial_cambios] PRIMARY KEY ([idhistorial_cambios])
);

IF OBJECT_ID(N'dbo.horario_excepciones', N'U') IS NULL
CREATE TABLE dbo.[horario_excepciones] (
    [idhorario_excepciones] INT IDENTITY(1,1) NOT NULL,
    [tipo] NVARCHAR(9) NOT NULL,
    [fecha] DATE NOT NULL,
    [horarios_idhorarios] INT NULL,
    [clases_idclases] INT NULL,
    [laboratorios_idlaboratorios] INT NULL,
    [hora_inicio] TIME(0) NULL,
    [hora_fin] TIME(0) NULL,
    [motivo] NVARCHAR(200) NULL,
    [creada_por] INT NULL,
    [creada_en] DATETIME2(0) NOT NULL,
    CONSTRAINT [PK_horario_excepciones] PRIMARY KEY ([idhorario_excepciones]),
    CONSTRAINT [CK_horario_excepciones_tipo] CHECK ([tipo] IN (N'cancelada', N'extra'))
);

IF OBJECT_ID(N'dbo.horarios', N'U') IS NULL
CREATE TABLE dbo.[horarios] (
    [idhorarios] INT IDENTITY(1,1) NOT NULL,
    [clases_idclases] INT NOT NULL,
    [laboratorios_idlaboratorios] INT NOT NULL,
    [dia_semana] TINYINT NOT NULL,
    [hora_inicio] TIME(0) NOT NULL,
    [hora_fin] TIME(0) NOT NULL,
    [vigente_desde] DATE NULL,
    [vigente_hasta] DATE NULL,
    CONSTRAINT [PK_horarios] PRIMARY KEY ([idhorarios]),
    CONSTRAINT [chk_horarios_dia] CHECK (dia_semana BETWEEN 1 AND 7),
    CONSTRAINT [chk_horarios_horas] CHECK (hora_fin > hora_inicio)
);

IF OBJECT_ID(N'dbo.horas_por_asignar', N'U') IS NULL
CREATE TABLE dbo.[horas_por_asignar] (
    [idhoras_por_asignar] INT IDENTITY(1,1) NOT NULL,
    [clases_idclases] INT NOT NULL,
    [minutos] INT NOT NULL,
    [minutos_originales] INT NOT NULL,
    [laboratorio_id] INT NULL,
    [dia_semana] TINYINT NOT NULL,
    [hora_inicio] TIME(0) NOT NULL,
    [hora_fin] TIME(0) NOT NULL,
    [desde] DATE NOT NULL,
    [motivo] NVARCHAR(12) NOT NULL,
    [creada_en] DATETIME2(0) NOT NULL,
    [creada_por] INT NULL,
    [estado] NVARCHAR(14) NOT NULL CONSTRAINT [DF_horas_por_asignar_estado] DEFAULT N'pendiente',
    [resuelta_en] DATETIME2(0) NULL,
    [resuelta_por] INT NULL,
    CONSTRAINT [PK_horas_por_asignar] PRIMARY KEY ([idhoras_por_asignar])
);

IF OBJECT_ID(N'dbo.laboratorios', N'U') IS NULL
CREATE TABLE dbo.[laboratorios] (
    [idlaboratorios] INT IDENTITY(1,1) NOT NULL,
    [nombre_laboratorio] NVARCHAR(80) NOT NULL,
    [activo] TINYINT NOT NULL CONSTRAINT [DF_laboratorios_activo] DEFAULT 1,
    [modo_codigo] NVARCHAR(10) NOT NULL CONSTRAINT [DF_laboratorios_modo_codigo] DEFAULT N'fijo',
    CONSTRAINT [PK_laboratorios] PRIMARY KEY ([idlaboratorios]),
    CONSTRAINT [CK_laboratorios_modo_codigo] CHECK ([modo_codigo] IN (N'fijo', N'renovable', N'sin_codigo'))
);

IF OBJECT_ID(N'dbo.laboratorios_grupo', N'U') IS NULL
CREATE TABLE dbo.[laboratorios_grupo] (
    [laboratorios_idlaboratorios] INT NOT NULL,
    [grupos_idgrupos] INT NOT NULL,
    CONSTRAINT [PK_laboratorios_grupo] PRIMARY KEY ([laboratorios_idlaboratorios])
);

IF OBJECT_ID(N'dbo.laboratorios_kiosco', N'U') IS NULL
CREATE TABLE dbo.[laboratorios_kiosco] (
    [laboratorios_idlaboratorios] INT NOT NULL,
    [sin_kiosco] TINYINT NOT NULL CONSTRAINT [DF_laboratorios_kiosco_sin_kiosco] DEFAULT 0,
    [cambiado_en] DATETIME2(0) NOT NULL,
    [cambiado_por] INT NULL,
    [al_terminar] NVARCHAR(12) NOT NULL CONSTRAINT [DF_laboratorios_kiosco_al_terminar] DEFAULT N'reiniciar',
    CONSTRAINT [PK_laboratorios_kiosco] PRIMARY KEY ([laboratorios_idlaboratorios])
);

IF OBJECT_ID(N'dbo.materias', N'U') IS NULL
CREATE TABLE dbo.[materias] (
    [id_materia] INT IDENTITY(1,1) NOT NULL,
    [nombre_materia] NVARCHAR(120) NOT NULL,
    [idcarreras] INT NULL,
    CONSTRAINT [PK_materias] PRIMARY KEY ([id_materia])
);

IF OBJECT_ID(N'dbo.memorias_emergencia', N'U') IS NULL
CREATE TABLE dbo.[memorias_emergencia] (
    [idmemorias_emergencia] INT IDENTITY(1,1) NOT NULL,
    [nombre] NVARCHAR(80) NOT NULL,
    [modelo] NVARCHAR(120) NULL,
    [huella] NVARCHAR(255) NOT NULL,
    [agregada_en] DATETIME2(0) NOT NULL,
    [agregada_por] INT NULL,
    [quitada_en] DATETIME2(0) NULL,
    [quitada_por] INT NULL,
    CONSTRAINT [PK_memorias_emergencia] PRIMARY KEY ([idmemorias_emergencia])
);

IF OBJECT_ID(N'dbo.ordenes_equipos', N'U') IS NULL
CREATE TABLE dbo.[ordenes_equipos] (
    [idordenes_equipos] INT IDENTITY(1,1) NOT NULL,
    [tipo] NVARCHAR(20) NOT NULL,
    [laboratorios_idlaboratorios] INT NULL,
    [creada_en] DATETIME2(0) NOT NULL,
    [creada_por] INT NULL,
    [caduca_en] DATETIME2(0) NOT NULL,
    CONSTRAINT [PK_ordenes_equipos] PRIMARY KEY ([idordenes_equipos])
);

IF OBJECT_ID(N'dbo.personalizacion_clases', N'U') IS NULL
CREATE TABLE dbo.[personalizacion_clases] (
    [fk_profesor] INT NOT NULL,
    [fk_materia] INT NOT NULL,
    [fk_grupo] INT NOT NULL CONSTRAINT [DF_personalizacion_clases_fk_grupo] DEFAULT 0,
    [color] NVARCHAR(7) NULL,
    [nombre_corto] NVARCHAR(24) NULL,
    [imagen] VARBINARY(MAX) NULL,
    [imagen_sha1] NCHAR(40) NULL,
    [actualizado_en] DATETIME2(0) NOT NULL,
    CONSTRAINT [PK_personalizacion_clases] PRIMARY KEY ([fk_profesor], [fk_materia], [fk_grupo])
);

IF OBJECT_ID(N'dbo.recuperacion_contrasena', N'U') IS NULL
CREATE TABLE dbo.[recuperacion_contrasena] (
    [idrecuperacion] INT IDENTITY(1,1) NOT NULL,
    [usuario_id] INT NULL,
    [matricula] NVARCHAR(45) NOT NULL,
    [codigo_hash] NCHAR(64) NULL,
    [correo_hash] NCHAR(64) NULL,
    [creado_en] DATETIME2(0) NOT NULL,
    [expira_en] DATETIME2(0) NOT NULL,
    [intentos] INT NOT NULL CONSTRAINT [DF_recuperacion_contrasena_intentos] DEFAULT 0,
    [usado_en] DATETIME2(0) NULL,
    [ip] NVARCHAR(45) NULL,
    [equipo] NVARCHAR(60) NULL,
    CONSTRAINT [PK_recuperacion_contrasena] PRIMARY KEY ([idrecuperacion])
);

IF OBJECT_ID(N'dbo.registros_bitacoras', N'U') IS NULL
CREATE TABLE dbo.[registros_bitacoras] (
    [idregistros_bitacoras] INT IDENTITY(1,1) NOT NULL,
    [fk_codigo_accesos] INT NOT NULL,
    [fk_usuario] INT NOT NULL,
    [numero_computadora] NVARCHAR(100) NULL,
    [falla_red] NVARCHAR(120) NULL,
    [comentarios_red] NVARCHAR(500) NULL,
    [falla_hardware] NVARCHAR(120) NULL,
    [comentarios_hardware] NVARCHAR(500) NULL,
    [falla_software] NVARCHAR(120) NULL,
    [comentarios_software] NVARCHAR(500) NULL,
    [registrado_sin_conexion] TINYINT NOT NULL CONSTRAINT [DF_registros_bitacoras_registrado_sin_conexion] DEFAULT 0,
    [registrado_en] DATETIME2(0) NULL,
    [equipos_sin_internet] NVARCHAR(120) NULL,
    [recibido_en] DATETIME2(0) NULL,
    CONSTRAINT [PK_registros_bitacoras] PRIMARY KEY ([idregistros_bitacoras])
);

IF OBJECT_ID(N'dbo.reportes_profesor', N'U') IS NULL
CREATE TABLE dbo.[reportes_profesor] (
    [idreportes_profesor] INT IDENTITY(1,1) NOT NULL,
    [fk_codigo_accesos] INT NOT NULL,
    [fk_usuario] INT NOT NULL,
    [numero_computadora] NVARCHAR(80) NULL,
    [area] NVARCHAR(8) NOT NULL,
    [falla] NVARCHAR(120) NOT NULL,
    [comentarios] NVARCHAR(500) NULL,
    [registrado_en] DATETIME2(0) NOT NULL,
    CONSTRAINT [PK_reportes_profesor] PRIMARY KEY ([idreportes_profesor]),
    CONSTRAINT [CK_reportes_profesor_area] CHECK ([area] IN (N'red', N'hardware', N'software', N'otro'))
);

IF OBJECT_ID(N'dbo.semestres', N'U') IS NULL
CREATE TABLE dbo.[semestres] (
    [idsemestres] INT IDENTITY(1,1) NOT NULL,
    [numero_semestre] NVARCHAR(100) NOT NULL,
    CONSTRAINT [PK_semestres] PRIMARY KEY ([idsemestres])
);

IF OBJECT_ID(N'dbo.siia_solicitudes', N'U') IS NULL
CREATE TABLE dbo.[siia_solicitudes] (
    [idsiia_solicitudes] INT IDENTITY(1,1) NOT NULL,
    [numero_empleado] NVARCHAR(45) NOT NULL,
    [nombre] NVARCHAR(100) NULL,
    [apellido_paterno] NVARCHAR(100) NULL,
    [apellido_materno] NVARCHAR(100) NULL,
    [nombre_completo] NVARCHAR(255) NULL,
    [correo] NVARCHAR(120) NULL,
    [tipo_siia] NVARCHAR(4) NULL,
    [primer_intento] DATETIME2(0) NOT NULL,
    [ultimo_intento] DATETIME2(0) NOT NULL,
    [intentos] INT NOT NULL CONSTRAINT [DF_siia_solicitudes_intentos] DEFAULT 1,
    [estado] NVARCHAR(12) NOT NULL CONSTRAINT [DF_siia_solicitudes_estado] DEFAULT N'pendiente',
    [usuario_id] INT NULL,
    [numero_anterior] NVARCHAR(45) NULL,
    [resuelta_en] DATETIME2(0) NULL,
    [resuelta_por] INT NULL,
    CONSTRAINT [PK_siia_solicitudes] PRIMARY KEY ([idsiia_solicitudes])
);

IF OBJECT_ID(N'dbo.suspensiones', N'U') IS NULL
CREATE TABLE dbo.[suspensiones] (
    [idsuspensiones] INT IDENTITY(1,1) NOT NULL,
    [usuarios_idusuarios] INT NOT NULL,
    [desde] DATETIME2(0) NOT NULL,
    [hasta] DATETIME2(0) NOT NULL,
    [razon] NVARCHAR(200) NOT NULL,
    [creada_por] INT NULL,
    [levantada_en] DATETIME2(0) NULL,
    [levantada_por] INT NULL,
    [grupos_idgrupos] INT NULL,
    CONSTRAINT [PK_suspensiones] PRIMARY KEY ([idsuspensiones])
);

IF OBJECT_ID(N'dbo.usuarios', N'U') IS NULL
CREATE TABLE dbo.[usuarios] (
    [idusuarios] INT IDENTITY(1,1) NOT NULL,
    [numero_identificador] NVARCHAR(45) NOT NULL,
    [nombre] NVARCHAR(100) NOT NULL,
    [apellido_paterno] NVARCHAR(100) NOT NULL,
    [apellido_materno] NVARCHAR(100) NOT NULL,
    [correo] NVARCHAR(120) NULL,
    [password] NVARCHAR(255) NOT NULL,
    [fk_tipo_usuario] TINYINT NOT NULL CONSTRAINT [DF_usuarios_fk_tipo_usuario] DEFAULT 1,
    [activo] TINYINT NOT NULL CONSTRAINT [DF_usuarios_activo] DEFAULT 1,
    [baja_en] DATETIME2(0) NULL,
    [codigo_clase] NVARCHAR(16) NULL,
    [color_horario] NVARCHAR(7) NULL,
    [siia_enlazado_en] DATETIME2(0) NULL,
    CONSTRAINT [PK_usuarios] PRIMARY KEY ([idusuarios])
);

IF OBJECT_ID(N'dbo.usuarios_grupo', N'U') IS NULL
CREATE TABLE dbo.[usuarios_grupo] (
    [usuarios_idusuarios] INT NOT NULL,
    [grupos_idgrupos] INT NOT NULL,
    CONSTRAINT [PK_usuarios_grupo] PRIMARY KEY ([usuarios_idusuarios])
);

-- Indices (los unicos con columnas que admiten NULL van filtrados, como se comportan en MySQL).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_actualizaciones_vigentes' AND object_id = OBJECT_ID(N'dbo.actualizaciones'))
    CREATE INDEX [idx_actualizaciones_vigentes] ON [actualizaciones] ([completa], [retirada_en]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_asistencias_dadas_dia' AND object_id = OBJECT_ID(N'dbo.asistencias_dadas'))
    CREATE UNIQUE INDEX [uq_asistencias_dadas_dia] ON [asistencias_dadas] ([fk_clase], [fecha], [fk_alumno], [activa]) WHERE [activa] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_asistencias_dadas_fecha' AND object_id = OBJECT_ID(N'dbo.asistencias_dadas'))
    CREATE INDEX [ix_asistencias_dadas_fecha] ON [asistencias_dadas] ([fecha]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_asistencias_dadas_sesion' AND object_id = OBJECT_ID(N'dbo.asistencias_dadas'))
    CREATE INDEX [ix_asistencias_dadas_sesion] ON [asistencias_dadas] ([fk_codigo_accesos]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_asistencias_dadas_alumno' AND object_id = OBJECT_ID(N'dbo.asistencias_dadas'))
    CREATE INDEX [ix_asistencias_dadas_alumno] ON [asistencias_dadas] ([fk_alumno], [fecha]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_asistencias_dadas_profesor' AND object_id = OBJECT_ID(N'dbo.asistencias_dadas'))
    CREATE INDEX [ix_asistencias_dadas_profesor] ON [asistencias_dadas] ([fk_profesor], [fecha]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_asistencias_dadas_anulada_por' AND object_id = OBJECT_ID(N'dbo.asistencias_dadas'))
    CREATE INDEX [ix_asistencias_dadas_anulada_por] ON [asistencias_dadas] ([anulada_por]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_asistencias_retiradas_profesor' AND object_id = OBJECT_ID(N'dbo.asistencias_retiradas'))
    CREATE INDEX [ix_asistencias_retiradas_profesor] ON [asistencias_retiradas] ([fk_profesor]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_cgs_usuario' AND object_id = OBJECT_ID(N'dbo.carrera_grupo_semestre'))
    CREATE INDEX [ix_cgs_usuario] ON [carrera_grupo_semestre] ([usuarios_numero_identificador]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_cgs_carrera' AND object_id = OBJECT_ID(N'dbo.carrera_grupo_semestre'))
    CREATE INDEX [fk_cgs_carrera] ON [carrera_grupo_semestre] ([carreras_idcarreras]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_cgs_grupo' AND object_id = OBJECT_ID(N'dbo.carrera_grupo_semestre'))
    CREATE INDEX [fk_cgs_grupo] ON [carrera_grupo_semestre] ([grupos_idgrupos]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_cgs_semestre' AND object_id = OBJECT_ID(N'dbo.carrera_grupo_semestre'))
    CREATE INDEX [fk_cgs_semestre] ON [carrera_grupo_semestre] ([semestres_idsemestres]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_carreras_nombre' AND object_id = OBJECT_ID(N'dbo.carreras'))
    CREATE UNIQUE INDEX [uq_carreras_nombre] ON [carreras] ([nombre_carrera]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_cargas_ciclo' AND object_id = OBJECT_ID(N'dbo.ciclo_cargas'))
    CREATE INDEX [ix_ciclo_cargas_ciclo] ON [ciclo_cargas] ([idciclo], [profesor]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_cargas_profesor' AND object_id = OBJECT_ID(N'dbo.ciclo_cargas'))
    CREATE INDEX [ix_ciclo_cargas_profesor] ON [ciclo_cargas] ([profesor]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_cargas_grupo' AND object_id = OBJECT_ID(N'dbo.ciclo_cargas'))
    CREATE INDEX [ix_ciclo_cargas_grupo] ON [ciclo_cargas] ([grupo]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_cargas_materia' AND object_id = OBJECT_ID(N'dbo.ciclo_cargas'))
    CREATE INDEX [ix_ciclo_cargas_materia] ON [ciclo_cargas] ([materia]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_cargas_origen' AND object_id = OBJECT_ID(N'dbo.ciclo_cargas'))
    CREATE INDEX [ix_ciclo_cargas_origen] ON [ciclo_cargas] ([clase_origen]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_cargas_publicada' AND object_id = OBJECT_ID(N'dbo.ciclo_cargas'))
    CREATE INDEX [ix_ciclo_cargas_publicada] ON [ciclo_cargas] ([clase_publicada]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_cargas_carga_origen' AND object_id = OBJECT_ID(N'dbo.ciclo_cargas'))
    CREATE INDEX [ix_ciclo_cargas_carga_origen] ON [ciclo_cargas] ([carga_origen]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_franjas_carga' AND object_id = OBJECT_ID(N'dbo.ciclo_franjas'))
    CREATE INDEX [ix_ciclo_franjas_carga] ON [ciclo_franjas] ([idcarga]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_franjas_lab_dia' AND object_id = OBJECT_ID(N'dbo.ciclo_franjas'))
    CREATE INDEX [ix_ciclo_franjas_lab_dia] ON [ciclo_franjas] ([laboratorio], [dia_semana]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_profesores_profesor' AND object_id = OBJECT_ID(N'dbo.ciclo_profesores'))
    CREATE INDEX [ix_ciclo_profesores_profesor] ON [ciclo_profesores] ([profesor]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclo_recortes_clase' AND object_id = OBJECT_ID(N'dbo.ciclo_recortes'))
    CREATE INDEX [ix_ciclo_recortes_clase] ON [ciclo_recortes] ([clase]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclos_preliminares_estado' AND object_id = OBJECT_ID(N'dbo.ciclos_preliminares'))
    CREATE INDEX [ix_ciclos_preliminares_estado] ON [ciclos_preliminares] ([estado]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_ciclos_preliminares_creador' AND object_id = OBJECT_ID(N'dbo.ciclos_preliminares'))
    CREATE INDEX [fk_ciclos_preliminares_creador] ON [ciclos_preliminares] ([creado_por]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_ciclos_preliminares_publicador' AND object_id = OBJECT_ID(N'dbo.ciclos_preliminares'))
    CREATE INDEX [fk_ciclos_preliminares_publicador] ON [ciclos_preliminares] ([publicado_por]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_ciclos_preliminares_origen' AND object_id = OBJECT_ID(N'dbo.ciclos_preliminares'))
    CREATE INDEX [ix_ciclos_preliminares_origen] ON [ciclos_preliminares] ([origen_ciclo]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_ciclos_preliminares_cambio' AND object_id = OBJECT_ID(N'dbo.ciclos_preliminares'))
    CREATE INDEX [fk_ciclos_preliminares_cambio] ON [ciclos_preliminares] ([cambiado_por]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_ciclos_preliminares_grupo' AND object_id = OBJECT_ID(N'dbo.ciclos_preliminares'))
    CREATE INDEX [idx_ciclos_preliminares_grupo] ON [ciclos_preliminares] ([grupo_labs], [estado]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_clases_codigo' AND object_id = OBJECT_ID(N'dbo.clases'))
    CREATE INDEX [ix_clases_codigo] ON [clases] ([codigo]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_clases_profesor' AND object_id = OBJECT_ID(N'dbo.clases'))
    CREATE INDEX [ix_clases_profesor] ON [clases] ([usuarios_idusuarios]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_clases_grupo' AND object_id = OBJECT_ID(N'dbo.clases'))
    CREATE INDEX [ix_clases_grupo] ON [clases] ([grupos_idgrupos]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_clases_materia' AND object_id = OBJECT_ID(N'dbo.clases'))
    CREATE INDEX [fk_clases_materia] ON [clases] ([materias_id_materia]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_clases_creador' AND object_id = OBJECT_ID(N'dbo.clases'))
    CREATE INDEX [fk_clases_creador] ON [clases] ([creada_por]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_sesion_franja_fecha' AND object_id = OBJECT_ID(N'dbo.codigos_accesos'))
    CREATE UNIQUE INDEX [uq_sesion_franja_fecha] ON [codigos_accesos] ([horarios_idhorarios], [fecha]) WHERE [horarios_idhorarios] IS NOT NULL AND [fecha] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_sesion_excepcion' AND object_id = OBJECT_ID(N'dbo.codigos_accesos'))
    CREATE UNIQUE INDEX [uq_sesion_excepcion] ON [codigos_accesos] ([horario_excepciones_id]) WHERE [horario_excepciones_id] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_codigos_codigo' AND object_id = OBJECT_ID(N'dbo.codigos_accesos'))
    CREATE INDEX [ix_codigos_codigo] ON [codigos_accesos] ([codigo]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_codigos_profesor' AND object_id = OBJECT_ID(N'dbo.codigos_accesos'))
    CREATE INDEX [ix_codigos_profesor] ON [codigos_accesos] ([usuarios_idusuarios]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_codigos_materia' AND object_id = OBJECT_ID(N'dbo.codigos_accesos'))
    CREATE INDEX [fk_codigos_materia] ON [codigos_accesos] ([materias_id_materia]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_codigos_grupo' AND object_id = OBJECT_ID(N'dbo.codigos_accesos'))
    CREATE INDEX [fk_codigos_grupo] ON [codigos_accesos] ([grupos_idgrupos]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_codigos_laboratorio' AND object_id = OBJECT_ID(N'dbo.codigos_accesos'))
    CREATE INDEX [fk_codigos_laboratorio] ON [codigos_accesos] ([laboratorios_idlaboratorios]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_equipos_estado_laboratorio' AND object_id = OBJECT_ID(N'dbo.equipos_estado'))
    CREATE INDEX [idx_equipos_estado_laboratorio] ON [equipos_estado] ([laboratorios_idlaboratorios], [visto_en]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_fallas_resueltas' AND object_id = OBJECT_ID(N'dbo.fallas_resueltas'))
    CREATE UNIQUE INDEX [uq_fallas_resueltas] ON [fallas_resueltas] ([origen], [registro_id]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_grupos_carrera' AND object_id = OBJECT_ID(N'dbo.grupos'))
    CREATE INDEX [ix_grupos_carrera] ON [grupos] ([Carrera_id]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_grupos_laboratorios_nombre' AND object_id = OBJECT_ID(N'dbo.grupos_laboratorios'))
    CREATE UNIQUE INDEX [uq_grupos_laboratorios_nombre] ON [grupos_laboratorios] ([nombre]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_historial_cambios_cuando' AND object_id = OBJECT_ID(N'dbo.historial_cambios'))
    CREATE INDEX [ix_historial_cambios_cuando] ON [historial_cambios] ([cuando]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_historial_cambios_tipo' AND object_id = OBJECT_ID(N'dbo.historial_cambios'))
    CREATE INDEX [ix_historial_cambios_tipo] ON [historial_cambios] ([tipo], [cuando]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_historial_cambios_registro' AND object_id = OBJECT_ID(N'dbo.historial_cambios'))
    CREATE INDEX [ix_historial_cambios_registro] ON [historial_cambios] ([tabla], [registro_id]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_excepcion_cancelada' AND object_id = OBJECT_ID(N'dbo.horario_excepciones'))
    CREATE UNIQUE INDEX [uq_excepcion_cancelada] ON [horario_excepciones] ([horarios_idhorarios], [fecha]) WHERE [horarios_idhorarios] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_excepciones_fecha' AND object_id = OBJECT_ID(N'dbo.horario_excepciones'))
    CREATE INDEX [ix_excepciones_fecha] ON [horario_excepciones] ([fecha]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_excepciones_clase' AND object_id = OBJECT_ID(N'dbo.horario_excepciones'))
    CREATE INDEX [ix_excepciones_clase] ON [horario_excepciones] ([clases_idclases]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_excepciones_laboratorio' AND object_id = OBJECT_ID(N'dbo.horario_excepciones'))
    CREATE INDEX [fk_excepciones_laboratorio] ON [horario_excepciones] ([laboratorios_idlaboratorios]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'fk_excepciones_creador' AND object_id = OBJECT_ID(N'dbo.horario_excepciones'))
    CREATE INDEX [fk_excepciones_creador] ON [horario_excepciones] ([creada_por]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_horarios_lab_dia' AND object_id = OBJECT_ID(N'dbo.horarios'))
    CREATE INDEX [ix_horarios_lab_dia] ON [horarios] ([laboratorios_idlaboratorios], [dia_semana]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_horarios_clase' AND object_id = OBJECT_ID(N'dbo.horarios'))
    CREATE INDEX [ix_horarios_clase] ON [horarios] ([clases_idclases]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_horas_por_asignar_estado' AND object_id = OBJECT_ID(N'dbo.horas_por_asignar'))
    CREATE INDEX [ix_horas_por_asignar_estado] ON [horas_por_asignar] ([estado], [clases_idclases], [creada_en]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_horas_por_asignar_clase' AND object_id = OBJECT_ID(N'dbo.horas_por_asignar'))
    CREATE INDEX [ix_horas_por_asignar_clase] ON [horas_por_asignar] ([clases_idclases]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_laboratorios_nombre' AND object_id = OBJECT_ID(N'dbo.laboratorios'))
    CREATE UNIQUE INDEX [uq_laboratorios_nombre] ON [laboratorios] ([nombre_laboratorio]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_laboratorios_grupo_grupo' AND object_id = OBJECT_ID(N'dbo.laboratorios_grupo'))
    CREATE INDEX [idx_laboratorios_grupo_grupo] ON [laboratorios_grupo] ([grupos_idgrupos]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_materias_carrera' AND object_id = OBJECT_ID(N'dbo.materias'))
    CREATE INDEX [ix_materias_carrera] ON [materias] ([idcarreras]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_memorias_emergencia_vigentes' AND object_id = OBJECT_ID(N'dbo.memorias_emergencia'))
    CREATE INDEX [idx_memorias_emergencia_vigentes] ON [memorias_emergencia] ([quitada_en]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_ordenes_equipos_vigentes' AND object_id = OBJECT_ID(N'dbo.ordenes_equipos'))
    CREATE INDEX [idx_ordenes_equipos_vigentes] ON [ordenes_equipos] ([tipo], [caduca_en]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_personalizacion_clases_materia' AND object_id = OBJECT_ID(N'dbo.personalizacion_clases'))
    CREATE INDEX [ix_personalizacion_clases_materia] ON [personalizacion_clases] ([fk_materia]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_recuperacion_usuario' AND object_id = OBJECT_ID(N'dbo.recuperacion_contrasena'))
    CREATE INDEX [ix_recuperacion_usuario] ON [recuperacion_contrasena] ([usuario_id], [creado_en]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_recuperacion_ip' AND object_id = OBJECT_ID(N'dbo.recuperacion_contrasena'))
    CREATE INDEX [ix_recuperacion_ip] ON [recuperacion_contrasena] ([ip], [creado_en]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_recuperacion_equipo' AND object_id = OBJECT_ID(N'dbo.recuperacion_contrasena'))
    CREATE INDEX [ix_recuperacion_equipo] ON [recuperacion_contrasena] ([equipo], [creado_en]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_recuperacion_creado' AND object_id = OBJECT_ID(N'dbo.recuperacion_contrasena'))
    CREATE INDEX [ix_recuperacion_creado] ON [recuperacion_contrasena] ([creado_en]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_bitacora_codigo_usuario' AND object_id = OBJECT_ID(N'dbo.registros_bitacoras'))
    CREATE UNIQUE INDEX [uq_bitacora_codigo_usuario] ON [registros_bitacoras] ([fk_codigo_accesos], [fk_usuario]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_bitacoras_usuario' AND object_id = OBJECT_ID(N'dbo.registros_bitacoras'))
    CREATE INDEX [ix_bitacoras_usuario] ON [registros_bitacoras] ([fk_usuario]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_reportes_profesor_sesion' AND object_id = OBJECT_ID(N'dbo.reportes_profesor'))
    CREATE INDEX [ix_reportes_profesor_sesion] ON [reportes_profesor] ([fk_codigo_accesos]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_reportes_profesor_usuario' AND object_id = OBJECT_ID(N'dbo.reportes_profesor'))
    CREATE INDEX [ix_reportes_profesor_usuario] ON [reportes_profesor] ([fk_usuario]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_semestres_numero' AND object_id = OBJECT_ID(N'dbo.semestres'))
    CREATE UNIQUE INDEX [uq_semestres_numero] ON [semestres] ([numero_semestre]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_siia_solicitudes_numero' AND object_id = OBJECT_ID(N'dbo.siia_solicitudes'))
    CREATE UNIQUE INDEX [uq_siia_solicitudes_numero] ON [siia_solicitudes] ([numero_empleado]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_siia_solicitudes_estado' AND object_id = OBJECT_ID(N'dbo.siia_solicitudes'))
    CREATE INDEX [ix_siia_solicitudes_estado] ON [siia_solicitudes] ([estado], [ultimo_intento]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_suspensiones_usuario' AND object_id = OBJECT_ID(N'dbo.suspensiones'))
    CREATE INDEX [idx_suspensiones_usuario] ON [suspensiones] ([usuarios_idusuarios], [hasta]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_suspensiones_grupo' AND object_id = OBJECT_ID(N'dbo.suspensiones'))
    CREATE INDEX [idx_suspensiones_grupo] ON [suspensiones] ([grupos_idgrupos]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_usuarios_numero_identificador' AND object_id = OBJECT_ID(N'dbo.usuarios'))
    CREATE UNIQUE INDEX [uq_usuarios_numero_identificador] ON [usuarios] ([numero_identificador]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_usuarios_codigo_clase' AND object_id = OBJECT_ID(N'dbo.usuarios'))
    CREATE UNIQUE INDEX [uq_usuarios_codigo_clase] ON [usuarios] ([codigo_clase]) WHERE [codigo_clase] IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_usuarios_grupo_grupo' AND object_id = OBJECT_ID(N'dbo.usuarios_grupo'))
    CREATE INDEX [idx_usuarios_grupo_grupo] ON [usuarios_grupo] ([grupos_idgrupos]);

-- Llaves foraneas: sin ON UPDATE (los ids son IDENTITY y no cambian).
IF OBJECT_ID(N'dbo.fk_trozos_actualizacion', N'F') IS NULL
    ALTER TABLE dbo.[actualizaciones_trozos] ADD CONSTRAINT [fk_trozos_actualizacion] FOREIGN KEY ([idactualizaciones]) REFERENCES dbo.[actualizaciones] ([idactualizaciones]) ON DELETE CASCADE;
IF OBJECT_ID(N'dbo.fk_asistencias_dadas_alumno', N'F') IS NULL
    ALTER TABLE dbo.[asistencias_dadas] ADD CONSTRAINT [fk_asistencias_dadas_alumno] FOREIGN KEY ([fk_alumno]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_asistencias_dadas_anulada_por', N'F') IS NULL
    ALTER TABLE dbo.[asistencias_dadas] ADD CONSTRAINT [fk_asistencias_dadas_anulada_por] FOREIGN KEY ([anulada_por]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_asistencias_dadas_clase', N'F') IS NULL
    ALTER TABLE dbo.[asistencias_dadas] ADD CONSTRAINT [fk_asistencias_dadas_clase] FOREIGN KEY ([fk_clase]) REFERENCES dbo.[clases] ([idclases]);
IF OBJECT_ID(N'dbo.fk_asistencias_dadas_profesor', N'F') IS NULL
    ALTER TABLE dbo.[asistencias_dadas] ADD CONSTRAINT [fk_asistencias_dadas_profesor] FOREIGN KEY ([fk_profesor]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_asistencias_dadas_sesion', N'F') IS NULL
    ALTER TABLE dbo.[asistencias_dadas] ADD CONSTRAINT [fk_asistencias_dadas_sesion] FOREIGN KEY ([fk_codigo_accesos]) REFERENCES dbo.[codigos_accesos] ([idcodigos_accesos]);
IF OBJECT_ID(N'dbo.fk_asistencias_retiradas_bitacora', N'F') IS NULL
    ALTER TABLE dbo.[asistencias_retiradas] ADD CONSTRAINT [fk_asistencias_retiradas_bitacora] FOREIGN KEY ([fk_bitacora]) REFERENCES dbo.[registros_bitacoras] ([idregistros_bitacoras]);
IF OBJECT_ID(N'dbo.fk_asistencias_retiradas_profesor', N'F') IS NULL
    ALTER TABLE dbo.[asistencias_retiradas] ADD CONSTRAINT [fk_asistencias_retiradas_profesor] FOREIGN KEY ([fk_profesor]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_cgs_carrera', N'F') IS NULL
    ALTER TABLE dbo.[carrera_grupo_semestre] ADD CONSTRAINT [fk_cgs_carrera] FOREIGN KEY ([carreras_idcarreras]) REFERENCES dbo.[carreras] ([idcarreras]);
IF OBJECT_ID(N'dbo.fk_cgs_grupo', N'F') IS NULL
    ALTER TABLE dbo.[carrera_grupo_semestre] ADD CONSTRAINT [fk_cgs_grupo] FOREIGN KEY ([grupos_idgrupos]) REFERENCES dbo.[grupos] ([idgrupos]);
IF OBJECT_ID(N'dbo.fk_cgs_semestre', N'F') IS NULL
    ALTER TABLE dbo.[carrera_grupo_semestre] ADD CONSTRAINT [fk_cgs_semestre] FOREIGN KEY ([semestres_idsemestres]) REFERENCES dbo.[semestres] ([idsemestres]);
IF OBJECT_ID(N'dbo.fk_cgs_usuario', N'F') IS NULL
    ALTER TABLE dbo.[carrera_grupo_semestre] ADD CONSTRAINT [fk_cgs_usuario] FOREIGN KEY ([usuarios_numero_identificador]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_ciclo_cargas_ciclo', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_cargas] ADD CONSTRAINT [fk_ciclo_cargas_ciclo] FOREIGN KEY ([idciclo]) REFERENCES dbo.[ciclos_preliminares] ([idciclo]) ON DELETE CASCADE;
IF OBJECT_ID(N'dbo.fk_ciclo_cargas_grupo', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_cargas] ADD CONSTRAINT [fk_ciclo_cargas_grupo] FOREIGN KEY ([grupo]) REFERENCES dbo.[grupos] ([idgrupos]);
IF OBJECT_ID(N'dbo.fk_ciclo_cargas_materia', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_cargas] ADD CONSTRAINT [fk_ciclo_cargas_materia] FOREIGN KEY ([materia]) REFERENCES dbo.[materias] ([id_materia]);
IF OBJECT_ID(N'dbo.fk_ciclo_cargas_origen', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_cargas] ADD CONSTRAINT [fk_ciclo_cargas_origen] FOREIGN KEY ([clase_origen]) REFERENCES dbo.[clases] ([idclases]) ON DELETE SET NULL;
IF OBJECT_ID(N'dbo.fk_ciclo_cargas_profesor', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_cargas] ADD CONSTRAINT [fk_ciclo_cargas_profesor] FOREIGN KEY ([profesor]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_ciclo_cargas_publicada', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_cargas] ADD CONSTRAINT [fk_ciclo_cargas_publicada] FOREIGN KEY ([clase_publicada]) REFERENCES dbo.[clases] ([idclases]);
IF OBJECT_ID(N'dbo.fk_ciclo_franjas_carga', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_franjas] ADD CONSTRAINT [fk_ciclo_franjas_carga] FOREIGN KEY ([idcarga]) REFERENCES dbo.[ciclo_cargas] ([idcarga]) ON DELETE CASCADE;
IF OBJECT_ID(N'dbo.fk_ciclo_franjas_laboratorio', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_franjas] ADD CONSTRAINT [fk_ciclo_franjas_laboratorio] FOREIGN KEY ([laboratorio]) REFERENCES dbo.[laboratorios] ([idlaboratorios]) ON DELETE CASCADE;
IF OBJECT_ID(N'dbo.fk_ciclo_profesores_ciclo', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_profesores] ADD CONSTRAINT [fk_ciclo_profesores_ciclo] FOREIGN KEY ([idciclo]) REFERENCES dbo.[ciclos_preliminares] ([idciclo]) ON DELETE CASCADE;
IF OBJECT_ID(N'dbo.fk_ciclo_profesores_usuario', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_profesores] ADD CONSTRAINT [fk_ciclo_profesores_usuario] FOREIGN KEY ([profesor]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_ciclo_recortes_ciclo', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_recortes] ADD CONSTRAINT [fk_ciclo_recortes_ciclo] FOREIGN KEY ([idciclo]) REFERENCES dbo.[ciclos_preliminares] ([idciclo]) ON DELETE CASCADE;
IF OBJECT_ID(N'dbo.fk_ciclo_recortes_clase', N'F') IS NULL
    ALTER TABLE dbo.[ciclo_recortes] ADD CONSTRAINT [fk_ciclo_recortes_clase] FOREIGN KEY ([clase]) REFERENCES dbo.[clases] ([idclases]) ON DELETE CASCADE;
IF OBJECT_ID(N'dbo.fk_ciclos_preliminares_cambio', N'F') IS NULL
    ALTER TABLE dbo.[ciclos_preliminares] ADD CONSTRAINT [fk_ciclos_preliminares_cambio] FOREIGN KEY ([cambiado_por]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_ciclos_preliminares_creador', N'F') IS NULL
    ALTER TABLE dbo.[ciclos_preliminares] ADD CONSTRAINT [fk_ciclos_preliminares_creador] FOREIGN KEY ([creado_por]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_ciclos_preliminares_publicador', N'F') IS NULL
    ALTER TABLE dbo.[ciclos_preliminares] ADD CONSTRAINT [fk_ciclos_preliminares_publicador] FOREIGN KEY ([publicado_por]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_clases_creador', N'F') IS NULL
    ALTER TABLE dbo.[clases] ADD CONSTRAINT [fk_clases_creador] FOREIGN KEY ([creada_por]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_clases_grupo', N'F') IS NULL
    ALTER TABLE dbo.[clases] ADD CONSTRAINT [fk_clases_grupo] FOREIGN KEY ([grupos_idgrupos]) REFERENCES dbo.[grupos] ([idgrupos]);
IF OBJECT_ID(N'dbo.fk_clases_materia', N'F') IS NULL
    ALTER TABLE dbo.[clases] ADD CONSTRAINT [fk_clases_materia] FOREIGN KEY ([materias_id_materia]) REFERENCES dbo.[materias] ([id_materia]);
IF OBJECT_ID(N'dbo.fk_clases_profesor', N'F') IS NULL
    ALTER TABLE dbo.[clases] ADD CONSTRAINT [fk_clases_profesor] FOREIGN KEY ([usuarios_idusuarios]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_codigos_excepcion', N'F') IS NULL
    ALTER TABLE dbo.[codigos_accesos] ADD CONSTRAINT [fk_codigos_excepcion] FOREIGN KEY ([horario_excepciones_id]) REFERENCES dbo.[horario_excepciones] ([idhorario_excepciones]);
IF OBJECT_ID(N'dbo.fk_codigos_grupo', N'F') IS NULL
    ALTER TABLE dbo.[codigos_accesos] ADD CONSTRAINT [fk_codigos_grupo] FOREIGN KEY ([grupos_idgrupos]) REFERENCES dbo.[grupos] ([idgrupos]);
IF OBJECT_ID(N'dbo.fk_codigos_horario', N'F') IS NULL
    ALTER TABLE dbo.[codigos_accesos] ADD CONSTRAINT [fk_codigos_horario] FOREIGN KEY ([horarios_idhorarios]) REFERENCES dbo.[horarios] ([idhorarios]) ON DELETE SET NULL;
IF OBJECT_ID(N'dbo.fk_codigos_laboratorio', N'F') IS NULL
    ALTER TABLE dbo.[codigos_accesos] ADD CONSTRAINT [fk_codigos_laboratorio] FOREIGN KEY ([laboratorios_idlaboratorios]) REFERENCES dbo.[laboratorios] ([idlaboratorios]);
IF OBJECT_ID(N'dbo.fk_codigos_materia', N'F') IS NULL
    ALTER TABLE dbo.[codigos_accesos] ADD CONSTRAINT [fk_codigos_materia] FOREIGN KEY ([materias_id_materia]) REFERENCES dbo.[materias] ([id_materia]);
IF OBJECT_ID(N'dbo.fk_codigos_profesor', N'F') IS NULL
    ALTER TABLE dbo.[codigos_accesos] ADD CONSTRAINT [fk_codigos_profesor] FOREIGN KEY ([usuarios_idusuarios]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_grupos_carrera', N'F') IS NULL
    ALTER TABLE dbo.[grupos] ADD CONSTRAINT [fk_grupos_carrera] FOREIGN KEY ([Carrera_id]) REFERENCES dbo.[carreras] ([idcarreras]);
IF OBJECT_ID(N'dbo.fk_excepciones_clase', N'F') IS NULL
    ALTER TABLE dbo.[horario_excepciones] ADD CONSTRAINT [fk_excepciones_clase] FOREIGN KEY ([clases_idclases]) REFERENCES dbo.[clases] ([idclases]);
IF OBJECT_ID(N'dbo.fk_excepciones_creador', N'F') IS NULL
    ALTER TABLE dbo.[horario_excepciones] ADD CONSTRAINT [fk_excepciones_creador] FOREIGN KEY ([creada_por]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_excepciones_horario', N'F') IS NULL
    ALTER TABLE dbo.[horario_excepciones] ADD CONSTRAINT [fk_excepciones_horario] FOREIGN KEY ([horarios_idhorarios]) REFERENCES dbo.[horarios] ([idhorarios]) ON DELETE CASCADE;
IF OBJECT_ID(N'dbo.fk_excepciones_laboratorio', N'F') IS NULL
    ALTER TABLE dbo.[horario_excepciones] ADD CONSTRAINT [fk_excepciones_laboratorio] FOREIGN KEY ([laboratorios_idlaboratorios]) REFERENCES dbo.[laboratorios] ([idlaboratorios]);
IF OBJECT_ID(N'dbo.fk_horarios_clase', N'F') IS NULL
    ALTER TABLE dbo.[horarios] ADD CONSTRAINT [fk_horarios_clase] FOREIGN KEY ([clases_idclases]) REFERENCES dbo.[clases] ([idclases]) ON DELETE CASCADE;
IF OBJECT_ID(N'dbo.fk_horarios_laboratorio', N'F') IS NULL
    ALTER TABLE dbo.[horarios] ADD CONSTRAINT [fk_horarios_laboratorio] FOREIGN KEY ([laboratorios_idlaboratorios]) REFERENCES dbo.[laboratorios] ([idlaboratorios]);
IF OBJECT_ID(N'dbo.fk_materias_carrera', N'F') IS NULL
    ALTER TABLE dbo.[materias] ADD CONSTRAINT [fk_materias_carrera] FOREIGN KEY ([idcarreras]) REFERENCES dbo.[carreras] ([idcarreras]);
IF OBJECT_ID(N'dbo.fk_personalizacion_clases_materia', N'F') IS NULL
    ALTER TABLE dbo.[personalizacion_clases] ADD CONSTRAINT [fk_personalizacion_clases_materia] FOREIGN KEY ([fk_materia]) REFERENCES dbo.[materias] ([id_materia]);
IF OBJECT_ID(N'dbo.fk_personalizacion_clases_profesor', N'F') IS NULL
    ALTER TABLE dbo.[personalizacion_clases] ADD CONSTRAINT [fk_personalizacion_clases_profesor] FOREIGN KEY ([fk_profesor]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_recuperacion_usuario', N'F') IS NULL
    ALTER TABLE dbo.[recuperacion_contrasena] ADD CONSTRAINT [fk_recuperacion_usuario] FOREIGN KEY ([usuario_id]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_bitacoras_codigo', N'F') IS NULL
    ALTER TABLE dbo.[registros_bitacoras] ADD CONSTRAINT [fk_bitacoras_codigo] FOREIGN KEY ([fk_codigo_accesos]) REFERENCES dbo.[codigos_accesos] ([idcodigos_accesos]);
IF OBJECT_ID(N'dbo.fk_bitacoras_usuario', N'F') IS NULL
    ALTER TABLE dbo.[registros_bitacoras] ADD CONSTRAINT [fk_bitacoras_usuario] FOREIGN KEY ([fk_usuario]) REFERENCES dbo.[usuarios] ([idusuarios]);
IF OBJECT_ID(N'dbo.fk_reportes_profesor_sesion', N'F') IS NULL
    ALTER TABLE dbo.[reportes_profesor] ADD CONSTRAINT [fk_reportes_profesor_sesion] FOREIGN KEY ([fk_codigo_accesos]) REFERENCES dbo.[codigos_accesos] ([idcodigos_accesos]);
IF OBJECT_ID(N'dbo.fk_reportes_profesor_usuario', N'F') IS NULL
    ALTER TABLE dbo.[reportes_profesor] ADD CONSTRAINT [fk_reportes_profesor_usuario] FOREIGN KEY ([fk_usuario]) REFERENCES dbo.[usuarios] ([idusuarios]);

