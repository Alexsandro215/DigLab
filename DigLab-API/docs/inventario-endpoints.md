# DigLab API: inventario de endpoints

Inventario del 01/12/2026, hecho leyendo el código de DigLab 1.4.2. Son las 512 consultas directas a la base, en 47 archivos, que se juntan en **158 operaciones**. Es la base para escribir el contrato OpenAPI. No es el contrato: las rutas y los cuerpos se afinan al escribirlo.

## Decisiones tomadas

- **Proyecto aparte.** Mientras se desarrolla vive en esta carpeta (`DigLab-API\`), sin depender de `DigLab\` ni de `DigLab.sln`; al final se copia fuera del proyecto.
- **Tecnología:**
  - ASP.NET Web API sobre .NET Framework 4.8, como el SIIA (IIS 8 con ASP.NET 4).
  - El contrato primero, en **OpenAPI 3 y YAML**, con **NSwag**, que sirve Swagger y genera el cliente de DigLab.
  - Los datos van en JSON.
- **Inicio de sesión como hoy:**
  - Con el SIIA (`login.ashx` y `nip.ashx`, sin tocarlos) para docentes y estudiantes, si está activado en Ajustes.
  - Con la contraseña de DigLab para los demás.
  - Los equipos se identifican con su nombre de Windows y su laboratorio, como ya están registrados.
  - No hay llaves nuevas.
- **Toda la API solo acepta conexiones desde las IP de la escuela**, como la API del SIIA; lo configura el asesor. DigLab solo funciona dentro de la escuela, como hoy.
- **Servidor:** el del SIIA. La API la crea Claude; el asesor la instala y pone la dirección.
- **Cuenta de la base:** `teschi_otru` por ahora.

## Cómo leer las tablas

- **Endpoint:**
  - Las rutas parten de `/v1`, con sustantivos en español, en plural y con guiones.
  - GET lee; POST crea o ejecuta una acción; PUT y PATCH cambian; DELETE quita o da de baja.
  - Una fila puede juntar varias rutas, por ejemplo una por tipo de cuenta, o un PUT y un DELETE.
- **Quién:**
  - `equipo`: kiosco o vigilante, sin nadie con sesión iniciada.
  - `estudiante`, `docente`.
  - `responsable`: solo lee.
  - `administrador`: de un grupo de laboratorios.
  - `master`: administración general.
  - `cualquiera`: cualquiera con sesión iniciada.
  - **†** significa que hoy solo la pantalla limita al grupo, y la API tiene que comprobarlo.
- **Frec.:**
  - `cada minuto`: temporizadores del kiosco o del vigilante.
  - `frecuente`: paneles que se refrescan cada 10 a 120 s.
  - `al abrir`: al abrir una ventana.
  - `ocasional`: una acción de alguien.
- **L/E:** lee, escribe o las dos.
- **Viene de:** `Archivo.Metodo` de `DigLab\conexion\` (o de donde se indique). Es lo que se muda a la API.

## Resumen por área

| # | Área | Operaciones |
|---|---|---|
| 1 | Inicio de sesión | 5 |
| 2 | SIIA | 5 |
| 3 | Kiosco, equipos y órdenes | 10 |
| 4 | Versiones de DigLab | 6 |
| 5 | Memorias y acceso de emergencia | 6 |
| 6 | Ajustes y reloj | 4 |
| 7 | Bitácoras y sesiones de clase | 7 |
| 8 | Asistencia | 9 |
| 9 | Fallas y reportes | 4 |
| 10 | Cuentas | 20 |
| 11 | Suspensiones | 3 |
| 12 | Personalización de clases | 3 |
| 13 | Laboratorios | 9 |
| 14 | Grupos de laboratorios y masters | 8 |
| 15 | Horario | 25 |
| 16 | Agenda y faltas | 4 |
| 17 | Catálogos | 6 |
| 18 | Próximo ciclo | 20 |
| 19 | Estadísticas, alertas e historial | 4 |
| | **Total** | **158** |

---

## 1. Inicio de sesión

Se usa `/inicios-sesion` porque en DigLab «sesión» es la sesión de una clase (`/v1/sesiones`).

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `POST /v1/inicios-sesion` | Paso 1: número y contraseña, con DigLab o con el SIIA según Ajustes. Rechaza bajas, suspendidos y administradores sin grupo que no son master. Devuelve el token y el perfil (tipo, grupo, laboratorios, master, si entró con el SIIA), «falta NIP» o «espera enlace». De paso da de alta al estudiante del SIIA o completa su carrera, guarda la huella, rehace el hash en PBKDF2 y deja la solicitud de enlace del docente | equipo (cualquier PC, sin sesión) | ocasional | L/E | Consultas.RealizarInicioSesionAsync, MigrarContrasena, EstaSuspendido; Consultas.Siia.*; InicioConSiia.Leer, ConsultarAsync; EnlacesSiia.GuardarSolicitud; AlcanceDeSesion.Cargar |
| `POST /v1/inicios-sesion/{id}/nip` | Paso 2: comprueba el NIP en el SIIA con el tempToken que guardó el servidor. Si el SIIA no responde, compara con la huella | equipo | ocasional | L/E | Consultas.Siia.PedirYVerificarNipAsync, EntrarConHuella, EsperarEnlace; InicioConSiia.VerificarNipAsync |
| `GET /v1/inicios-sesion/{id}` | Para el docente que espera a que lo enlacen: cuando la administración lo enlaza, devuelve el token | equipo | frecuente (20 s mientras espera) | L/E | EnlacesSiia.EstaEnlazado, Consultas.Siia.EsperarEnlace, LeerCuenta, GuardarHuella |
| `POST /v1/cuentas/actual/confirmaciones` | Vuelve a comprobar la contraseña (y el NIP si entró con el SIIA) antes de un cambio delicado. El servidor lleva la cuenta de los intentos fallidos | administrador, master, docente | ocasional | L | Consultas.ConfirmarContrasena |
| `GET /v1/cuentas/{numero}/metodo-recuperacion` | «¿Olvidaste tu contraseña?»: si se recupera en el SIIA o por correo, sin delatar el tipo de cuenta | equipo | ocasional | L | InicioConSiia.TipoDeCuenta |

## 2. SIIA

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/enlaces-siia` | Docentes enlazados (desde cuándo) y solicitudes pendientes | administrador, responsable | al abrir | L | EnlacesSiia.Leer, LeerPendientes |
| `POST /v1/solicitudes-siia/{id}/enlace` | Enlaza la solicitud con un docente activo sin enlazar. Una transacción con FOR UPDATE e historial | administrador † | ocasional | E | EnlacesSiia.Enlazar, ComprobarPendiente, LeerDocente, QuienTieneElNumero |
| `DELETE /v1/solicitudes-siia/{id}` | Descarta la solicitud, con historial | administrador | ocasional | E | EnlacesSiia.Descartar |
| `DELETE /v1/docentes/{id}/enlace-siia` | Desenlaza al docente (vuelve a su número anterior o a SINSIIA{id}). Reabre la solicitud | administrador | ocasional | E | EnlacesSiia.Desenlazar, Provisional |
| `POST /v1/ajustes/siia/comprobaciones` | «Comprobar» de Ajustes: el servidor prueba la dirección de login.ashx (no toca la base) | administrador | ocasional | — | InicioConSiia.Comprobar |

## 3. Kiosco, equipos y órdenes

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `POST /v1/equipos/{nombre}/latido` | El vigilante deja su estado (laboratorio, número de máquina, versión, estado, en uso hasta, actualización, orden cumplida, segundos encendido). Recibe apagar o reiniciar (solo órdenes posteriores a su encendido), actualizar, kiosco sí o no, y qué hacer al terminar la clase | equipo (vigilante) | cada minuto | L/E | OrdenesEquiposDatos.RevisarParaElEquipo, EquiposDatos.Reportar |
| `GET /v1/equipos/{nombre}/ordenes` | Para el inicio de sesión del kiosco: si hay versión vigente más nueva, «actualizar ya» y si el laboratorio tiene el kiosco quitado | equipo (kiosco) | cada minuto | L | ActualizacionesDatos.UltimaVigente, HayOrdenDeActualizar; EquiposDatos.KioscoQuitado |
| `GET /v1/laboratorios/{id}/copia-local` | Foto para el modo sin conexión: hora del servidor, modo, si está deshabilitado, uso libre, equipos recientes, clases activas con su código, franjas, excepciones de −1 a +14 días y estudiantes activos no suspendidos | equipo | cada 10 min (y al caer o volver la red) | L | CacheHorario.Actualizar (+ModosDeAcceso.Leer, LaboratoriosDeshabilitados.Esta, Consultas.EquiposDelLaboratorio) |
| `GET /v1/laboratorios/{id}/ahora` | La clase en curso (con 15 min de margen). Con `vista=estudiante`: modo, uso libre, agenda del estudiante con sus sesiones y equipos | equipo; estudiante | cada minuto | L | HorariosDatos.ClaseEnCurso, SituacionDelLaboratorio |
| `POST /v1/laboratorios/{id}/entradas` | El estudiante entra a su clase: por código (fijo o de sesión), eligiendo la clase o en uso libre. Crea la sesión si falta | estudiante | ocasional (ráfagas al empezar la clase) | L/E | HorariosDatos.ResolverCodigo, ResolverClase, ResolverUsoLibre |
| `GET /v1/equipos/resumen` | Por laboratorio: equipos que reportan, encendidos (vistos hace ≤ 200 s) y si tiene el kiosco quitado | administrador †, responsable, master | frecuente (panel del master, 30 s) | L | EquiposDatos.ResumenPorLaboratorio |
| `GET /v1/laboratorios/{id}/equipos` | Estado de cada equipo: versión, estado, actualización, última orden, encendido desde, segundos sin verlo | administrador †, responsable | frecuente (Mantenimiento, 20 s) | L | EquiposDatos.DelLaboratorio |
| `GET /v1/laboratorios/{id}/kiosco` | Kiosco quitado (desde cuándo y quién) y qué hacen los equipos al terminar la clase | administrador †, responsable | frecuente (Mantenimiento, 20 s) | L | EquiposDatos.KioscoDe |
| `PATCH /v1/laboratorios/{id}/kiosco` | Quita o pone el kiosco, o cambia «al terminar la clase» (reiniciar o suspender), con historial | administrador (su grupo; pide su contraseña) | ocasional | E | EquiposDatos.CambiarKiosco, CambiarAlTerminar |
| `POST /v1/ordenes-equipos` | Manda apagar, reiniciar o «actualizar ya» a un laboratorio o a todos. Caducan a los 10 o 15 min. Con historial | administrador (su laboratorio); master (todos); pide la contraseña | ocasional | E | OrdenesEquiposDatos.MandarApagar, MandarReiniciar; ActualizacionesDatos.MandarActualizarYa |

## 4. Versiones de DigLab

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/versiones` | Todas, también las retiradas (máx. 50). Con `vigente=true`, la vigente más alta con su huella, tamaño y trozos | master (todas); equipo y cualquiera (la vigente) | vigente: 10 min (vigilante), 20 s (Mantenimiento), al abrir | L | ActualizacionesDatos.Listar, UltimaVigente, Leer |
| `POST /v1/versiones` | Crea la versión incompleta: versión, archivo, tamaño, SHA-256, trozos y notas. Rechaza una igual o más vieja | master | ocasional | E | ActualizacionesDatos.Publicar (inicio) |
| `PUT /v1/versiones/{id}/trozos/{numero}` | Sube un trozo del instalador (≤ 512 KB) | master | ocasional (~25 por versión) | E | ActualizacionesDatos.Publicar (bucle) |
| `POST /v1/versiones/{id}/publicacion` | Comprueba tamaño y SHA-256 y la deja vigente, con historial. Si falla, borra lo subido | master | ocasional | E | ActualizacionesDatos.Publicar (final), BorrarAMedias |
| `GET /v1/versiones/{id}/trozos/{numero}` | Baja un trozo, o el instalador entero con `Range` | equipo, cualquiera, master | ocasional | L | ActualizacionesDatos.Descargar |
| `DELETE /v1/versiones/{id}` | Retira la versión y borra sus trozos (el renglón queda), con historial | master | ocasional | E | ActualizacionesDatos.Retirar |

## 5. Memorias y acceso de emergencia

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/memorias-emergencia` | Las memorias vigentes: nombre, modelo, cuándo y quién | master | al abrir | L | MemoriasEmergenciaDatos.Vigentes |
| `POST /v1/memorias-emergencia/busquedas` | Con la serie de la memoria conectada, dice si ya está registrada y con qué nombre | master | ocasional | L | MemoriasEmergenciaDatos.YaRegistrada, NombreDeLaQueCoincide |
| `POST /v1/memorias-emergencia` | Registra la memoria (huella PBKDF2 de la serie). Máx. 20, sin repetir, con historial | master | ocasional | E | MemoriasEmergenciaDatos.Registrar |
| `DELETE /v1/memorias-emergencia/{id}` | La memoria deja de abrir los equipos, con historial | master | ocasional | E | MemoriasEmergenciaDatos.Quitar |
| `GET /v1/equipos/{nombre}/emergencia` | Para la copia del equipo: huellas de las memorias vigentes y del administrador que publicó la versión vigente | equipo | 10 min (vigilante); al conectar una memoria | L | MemoriasEmergenciaDatos.HuellasVigentes, CopiarAlEquipo; AdminDeEmergencia.CopiarAlEquipo |
| `POST /v1/equipos/{nombre}/accesos-emergencia` | Comprueba el número y la contraseña de un administrador para abrir un equipo que no arranca | equipo | ocasional | L | AdminDeEmergencia.Verificar |

## 6. Ajustes y reloj

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/ajustes/publicos` | Lo que necesitan las pantallas sin sesión: SIIA (activado, páginas de recuperar y de NIP) y aviso de privacidad. Lista blanca, sin claves | equipo, cualquiera | cada minuto (inicio de sesión) | L | InicioConSiia.LeerSinFallar, AjustesDatos.Leer |
| `GET /v1/ajustes` | Todos los ajustes de la escuela, con los valores partidos ya unidos | administrador (no el responsable) | al abrir | L | AjustesDatos.Leer |
| `PATCH /v1/ajustes` | Guarda varios ajustes, todos o ninguno (vacío borra; más de 500 caracteres se parte) | administrador (decidir si solo el master) | ocasional | E | AjustesDatos.Guardar, GuardarEn |
| `GET /v1/reloj` | Fecha y hora del servidor (−06:00). También puede ir en la cabecera `Date` de cada respuesta | cualquiera | al abrir | L | Consultas.AhoraServidor, SuspensionesDatos.AhoraEnElServidor |

## 7. Bitácoras y sesiones de clase

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `POST /v1/sesiones/{id}/bitacoras` | Registra la bitácora del estudiante (equipo, fallas por área, comentarios, sin internet). Solo cuenta la primera; valida la hora con el reloj del servidor. 409 si ya registró; 422 si está fuera de hora | estudiante (la matrícula sale de su sesión) | ocasional (picos al empezar la clase) | E | Consultas.GuardarBitacora |
| `POST /v1/bitacoras/pendientes` | Sube un lote de la cola sin conexión: para cada una busca o crea su sesión y la inserta si no existe. Resultado por bitácora: `enviada`, `duplicada` o `rechazada` | equipo | cada minuto (solo con cola) | E | ColaBitacoras.Sincronizar (Enviar, ObtenerOCrearSesion, SesionDeUsoLibre, FranjaQueSeDa) |
| `GET /v1/sesiones` | Sesiones con su resumen (estudiantes, fallas, sin conexión, reportes del docente). Filtros: docente, franja y fecha, excepción, laboratorio, fechas, límite. Necesita paginación | docente (las suyas), responsable, administrador (su grupo), master | al abrir; 10 s mientras la Bitácora de la clase no tiene sesión | L | Consultas.ObtenerSesionesAdministrador, ObtenerIdSesionDeFranja, ObtenerIdSesionDeExcepcion |
| `GET /v1/sesiones/{id}` | Ventana y encabezado de la sesión: código, inicio y fin, laboratorio, grupo, materia, docente, uso libre, hora del servidor | estudiante, docente, responsable, administrador, master | al abrir | L | Consultas.ObtenerVentanaSesion, ConsultarDatosPdfSesion |
| `GET /v1/sesiones/{id}/bitacoras` | Quién registró: nombre, matrícula, equipo, fallas, comentarios, hora y si se resolvió. Puede incluir asistencias dadas y reportes en la misma llamada | docente (solo las suyas: hoy no se comprueba), responsable, administrador †, master | frecuente (10 s en la Bitácora de la clase) | L | Consultas.consultaRegistroSesion |
| `PATCH /v1/sesiones/{id}/bitacoras/{idUsuario}` | Corrige un registro si sigue como se leyó (con `If-Match`), con historial | administrador †, master | ocasional | E | Consultas.ActualizarRegistroBitacora, AnotarCorreccion |
| `GET /v1/laboratorios/{id}/equipos-registrados` | Equipos que registraron bitácoras en los últimos 30 días | equipo, estudiante, docente | frecuente (60 s) | L | Consultas.EquiposDelLaboratorio, ReportesProfesorDatos.Equipos |

## 8. Asistencia

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/clases/{id}/asistencia` | Lista de asistencia calculada en el servidor: días que cuentan y, por estudiante, presente, retirada, dada o sin bitácora | docente (sus clases: hoy no se comprueba) | frecuente (30 s en Mis grupos) | L | AsistenciaDatos.DeLaClase (+Calcular) |
| `GET /v1/clases/{id}/asistencias-dadas/preparacion` | Bloque en curso, laboratorio, equipos y avisos de sin internet, o por qué no se puede dar ahora | docente | ocasional | L | AsistenciaDatos.PrepararDar |
| `GET /v1/clases/{id}/estudiantes/{matricula}` | Busca una cuenta por matrícula exacta: nombre, si está activa y lo que tiene hoy en la clase | docente | ocasional | L | AsistenciaDatos.BuscarEstudiante |
| `POST /v1/clases/{id}/asistencias-dadas` | Da la asistencia de hoy a quien no pudo registrar (motivo, equipo, detalle); crea la sesión si falta | docente (durante el bloque) | ocasional | E | AsistenciaDatos.DarAsistencia |
| `DELETE /v1/clases/{id}/asistencias-dadas/{idAlumno}` | Anula sin borrar la que dio hoy | docente (las suyas, durante el bloque) | ocasional | E | AsistenciaDatos.QuitarLaQueDiste |
| `POST /v1/clases/{id}/asistencias-retiradas` | Quita la asistencia de hoy a quien registró pero no está; anula su asistencia dada | docente (durante el bloque) | ocasional | E | AsistenciaDatos.CambiarAsistencia (quitar) |
| `DELETE /v1/clases/{id}/asistencias-retiradas/{idAlumno}` | Le devuelve la asistencia | docente (durante el bloque) | ocasional | E | AsistenciaDatos.CambiarAsistencia (devolver) |
| `GET /v1/sesiones/{id}/asistencias-dadas` | Asistencias dadas que cuentan en la sesión (lista oficial y PDF) | docente, responsable, administrador, master | frecuente (10 s) | L | AsistenciasDadas.DeLaSesion, LectorDeDadas; consulta de TablaAlumnosPdf.cs |
| `GET /v1/estudiantes/{id}/asistencias-dadas` | Todas las del estudiante, también anuladas | responsable, administrador, master | al abrir | L | AsistenciasDadas.DelEstudiante |

## 9. Fallas y reportes

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `POST /v1/clases/{id}/reportes-docente` | El docente reporta una falla de su clase en curso; crea la sesión si falta | docente | ocasional | E | ReportesProfesorDatos.Guardar |
| `GET /v1/sesiones/{id}/reportes-docente` | Fallas que reportó el docente en la sesión, con su estado | docente, responsable, administrador, master | frecuente (10 s) | L | ReportesProfesorDatos.DeLaSesion |
| `GET /v1/sesiones/{id}/fallas` | Todo lo reportado en la sesión, para «Resolver fallas…» | responsable, administrador †, master | ocasional | L | FallasResueltasDatos.DeLaSesion |
| `PATCH /v1/sesiones/{id}/fallas` | Da por resueltas unas y reabre otras, con nota. Una transacción, historial por cada cambio | administrador †, master | ocasional | E | FallasResueltasDatos.Guardar |

## 10. Cuentas

Una colección por tipo (`/v1/estudiantes`, `/v1/docentes`, `/v1/responsables`, `/v1/administradores`) con las mismas subrutas; en el servidor, un controlador común como hoy `UsuariosDatos`. No conviene un solo `/v1/{tipo}`: cuerpos, permisos y anonimización cambian por tipo.

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `POST /v1/estudiantes` · `docentes` · `responsables` | Alta, con lo propio de cada tipo en la misma transacción (carrera y semestre; código y color del docente). Sin contraseña es cuenta del SIIA. 409 con el campo que choca | administrador, master | ocasional | E | UsuariosDatos.Crear (+GuardarExtras de Alumnos y Profesores) |
| `PUT /v1/{estudiantes\|docentes\|responsables}/{id}` | Edita y, si se pide, pone contraseña nueva; anula los códigos de recuperación. No edita una cuenta anonimizada | administrador, master | ocasional | E | UsuariosDatos.Actualizar |
| `PUT /v1/{docentes\|responsables}/{id}/contrasena` | Restablece la contraseña y anula los códigos de recuperación | administrador, master | ocasional | E | UsuariosDatos.RestablecerContrasena |
| `DELETE /v1/{estudiantes\|docentes\|responsables}/{id}` | Da de baja. Para docentes, `terminarClases=true` termina sus clases vigentes con historial | administrador, master | ocasional | E | UsuariosDatos.DarDeBaja, ProfesoresDatos.DarDeBaja |
| `POST /v1/{estudiantes\|docentes\|responsables}/{id}/reactivacion` | Reactiva la cuenta, salvo si está anonimizada | administrador, master | ocasional | E | UsuariosDatos.Reactivar |
| `GET /v1/{estudiantes\|docentes}/{id}/anonimizacion` | Comprueba, sin cambiar nada, si se puede anonimizar | administrador, master | ocasional | L | UsuariosDatos.ComprobarAnonimizar |
| `POST /v1/{estudiantes\|docentes}/{id}/anonimizacion` | Anonimiza (derechos ARCO, irreversible): cinco tablas e historial en una transacción. Pide volver a autenticarse | administrador, master | ocasional | E | UsuariosDatos.Anonimizar |
| `GET /v1/estudiantes` | Lista con carrera, grupo, semestre, correo, estado, cuentas de bitácoras y la suspensión vigente que ve la sesión | responsable, administrador, master | al abrir | L | AlumnosDatos.Listar |
| `GET /v1/estudiantes/{id}` | Un estudiante | responsable, administrador, master | ocasional | L | AlumnosDatos.Obtener |
| `GET /v1/estudiantes/{id}/bitacoras` | Su historial de bitácoras | responsable, administrador, master | al abrir | L | AlumnosDatos.Bitacoras |
| `GET /v1/docentes` | Lista con código (solo si la sesión puede verlo), color, estado, clases, laboratorios y sesiones. Con `activos=true&incluir={id}`, la lista corta para los combos | responsable, administrador, master | al abrir | L | ProfesoresDatos.Listar, HorariosDatos.ObtenerProfesores |
| `GET /v1/docentes/{id}` | Un docente (hoy FichaDocente lee la lista entera) | responsable, administrador, master | ocasional | L | ProfesoresDatos.Listar |
| `GET /v1/docentes/{id}/exportacion` | Sus datos para derechos ARCO | administrador, master (no en el kiosco) | ocasional | L | ProfesoresDatos.DatosParaExportar |
| `GET /v1/docentes/codigos-libres` | Propone un código libre de 5 caracteres para un docente, sin guardar | administrador, master | ocasional | L | ProfesoresDatos.ProponerCodigo |
| `GET /v1/responsables` | Lista, con avisos de si se pueden dar de alta y entrar | administrador, master | al abrir | L | EncargadosDatos.Listar |
| `GET /v1/administradores/{id}` | Datos de un administrador para editarlo | master | ocasional | L | GruposDatos.LeerAdministrador |
| `POST /v1/administradores` | Alta de un administrador ya dentro de su grupo, en una sola transacción (hoy son dos pasos y puede quedar sin grupo) | master | ocasional | E | AdministradoresDatos.Crear + GruposDatos.PonerCuentaNueva |
| `PUT /v1/administradores/{id}` | Edita usuario, nombre y contraseña, con historial | master | ocasional | E | AdministradoresDatos.Actualizar (UsuariosDatos) |
| `GET /v1/cuentas/actual` | La cuenta de la sesión: id, número, nombre, correo, tipo y alcance (grupo, laboratorios, master); carrera y semestre si es estudiante | cualquiera | al abrir | L | MiPerfilDatos.Leer, Consultas.NombreDeUsuario, IdDeUsuario, ObtenerIdPorMatricula, MostrarNombreProfesor; AlcanceDeSesion.Cargar |
| `PUT /v1/cuentas/actual` | «Mi perfil»: nombre, correo y contraseña nueva (pide la actual para correo o contraseña) | cualquiera (también el responsable) | ocasional | E | MiPerfilDatos.Guardar |

## 11. Suspensiones

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/estudiantes/{id}/suspensiones` | Todas sus suspensiones, para exportar sus datos | administrador, master | ocasional | L | SuspensionesDatos.DelEstudiante |
| `POST /v1/estudiantes/{id}/suspensiones` | Suspende de 1 a 365 días, con razón. La de un administrador vale en su grupo; la del master, en toda la escuela. Historial sin la razón | administrador, master | ocasional | E | SuspensionesDatos.Suspender |
| `DELETE /v1/estudiantes/{id}/suspensiones/vigente` | Quita la vigente (el administrador, solo las de su grupo) | administrador, master | ocasional | E | SuspensionesDatos.Quitar |

## 12. Personalización de clases

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/docentes/{id}/personalizacion` | Sus clases con color, nombre corto y SHA1 de la imagen (sin los bytes) | cualquiera (el docente, las suyas; el estudiante, las de su agenda) | frecuente (30 a 60 s) | L | PersonalizacionClasesDatos.Leer |
| `GET /v1/docentes/{id}/personalizacion/imagenes/{sha1}` | La imagen (PNG o JPEG ≤ 60 KB), con caché permanente | docente, estudiante | ocasional | L | PersonalizacionClasesDatos.Imagenes |
| `PUT /v1/docentes/{id}/personalizacion/materias/{idMateria}` | Guarda color, nombre corto e imagen para un grupo o la materia | docente (solo él) | ocasional | E | PersonalizacionClasesDatos.Guardar |

## 13. Laboratorios

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/laboratorios` | Lista (id, nombre, activo, modo). Filtros: `nombre` (el equipo busca el suyo), `activo`, `conteos` (franjas, sesiones, última sesión, equipos de 30 días) | equipo (`nombre`); administrador, master, responsable (por grupo); docente (los deshabilitados) | al abrir | L | LaboratoriosDatos.Listar, HorariosDatos.ObtenerLaboratoriosActivos, LaboratoriosDeshabilitadosHoy; LaboratorioEquipo.Resolver; ActualizacionesDatos.LaboratoriosHabilitados |
| `POST /v1/laboratorios` | Alta; si la sesión trabaja en un grupo, nace en ese grupo. Historial | administrador, master | ocasional | E | LaboratoriosDatos.Crear |
| `PATCH /v1/laboratorios/{id}` | Renombra, con historial | administrador †, master | ocasional | E | LaboratoriosDatos.Renombrar |
| `PATCH /v1/laboratorios` | Habilita y deshabilita varios, todo o nada (conserva el horario y abre o cierra el periodo). Historial | administrador †, master | ocasional | E | LaboratoriosDatos.CambiarHabilitados, Reactivar |
| `DELETE /v1/laboratorios/{id}` | Lo borra si nunca se usó; si tiene historia y no tiene clases vigentes, lo deshabilita (409 si las tiene) | administrador †, master | ocasional | E | LaboratoriosDatos.Borrar, Desactivar |
| `GET /v1/laboratorios/formas-de-entrar` | Modo de cada laboratorio, forma general y «los docentes no ven los códigos» | cualquiera | al abrir | L | HorariosDatos.LeerModos, ModosDeAcceso.LeerAjustes |
| `PUT /v1/laboratorios/formas-de-entrar` | Cambia modos y, si se pide, la forma general y quién ve los códigos. Historial | administrador † (sus laboratorios); master (forma general y casilla) | ocasional | E | LaboratoriosDatos.CambiarModos |
| `GET /v1/laboratorios/indicadores` | Por laboratorio: ciclo vigente, bitácoras del ciclo, docentes y enlazados con el SIIA | master | frecuente (5 min) | L | GruposDatos.LeerIndicadores |
| `GET /v1/laboratorios/{id}/codigos-generados` | Código de cada clase en la semana (de la sesión o generado) | administrador †, master; responsable con la casilla | al abrir | L | HorariosDatos.CodigosGeneradosDe |

## 14. Grupos de laboratorios y masters

Los grupos escolares (`/v1/grupos`, tabla `grupos`) no son los grupos de laboratorios (`/v1/grupos-laboratorios`).

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/grupos-laboratorios` | Todo el mapa: grupos, laboratorios, cuentas con su grupo, quién es master y si manda la lista | master | frecuente (panel del master, 30 s) | L | GruposDatos.Leer |
| `POST /v1/grupos-laboratorios` | Crea un grupo vacío (nombre único, ≤ 80). Historial | master | ocasional | E | GruposDatos.CrearGrupo |
| `PATCH /v1/grupos-laboratorios/{id}` | Renombra. Historial | master | ocasional | E | GruposDatos.RenombrarGrupo |
| `DELETE /v1/grupos-laboratorios/{id}` | Lo borra si no tiene cuentas ni plantilla en preparación o por empezar. Historial | master | ocasional | E | GruposDatos.BorrarGrupo |
| `PUT` · `DELETE /v1/grupos-laboratorios/{id}/laboratorios/{idLab}` | Mete o mueve un laboratorio al grupo, o lo deja sin grupo. Historial | master | ocasional | E | GruposDatos.PonerLaboratorio |
| `PUT` · `DELETE /v1/grupos-laboratorios/{id}/cuentas/{idUsuario}` | Mete a un administrador o responsable en el grupo (sale de la lista de masters, sin dejar la escuela sin master), o lo deja sin grupo. Historial | master | ocasional | E | GruposDatos.PonerCuenta |
| `PUT /v1/masters` | Fija quiénes son master: al menos uno, nadie se quita a sí mismo, los elegidos salen de su grupo. Historial | master | ocasional | E | GruposDatos.GuardarMasters |
| `POST /v1/masters/fijar` | La primera vez guarda la lista con los masters de ese momento (mejor al arrancar el servicio) | master | una sola vez | E | GruposDatos.FijarListaDeMasters |

## 15. Horario

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/clases` | Clases (docente, grupo, materia, código, vigencia, activa) con sesiones. Filtros: `activa`, `profesor`, `delGrupo` | administrador, master, responsable (por grupo); docente (las suyas) | al abrir; frecuente (docente, 30 s) | L | HorariosDatos.ObtenerClases, ObtenerClasesDeProfesor |
| `POST /v1/clases` | Crea la clase (código por docente si aplica); rechaza el cruce de la terna. Historial | administrador †, master | ocasional | E | HorariosDatos.CrearClase |
| `PUT /v1/clases/{id}` | Edita; con historia no cambia la terna. Pasa los datos a las sesiones vacías de hoy en adelante. Historial | administrador †, master | ocasional | E | HorariosDatos.ActualizarClase |
| `PATCH /v1/clases/{id}` | `activa` (solo sin sesiones) o `terminaEl`. Historial | administrador †, master | ocasional | E | HorariosDatos.CambiarEstadoClase, TerminarClase |
| `GET /v1/clases/codigo-libre` | Si un código de clase está libre; sin código, propone uno | administrador, master | ocasional | L | HorariosDatos.CodigoDisponible, ProponerCodigo |
| `GET /v1/docentes/{id}/codigo` | Código único del docente (null si no tiene) | administrador, master | ocasional | L | HorariosDatos.CodigoDelProfesor |
| `GET /v1/franjas` | Franjas con su clase y vigencia. Filtros: laboratorio, clase, profesor, de hoy en adelante. Los choques con otros laboratorios, mejor calcularlos en el servidor | administrador †, master, responsable; docente (las suyas) | al abrir; frecuente (docente, 30 s) | L | HorariosDatos.ObtenerTodasLasFranjas, ObtenerFranjasDeClase, ObtenerFranjasDeProfesor |
| `GET /v1/franjas/{id}/historia` | Si tiene historia y el primer día en que se puede cambiar | administrador †, master | al abrir | L | HorariosDatos.HistoriaDeFranja |
| `GET /v1/franjas/plan-de-reemplazo` | Simula poner horas encima de otras: qué se recortaría y qué lo impide | administrador †, master | ocasional | L | HorariosDatos.PlanDeReemplazo |
| `POST /v1/franjas` | Crea la franja y valida choques; con `reemplazar` recorta otras y deja horas por asignar. Historial | administrador †, master | ocasional | E | HorariosDatos.CrearFranja, PonerClaseReemplazando |
| `PUT /v1/franjas/{id}` | Cambia clase, laboratorio, día u horas; con historia termina la vieja y crea otra (devuelve id nuevo). Historial | administrador †, master | ocasional | E | HorariosDatos.ActualizarFranja, CambiarFranjaDesde, CambiarFranjaReemplazando |
| `DELETE /v1/franjas/{id}` | La borra (sin historia) o la termina desde una fecha; con `porAsignar` deja sus horas por asignar. Historial | administrador †, master | ocasional | E | HorariosDatos.BorrarFranja, QuitarFranjaDesde |
| `GET /v1/excepciones` | Cancelaciones y sesiones extra del rango, con bitácoras y asistencias dadas. Filtrar por docente en el servidor | administrador †, master, responsable; docente | al abrir | L | HorariosDatos.ObtenerExcepciones |
| `POST /v1/cancelaciones` | Cancela una franja un día. Historial | administrador †, master | ocasional | E | HorariosDatos.CancelarFranja |
| `GET /v1/cancelaciones/{id}/restos` | Lo que le quedó a la clase de un recorte | administrador †, master | ocasional | L | HorariosDatos.RestosDeCancelacion |
| `DELETE /v1/cancelaciones/{id}` | Quita la cancelación y sus restos (no si tienen registros). Historial | administrador †, master | ocasional | E | HorariosDatos.QuitarCancelacion |
| `POST /v1/sesiones-extra` | Sesión extra en horas libres. Historial | administrador †, master | ocasional | E | HorariosDatos.CrearExtra |
| `GET /v1/sesiones-extra/{id}/cancelaciones` | Las cancelaciones que provocó esa sesión extra | administrador †, master | ocasional | L | HorariosDatos.CancelacionesBajoExtra |
| `DELETE /v1/sesiones-extra/{id}` | La quita (no si tiene registros) y, si se pide, devuelve las clases que canceló. Historial | administrador †, master | ocasional | E | HorariosDatos.QuitarExtra |
| `POST /v1/laboratorios/{id}/excepciones` | Sobre un tramo cancela y recorta lo que se cruza y, si se pide, pone una sesión extra. Todo o nada | administrador †, master | ocasional | E | HorariosDatos.AplicarExcepcion |
| `POST /v1/cancelaciones/lotes` | «No tomar en cuenta»: cancela en lote las clases en rojo. Un renglón de historial | administrador †, master | ocasional | E | HorariosDatos.NoTomarEnCuenta |
| `GET /v1/cancelaciones/lotes` | Lotes de «no tomar en cuenta» vigentes (≤ 300) | administrador †, master | al abrir | L | HorariosDatos.LeerLotesSinContar |
| `DELETE /v1/cancelaciones/lotes/{lote}` | «Volver a contar». Historial (el lote necesita un id) | administrador †, master | ocasional | E | HorariosDatos.VolverAContar |
| `GET /v1/horas-por-asignar` | Horas que les faltan a clases activas | administrador †, master | al abrir | L | HorariosDatos.LeerHorasPorAsignar |
| `PATCH /v1/horas-por-asignar/{id}` | «Ya no hace falta». Historial | administrador †, master | ocasional | E | HorariosDatos.YaNoHaceFalta |

## 16. Agenda y faltas

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/agenda` | Agenda efectiva del día (franjas, canceladas, extras). Con `conteos`: sesión, bitácoras, fallas, sin internet, asistencias dadas, código, modos y colores | administrador, master, responsable (por grupo) | frecuente (panel, 30 s) | L | HorariosDatos.PanoramaDelDia, AgendaDelDia |
| `GET /v1/calendario` | Faltas: cada clase de cada día (≤ 400 días) con su sesión, bitácoras y estado, y los periodos deshabilitados | administrador, master, responsable (por grupo) | al abrir | L | HorariosDatos.LeerCalendario |
| `GET /v1/docentes/{id}/agenda` | Panel del docente: hoy, el día anterior y el siguiente con clases, conteos, su código, horario semanal, reportes y personalización. Hoy lee toda la escuela para quedarse con lo suyo | docente (el suyo) | frecuente (30 s) | L | HorariosDatos.PanoramaDeProfesor |
| `POST /v1/sesiones` | Abre la sesión de hoy de una clase con su código, o devuelve la abierta. Con `mias=hoy`, todas las del docente que ya tocan (mejor como tarea del servidor) | administrador †, master; docente | ocasional; frecuente (docente, 30 s) | E | HorariosDatos.AbrirSesion, AbrirClasesDeHoy |

## 17. Catálogos

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/carreras` | Carreras | cualquiera; equipo | al abrir | L | CatalogosDatos.Carreras |
| `GET /v1/semestres` | Semestres | cualquiera; equipo | al abrir | L | CatalogosDatos.Semestres |
| `GET /v1/grupos` | Grupos escolares con su carrera | administrador, master | al abrir | L | HorariosDatos.GruposConCarrera |
| `POST /v1/grupos` | Crea un grupo escolar en una carrera (nombre único por carrera) | administrador, master | ocasional | E | CatalogosDatos.CrearGrupo |
| `GET /v1/materias` | Materias con su carrera | administrador, master | al abrir | L | HorariosDatos.MateriasConCarrera |
| `GET /v1/docentes/colores` | Orden y colores de los docentes | cualquiera | al abrir | L | HorariosDatos.DatosDeColores |

## 18. Próximo ciclo

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/ciclos` | Lo que muestra la pestaña al entrar: en preparación, aplicada por empezar, guardadas y aplicadas, `hoy` del servidor, clases de hoy y su fin más común | administrador (su grupo); responsable (sin la de preparación) | al abrir | L | CicloPreliminarDatos.LeerSituacion, ContarClasesDelDia, FinMasComunDeHoy |
| `GET /v1/ciclos/{id}` | Una plantilla completa: clases, franjas, docentes, «Falta asignar» | administrador; responsable (no el borrador) | al abrir y tras cada cambio | L | CicloPreliminarDatos.Leer |
| `GET /v1/ciclos/nombres-libres` | Propone el primer nombre libre | administrador | ocasional | L | CicloPreliminarDatos.NombreLibre |
| `POST /v1/ciclos` | Crea el horario en preparación: desde un día, desde otra plantilla, en blanco o desde Excel (`fuente=excel`, en un solo paso). `reemplazar` descarta el que había | administrador | ocasional | E | CicloPreliminarDatos.Preparar, GuardarDia (+CargarDesdeExcel) |
| `POST /v1/ciclos/{id}/guardado` | Guarda el horario en preparación encima de la guardada de la que viene, o como nueva | administrador | ocasional | E | CicloPreliminarDatos.GuardarEn, GuardarComo |
| `PATCH /v1/ciclos/{id}` | Cambia el nombre y las fechas propuestas | administrador | ocasional | E | CicloPreliminarDatos.Renombrar, GuardarFechas |
| `DELETE /v1/ciclos/{id}` | Borra una guardada o descarta el borrador (409 con una aplicada) | administrador | ocasional | E | CicloPreliminarDatos.Borrar, Descartar |
| `POST /v1/ciclos/{id}/clases` | Agrega una clase y quita lo que se encima | administrador | ocasional | E | CicloPreliminarDatos.AgregarClase |
| `PUT /v1/ciclos/{id}/clases/{idClase}` | Reemplaza docente, grupo, materia y franjas de una clase | administrador | ocasional | E | CicloPreliminarDatos.CambiarClase |
| `DELETE /v1/ciclos/{id}/clases` | Quita varias clases de una vez (`ids=`) | administrador | ocasional | E | CicloPreliminarDatos.QuitarClases |
| `POST /v1/ciclos/{id}/clases/{idClase}/franjas` | Le agrega horas a una clase | administrador | ocasional | E | CicloPreliminarDatos.PonerHoras |
| `PUT /v1/ciclos/{id}/franjas/{idFranja}` | Mueve una franja | administrador | ocasional | E | CicloPreliminarDatos.CambiarFranja |
| `DELETE /v1/ciclos/{id}/franjas/{idFranja}` | Quita una franja; con `porAsignar`, sus horas quedan en «Falta asignar» | administrador | ocasional | E | CicloPreliminarDatos.QuitarHoras, QuitarFranja |
| `DELETE /v1/ciclos/{id}/por-asignar/{idPorAsignar}` | «Ya no hace falta» | administrador | ocasional | E | CicloPreliminarDatos.YaNoHaceFalta |
| `GET /v1/ciclos/{id}/revision` | «Antes de aplicar»: lo que se recorta, choques, docentes sin código, lo de otros grupos. Es la lectura más pesada | administrador | al abrir y con cada cambio de fecha | L | CicloPreliminarDatos.LeerParaAplicar, LeerParaAplicarAhora |
| `POST /v1/ciclos/{id}/aplicacion` | Aplica el horario con fechas o «Ahora mismo». Repite la revisión dentro de la transacción; 409 o 422 si algo bloquea | administrador | ocasional | E | CicloPreliminarDatos.Aplicar, AplicarAhora |
| `GET /v1/ciclos/{id}/aplicacion` | De una aplicada que no ha empezado: qué recortó, qué creó y si se puede deshacer | administrador | al abrir | L | CicloPreliminarDatos.LeerAplicada |
| `DELETE /v1/ciclos/{id}/aplicacion` | Deshace una aplicada que no ha empezado | administrador | ocasional | E | CicloPreliminarDatos.Deshacer |
| `GET /v1/catalogos-de-horario` | Docentes (también de baja), grupos, materias, laboratorios del grupo y ternas vigentes, para la plantilla de Excel | administrador | ocasional | L | CicloPreliminarDatos.LeerCatalogosDeHorario |
| `POST /v1/ciclos/{id}/excel` | Reemplaza en el borrador lo de los laboratorios del Excel, todo o nada. Opción: subir el .xlsx y validar en el servidor (`soloRevisar`) | administrador | ocasional | E | CicloPreliminarDatos.CargarDesdeExcel |

**No exponer en la v1** (hoy sin botón): `GET` y `POST /v1/horario-actual/baja` (CicloPreliminarDatos.LeerParaDarDeBaja, DarDeBajaElHorarioActual).

## 19. Estadísticas, alertas e historial

| Endpoint | Qué hace | Quién | Frec. | L/E | Viene de |
|---|---|---|---|---|---|
| `GET /v1/estadisticas` | Todo el periodo de una vez y ya calculado (7 pestañas, opciones de periodo y filtros). Caché de 10 min en el servidor por alcance y día; `actualizar=true` equivale a F5 | administrador (sus laboratorios), master (toda la escuela), responsable | al abrir y al cambiar el periodo | L | EstadisticasDatos.Leer (+Resolver, Calcular, OpcionesDePeriodo en el servidor) |
| `GET /v1/alertas` | Alertas de 1, 7 o 30 días: clases sin bitácoras, en curso sin registro, fallas, cambios de horario de otros y docentes por enlazar | administrador (su grupo), master, responsable | frecuente (120 s por panel) | L | AlertasDatos.Leer, LeerVistas; HistorialCambios.DeHorario; EnlacesSiia.ParaAlertas |
| `PUT /v1/alertas/vistas` | Hasta qué hora vio las alertas quien tiene la sesión | administrador, master, responsable | ocasional | E | AlertasDatos.GuardarVistas |
| `GET /v1/historial-cambios` | Los cambios del rango (≤ 3000), del más reciente al más viejo; dentro de un grupo, solo los suyos | administrador, master, responsable | al abrir | L | HistorialCambios.Leer |

---

## Lo que no pasa a la API

- **Código muerto: 41 métodos que no usa nadie**, 32 de ellos en `Consultas.cs` (catálogos, Mi perfil, PDF y bitácora antiguos). No se migran.
- **Unos 330 métodos que no tocan la base**: formatos, textos y cálculos en memoria. Siguen en DigLab, salvo los cálculos de estadísticas, que pasan al servidor dentro de `GET /v1/estadisticas`.
- **Auxiliares de otras operaciones**, como `HistorialCambios.Anotar`, `TramoLibreEn` o `ObtenerOCrearSesionLibre`. Van por dentro, en la transacción de cada endpoint.
- **Las comprobaciones de `Esquema.*`** (unas 20 distintas, más de 200 llamadas). Pasan a ser cosa del servidor: si falta una migración, el endpoint responde 501 o 503 con el mensaje.
- **Lo que se queda en el equipo**: la copia sin conexión (`horario_local.xml`), la cola de bitácoras, `memorias_emergencia.txt` y `admin_emergencia.txt`, el estado de la actualización, el laboratorio y el número de máquina. La API solo los alimenta.

## Casos especiales para el diseño

1. **Permisos en el servidor.** Hoy muchos límites solo los pone la pantalla (marcados con †), y algunos no existen:
   - Un docente puede leer la asistencia de cualquier clase.
   - Un administrador puede resolver fallas o corregir bitácoras de otro grupo.
   - El responsable «solo lee» porque usa otra cuenta de MySQL.

   En la API todo eso se comprueba con el token, y quien hace el cambio sale del token, nunca del cuerpo.
2. **El grupo viaja en cada petición.** «El master entró a un grupo» hoy solo existe en la memoria de la computadora (`AlcanceDeSesion.EntrarAlGrupo`). Hace falta un parámetro o una cabecera (por ejemplo `X-DigLab-Grupo`), validado contra `configuracion.cuentas_master`.
3. **Datos delicados que dejan de salir de la base.** Hoy cada kiosco puede leer las contraseñas cifradas, el secreto de los códigos (`codigos_secreto`), la clave del correo de recuperación y todas las matrículas. Con la API:
   - `ajustes/publicos` usa una lista blanca.
   - La recuperación por correo pasa por la API.
   - El código del docente se oculta en el servidor según quién pregunta.
4. **Un solo latido por equipo.** Hoy cada kiosco hace 4 o 5 llamadas por minuto: latido, órdenes, ajustes públicos, la clase de ahora y la copia local. Juntarlas en una, con `ETag` o 304, es lo que quita los picos de conexiones medidos (59 de DigLab con unos 50 equipos).
5. **Caché en el servidor para las lecturas pesadas:**
   - La agenda del día: cada panel de administración la pide cada 30 s.
   - El panel del docente: hoy lee toda la escuela.
   - Las alertas: cada 120 s por panel.
   - La Bitácora de la clase: 3 lecturas cada 10 s.
   - Las estadísticas: hasta 400 días.

   Unos segundos o minutos de caché por grupo y fecha, compartida entre todos, alivian mucho la base.
6. **Operaciones de varios pasos, en uno solo.** Registrar un administrador, crear un ciclo desde Excel, poner clase o aplicar una excepción bloque por bloque pueden quedar a medias hoy. En la API cada una es un endpoint con su transacción, o un lote con un resultado por elemento.
7. **El inicio de sesión guarda estado.** Entre el paso 1 y el NIP, el servidor guarda el tempToken del SIIA con un id que caduca. El alta del estudiante del SIIA tiene que resolver el choque cuando dos equipos crean la misma cuenta a la vez (error 1062).
8. **La cola sin conexión necesita idempotencia.** Cada bitácora lleva su GUID. La respuesta va por bitácora, y hay que distinguir «culpa de la bitácora» (4xx: se aparta tras 5 intentos) de «red o servidor» (5xx: se reintenta).
9. **El instalador.** Se sube en trozos y se arma un archivo en el servidor, que los equipos bajan con `Range` y `ETag` en lugar de leer los MEDIUMBLOB de la base cada vez. En IIS hay que subir `maxRequestLength` y `maxAllowedContentLength`.
10. **Errores en español, listos para mostrar.** Hoy muchos métodos devuelven «null = hecho, texto = por qué no» o lanzan `ErrorDeDatos`. En la API:
    - 409 o 422 con `{ motivo, campo }`.
    - 403 para lo que no está permitido.
    - 503 cuando la base no responde o está llena.
11. **Endpoints que no encajan del todo en REST.** Son simulaciones o acciones raras, y quedan como GET o POST de acción:
    - el PUT de una franja que devuelve un id nuevo;
    - el DELETE que en realidad termina la franja;
    - `plan-de-reemplazo`;
    - la revisión antes de aplicar;
    - el lote de «no tomar en cuenta», que no tiene id;
    - `AbrirClasesDeHoy`, que escribe en cada refresco.

## Pendiente

- **La API va con DigLab 1.5** (decisión del usuario, 01/12/2026: «aún no sé cómo quedará»). Hasta entonces sigue en desarrollo aquí: no se le entrega al asesor ni se instala en el servidor. DigLab 1.4.3 no usa la API.

- **Etapa 1 programada (API 0.2.0, el 01/12/2026).** Es lo que un equipo hace sin sesión, en 6 endpoints:
  - Lo de cada minuto queda en dos llamadas en lugar de 4 o 5:
    - `POST /v1/equipos/{nombre}/latido`, del vigilante.
    - `GET /v1/equipos/{nombre}/situacion`, del kiosco, con `ETag` y 304.

    Las dos devuelven la misma `SituacionDelEquipo`, que junta lo que aquí arriba estaba separado: órdenes, kiosco, versión vigente, clase de ahora y ajustes públicos.
  - La copia sin conexión, el acceso de emergencia (huellas y comprobación) y la descarga del instalador, servido como archivo con `Range` en lugar de los trozos de la base.

  **Probado en IIS Express contra `teschi_otru`, solo leyendo:**
  - situación: 200, 304, 404, y 50 kioscos a la vez en 86 ms;
  - copia local: 200 (68 KB), 304, 404;
  - emergencia: 200, 304;
  - acceso de emergencia: 401 a un número que no existe;
  - instalador 1.4.2: completo, con el SHA-256 correcto; desde la mitad, 206; versión que no existe, 404.

  **0.2.1 (01/12/2026):** la orden de suspender de DigLab 1.4.3 (`ordenes.suspender`, solo sin apagar ni reiniciar) y el estado `suspendido`.

  **Probado completo, también lo que escribe, en la base local** (`herramientas\probar_etapa1_local.ps1`, 55 de 55 con 0.2.1, el 01/12/2026):
  - el latido guarda y reescribe el estado del equipo;
  - apagar, reiniciar y suspender solo llegan a los equipos encendidos antes de la orden, y suspender solo sin las otras dos;
  - quitar el kiosco o retirar la versión cambia el ETag;
  - las suspensiones de toda la escuela y de un grupo salen de la copia;
  - el acceso de emergencia funciona con PBKDF2 y con MD5, y rechaza a un estudiante y a un administrador dado de baja; la contraseña no queda en el registro;
  - el instalador se arma desde los trozos;
  - 100 latidos a la vez abrieron como mucho 21 conexiones.
- **Para cuando la administración del horario pase a la API:** desde DigLab 1.4.3, «Poner clase», «Cambiar horas», «Cambio de un día» y «Mover solo ese día» (arrastrar una clase o jalar su ▼) quitan, con aviso, lo de la misma clase, persona docente o grupo en otro laboratorio, en lugar de no dejar. Sus endpoints tienen que ofrecer lo mismo: una vista previa con lo que se quitaría (aquí y en otros laboratorios) y luego aplicarlo todo o nada (HorariosDatos.PlanDeReemplazo, CrucesEnOtrosLaboratorios, OcupadoEseDia, MoverUnDia).
- **DigLab 1.5** usa la etapa 1: el vigilante y el kiosco llaman a la API en lugar de a la base, y la base queda de respaldo si la API no responde.
- Que el asesor diga qué IP o redes de la escuela acepta la API: la de internet (`148.230.236.x`) y, si los equipos llegan por dentro, la red interna.
- Decidir si **Ajustes** queda solo para el master.
