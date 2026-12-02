# DigLab API: instalación en el servidor

DigLab API es la API de DigLab. Con el tiempo, las computadoras de la escuela hablarán con ella en lugar de conectarse directo a la base de datos. Se instala en el **mismo servidor que el SIIA**: IIS con ASP.NET 4, como una aplicación más.

La versión 0.2.3 trae:

- `/v1/salud`, para confirmar que la aplicación corre y llega a la base `sql.teschi.edu.mx`.
- La página de Swagger con el contrato.
- La **etapa 1**: lo que hacen los equipos del laboratorio sin sesión (situación, latido, copia sin conexión, acceso de emergencia y descarga del instalador). Los equipos todavía no la usan: DigLab la usará desde su versión 1.5.
- **La clave de los equipos** (nueva en la 0.2.2): sin ella, nadie en la red puede hacerse pasar por un equipo ni pedir los datos que usan los equipos. Ver el paso 2b.
- **Sin reinicios dobles** (0.2.3): a un equipo que ya cumplió una orden de reiniciar no se le vuelve a mandar después de reiniciarse.

## Requisitos

- IIS 8 o posterior, con **ASP.NET 4.5+** y **.NET Framework 4.8**.
- Que el servidor llegue a `sql.teschi.edu.mx`, puerto **3306**.
- La contraseña de la cuenta `teschi_otru` de la base. La escribe en el servidor quien la conoce.

## Instalación

1. **Descomprime el .zip** en una carpeta propia del servidor, fuera de la del SIIA. Por ejemplo, `D:\Sitios\DigLabApi`. Debe quedar así:
   ```
   D:\Sitios\DigLabApi\Global.asax
   D:\Sitios\DigLabApi\Web.config
   D:\Sitios\DigLabApi\connections.config.example
   D:\Sitios\DigLabApi\claves.config.example
   D:\Sitios\DigLabApi\bin\DigLab.Api.dll    (y las demás .dll)
   D:\Sitios\DigLabApi\swagger\index.html    (y sus archivos)
   ```

2. **Crea la cadena de conexión.** Copia `connections.config.example` como `connections.config`, en la misma carpeta, y escribe la contraseña de `teschi_otru` donde dice `ESCRIBE_AQUI_LA_CONTRASENA`.
   - Ese archivo solo vive en el servidor: no lo subas a ningún repositorio ni lo mandes por correo.
   - Sin él, la aplicación no arranca (error 500.19).

2b. **Crea la clave de los equipos** (0.2.2). Copia `claves.config.example` como `claves.config`, en la misma carpeta, y escribe la clave donde dice `ESCRIBE_AQUI_LA_CLAVE`.
   - Una sola clave para toda la escuela, de **32 letras o más**. Para sacar una al azar, en PowerShell:
     ```powershell
     $b = New-Object byte[] 36; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
     ```
   - Guárdala en un lugar seguro: la misma clave se le dará a DigLab al instalar los equipos (desde DigLab 1.5).
   - Igual que `connections.config`, solo vive en el servidor.
   - Sin ella, o si es más corta, la API arranca, pero todo lo de los equipos responde **503** («al servidor le falta la clave de los equipos») y el registro lo dice. `/v1/salud` sí funciona.

3. **Crea un grupo de aplicaciones propio** en el Administrador de IIS › *Grupos de aplicaciones* › *Agregar*:
   - Nombre: `DigLabApi`
   - .NET CLR: **v4.0**
   - Canalización: **Integrada**

   Así, si la API falla o se reinicia, el SIIA no se entera.

4. **Agrega la aplicación** con clic derecho en el sitio del SIIA › *Agregar aplicación*:
   - Alias: el que se acuerde, por ejemplo `DigLabApi`
   - Grupo de aplicaciones: `DigLabApi`
   - Ruta física: la carpeta del paso 1

   Si se usa un panel web en lugar del Administrador de IIS, haz lo equivalente: una aplicación ASP.NET 4 (.NET Framework, canalización integrada) que apunte a esa carpeta.

5. **Restringe el acceso a las IP de la escuela**, igual que en la API del SIIA (*Restricciones de direcciones IP y dominios* en IIS, o el firewall). Incluye la red interna si los equipos llegan al servidor por dentro.

6. **Permisos:** la identidad del grupo (`IIS AppPool\DigLabApi`) necesita:
   - **Lectura** sobre la carpeta de la aplicación.
   - **Modificar** sobre la subcarpeta `App_Data`. Créala si no existe. Ahí la API escribe:
     - su registro (`App_Data\registro\api-aaaammdd.log`, 90 días);
     - los instaladores de DigLab que arma desde la base (`App_Data\instaladores`).

   IIS nunca sirve `App_Data` por web. Sin ese permiso la API funciona, pero sin registro y sin poder dar el instalador a los equipos.

## Comprobar que funciona

Con la dirección que se haya elegido (por ejemplo `https://siia.teschi.edu.mx/DigLabApi`):

- **`/v1/salud`** debe responder `"conectada": true`, la versión de MariaDB y cuánto tardó.
- **`/swagger/`** muestra el contrato. Con «Try it out» se puede probar cada endpoint. Para los de equipos, primero *Authorize* con la clave de los equipos; sin ella responden **403**.

Si `/v1/salud` dice `"conectada": false`, el `error` indica la causa:

| error | Qué significa | Qué hacer |
|---|---|---|
| `configuracion` | No encuentra la cadena en `connections.config` | Revisa el paso 2: el nombre del archivo y `name="DigLab"` |
| `1045` | La base rechazó la contraseña | Revisa la contraseña en `connections.config` |
| `1042` o `2003` | No llega al servidor de la base | Firewall, o la IP del servidor no está permitida en la base |
| `1040` | La base está llena («Too many connections») | Reintenta más tarde |

## El registro

En `App_Data\registro\` queda un archivo por día con:

- los errores;
- las veces que no se llegó a la base;
- cada acceso de emergencia: equipo, IP, número de administrador y si se aceptó. Nunca la contraseña;
- los bloqueos de la emergencia: tras 5 intentos fallidos en 15 minutos con el mismo número, o desde la misma IP, se bloquea 15 minutos (0.2.2);
- las peticiones sin la clave de los equipos, una vez cada 10 minutos por IP.

Se borran solos a los 90 días. Cada día crece **20 MB como mucho** (0.2.2): al llegar, lo anota y no escribe más hasta el día siguiente, para no llenar el disco que comparte con el SIIA.

## Si aparece un error 500 de configuración

Una aplicación dentro del sitio del SIIA **hereda su Web.config**. Si el del SIIA carga módulos o ensamblados que la API no tiene, IIS muestra un error 500 que menciona algo del SIIA. Hay dos salidas:

- **Montar la API como un sitio aparte**, con su propio nombre o puerto.
- **Que el Web.config del SIIA no herede a sus aplicaciones**, envolviendo su `<system.web>` y `<system.webServer>` en `<location path="." inheritInChildApplications="false">`. Esto cambia la configuración del SIIA: hazlo con cuidado y con respaldo.

## Para actualizarla

Cada versión nueva llega como otro .zip. Para instalarla:

1. Reemplaza `bin\`, `swagger\`, `Global.asax` y `Web.config`.
2. **No borres `connections.config`, `claves.config` ni `App_Data`.**
3. **De la 0.2.1 a la 0.2.2 o posterior:** crea `claves.config` (paso 2b). Sin ella, lo de los equipos responde 503. De la 0.2.2 a la 0.2.3 no hay nada nuevo que configurar.

IIS reinicia la aplicación solo al detectar el cambio.
