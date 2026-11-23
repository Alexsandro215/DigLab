# Copia de la base para pruebas y usuario observador

**Para:** quien administra el servidor de base de datos del TESCHI (`sql.teschi.edu.mx`) y tiene la cuenta `root`.
La cuenta `teschi_otru` no puede crear bases ni usuarios, así que esto solo lo puede hacer `root` (o una cuenta con esos permisos).

## Para qué sirve

Sirve para probar DigLab con los datos reales de la escuela sin tocarlos. Se hacen dos cosas en el mismo servidor:

1. **Una copia de la base** `teschi_otru`, llamada `teschi_pruebas`.
2. **Un usuario nuevo, `teschi_observa`**, que:
   - en la base real (`teschi_otru`) **solo puede leer**: no puede guardar, cambiar ni borrar nada;
   - en la copia (`teschi_pruebas`) puede todo: ahí se ensayan las migraciones y las pruebas.

Los datos de los estudiantes no salen del servidor. La base real no cambia, y los equipos de los laboratorios siguen usando `teschi_otru`. Se hace en unos 10 minutos.

## 1. Hacer la copia

Elige **una** de las dos formas.

### Forma A: con phpMyAdmin

1. Entra con `root` y elige la base `teschi_otru` en la lista de la izquierda.
2. Abre la pestaña **Operaciones**.
3. En el recuadro **Copiar base de datos a:**
   - escribe `teschi_pruebas`;
   - elige **Estructura y datos**;
   - deja marcada **CREATE DATABASE antes de copiar**.
4. Pulsa **Continuar** y espera el mensaje de que se copió.

### Forma B: con la línea de comandos, en el servidor

```bash
# Muestra el juego de caracteres de la base real (lo que va después de CHARACTER SET).
mysql -u root -p -e "SHOW CREATE DATABASE teschi_otru"

# Crea la copia con ese mismo juego de caracteres (cambia utf8 si arriba salió otro, p. ej. latin1).
mysql -u root -p -e "CREATE DATABASE teschi_pruebas DEFAULT CHARACTER SET utf8"

# Copia estructura y datos. El archivo lleva datos personales: solo tú puedes leerlo.
umask 077
mysqldump -u root -p --single-transaction --routines --triggers \
  --default-character-set=utf8mb4 --result-file="$HOME/copia_teschi.sql" teschi_otru
mysql -u root -p --default-character-set=utf8mb4 teschi_pruebas < "$HOME/copia_teschi.sql"

# Bórralo en cuanto termine: no lo copies a ningún otro lado.
rm "$HOME/copia_teschi.sql"
```

**Desde una computadora con Windows** en lugar del servidor:
- Abre el **Símbolo del sistema** (cmd), no PowerShell: PowerShell 5.1 daña los acentos al redirigir.
- Usa los mismos comandos, agregando `-h sql.teschi.edu.mx`.
- Quita `umask 077` y la `\` del final de línea (escribe ese comando en una sola línea).
- Cambia `$HOME/` por una carpeta tuya y `rm` por `del`.

## 2. Crear el usuario observador

Ejecuta esto con `root`, en la pestaña **SQL** de phpMyAdmin o en `mysql -u root -p`. Antes, cambia `ESCRIBE_AQUI_LA_CONTRASENA` por una contraseña larga y distinta de la de `teschi_otru` y de la de `root`:

```sql
CREATE USER 'teschi_observa'@'%' IDENTIFIED BY 'ESCRIBE_AQUI_LA_CONTRASENA';
GRANT SELECT ON teschi_otru.* TO 'teschi_observa'@'%';
GRANT ALL PRIVILEGES ON teschi_pruebas.* TO 'teschi_observa'@'%';
GRANT USAGE ON *.* TO 'teschi_observa'@'%' WITH MAX_USER_CONNECTIONS 10;
```

Qué hace cada línea:

- **`SELECT ON teschi_otru.*`**: en la base real solo puede leer.
- **`ALL PRIVILEGES ON teschi_pruebas.*`**: en la copia puede crear tablas, cambiarlas y guardar datos. Eso hace falta para ensayar las migraciones.
- **`MAX_USER_CONNECTIONS 10`**: el servidor tiene un límite de conexiones que comparte con los laboratorios. Con esto las pruebas nunca lo acaparan.
- **`'%'`**: deja entrar desde cualquier red, igual que `teschi_otru`. Si prefieres, cámbialo por la dirección IP desde donde se harán las pruebas.

## 3. Comprobar

```sql
SHOW GRANTS FOR 'teschi_observa'@'%';
```

Deben salir tres renglones:

- uno con `USAGE ON *.*` y `MAX_USER_CONNECTIONS 10`;
- uno con ``SELECT ON `teschi_otru`.*``;
- uno con ``ALL PRIVILEGES ON `teschi_pruebas`.*``.

Si en `teschi_otru` sale algo más que `SELECT` (por ejemplo `INSERT`, `UPDATE` o `ALL`), quítalo antes de entregar la contraseña:

```sql
REVOKE ALL PRIVILEGES ON teschi_otru.* FROM 'teschi_observa'@'%';
GRANT SELECT ON teschi_otru.* TO 'teschi_observa'@'%';
```

## 4. Entregar la contraseña

Dásela en persona o por teléfono a quien hará las pruebas, no por correo ni por chat. No la escribas en ningún archivo.
No hay que instalar nada más.

## Renovar la copia con datos al día

Borra la copia y repite el paso 1:

```sql
DROP DATABASE teschi_pruebas;
```

El usuario conserva sus permisos, así que no hay que crearlo otra vez.

## Quitarlo todo al terminar las pruebas

```sql
DROP USER 'teschi_observa'@'%';
DROP DATABASE teschi_pruebas;
```

---

## Para quien hace las pruebas

- **Mirar la base real sin riesgo:**
  ```
  mysql -h sql.teschi.edu.mx -u teschi_observa -p teschi_otru
  ```
  El servidor rechaza cualquier intento de escribir.

- **Ensayar una migración en la copia antes de la real** (por ejemplo la `db/30`). El guion respalda la copia antes de tocarla:
  ```powershell
  .\deploy\migrar_bd.ps1 -Servidor sql.teschi.edu.mx -Base teschi_pruebas -Usuario teschi_observa -Contrasena (Read-Host 'Contrasena de teschi_observa')
  ```
  - Agrega `-BinMysql 'CARPETA'` si `mysql.exe` y `mysqldump.exe` no están en el PATH.
  - Los AVISO de permisos para `digbit_equipo` y `digbit_consulta` son normales: solo `root` puede darlos.
  - El respaldo queda en `respaldos\` con datos personales. Esa carpeta no se sube a git; bórralo al terminar.

- **Abrir DigLab contra la copia:**
  - Usa una carpeta propia de DigLab 1.3.5 o posterior. Las versiones anteriores tenían el nombre `teschi_otru` escrito en dos consultas y esas leían de la base real.
  - Su `connections.config` lleva `Database=teschi_pruebas;Server=sql.teschi.edu.mx;User Id=teschi_observa;Password=...`. Ese archivo no se sube a git.
  - Nunca cambies el `connections.config` de una instalación que use la escuela.
