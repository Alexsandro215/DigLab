# DigLab 2.0 en SQL Server 2019

Desde la versión 2.0, DigLab guarda todo en **SQL Server** en lugar de MySQL/MariaDB. Esta carpeta
tiene lo necesario para crear la base, sus cuentas y pasar los datos de la base de antes.

Una base de DigLab 1.x (MySQL) **no sirve** con DigLab 2.0, ni al revés: el día que se cambie,
todos los equipos pasan a la 2.0.

## Lo que hay aquí

| Archivo | Para qué |
|---|---|
| `instalar_bd.ps1` | Crea la base (o la completa) y le aplica los dos `.sql`. Repetible. |
| `01_esquema.sql` | Las 37 tablas, sus índices y sus llaves foráneas. Repetible. |
| `02_seguridad.sql` | Los 4 roles, sus permisos y el disparador que protege las cuentas de administración. Al final, comentados, los inicios de sesión (por si se hacen a mano). Repetible. |
| `crear_cuentas.ps1` | Crea las 4 cuentas (inicios de sesión), cada una en su rol, pidiendo las contraseñas en pantalla, y comprueba que entren. Repetible. |
| `copiar_datos.ps1` | Pasa los datos de la base de MySQL/MariaDB a la de SQL Server. Solo lee MySQL. |
| `comparar_esquema.py` | Compara la estructura de un respaldo de MySQL con la de SQL Server (sin leer datos). |
| `convertir_esquema.py` | Genera `01_esquema.sql` a partir de las tablas de MySQL. Solo para desarrollo. |

## Qué SQL Server

- **SQL Server 2017 o posterior** (se probó con **2019**). DigLab usa `STRING_AGG`, `CONCAT_WS`,
  `TRIM` y `CREATE OR ALTER`, que no existen antes de 2017.
- **Edición:** la **Developer** es gratis pero su licencia solo permite desarrollo y pruebas, no
  usarla con la escuela trabajando. Para producción sirve **Express** (gratis; hasta 10 GB por
  base, que a DigLab le sobran) o la edición que ya tenga la institución.
- **Autenticación mixta** (SQL Server y Windows): los equipos entran con inicios de sesión de SQL
  Server, no con cuentas de Windows.
- **TCP/IP encendido** (SQL Server Configuration Manager) y el puerto (1433 por omisión) abierto en
  el firewall para las redes de los laboratorios y de la administración.
- La base, con orden `Modern_Spanish_CI_AI` (lo pone `instalar_bd.ps1`): compara sin distinguir
  mayúsculas ni acentos, como lo hacía MySQL.

## Pasos

### 1. Crear la base

En una computadora con `sqlcmd` (viene con SQL Server o con sus herramientas de línea de comandos),
con una cuenta que pueda crear bases:

```powershell
.\db\sqlserver\instalar_bd.ps1 -Servidor SERVIDOR            # con la cuenta de Windows
.\db\sqlserver\instalar_bd.ps1 -Servidor SERVIDOR -Usuario sa # con un inicio de sesión (pide la contraseña)
```

`-Servidor` puede ser `SERVIDOR`, `SERVIDOR\INSTANCIA` o `SERVIDOR,PUERTO`. La base se llama
`teschi_otru`, como antes (`-Base` para otro nombre). Al final dice cuántas tablas, llaves, roles y
disparadores quedaron: **37, 52, 4 y 1**.

Sin PowerShell se puede hacer a mano en SQL Server Management Studio: crear la base con
`COLLATE Modern_Spanish_CI_AI`, `ALTER DATABASE … SET READ_COMMITTED_SNAPSHOT ON`, y ejecutar
`01_esquema.sql` y luego `02_seguridad.sql` sobre ella.

### 2. Los inicios de sesión

Son cuatro, cada uno con su contraseña propia y larga, y cada uno en **un** rol. Lo más fácil:

