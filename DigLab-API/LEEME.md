# DigLab API

La API de DigLab es un proyecto aparte. Mientras se desarrolla vive en esta carpeta, dentro del repositorio de DigLab, sin depender de nada de fuera. Al final se copia como su propio proyecto.

**Estado:** en desarrollo para DigLab 1.5. Todavía no se instala en el servidor ni se le entrega al asesor.

- **ASP.NET Web API 2 sobre .NET Framework 4.8**, como el SIIA (IIS con ASP.NET 4).
- **El contrato primero:** `contrato/openapi.yaml` (OpenAPI 3, YAML). De él, **NSwag** genera al compilar los controladores base y los modelos (`src/DigLab.Api/Generado/Contrato.g.cs`). Ese archivo no se edita a mano.
- **Swagger** en `/swagger/` muestra el contrato y deja probar cada endpoint.
- **Inicio de sesión:** el mismo de DigLab hoy, SIIA o contraseña de DigLab. Llega en etapas siguientes.
- **Solo acepta las IP de la escuela**, como la API del SIIA. Lo configura el servidor.

## Carpetas

```
DigLab-API\
  DigLab.Api.sln
  contrato\openapi.yaml              el contrato (lo que manda)
  contrato\nswag.json                cómo NSwag genera el código del contrato
  src\DigLab.Api\                    la aplicación que sirve IIS
    Controladores\                   lo que implementa cada parte del contrato
    Datos\                           las consultas (BaseDeDatos.cs: conexiones a MariaDB, pool de 20)
    Infraestructura\                 errores, ETag y 304, caché corta, archivos con Range, registro
    Generado\Contrato.g.cs           lo genera NSwag: no editar
    App_Data\                        lo escribe la API al correr: registro e instaladores (no va al repositorio)
    swagger\                         Swagger UI 5.36.0 (Apache 2.0)
    Web.config, Global.asax
    connections.config.example       la cadena de la base, sin contraseña
    claves.config.example            la clave de los equipos (0.2.2), sin la clave
  herramientas\probar_local.ps1      compila y la abre aquí, en IIS Express (-Local o -ConBase)
  herramientas\base_local.ps1        la base de prueba de esta computadora (MariaDB 5.5.68, datos inventados)
  herramientas\datos_de_prueba.sql   lo inventado que base_local.ps1 agrega a los datos de ejemplo
  herramientas\probar_etapa1_local.ps1  prueba toda la etapa 1, también lo que escribe, contra la base local
  herramientas\crear_paquete.ps1     arma el .zip para el servidor (en paquetes\)
  herramientas\redirecciones.ps1     redirecciones de ensamblados en Web.config
  docs\inventario-endpoints.md       los 158 endpoints que hacen falta, sacados de DigLab
  docs\instalacion-servidor.md       cómo se instala en el servidor
```

## Cómo se trabaja

1. **Se escribe o se cambia el endpoint en `contrato/openapi.yaml`** y se revisa: ruta, qué recibe, qué devuelve, errores y quién puede usarlo.
2. **Se compila.** NSwag regenera `Generado/Contrato.g.cs`, con un método abstracto por endpoint.
3. **Se implementa en `Controladores/`**, heredando del controlador base generado. La ruta y los modelos vienen del contrato, así que no pueden desalinearse.
4. **Se prueba aquí**, sin la base de la escuela:
   - `herramientas\probar_etapa1_local.ps1` corre todas las comprobaciones de la etapa 1 (55) contra la base local. La arma la primera vez.
   - `herramientas\probar_local.ps1 -Local` abre la API con la base local en `http://localhost:5080/swagger/`, para probar a mano.
   - Con `-ConBase` se conecta a `teschi_otru`, solo para comprobar lecturas.
5. **Se arma el paquete** con `herramientas\crear_paquete.ps1` y el asesor lo instala (`docs/instalacion-servidor.md`).

Necesita: Build Tools de Visual Studio 2022 (MSBuild), el SDK de .NET (lo trae Build Tools) y, para probar, IIS 10.0 Express.

## Reglas

- **La contraseña de la base no se escribe en ningún archivo del repositorio.**
  - En el servidor va en `connections.config`, que está en `.gitignore`.
  - En una computadora de desarrollo, `probar_local.ps1 -ConBase` la pide y la pasa en memoria, en la variable `DIGLAB_API_BD_CONTRASENA`.
- **La clave de los equipos (0.2.2) tampoco.** Todo lo de `Equipos` y `Versiones` la pide en la cabecera `X-DigLab-Clave`: sin ella, 403.
  - En el servidor va en `claves.config` (en `.gitignore`); sin ella, lo de los equipos responde 503.
  - Las pruebas usan una de prueba en la variable `DIGLAB_API_CLAVE_EQUIPOS`, que `probar_local.ps1` muestra para usarla en Swagger (*Authorize*).
  - Hacía falta tras la auditoría del 01/12/2026: sin clave, cualquiera en la red de la escuela podía hacerse pasar por un equipo, pedir las matrículas y los códigos, o el hash de la contraseña de un administrador.
- **Lo que escribe en la base no se prueba en `teschi_otru`.** Va en la base local:
  - `base_local.ps1` la crea en `C:\DigLab-pruebas`, fuera del repositorio.
  - Es MariaDB 5.5.68, la misma versión que la escuela, en el puerto 3307 y solo para esta computadora.
  - Se arma con `db\01_schema.sql`, `db\02_seed.sql`, las migraciones 03 a 31 y datos inventados.
  - Sus cuentas solo existen ahí:
    - la de la base: `diglab_local` / `diglab_local`;
    - las de DigLab: `ADMINPRUEBA` / `prueba-local` y `ADMIN001` / `admin123`.
  - Para empezar de cero: `base_local.ps1 -Rehacer`. Para apagarla: `base_local.ps1 -Detener`.
- **Los mensajes que ve la persona van en español.**
