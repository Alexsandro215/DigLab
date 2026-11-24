# DigLab: lo primero al abrir este proyecto

## ⚠ Tarea pendiente en la escuela: aplicar db/30 y db/31 antes de publicar DigLab 1.4.0

**Estado: PENDIENTE** (24/11/2026). La 1.3.5 nunca se publicó en la escuela: va directo la 1.4.0.

- **`db/30_equipos.sql`** crea dos tablas: `equipos_estado` y `laboratorios_kiosco` (con su columna `al_terminar`).
- **`db/31_grupos.sql`** crea tres tablas (`grupos_laboratorios`, `laboratorios_grupo` y `usuarios_grupo`). También agrega una columna vacía a `suspensiones` y otra a `ciclos_preliminares`.

Ninguna de las dos cambia datos. Sin ellas la 1.4.0 funciona, pero sin Mantenimiento de los equipos ni grupos de laboratorios.

**Cómo aplicarlas:** igual que la db/29 de abajo (pasos 1 a 4). En la consulta del paso 2 van las tablas `equipos_estado` y `grupos_laboratorios`. `deploy/migrar_bd.ps1` ya las incluye y respalda la base antes. Las dos se probaron el 23/11/2026 en la VM con MariaDB 5.5 y la cuenta `teschi_otru`; sale el AVISO de permisos de siempre.

**Después:** se publica `instalador/DigLab-Setup.exe` (1.4.0) desde un equipo de la administración, que todavía tiene la 1.3.4: Laboratorios › «Versión de DigLab...». En adelante, las versiones las publica la administración general (el master) desde su panel, en «Equipos y versiones».

Al terminar, cambia este estado por «HECHA el dd/mm/aaaa».

## ✓ Tarea de la escuela: aplicar db/29 antes de instalar DigLab 1.3

**Estado: HECHA el 13/11/2026.** Comprobado el 15/11/2026 solo leyendo: en `sql.teschi.edu.mx` las tablas `actualizaciones`, `actualizaciones_trozos` y `ordenes_equipos` existen desde el 13/11/2026 a las 10:07 (hora de México; el respaldo de `migrar_bd.ps1` es de las 10:06), y ya se publicaron ahí las versiones 1.3.0, 1.3.1 y 1.3.4. No hay que volver a aplicarla; lo de abajo queda como referencia.

(La dejó el usuario el 13/11/2026: «cuando se lea este proyecto, que se haga la migración, ya que no estaré aquí para hacerla».)

La base de la escuela (servidor `sql.teschi.edu.mx`, base `teschi_otru`) tiene las migraciones hasta la `db/28` (comprobado el 13/11/2026). Le falta **`db/29_actualizaciones.sql`**, que crea tres tablas: `actualizaciones`, `actualizaciones_trozos` y `ordenes_equipos`. No toca nada más.

Sin ella, DigLab 1.3 se instala y funciona en todo lo demás. Pero no se pueden publicar versiones para que los equipos se actualicen solos, ni usar «Actualizar ya» o «Apagar equipos»: esas ventanas avisan que falta la db/29.

Hazlo en una computadora de la escuela que tenga este repositorio y llegue a la base:

1. **Confirma con la persona que está en la computadora** antes de escribir en la base: es la base real, con datos de estudiantes. La contraseña de la cuenta `teschi_otru` la teclea esa persona (es la misma que se escribe al instalar DigLab). No la escribas en ningún archivo, commit ni conversación, ni la pidas por escrito.

2. **Comprueba si ya está** (solo lectura). Pide a la persona que corra esto en una ventana de PowerShell y te diga qué sale (te pedirá la contraseña):

   ```powershell
   mysql -h sql.teschi.edu.mx -u teschi_otru -p teschi_otru -e "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name IN ('actualizaciones','actualizaciones_trozos','ordenes_equipos');"
   ```

   Si salen las tres tablas, ya está hecha: salta al paso 5.

3. **Aplícala con el guion de migraciones**, que antes respalda la base entera con mysqldump y la revisa con `db/00_revision_previa.sql`, y se detiene si algo va a fallar. Todas las migraciones son repetibles: las que la escuela ya tiene (de la 03 a la 28) solo dicen que ya estaban. Pide a la persona que lo corra desde la carpeta del repositorio:

   ```powershell
   .\deploy\migrar_bd.ps1 -Servidor sql.teschi.edu.mx -Base teschi_otru -Usuario teschi_otru -Contrasena (Read-Host 'Contrasena de teschi_otru') -BinMysql 'CARPETA_CON_MYSQL_Y_MYSQLDUMP'
   ```

   - `-BinMysql`: la carpeta donde están `mysql.exe` y `mysqldump.exe`. Si ya están en el PATH, quita ese parámetro.
   - El respaldo queda en la carpeta `respaldos` del repositorio. No se sube a git: lleva datos personales.
   - Con `teschi_otru` basta. La parte de permisos para la cuenta `digbit_equipo` (que los equipos solo puedan leer esas tablas) solo la puede hacer root. Sin root sale un AVISO, y es normal.
   - Si sale un BLOQUEA o un error, no sigas: deja la base como está y anota aquí lo que dijo.

4. **Comprueba** que ya están las tres tablas (la consulta del paso 2).

5. **Después:** instala DigLab 1.3 una sola vez en cada equipo, con `instalador/DigLab-Setup.exe` (de este repositorio) en la memoria USB. Desde entonces, las versiones nuevas se publican en Laboratorios › Mantenimiento › «Versión de DigLab...» (desde la 1.3.5; antes, un botón en Laboratorios) y los equipos se actualizan solos.

6. **Marca la tarea como hecha:** cambia arriba «Estado: PENDIENTE» por «Estado: HECHA el dd/mm/aaaa, con lo que dijo el guion». Si se puede, haz commit.

## Lo demás

- Responde en español. El programa se llama DigLab (antes DigBit; ver README.md).
- No escribas en la base de la escuela salvo esta tarea, y solo con el respaldo que hace `migrar_bd.ps1`.
- Copia de pruebas: `docs/copia-de-pruebas.md` explica cómo el profe, con root, copia `teschi_otru` a `teschi_pruebas` en el mismo servidor y crea el usuario `teschi_observa`. Ese usuario solo puede leer `teschi_otru` y en la copia puede todo. Las pruebas que escriben van en `teschi_pruebas`, y solo cuando el usuario lo pida; en `teschi_otru`, nunca. La contraseña de `teschi_observa` tampoco se escribe en archivos, commits ni conversación.
- Los pendientes y las decisiones están en `docs/pendientes.md` (para la 1.3, los puntos 1m, 1n y 1o). Cómo instalar: `INSTALAR.md`.
- **Rama `sql-server`: DigLab 2.0 sobre SQL Server 2019** (punto 1t de `docs/pendientes.md`). La guía para quien administra el servidor es `db/sqlserver/LEEME.md`. En esa rama ya no hay MySQL: la base es SQL Server, las consultas van en T-SQL y la conexión pasa por `DigLab/conexion/Bd.cs`. Para probar en esta PC: SQL Server 2019 Developer (servicio MSSQLSERVER, arranque manual) con la base `teschi_otru`, y `Abrir-DigLabPrueba -SqlServer admin|equipo|consulta` en `.claude/herramientas/DigLabUI.psm1`. Las tareas de la escuela de arriba (db/30 y db/31) son de la 1.4, en MySQL.