```powershell
.\db\sqlserver\crear_cuentas.ps1 -Servidor SERVIDOR            # con la cuenta de Windows
.\db\sqlserver\crear_cuentas.ps1 -Servidor SERVIDOR -Usuario sa # con un inicio de sesión
```

Pide cada contraseña dos veces (al menos 12 caracteres) y no la escribe en ningún archivo ni en la
pantalla. Crea el inicio de sesión, su usuario en la base y lo mete en su rol. Al final entra con
cada cuenta para comprobar que funciona. Si una cuenta ya existe, Enter sin escribir nada la deja como
está. Necesita una cuenta que pueda crear inicios de sesión (sysadmin, o securityadmin y db_owner de
la base). Si el servidor no está en modo mixto, lo dice y no hace nada.

A mano, en Management Studio, es lo que está comentado al final de `02_seguridad.sql`.

| Inicio de sesión | Rol | Quién lo usa |
|---|---|---|
| `diglab_admin` | `rol_diglab_admin` | Las computadoras de la administración (y el master): leer y escribir todo. |
| `diglab_equipo` | `rol_diglab_equipo` | Las computadoras de los laboratorios (kiosco y docentes): lo justo. |
| `diglab_consulta` | `rol_diglab_consulta` | Las personas responsables de laboratorio: solo leer. |
| `diglab_api` | `rol_diglab_api` | La API de recuperación de contraseña por correo (`api/`). |

`diglab_consulta` no se teclea en ningún equipo: DigLab la toma de la tabla `configuracion`
(`consulta_usuario` y `consulta_clave`; las guarda `crear_cuentas.ps1`, o la última línea de
`02_seguridad.sql`). Las contraseñas no
van en ningún archivo del repositorio.

Ninguna de estas cuentas puede cambiar tablas, borrar la base ni dar permisos. Para eso, la cuenta
de quien administra el servidor.

### 3. Pasar los datos de la base de antes

Mientras nadie use DigLab (por ejemplo, un fin de semana):

1. **Respaldar la base de MySQL**, como siempre, con `deploy\migrar_bd.ps1 -SoloRevisar` o `mysqldump`.
2. **Copiar** desde una computadora con DigLab 1.4 instalado: `copiar_datos.ps1` usa el
   `MySql.Data.dll` que trae DigLab 1.4 (en `C:\DigLab`).

```powershell
.\db\sqlserver\copiar_datos.ps1 `
    -MySql 'Server=sql.teschi.edu.mx;Port=3306;Database=teschi_otru;User Id=teschi_otru' `
    -SqlServer 'Server=SERVIDOR;Database=teschi_otru;Integrated Security=true' `
    -BinDigLab 'C:\DigLab' -PedirContrasenaMySql
