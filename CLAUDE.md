# DigLab: lo primero al abrir este proyecto

## Cómo está la escuela (30/11/2026)

- **Base:** migraciones hasta la db/31 (ver abajo). **DigLab 1.4.1 publicada** por el usuario desde MASTER01 el 30/11/2026, en «Equipos y versiones».
- **Cuentas master:** solo **MASTER01** («Master DigLab», tipo 3, sin grupo). La dio de alta el 30/11/2026 un guion directo en la base, a pedido del usuario; su contraseña la tecleó la persona y no está escrita en ningún lado. El usuario entró con ella a la 1.4.1. Respaldo previo: `C:\DigLab-respaldos\usuarios-antes-de-MASTER01-20261130-131630.sql`.
- **Grupos:** «Sistemas Computacionales» (id 1), creado el 30/11/2026 a nombre de MASTER01 con su historial. Tiene los 5 laboratorios: DESARROLLO DE SOFTWARE, el único activo, y BASE DE DE DATOS, CISCO, MULTIDICIPLINARIO y SISTEMAS PROGRAMABLES, que están dados de baja. También tiene a **ADMIN001** («Administrador DigBit»), que así dejó de ser master. Las 6 plantillas de horario de antes de los grupos (Próximo ciclo: ids 4, 25, 29, 31, 32 y 34) también pasaron a ese grupo. Ya no queda nada «sin grupo». Respaldos previos en `C:\DigLab-respaldos\`: `grupos-antes-de-sistemas-20261130-134050.sql` y `labs-a-sistemas-antes-20261130-140831.sql`.
- **Servidor saturado:** el 30/11/2026 tenía `max_connections` 151, 141 conexiones abiertas, un máximo usado de 152 y `wait_timeout` 28800 (8 h). Por eso salía a ratos «Too many connections». La 1.3.5 y la 1.4.0 cierran las conexiones que no usan. **Con los equipos en la 1.4.1 bajó:** el 01/12/2026 a las 12:19 había 21 conexiones en todo el servidor, 10 de ellas de `teschi_otru`, y ninguna llevaba más de 10 minutos sin hacer nada. Si vuelve a subir, quien administre el servidor tendría que bajar `wait_timeout` o subir `max_connections`.
- **1.4.2 publicada** por el usuario el 01/12/2026, desde MASTER01. Falta comprobar en uso lo nuevo (ver la lista de abajo). El instalador está en `E:\DigLab 1.4.2\DigLab-Setup.exe` (en `instalador\` ya está el de la 1.4.4), con SHA256 `463BE76A9D321CE56A807626FFEAB502208C60F2184C81CADD87CC6D7BE7CD0B` (se volvió a armar a las 14:08 con lo de los laboratorios deshabilitados; el de antes no se publicó). Lo armó `crear_setup.ps1` con `-Servidor sql.teschi.edu.mx -Base teschi_otru -Usuario teschi_otru`. Compila sin advertencias, pero no se probó funcionando contra una base: lo nuevo se prueba al publicarla. Trae:
  - El master es una lista (Grupos › «Masters...», `configuracion.cuentas_master`) y no cualquier administrador sin grupo. Un administrador sin grupo que no es master no entra. Sin migración.
  - «Reiniciar el equipo» en el inicio de sesión del kiosco.
  - Reiniciar los equipos desde Mantenimiento («Reiniciar sus equipos...», «Reiniciar todos...») y desde «Equipos y versiones». Es una orden nueva, `reiniciar` en `ordenes_equipos`, que la 1.4.1 ignora.
  - Los laboratorios deshabilitados ya no salen en el panel del master. El usuario no quiere que los vea el asesor. Siguen en Grupos y, al entrar al grupo, en Laboratorios, donde se pueden volver a habilitar. El panel de los administradores de grupo ya los ocultaba.
  - Para compilar en `DESKTOP-3FHK0UO` se instalaron Build Tools 2022 e Inno Setup 7.1.1 (este para el usuario: `%LOCALAPPDATA%\Programs\Inno Setup 7\ISCC.exe`, que se le pasa a `crear_setup.ps1` con `-Inno`).
- **1.4.4 lista, SIN PUBLICAR** (16/12/2026). El instalador está en `instalador\DigLab-Setup.exe`, con SHA256 `7853DB0AFB1EC4805E3AA2D28ECD88DA0506949AE7217D08D7150C0AFAB93D67`. Sin migración. Lleva también la 1.4.3, que no se publicó. Probada en las máquinas virtuales (kiosco de la 1.4.2 a la 1.4.4 y administración). Qué trae y qué se probó: `docs/pendientes.md`, punto 1u. **Antes de publicarla, comprueba (solo lectura) que la base tiene la llave única de las bitácoras.** La contraseña la teclea la persona:

  ```powershell
  mysql -h sql.teschi.edu.mx -u teschi_otru -p teschi_otru -e "SHOW INDEX FROM registros_bitacoras WHERE Key_name = 'uq_bitacora_codigo_usuario';"
  ```

  Si salen dos renglones, está, y se publica desde MASTER01 en «Equipos y versiones». Si no sale nada, no la publiques y avisa al usuario: sin la llave, dos bitácoras iguales que lleguen en el mismo instante se guardarían las dos.

## ✓ Tarea de la escuela: aplicar db/30 y db/31 antes de publicar DigLab 1.4.1

**Estado: HECHA el 30/11/2026**, con `deploy/migrar_bd.ps1` y la cuenta `teschi_otru`. El guion respaldó la base en `teschi_otru-20261130-130656.sql` (36 MB; sin rutinas ni eventos, que esa cuenta no puede volcar y la base no tiene; movido de la USB a `C:\DigLab-respaldos` en la computadora `DESKTOP-3FHK0UO`), la revisión salió sin bloqueos y todas las migraciones dijeron «ok», con los AVISO de permisos de siempre. Comprobado después solo leyendo: las cinco tablas existen desde el 30/11/2026 a las 13:08 (hora de México), vacías, y también las columnas `laboratorios_kiosco.al_terminar`, `suspensiones.grupos_idgrupos` y `ciclos_preliminares.grupo_labs`. No hay que volver a aplicarlas. La 1.4.1 ya se publicó.

Ni la 1.3.5 ni la 1.4.0 se publicaron en la escuela: va directo la 1.4.1, que no trae migraciones propias.

- **`db/30_equipos.sql`** crea dos tablas: `equipos_estado` y `laboratorios_kiosco` (con su columna `al_terminar`).
- **`db/31_grupos.sql`** crea tres tablas (`grupos_laboratorios`, `laboratorios_grupo` y `usuarios_grupo`). También agrega una columna vacía a `suspensiones` y otra a `ciclos_preliminares`.

Ninguna de las dos cambia datos. Sin ellas la 1.4.1 funciona, pero sin Mantenimiento de los equipos ni grupos de laboratorios.

**Cómo aplicarlas:** igual que la db/29 de abajo (pasos 1 a 4). En la consulta del paso 2 van las tablas `equipos_estado` y `grupos_laboratorios`. `deploy/migrar_bd.ps1` ya las incluye y respalda la base antes. Las dos se probaron el 23/11/2026 en la VM con MariaDB 5.5 y la cuenta `teschi_otru`; sale el AVISO de permisos de siempre.

**Después:** se publica `instalador/DigLab-Setup.exe` (1.4.1) desde un equipo de la administración, que todavía tiene la 1.3.4: Laboratorios › «Versión de DigLab...». En adelante, las versiones las publica la administración general (el master) desde su panel, en «Equipos y versiones».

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
- **Cliente de MySQL para la base de la escuela (MariaDB 5.5.68):** usa el de MariaDB 5.5.68 (zip oficial de mariadb.org). El `mysqldump` de MariaDB 10.2 o posterior falla con «Unknown column 'generation_expression'», y `migrar_bd.ps1` se detiene sin respaldo (pasó el 30/11/2026). En la computadora `DESKTOP-3FHK0UO` está en `%LOCALAPPDATA%\Programs\MariaDB\mariadb-5.5.68-winx64\bin` y en el PATH del usuario.
- Copia de pruebas: `docs/copia-de-pruebas.md` explica cómo el profe, con root, copia `teschi_otru` a `teschi_pruebas` en el mismo servidor y crea el usuario `teschi_observa`. Ese usuario solo puede leer `teschi_otru` y en la copia puede todo. Las pruebas que escriben van en `teschi_pruebas`, y solo cuando el usuario lo pida; en `teschi_otru`, nunca. La contraseña de `teschi_observa` tampoco se escribe en archivos, commits ni conversación.
- Los pendientes y las decisiones están en `docs/pendientes.md` (para la 1.3, los puntos 1m, 1n y 1o). Cómo instalar: `INSTALAR.md`.