```

La contraseña de MySQL se teclea cuando la pide. La cuenta de SQL Server tiene que poder escribir en
todas las tablas y apagar y encender sus llaves (`db_owner`). Al final debe decir
**`llaves con problemas: 0`**. Si una tabla de SQL Server ya tiene datos, no la toca (con `-Vaciar`
la vacía antes).

Lo que no es igual en las dos bases, y cómo queda:

- **No se copian** las tablas del sistema de antes que DigLab ya no usa: `pregunta_seguridad`,
  `usuarios_has_pregunta_seguridad`, `recuperarpassword`, `reportess` y `tipo_usuarios`.
- **No se copian** las versiones de DigLab publicadas (`actualizaciones`, sus trozos y
  `ordenes_equipos`): son instaladores de DigLab 1.x, que no funcionan con SQL Server.
- `codigos_accesos.hora_salida` es texto en la base de la escuela y en SQL Server es `TIME`: se
  convierte. Una hora que no se entienda queda vacía y se cuenta en un AVISO al final.
- `configuracion` se junta: las claves que ya pusiste en el paso 2 (`consulta_usuario` y
  `consulta_clave`) se respetan, y lo demás (cómo funcionan los códigos, el SIIA, el correo…) viene
  de la base de antes.
- Las columnas de texto de la escuela más largas que las del repositorio (nombres y apellidos de
  100, `numero_identificador` de 45…) ya están así de largas en `01_esquema.sql`.

### 4. Los equipos

Cada computadora se instala otra vez con **DigLab-Setup.exe 2.0**, que pide:

- **Servidor:** el de SQL Server (`SERVIDOR` o `SERVIDOR\INSTANCIA`).
- **Puerto:** 1433, o vacío con una instancia con nombre.
- **Base:** `teschi_otru`.
- **Usuario:** `diglab_admin` en la administración y `diglab_equipo` en los laboratorios.
- **Contraseña:** la del inicio de sesión.

**No publiques la 2.0 desde la 1.4** (Laboratorios › «Versión de DigLab...» o «Equipos y versiones»
del master): los equipos se actualizarían solos a una versión que ya no se conecta a MySQL y se
quedarían sin DigLab. El cambio a la 2.0 se hace a mano, equipo por equipo, con el Setup.

Antes de instalar, comprueba la conexión y la lista de laboratorios. La conexión queda cifrada en el
equipo, como en la 1.x. Si el equipo tenía la de MySQL, el Setup la descarta y vuelve a pedir los
datos.

DigLab cifra la conexión con SQL Server y acepta el certificado que tenga el servidor (el que SQL
Server se crea solo). Si se le pone un certificado de verdad, se puede exigir agregando
`TrustServerCertificate=false` a la cadena.

### 5. La API de recuperación de contraseña

En el `config.php` del hosting (ver `api/config.example.php`):

- `bd_servidor` y `bd_puerto`;
- `bd_usuario` = `diglab_api`, con su contraseña;
- `bd_driver`, según lo que tenga el PHP del hosting: `sqlsrv` (pdo_sqlsrv de Microsoft), `dblib`
  (FreeTDS) u `odbc` (pdo_odbc con el ODBC Driver 17/18).

El botón «Probar» de Ajustes, en DigLab, dice si falta algo.

## Qué cambió frente a MySQL (para quien administre la base)

- **La hora.** DigLab decide todo con el reloj del servidor en hora del centro de México (UTC-6),
  aunque el servidor vaya en UTC: cada consulta usa `SWITCHOFFSET(SYSDATETIMEOFFSET(), '-06:00')`.
  En MySQL lo hacía con `SET time_zone` en cada conexión.
- **Lecturas sin esperar.** La base usa `READ_COMMITTED_SNAPSHOT`: leer no espera a quien está
  escribiendo. Donde DigLab necesita que nadie más cambie lo que leyó (aplicar un horario, crear la
  sesión de una clase…) bloquea con `WITH (UPDLOCK, HOLDLOCK)`, lo que en MySQL era `FOR UPDATE`.
- **Borrados en cascada.** SQL Server no admite dos caminos de cascada hacia la misma tabla. Seis
  llaves quedaron sin acción (`fk_ciclo_cargas_publicada`, `fk_excepciones_clase`,
  `fk_codigos_excepcion`, `fk_excepciones_laboratorio`, `fk_horarios_laboratorio`,
  `fk_codigos_laboratorio`). Lo que hacían en MySQL lo hace DigLab antes de borrar (`Bd.SoltarClases`
  y `Bd.SoltarSesionesDeExcepciones`, en `DigLab/conexion/Bd.cs`). Las tablas que DigLab nunca borra
  (usuarios, grupos, materias, sesiones, bitácoras…) no tienen cascada.
- **Únicos con NULL.** En MySQL varias filas con NULL no chocan en un índice único; en SQL Server sí.
  Esos índices son filtrados (`WHERE columna IS NOT NULL`), así que se comportan igual.
- **Tipos.** Texto en `NVARCHAR`, fechas en `DATE` y `DATETIME2(0)`, horas en `TIME(0)` y archivos en
  `VARBINARY(MAX)`. Los `enum` de MySQL son `NVARCHAR` con un `CHECK`.
- **El disparador** `trg_usuarios_admin_protegido` (como el de db/07): con los roles de los equipos o
  de la API no se modifica ninguna cuenta de administración, y solo se dan de alta estudiantes.
  SQL Server no da permiso de `INSERT` por columna (MySQL sí): esta segunda regla la cubre el
  disparador.
- **Candado de uso libre.** Donde MySQL usaba `GET_LOCK`, ahora es `sp_getapplock` (de la sesión).
- **Respaldos.** Con `BACKUP DATABASE teschi_otru TO DISK = '…'`. Express no trae el Agente de SQL
  Server: para programarlo, `sqlcmd` desde el Programador de tareas de Windows.

## Cómo se probó (simulación en la computadora de desarrollo, 24/11/2026)

SQL Server 2019 Developer en la misma PC, la base creada con `instalar_bd.ps1`, las cuatro cuentas
con sus roles y los datos de la base local de pruebas copiados con `copiar_datos.ps1` (873 filas,
llaves sin problemas). También, en una base aparte, los pasos 1, 2 y 3 en el orden de esta guía:
`crear_cuentas.ps1` creó o cambió cada cuenta, la dejó como estaba con Enter, rechazó una contraseña
corta y volvió a enlazar un usuario que había perdido su inicio de sesión; luego `copiar_datos.ps1`
respetó la cuenta de solo consulta y trajo la configuración de la base de antes. Y las 587 consultas
de DigLab se compilaron en SQL Server sin ejecutarlas (también las que ninguna prueba recorre), y se
probó con un inicio de sesión en español (el idioma cambia cómo SQL Server lee las fechas escritas
como texto). Con DigLab 2.0:

- **Administración.** Como administrador de grupo y como master, todas las secciones y todas sus
  pestañas, sin un error de SQL Server.
- **Kiosco con `diglab_equipo`:**
  - una estudiante nueva entra con el SIIA (simulado) y su cuenta se crea;
  - una docente entra a su panel;
  - la sesión de una clase en curso se abre y la bitácora se guarda;
  - el reporte de falla funciona, y la asistencia se da y se quita;
  - el estado del equipo se reporta;
  - la cola sin conexión se envía.
- **Responsable de laboratorio.** Pasa sola a `diglab_consulta`, que DigLab comprueba que no puede
  escribir, y abre todas sus secciones.
- **Escrituras de la administración:**
  - laboratorios, grupos de laboratorios, kiosco, apagar equipos;
  - clases, franjas, cancelaciones y sesiones extra;
  - suspensiones;
  - cuentas: crear, editar, dar de baja y anonimizar;
  - enlace del SIIA y fallas resueltas;
  - publicar una versión: 11 MB en 23 trozos, que suman el archivo exacto;
  - memorias de emergencia y personalización con imagen;
  - plantillas: preparar, guardar, aplicar, deshacer, aplicar «ahora mismo» y dar de baja el
    horario.
- **Permisos:**
  - el disparador para a `diglab_equipo` y a `diglab_api` cuando tocan una cuenta de administración;
  - `diglab_equipo` no puede cambiar el tipo de una cuenta;
  - `diglab_api` no puede leer contraseñas.
- **API.** Cada consulta, ejecutada con `diglab_api`.
- **Setup.** La comprobación de la conexión (`ESTADO OK` con la contraseña buena, `DENEGADO` con
  una mala).

No se probó: importar un horario desde Excel ni la instalación completa de un equipo con el Setup 2.0
(falta construirlo con los datos del servidor nuevo).

## Lo que ya no aplica con SQL Server

`db/00` a `db/31` y `deploy\migrar_bd.ps1`, `preparar_bd.ps1`, `importar_horarios.ps1` y los
`probar_*.ps1` de `deploy\` son de MySQL. Quedan para la base de antes y para respaldarla antes de
copiar. Con SQL Server, el esquema completo es `01_esquema.sql`.
