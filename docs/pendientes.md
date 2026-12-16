# Pendientes por aplicar en DigLab

Lo que el Capítulo III (segunda versión, 2026-10-12) pide y DigLab todavía no hace, o hace solo en parte. Salió de comparar cada requerimiento con el código de la rama rediseno-y-instalador. Entre paréntesis, los requerimientos del capítulo de los que viene cada punto.

**Estado al 2026-10-23 (sin commit, rama rediseno-y-instalador).** Entre el 2026-10-14 y el 16 se aplicaron tres tandas de mejoras de uso y de estos pendientes, y el 2026-10-21/22, el apartado de Estadísticas (punto 1, primera versión) y «Dar asistencia» en Mis grupos (punto 1b, db/22), cada parte implementada, revisada y corregida por separado. Están **hechos** los puntos 1 (v1), 1b, 3, 4 (cumplido como está, por decisión del usuario), 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 29, 30 y 33 (cada uno dice cómo quedó), y **en parte** el 2, el 5, el 27 y el 28 (cada uno dice lo que falta). El 2026-10-24 se añadió el 1c (guardar y aplicar horarios): la pestaña Aplicación está hecha. Las migraciones nuevas db/15 a db/23 solo están aplicadas en las bases locales de pruebas. Al final, lo que quedó de la auditoría de uso.

## Lo que pidieron el usuario y los interesados

### 1. Apartado de Estadísticas (asistencias «entró X de N veces», reportes, por periodo) (RF140, RF141, RF142)

**Hecho (v1, 2026-10-22):** el panel de la administración tiene una sexta tarjeta, «Estadísticas» («Asistencias y reportes de fallas por periodo.»), a la derecha de Horarios; la persona responsable del laboratorio tiene la misma. Abre la ventana Estadísticas (DigLab/VentanaEstadisticas.cs), maximizada:

- **Filtros:** periodo, arriba a la derecha, en este orden (2026-10-31, pedido del usuario: «de tal fecha a tal fecha, hasta el momento, de todo el semestre» y «ver reportes de ciclos pasados»):
  - «Este ciclo (desde el dd/mm/aaaa)», que empieza el día en que empezó la clase vigente más antigua; si el ciclo se aplicó con una plantilla de Horarios > Aplicación, con su nombre: «Este ciclo: 2027-1 (desde el dd/mm/aaaa)». Sale solo si hoy vale alguna clase.
  - Un renglón por cada ciclo que ya terminó, del más reciente al más viejo: «Ciclo septiembre 2026-febrero 2027», o con el nombre que se le puso al aplicarlo («Ciclo 2027-1»; el que propone Aplicación, «Abril-septiembre 2026», se lee «Ciclo abril-septiembre 2026»); si dos se llaman igual, «(desde el dd/mm/aaaa)». Se calcula como ciclo: solo sus clases y «Derecho a evaluación (80 %)». Entre ciclos, «Este ciclo» no sale y se ve el último que terminó, con su aviso.
  - «Este mes», «Esta semana» y «Últimos 30 días».
  - «Elegir fechas...»: cualquier día hasta hoy, con 400 días como mucho entre los dos, y la casilla «Hasta hoy (avanza solo cada día)»; el combo dice «Del 01/10/2026 al 15/10/2026» o «Del 01/10/2026 a hoy».

  Y laboratorio, docente (con su color) y grupo, en cada pestaña. Lo elegido se recuerda mientras DigLab siga abierto (también un ciclo pasado y «Hasta hoy»). El reporte para auditoría y el CSV dicen el nombre del periodo y sus fechas; con un ciclo pasado, que es un cálculo de hoy y no un cierre congelado. Un periodo de más de 400 días (un ciclo muy largo o un «Del … a hoy» que crece con DigLab abierto) se cuenta desde su último día − 399: la línea de abajo, la ayuda, el PDF y el CSV dicen «sus últimos 400 días» en vez de «completo», y con unas fechas las clases y los docentes se eligen con los días que cuentan. Con un laboratorio elegido, el PDF dice que el 80 % es el de esos días (no el derecho a evaluación) y cuántas clases son de los filtros. Si el fin de «Este ciclo» ya pasó porque alguna clase se alargó, dice «la mayoría de sus clases terminaron el …» y hasta cuándo sigue la que queda.
- **Cinco cifras**, que al pulsarlas llevan a su pestaña ya ordenada: asistencia de los estudiantes (con cuántos quedan bajo el 80 %); **clases que se dieron**, «X de N», que es lo que pidió el usuario («la cantidad de veces que los maestros asisten a X de X clases»): una clase se dio si alguien registró su bitácora o si su docente dio la asistencia a quien no pudo registrar (punto 1b), N son las que ya pasaron y contaban (las canceladas no cuentan) y «sin registro» va en rojo (puede ser que no se dio o que nadie registró); bitácoras registradas; fallas reportadas (hardware, software y red, y con db/15 también las de los docentes); y equipos avisados sin internet (db/10).
- **Seis pestañas:**
  - Estudiantes: entró X de N con su barra, asistencia, faltas y bajo el 80 %. Al elegir a un estudiante, «Sus clases» y «Ver sus bitácoras».
  - Clases: se dieron, sin registro, clases con bitácoras y la asistencia del grupo. Al elegir una, su lista de estudiantes.
  - Grupos.
  - Docentes (abajo).
  - Laboratorios: con «Todos los laboratorios» arriba y desde cuándo registra cada uno con DigLab.
  - Equipos: fallas por equipo, en cuántas sesiones falló, avisos sin internet y el último reporte; en naranja, los que tienen reportes en dos días o más.

  Cada una se ordena por columna y tiene su buscador, salvo Laboratorios.
- **Docentes es solo la asistencia de los docentes**, sin datos de estudiantes (decisión del usuario, 2026-10-22). Columnas: docente, materias, se dieron X de N, sin registro (en rojo), canceladas, asistencias que dio (db/22) y sus reportes (db/15). Se ordena por «Sin registro». Al elegir a un docente, debajo (o al lado, en pantallas anchas) salen sus clases **día por día**, de la más reciente a la más vieja: fecha, materia, grupo, horario, laboratorio y «¿Se dio?». Esta última dice «Sí (16 bitácoras)», «Sí (2 asistencias dadas, sin bitácoras)» (en ámbar), «Sin registro», «Cancelada», «Aún no pasa» o «No cuenta», con el porqué en la ayuda. Doble clic en una clase abre su bitácora si tiene sesión.
- **Cuadra con lo demás:** la asistencia es la de Mis grupos (las mismas listas y la misma regla, leídas de una vez para todas las clases con AsistenciaDatos.LeerClasesEnLote y LeerElRestoEnLote) y las clases son las de Faltas (HorariosDatos.LeerCalendario, con sus correcciones). Así, las cifras coinciden con Mis grupos, Faltas, Alertas y Bitácoras. Para el Capítulo III: RF141 cuenta, como Mis grupos, los días de clase en que alguien registró su bitácora o recibió una asistencia dada (esa es la N), no las clases del horario.
- **«Guardar en Excel (CSV)...»** guarda la pestaña que se ve, con un membrete con el periodo y los filtros. En Clases va una fila por clase y estudiante; en Docentes, al final, sus clases día por día. **Sin PDF** (decisión del usuario, 2026-10-21: «basta con verlas»). La persona responsable del laboratorio la ve en solo consulta y **solo guarda Laboratorios, Grupos y Equipos**, que no llevan datos personales (confirmado por el usuario el 2026-10-22). En las otras tres pestañas el botón queda apagado y explica por qué. En el kiosco no hay CSV ni se copia de las tablas.
- **Lectura:** lee en segundo plano, una lectura a la vez, y guarda lo leído 10 minutos para la misma cuenta y el mismo día. F5 o «Actualizar» vuelve a leer. Sin conexión se sigue viendo lo leído, con su hora.
- **Lo demás:** no necesita migración; sin la 10, la 15 o la 22 faltan sus columnas. Los datos los calcula DigLab/conexion/EstadisticasDatos.cs y las cifras y las barras de las tablas están en DigLab/PiezasEstadisticas.cs. El docente no ve estadísticas (decisión del usuario, 2026-10-21) y no hay marca «ya se revisó» por equipo (el usuario dijo que no).

**Lo que falta** (lo que la especificación dejó para después):

- **PDF del periodo** con el membrete del TESCHI (RNF67), cuando se sepa qué entregarle a la jefatura: las cinco cifras y la pestaña elegida, en el visor de PDF.
- **Enlaces:**
  - «Ver en Faltas» desde Docentes y Laboratorios;
  - «Ver la lista por día» desde Clases (la hoja de Mis grupos en solo lectura);
  - «Ver sus estadísticas» desde un estudiante;
  - doble clic en un equipo para abrir Bitácoras filtrada por ese equipo. Para eso hay que ampliar GestionBitacorasAdministrador.Filtrar con el equipo: hoy solo recibe el día, el laboratorio y «solo con fallas».
- **Por día y por semana:** el mes con colores y barras semana a semana.
- **Asistencias dadas:** la pestaña «Asistencias dadas», con cada una (fecha, docente, estudiante, motivo y equipo).
- **Docente:** si lo pide, una línea «Clases con bitácoras 9 de 10» en el tablero de Mis grupos, no otra ventana.
- **Ciclos:**
  - hecho (2026-10-31): los ciclos pasados se deducen de las fechas de las clases (EstadisticasDatos.ArmarCiclos); de los aplicados en Horarios > Aplicación (db/16 y db/23) solo se toma el nombre, si la cuenta puede leerlo;
  - un ciclo pasado se vuelve a calcular cada vez, con los datos de hoy; para que sirva como documento oficial hay que congelarlo con el cierre de ciclo (plan E, con las asistencias dadas aparte de las bitácoras);
  - ponerles nombre a los ciclos desde DigLab (hoy, el de sus meses o el de la plantilla aplicada);
  - Mis grupos, Bitácoras y Faltas por ciclo;
  - la nota de los laboratorios que empezaron a registrar con DigLab a mitad del periodo.
- **Inscritos que nunca registraron:** solo se pueden saber con las listas de Control Escolar.
- **Fallas del sistema anterior:** sus áreas guardadas como número. Corregirlo en Consultas, para todas las pantallas a la vez, solo con el visto bueno del usuario.
- **Índice:** uno de (laboratorio, fecha) en codigos_accesos, si con los 4 laboratorios llenos la lectura pasa de unos 5 s (es una migración).
- **Pruebas en la escuela:** probarla con la base remota y un semestre lleno.
- **Pantallas chicas:** al 125 % en una pantalla de 1366×768, Docentes enseña dos o tres filas por tabla y algunas tablas llevan barra horizontal.

### 1b. Dar asistencia en «Mis grupos» a quien no pudo registrar su bitácora (pedido del usuario, 2026-10-22)

**Hecho (2026-10-22, con db/22_asistencia_dada.sql):** el usuario lo pidió «por si una compu no sirve el internet». En Mis grupos, **solo mientras dura la clase** (con el reloj del servidor: ni antes, ni en la pausa entre dos bloques, ni después), el docente le da la asistencia a quien está en el salón y no pudo registrar su bitácora:

- **Desde la lista:** en la casilla P de hoy, «Darle la asistencia...».
- **Si aún no está en la lista:** con «Dar asistencia a alguien que no está en la lista...», por matrícula exacta. Nunca se busca por nombre ni se enseña el correo. Quien entra así a la lista queda con falta en las clases anteriores.
- **Qué pide:** el motivo (su equipo no tenía internet, su equipo no funcionaba, no había un equipo libre u otro motivo, que exige un detalle), el equipo (de la lista del laboratorio, o «No lo sé») y un detalle opcional de hasta 200 caracteres.
- **Cómo se deshace:** la casilla queda en una A verde. Mientras dure la clase, «Quitarle la asistencia que le diste: no está en el salón» la anula; no la borra, y se puede volver a dar.
- **A quién no:** a quien ya registró su bitácora no le hace falta, porque ya tiene su A. A quien se le quitó la asistencia, se le devuelve con «Devolverle la asistencia».
- **En el kiosco:** pide la contraseña del docente antes de cualquier cambio de la lista (dar, anular, quitar y devolver) y no la vuelve a pedir en 2 minutos. Tres contraseñas equivocadas cierran la sesión.
- **Quién no puede:** la persona responsable del laboratorio (solo consulta). La administración no da asistencias en esta versión.

Sin la 22 no se ofrece y todo se ve como antes.

- **Cómo cuenta:**
  - Es asistencia de ese día en todas partes: Asist., %, derecho al 80 %, el tablero y la ficha del docente, y Estadísticas.
  - Hace contar ese día para toda la lista.
  - Si después llega su bitácora (cola sin conexión), cuenta una sola vez.
  - Nunca es bitácora: no cuenta en Bitácoras, fallas, equipos ni «clases con bitácoras».
  - Una anulada no cuenta.
  - El CSV de Mis grupos la pone como «A», igual que la registrada, y al final añade el bloque «Asistencias que dio el docente sin bitácora» (fecha, matrícula, nombre, hora, motivo y equipo). «Copiar la lista» lleva solo la cuadrícula.
- **Constancia:**
  - Cada una guarda la clase, el día, el estudiante, la sesión, el docente, la hora del servidor, el motivo, el equipo, el detalle y desde qué equipo se dio. Al anularla queda cuándo y quién lo hizo.
  - Ningún equipo la puede borrar: digbit_equipo no tiene DELETE y sus claves son RESTRICT.
  - Se ve en:
    - la Bitácora de la clase («Su docente dio 2 asistencias sin bitácora», con a quién, a qué hora y por qué en la ayuda) y su PDF (en una tabla aparte, porque no son bitácoras);
    - el detalle de Bitácoras y de Mis bitácoras;
    - el historial del estudiante (también las anuladas, en gris) y la exportación de sus datos;
    - la exportación de los datos del docente (cuántas dio en cada sesión).
  - Anonimizar a un estudiante vacía el detalle que escribió el docente; la fila se queda.
- **Administración:**
  - En Faltas, una clase que ya pasó sin bitácoras pero con asistencias dadas sale en **ámbar** («Sin bitácoras: 2 asistencias dadas»): se dio. No da la alerta «Nadie registró bitácora» ni ofrece «Marcar como no dada».
  - Alertas, «Los laboratorios ahora» y el horario de tres días del docente también lo dicen.
  - Horarios no deja cambiar, quitar ni recortar lo que ya tiene asistencias dadas, igual que con las bitácoras (docs/fase6-horarios.md).
- **Estudiante:**
  - Cuando su equipo no llega al servidor, el aviso le dice que se acerque a su docente: «Si vienes a una clase, avísale ahora a tu docente para que te dé la asistencia.»
  - Sale en la pantalla «Sin conexión» y en el inicio de sesión del kiosco, y al validar el código sin copia del horario.
  - En el kiosco sale también en las demás pantallas de arranque que dejan el equipo inservible: sin connections.config (o dañado), cuenta de la base rechazada, sin laboratorio asignado o no dado de alta, y cuando no se pudo comprobar el laboratorio del equipo (decisión del usuario, 2026-10-22).
  - Sale también cuando su bitácora se quedó guardada en el equipo, porque su docente aún no la ve: en «Listo» (con el botón «Entendido (15)»), con equipo propio y en el globo al abrir el escritorio.
  - En el uso libre no sale.

**Lo que falta:**

- **Aplicar db/22 en sql.teschi.edu.mx:** solo cuando el usuario lo pida, con root y **después de actualizar DigLab en todos los equipos** (laboratorios, docentes y administración). Un DigLab anterior no la lee y vería falta donde el docente dio la asistencia.
  - Hoy solo está en las bases locales de pruebas.
  - deploy/migrar_bd.ps1 la aplica junto con las demás y no se puede saltar.
  - Mientras no esté, los avisos al estudiante piden y no prometen: el docente puede anotarla a mano.
- **Después (no en esta versión):**
  - dar la asistencia a varios a la vez;
  - que la administración corrija días pasados, con historial. Cubriría un laboratorio entero sin internet, cuando el equipo del docente tampoco llega al servidor;
  - reportar la falla de red del equipo desde el mismo diálogo (db/15);
  - que el cierre de ciclo congele también las asistencias dadas, aparte de las bitácoras.

### 1c. Guardar y aplicar horarios: «Configuraciones» y «Aplicación» en Horarios (pedido del usuario, 2026-10-24)

El usuario pidió guardar el horario (cada docente con sus clases y sus horas en cada laboratorio), tener varios guardados, cargar uno de un ciclo anterior y un apartado aparte para aplicarlo, con sus fechas de inicio y de término. Va con db/16 y db/23_horarios_guardados.sql. Cómo funciona: docs/fase6-horarios.md (cambio del 2026-10-24).

**Hecho, la pestaña «Aplicación» (2026-10-24, sin commit):**

- **Qué pide:** el primer y el último día del horario nuevo, el último día del de ahora (por omisión, la víspera; si antes hay vacaciones, el último día de clases) y el nombre con que queda en el registro.
- **Antes de aplicar:** se revisa en segundo plano. En rojo, lo que no deja aplicar, y en ámbar, lo que solo avisa (entre otras cosas, si la casilla de Ajustes «Los cambios de horario aplican desde una fecha» está apagada y dónde se enciende).
- **El botón de aplicar** («Aplicar ahora mismo...» o «Aplicar desde el ...»; 2026-11-05: con tarjetas para elegir cuándo empieza y línea de tiempo, `LineaDeFechasHorario`): pide la contraseña de la administración y lo hace en una transacción.
  - Crea las clases con el código de su docente y sus franjas sin fecha propia.
  - Termina en el último día las de ahora que siguen después.
  - No borra ni desactiva nada y deja un solo renglón en el historial, que llega como alerta a las demás cuentas.
  - Si se marca, antes guarda el horario de ahora «como quedó».
- **Deshacer la aplicación...:** mientras no empiece y sus clases no tengan sesiones.
- **Los equipos:** no se actualizan. Un DigLab anterior a la 20 no ve las clases nuevas antes de su primer día.
- **La persona responsable del laboratorio:** ve lo aplicado, sin aplicar ni deshacer.
- **Pruebas:** deploy/probar_aplicar.ps1, en la base local (MySQL 8) y en MariaDB 5.5. Deja la base como estaba.

**Hecho, «No tomar en cuenta» en Faltas (2026-10-25, sin commit, sin migración):** tras un cambio de horario, las clases sin bitácoras de unas fechas (un laboratorio o todos) dejan de contar en lote, canceladas con un motivo en una transacción y con un solo renglón en el historial; «Volver a contar...» lo deshace quitando solo esas cancelaciones. Solo la administración. Las sesiones extra en rojo no entran (se quitan una por una). Cómo funciona: docs/fase6-horarios.md (cambio del 2026-10-25).

**Lo que falta:**

- **Aplicar a mitad del ciclo conservando las clases que siguen igual.** Hoy cada una queda partida en dos, con su asistencia por separado. Depende de la pregunta al usuario: si a veces cambia todo el horario a mitad del ciclo o solo algunas clases (eso ya se hace «desde una fecha»).
- **Estadísticas:** que «Este ciclo» salga de los horarios aplicados.
- **Plan A-E del 13/10:** un respaldo de la base al aplicar (D) y el cierre de ciclo oficial congelado (E).
- **Lo que quedó del punto 11 de octubre:**
  - que el diálogo de una clase proponga como fin la víspera de la aplicada por empezar;
  - que cambiar una clase revise sus franjas con el docente y las fechas nuevas;
  - que las cuentas de Docentes cuenten solo las clases vigentes hoy.
- **Códigos:** si a alguien sin código se le da uno al aplicar, se le queda aunque se deshaga. Como siempre que se le da código, también se pone en sus clases de antes, si tuviera.
- **En la escuela:** db/23 solo está en las bases locales de pruebas. La aplica root con deploy/migrar_bd.ps1 cuando el usuario lo pida.

### 1d. Ficha del docente: «Ver todo lo suyo» en Docentes (pedido del usuario, 2026-10-31)

**Hecha (2026-10-31, sin commit; especificación del juez en la memoria ficha-docente):** el usuario pidió «aparte de sus configuraciones, quiero ver todo lo relacionado a él: estadísticas, lista de alumnos con sus asistencias, asistencias de él, faltas, gráficas, etc.» y decidió que **solo enseña**: cancelar un día o «No tomar en cuenta» siguen en Horarios > Faltas.

- **Cómo se abre:** en Docentes, el botón «Ver todo lo suyo...» (arriba, a la izquierda de «Registrar docente»; para la responsable, solo en la esquina), con cualquier docente elegido, también de baja o anonimizado. La responsable la abre también con doble clic. Una ventana por docente, maximizada (DigLab/FichaDocente.cs); se cierra con el panel.
- **Arriba:** su nombre con su color, su número de empleado, su cuenta, su enlace con el SIIA (db/24) y sus clases vigentes (sin correo ni código); el periodo, **la misma pieza que Estadísticas** (DigLab/SelectorDePeriodo.cs: ciclos pasados, «Elegir fechas» con «Hasta hoy»), recordado aparte para todas las fichas; «Ver su horario...», «Ver sus bitácoras...» y, si el periodo llega a hoy y tiene horas pendientes (db/25), «Falta asignar: 2 h...» (solo la lista). Debajo, **las cinco cifras calculadas igual que en Estadísticas con Docente = él** (arriba, Estadísticas enseña siempre las de todo el TESCHI: no cambian con ese filtro; su ayuda lo dice). La de bitácoras no cuenta el uso libre (no tiene docente).
- **Seis pestañas:**
  - Resumen: «Para revisar» (sin registro, grupos bajo el 80 %, falta asignar, equipos que fallaron en dos días o más, lo que reportó, lo que dio, canceladas, las que no cuentan y su cuenta), cada renglón con «Ver ›» a su evidencia, y la gráfica de sus clases por semana.
  - Sus clases y faltas: el mes de Faltas con sus clases y sus clases día por día, con «Mostrar» (todas, sin registro, canceladas, se dieron, aún no / no cuentan); un clic en una semana deja la tabla en esa semana; doble clic, su bitácora; clic derecho, «Ver esa semana en su horario».
  - Sus grupos: sus clases y la lista de cada una con la asistencia de cada estudiante; «Ver la lista día por día...» abre la hoja y el tablero de Mis grupos **solo para ver** y en tercera persona (DigLab/VentanaListaDeClase.cs; HojaAsistencia y TableroAsistencia tienen EnTerceraPersona).
  - Gráficas: las cuatro secciones de Estadísticas, ya de él.
  - Fallas: lo que reportó desde su panel (db/15) y los equipos con fallas en sus clases.
  - Asistencias que dio (solo con db/22).
- **Abajo:** «Reporte del docente (PDF)...» (pregunta si lleva la lista de cada grupo, sin marcar; sin ella no lleva ningún nombre ni matrícula de estudiante), «Ver en Estadísticas» (Estadísticas con él, el periodo que se ve y la misma lectura de la ficha, para que sus cifras y sus CSV cuadren; mientras la ficha lee, espera; ahí cada pestaña se guarda en Excel), «Actualizar» (F5) y «Cerrar».
- **Datos:** un solo cálculo de Estadísticas con el docente fijo (EstadisticasDatos.Resolver con docenteFijo; DigLab/conexion/FichaDocenteDatos.cs nunca acepta cifras de toda la escuela). Lee en segundo plano y casi siempre de la lectura guardada de Estadísticas. ResultadoEstadisticas lleva ahora ReportesDocentes y AsistenciasDadas, llenadas donde se cuentan.
- **Solo consulta y kiosco:** la responsable la ve entera (con digbit_consulta); el PDF, copiar y guardar la lista salen apagados con su motivo, y la hoja tampoco se copia con Ctrl+A y Ctrl+C. En kiosco no hay PDF ni archivos, no se copia de las tablas y al cerrar se vacía lo que DigLab dejó en el portapapeles. Nunca enseña códigos.
- **Pruebas:** deploy/probar_ficha_docente.ps1 (solo lee; T1 a T12 de la especificación).
- Cubre «Ver la lista por día» (la ventana sirve también para Estadísticas > Clases, aún sin enlazar) y la lista de cada asistencia dada (por docente) de los pendientes del punto 1.
- **Falta (opcional):** «Ver sus bitácoras...» abre Bitácoras buscando su nombre y su número; abrirla por su id en modo administración toca GestionBitacorasAdministrador.cs (hoy el modo por id es «Mis bitácoras» del docente).

### 1e. Dar de baja el horario actual (pedido del usuario, 2026-11-04)

**El botón se quitó el 2026-11-12** («si se borra la plantilla en uso se borran todos los horarios; no quiero eso si está en uso, y solo se borra si se va a sustituir por otra»): dejaba todos los laboratorios sin clases. El horario en uso solo se quita al aplicar otro con «Ahora mismo». `CicloPreliminarDatos.DarDeBajaElHorarioActual` sigue en el código (lo usan las pruebas), sin ningún botón que lo llame. Borrar una plantilla nunca tocó las clases reales: solo se borran las guardadas.

**Hecha (sin migración; se explica en el README, «Próximo ciclo»):** «si trato de subir una plantilla nueva, no me deja». Con «Ahora mismo» no se recortaba lo que empezó ese mismo día. Después el usuario pidió que fuera en el momento de aplicar: «Ahora mismo» ya sustituye también lo de hoy, en un solo paso, y el botón queda para dejar la escuela sin clases sin poner otro horario. Lo que empezó hoy con registros queda sin días propios, y nadie carga una falta por la sustitución (`-` en la lista).

Lo que quedó sin arreglar, porque ya pasaba antes con «Ahora mismo» y es raro o solo se ve en pantalla:

- **Sesión extra en curso al sustituir:** no tiene franja que cancelar, así que quien no registró tiene F, como antes.
- **Uso libre en «Sin códigos»:** con el botón, hasta aplicar otro horario, quien entra queda en uso libre, con el equipo liberado hasta las 23:59, y su bitácora no cuenta en la clase nueva. La solución sería no ofrecer uso libre mientras dure una baja de hoy sin horario nuevo.
- **Bitácora de la cola en otra clase:** con código fijo, una bitácora sin red de una clase vieja puede caer en la sesión de otra clase del mismo docente, a la misma hora y en el mismo laboratorio. La búsqueda de respaldo de `ColaBitacoras.ObtenerOCrearSesion` no compara materia ni grupo; agregarlos tiene que respetar el uso libre, que no tiene ninguno de los dos.
- **Extra con sesión de una clase terminada:** el panel «Los laboratorios ahora» y Faltas la pintan en curso junto a «No se puede usar hoy». Solo es de pantalla; se arregla mirando `Utilizable` en `PanelLaboratoriosAhora` y en `HorariosDatos.EstadoDe`.
- **Cerrar «Ver» durante el deslizamiento:** si se cierra la ventana en esos 260 ms, `Deslizamiento` conserva su instancia en memoria hasta que termina el proceso. No se ve nada ni falla nada.
- **Una clase que termina mucho después que las demás:** si termina más de una semana después y el último día no tiene clases, la copia «como quedó» lleva solo esa. La casilla dice cuántas lleva.
- **Bitácora de la cola de una clase que se quitó:** si un equipo sin red registró en una clase que empezó hoy y se quitó (en el servidor no había nada), al volver la red esa bitácora cuenta en la clase de la misma terna que terminó ayer, le abre ese día y los demás de esa lista tienen F, porque no hay cancelación que lo evite. Es raro: pide sustituir dos veces el mismo día con un equipo sin red en medio.

### 1f. El programa se llama DigLab (pedido del usuario, 2026-11-05)

**Hecho en el código, el instalador, la API y los documentos.** Falta, porque no está en este repositorio y se hace por fuera:

- **Cuentas de MySQL:** siguen siendo `digbit_equipo`, `digbit_admin`, `digbit_consulta` y `digbit_api`. Cambiarlas pide root en el servidor, repetir `db/07` y `db/18` con los nombres nuevos y volver a configurar cada equipo. Hasta entonces, esos nombres casi no se ven: solo en el asistente del instalador antiguo y en los mensajes de permisos para quien administra el servidor.
- **Cuenta de Gmail:** `digbit.teschi@gmail.com` sigue siendo la de la recuperación de contraseña. El nombre que ve quien recibe el correo sí es DigLab (`nombre_remitente` de `api/config.example.php`; una `api/config.php` ya hecha conserva el suyo).
- **Repositorio de GitHub y carpeta del proyecto:** ya hechos. El repositorio se llama `DigLab` en GitHub; la dirección vieja (`DigBit-2.0`), que todavía usa el remoto `origin`, redirige ahí. La carpeta es `A:\Diglab` desde el 26/11/2026 (antes, `A:\Digbit_2.0-Produccion`).
- **Documentos Word del capítulo III:** no están aquí y dicen DigBit.

### 1g. Marcar como resueltas las fallas reportadas (pedido del usuario, 2026-11-06)

**Hecho en el código, falta en la escuela:** hay que aplicar `db/26_fallas_resueltas.sql` allí; hasta entonces todo sigue como antes y no sale «Resolver fallas...». Crea una tabla nueva y no toca ninguna otra. Solo hace falta el DigLab nuevo en el equipo de la administración; para que un docente con `digbit_equipo` vea lo resuelto, el permiso lo da root (la propia 26).

- **El PDF no dice quién la resolvió,** solo cuándo y qué se hizo; quién queda en el historial de cambios.

### 1h. Suspender el acceso de un estudiante (pedido del usuario, 2026-11-06)

**Hecho en el código, falta en la escuela:** hay que aplicar `db/27_suspensiones.sql` allí **con root** (da el permiso de lectura a `digbit_equipo`, sin el cual un suspendido entra igual en los laboratorios) y actualizar DigLab en los equipos: una versión anterior no mira las suspensiones. Hasta entonces todo sigue como antes y no sale «Suspender acceso...».

En Estudiantes, «Suspender acceso...»: días desde ese momento y la razón, que la persona ve al intentar entrar; al vencer el plazo vuelve a entrar sola, y «Quitar suspensión...» la termina antes.

- **Quien ya está dentro** sigue en esa sesión hasta que salga: la suspensión se mira al iniciar sesión.
- **Sin servidor** no está en la copia local del equipo, como los dados de baja, y por eso no entra; el equipo se entera la siguiente vez que refresca su copia. Una suspensión puesta después del último refresco no llega a un equipo sin conexión.
- **Las faltas no cambian:** si no viene a clase le cuenta la falta, y su docente le puede dar asistencia. No hay ningún aviso al docente.
- **La razón no va al historial ni a la copia local:** va al archivo de sus datos personales y se vacía al anonimizar la cuenta. El historial sí guarda la matrícula, y nunca se borra (ver el punto siguiente).
- **Por decidir, viene de antes:** el historial no se cambia nunca (db/21) y anonimizar no lo toca, así que el renglón «Cuenta creada con el SIIA» conserva la matrícula y el nombre de una cuenta anonimizada.

### 1i. Memorias de emergencia registradas en la base (pedido del usuario, 2026-11-07)

**Hecho en el código, falta en la escuela:** hay que aplicar `db/28_memorias_emergencia.sql` allí **con root** (da a `digbit_equipo` el permiso de solo leerlas; sin él los equipos no ven la lista), registrar al menos una memoria y actualizar DigLab en los equipos de laboratorio (DigLab, el vigilante y el configurador cambian). Hasta entonces todo sigue como antes: cada equipo acepta la memoria que se le autorizó al instalarlo.

Ya no se autoriza ninguna memoria al instalar («para que se instale rápido y no dependa de 1 memoria»). Se registran en **Laboratorios → Memorias de emergencia...**, con la memoria conectada a la computadora de la administración, un nombre y la contraseña de quien la registra; hasta 20. Cualquiera abre cualquier equipo.

- **Sin servidor** vale la copia `C:\DigLab\memorias_emergencia.txt`, que deja el instalador y renueva el vigilante (como SYSTEM) cada 10 minutos con `DigLab.exe --memorias-emergencia`. Un estudiante no puede escribir en `C:\DigLab`: por eso no la escribe DigLab desde su sesión. Con servidor manda la base: una memoria quitada deja de abrir al momento en los equipos con conexión.
- **Con Deep Freeze** la copia vuelve, al reiniciar, a la del día que se congeló, hasta que el vigilante la renueva (a los 30 s de arrancar, si hay red). Una memoria quitada después de congelar sigue abriendo un equipo que arranque sin red.
- **Mientras no haya ninguna registrada**, un equipo instalado antes acepta la que se le autorizó entonces (`EmergenciaMemoria` en su configuración). En cuanto hay una registrada, esa ya no.
- **Las memorias baratas** cuyo número de serie no distingue a una de otra (vacío, muy corto o un solo carácter repetido) no se dejan registrar.
- El instalador anterior de un solo archivo y `deploy\configurar_equipo.ps1 -AutorizarMemoria` siguen autorizando una sola memoria en el equipo, como antes.

### 1j. Reiniciar el equipo al terminar la clase (pedido del usuario, 2026-11-07)

«Que cuando acabe una clase se reinicie la pc. No por hora, debe ser por clase.» **Hecho en el código, sin migración;** vale en cada equipo al actualizar DigLab y el vigilante.

- La hora de salida ya era el fin de la clase con cuyo código se registró la bitácora (en el uso libre, el inicio de la siguiente clase o el final del día). A esa hora, en lugar de cerrar la sesión de Windows, **se reinicia el equipo**: lo hace el vigilante (`shutdown.exe /r /f /t 0`, como SYSTEM) y DigLab como respaldo (`ExitWindowsEx` con `EWX_REBOOT | EWX_FORCE`). Si Windows no acepta el reinicio, se cierra la sesión, como antes.
- Los programas se cierran sin preguntar (si no, uno con un documento sin guardar pararía el reinicio y se podría cancelar): por eso los avisos de 5 minutos y del último minuto, y el globo de bienvenida, ahora dicen que el equipo se reinicia.
- Quien se va antes («Cerrar mi sesión ahora») solo cierra su sesión; el acceso de emergencia sigue sin hora de salida.
- **Sin probar de verdad:** el reinicio solo se probó simulado (en esta computadora reiniciaría). Falta verlo en la VM o en un equipo del laboratorio.

### 1l. La lista de asistencia en Excel, con formato (pedido del usuario, 2026-11-08)

«El excel generado por los maestros debe ser más... que se vea mejor cuando se descargue.» **Hecho, sin migración.** «Guardar en Excel...» (Mis grupos y la lista de una clase desde la ficha del docente) ya no guarda un CSV sino un libro de Excel (.xlsx) con la cara de la pantalla: encabezado verde, fechas en vertical (hoy en amarillo), faltas en rojo, la naranja, la verde, la P, el % como porcentaje (rojo sin derecho), el derecho a evaluación en verde o rojo, la fila Asistieron, la simbología con sus colores y, en otra pestaña, las asistencias dadas. Congelada bajo los encabezados; al imprimir, horizontal, a una hoja de ancho y con el encabezado en cada página. El CSV sigue en el diálogo. Pasa el validador oficial de Office (Open XML SDK) sin errores; **falta verlo abierto en un Excel activado** (el de la computadora de desarrollo no lo está).

### 1o. La contraseña de la base, cifrada en cada equipo (pedido del usuario, 2026-11-08)

Los equipos de la escuela se conectan con `teschi_otru`, que puede todo en la base, y el estudiante puede abrir `C:\DigLab\connections.config` tras su bitácora (DigLab corre con su sesión y tiene que leerlo). El usuario pidió «ocultar» los archivos; ocultar no sirve (es una casilla de Windows), así que **se cifra**: DigLab-Setup.exe escribe la conexión cifrada para ese equipo (DPAPI de la máquina, `CadenaCifrada.cs`), al actualizar cifra la que esté en claro, y DigLab la descifra al conectarse (una en claro sigue funcionando). La cuenta de Windows no cambia. **Detiene al curioso, no a quien sabe programar**: lo que protege de verdad es el punto 20 (`digbit_equipo`), que pide root. Si un equipo se reimagina desde otro y su conexión «no se puede descifrar», se vuelve a instalar. Probado: 14 comprobaciones con el DigLab.exe y el configurador de verdad en una carpeta de pruebas; falta la VM.

### 1p. Cargar el horario desde un Excel en cuadrícula (pedido del usuario, 2026-11-12)

«Que los horarios se puedan aplicar por Excel... cuadrícula, ya solo arrastra o alguna función para que los ponga en la cuadrícula y los suba a la plantilla en preparación. Todo esto en base a los maestros, clases y grupos registrados.» Con algo sin registrar: «avisar y no cargar». **Hecho, sin migración** (README, «Próximo ciclo», «El horario en Excel»):

- En la preparación, «Excel ▾» descarga el horario en cuadrícula (una hoja por laboratorio, «Cómo llenarlo» y «Registrados») y carga uno lleno; también se arrastra el archivo hasta el horario. En el paso 2 vacío, o en «Crear horario nuevo...», «Desde un Excel en cuadrícula» crea el horario con él.
- Lo de cada laboratorio del Excel reemplaza lo que la preparación tiene en ese laboratorio, todo o nada; los demás no cambian. Antes enseña qué cambia, qué clases se quitan y los choques (que no impiden cargar, pero sí aplicar).
- **Lista desplegable en cada casilla** (el usuario, al ver la plantilla: «para llenarlo debe haber una selección de maestro-clase-grupo de los registrados para que no tenga que escribir»): las clases del horario y las vigentes de Horarios, como «Docente · Grupo · Materia». El grupo va antes que la materia porque Excel corta la lista al ancho de la columna y no deja agrandarla ni cambiar su letra (sin macros): las columnas de los días van a 40 («se ve muy reducida»), se leen unos 49 caracteres y, si algo no cabe, es el final de la materia. Con Ctrl + rueda la lista crece con la hoja. Escribir otra se puede, tras un aviso de Excel.
- **El color del docente al elegirla** («cuando se agregue uno de los seleccionados también debe iluminarse del color del maestro»): formato condicional, una regla por docente (sin macros). Las casillas que ya vienen llenas usan la misma regla, así que al borrar una el color se va.
- Entiende la casilla en tres renglones o en uno («Materia / Grupo / Docente», la de la lista o todo seguido), con el docente por su nombre completo, «nombre apellido», su número o con «Ing.» delante, y «Sin docente». Las horas, como «07:00 - 08:00», «7-8», «1:00 pm» o una hora de Excel.
- **Probado** con una copia local de la escuela (69 comprobaciones de datos, cada una de las 72 opciones de la lista leída como su clase y pintada del color de su docente; la plantilla de los 4 laboratorios pasa el validador de Office y se vuelve a leer igual, un Excel como los que guarda Excel, 10 tipos de errores, todo o nada; y 16 de pantalla). **Falta:** verlo abierto en un Excel activado y probarlo con el horario real que arme la escuela.
- **El flujo completo por la pestaña** (18 comprobaciones, escritorio oculto, copia local): un Excel con errores no carga nada, un .xls viejo pide guardarlo como .xlsx, cancelar no cambia nada, cargar reemplaza solo CISCO, soltarlo en el paso 2 vacío crea el horario con él, y al aplicarlo las 68 clases y 147 horarios reales son los del Excel. El usuario cargó uno lleno por él (dos horas nuevas y un choque bien detectado). Los .xlsx quedan fuera de git (`.gitignore`): llevan nombres reales.
- **En 1366 px** el botón «Excel ▾» le quita sitio a la leyenda gris de la fila («Arrastra para elegir cuadros...»), que sigue en la ayuda al pasar el ratón; más angosta, «Excel» pasa a «Más acciones».
- **Un laboratorio cuyo nombre en DigLab tiene una errata** («BASE DE DE DATOS») no se reconoce por «Base de datos»: lo dice con «¿es "BASE DE DE DATOS"?». La plantilla que descarga DigLab ya lleva el nombre exacto.

### 1m. Actualizar los equipos desde la base, sin llevar el instalador en una memoria (idea del usuario, 2026-11-08; hecho el 2026-11-13, versión 1.2.3)

**Hecho y probado en las máquinas virtuales (2026-11-13), sin commit:** con `db/29_actualizaciones.sql`, la administración publica el `DigLab-Setup.exe` nuevo en Laboratorios > «Versión de DigLab...» (pide su contraseña): va a la base en trozos de hasta 512 KB (o la mitad de `max_allowed_packet`), con su huella SHA-256, y solo cuenta cuando está completo. Se puede retirar (deja de ofrecerse y se borran sus trozos). Publicar y retirar quedan en el historial de cambios («Versiones de DigLab»).

- **Equipos de administración y docentes:** al abrir DigLab con servidor, si hay una versión más nueva, sale «Hay una versión nueva de DigLab» (con lo que cambia); «Actualizar ahora» la descarga, comprueba tamaño y huella, corre el instalador con `/SILENT /ABRIRDIGLAB` (Windows pide el permiso de administrador) y DigLab se vuelve a abrir solo. «Más tarde» la ofrece la siguiente vez.
- **Equipos del laboratorio (kiosco):** el vigilante lanza cada 10 minutos (a los 2 de arrancar) `DigLab.exe --buscar-actualizacion` como SYSTEM, que la deja descargada y comprobada en `C:\DigLab\Actualizacion` (los usuarios del equipo solo leen ahí). Cuando nadie usa el equipo (sin sesión liberada y sin explorer.exe en la consola), el vigilante vuelve a comprobar la huella y corre el instalador con `/VERYSILENT`, que reinicia el equipo. Si una versión no queda, no se reintenta antes de 6 horas.
- **Botón en el kiosco** (pedido del usuario): si hay una versión publicada más nueva, el inicio de sesión del kiosco muestra un botón naranja «Actualizar a la X» con un ícono de descarga, encima del de las memorias de emergencia (lo revisa cada minuto). Al pulsarlo pregunta (por omisión «No») y deja el pedido en `%ProgramData%\DigLab\actualizar_ahora.txt`; el vigilante lo ve en menos de 10 segundos, busca, instala y el equipo se reinicia. El botón pasa a «Instalando la X...» y vuelve a su texto si en 10 minutos no ocurrió nada. Crear ese archivo no da nada: solo adelanta la versión que ya publicó la administración.
- **«Actualizar ya un laboratorio...»** (en la misma ventana de versiones, pedido del usuario): la administración elige un laboratorio o «Todos los laboratorios» y lo confirma con su contraseña; queda una orden en `ordenes_equipos` (db/29) que caduca a los 15 minutos. Cada kiosco libre de ese laboratorio la ve en el siguiente minuto, pide la instalación al vigilante y se reinicia; los que están en uso, al quedar libres (dentro de esos 15 minutos; si no, en su revisión normal de cada 10). Queda en el historial («Se mandó actualizar ya»). Probado en la VM: el kiosco pasó de 1.2.6 a 1.2.7 y se reinició 69 segundos después de mandarla.
- **Arreglado de paso:** el instalador nunca ofrecía reiniciar un kiosco al terminar (`NeedRestart` miraba un resultado que Inno aún no tenía); ahora un kiosco siempre lo pide, y en silencio reinicia solo.
- **Queda:** firmar el instalador (punto 24) para comprobar la firma además de la huella; que cada equipo anote en la base qué versión tiene, para verlo desde la administración; las migraciones siguen a mano, antes de publicar. Con Deep Freeze congelado, lo instalado se pierde al reiniciar (el usuario pidió no ocuparse de eso por ahora). `digbit_equipo` solo debe leer las tres tablas (db/29 lo da con root).

### 1n. Apagar los equipos desde el administrador (idea del usuario, 2026-11-08; hecho el 2026-11-13, versión 1.3.0)

**Hecho, sin commit (2026-11-13):** Laboratorios > «Apagar equipos...» elige un laboratorio o «Todos los laboratorios» y pide la contraseña; deja una orden `apagar` en `ordenes_equipos` (db/29, sin migración nueva) que caduca a los 10 minutos y queda en el historial («Se mandó apagar los equipos»). El vigilante de cada equipo del laboratorio lanza cada minuto `DigLab.exe --revisar-ordenes` (OrdenesEquiposDatos) y, si hay una orden para su laboratorio **mandada después de encenderse**, apaga con `shutdown /s /f` y el aviso de Windows: 2 minutos si alguien usa el equipo, 15 segundos si está libre; cada orden se cumple una vez (HKLM\SOFTWARE\DigLab\OrdenCumplida). Probado en la base local: con la orden responde «APAGAR n» (código 20); una orden de antes de encender o de otro laboratorio, «Sin ordenes». **Falta** probar el apagado de verdad en la VM del laboratorio (el vigilante nuevo llega con el instalador). Los equipos con DigLab anterior a 1.3 no la cumplen.

Lo que se pensó antes y queda para después: reiniciar en vez de apagar, solo los equipos libres, cancelar durante la cuenta atrás y que cada equipo anote que la recibió («18 de 20; faltan PC-07 y PC-12»).

- **La orden caduca** (unos 10 minutos): un equipo apagado no la recibe y, sin caducidad, se apagaría al encenderlo al día siguiente.
- **Solo la administración la escribe:** `digbit_equipo` solo la lee (si no, un estudiante apagaría el laboratorio).
- Solo los equipos del laboratorio (los que tienen vigilante). Deep Freeze no estorba.
- Opciones: solo los que no se usan, reiniciar en vez de apagar, cancelar durante la cuenta atrás.
- **Encender no se puede así:** hace falta Wake-on-LAN (BIOS y red), o la consola de Deep Freeze Enterprise.
- Usa la tabla de «Actualizar ya» (`ordenes_equipos`) con `tipo = 'apagar'`.

### 1o. DigLab 1.3.0: lo que pidió el usuario el 2026-11-13 (sin commit)

- **Bitácoras:** una sesión ya no sale en verde si su docente tiene la falla resuelta pero un estudiante avisó equipos sin internet y eso sigue pendiente (la columna Fallas cuenta ahora también esos avisos sin resolver; Consultas.CondicionReportePendiente).
- **Estudiantes:** sin «Restablecer contraseña»; «Editar estudiante» sin «Contraseña nueva», «Repítela» ni el correo para recuperarla, también sin el SIIA (DigLab solo consulta el SIIA). El correo que ya tuviera se conserva.
- **Inicio de sesión:** sin «Crear cuenta» (el botón queda solo como «Volver» del paso del NIP); los textos de Ajustes y avisos ya no la mencionan.
- **Suspender acceso:** vence al empezar el día en que termina (CURDATE() + días), no a la hora en que se puso; los textos dicen «Podrá volver a entrar desde el viernes 20/11/2026». Las de antes se muestran con su hora.
- **Kiosco:** arriba a la derecha, «Con internet» o «Sin internet» (sin red, o el servidor no respondió en la revisión de cada minuto); abajo a la izquierda, «DigLab 1.3.0». En los demás equipos, la versión va al pie de la tarjeta de inicio de sesión.
- **Versión de DigLab...:** al elegir una versión, a la derecha se ven sus cambios en lista y, al final, «Por <autores>» y la fecha; al publicar se escribe un cambio por renglón y los autores (van en las notas, sin migración). El aviso de versión nueva de admin y docentes y el del kiosco los muestran igual.
- **Estadísticas > Equipos:** columna «Por resolver» (fallas, reportes de docentes y avisos que nadie ha dado por resueltos en Bitácoras) y la línea de arriba dice cuántos equipos tienen algo por resolver; también en el CSV.
- **Instaladores (2026-11-13):** `A:\DigLab-Setup.exe` 1.3.0.0 para la escuela (sql.teschi.edu.mx; el 1.2.0.0 de antes quedó como `A:\DigLab-Setup-1.2.0.0.exe`; `instalador/DigLab-Setup.exe` del repositorio sigue en 1.2.0.0 hasta el commit) y `A:\VB traspaso\DigLab-Setup-VM-1.3.0.exe` para las VM (10.0.2.2:13306), los dos sin secretos dentro. En la escuela, aplicar db/29 antes de llevar la 1.3: sin ella no hay versiones ni órdenes, y el vigilante pregunta por órdenes cada 10 minutos en lugar de cada minuto.
- **Notas de una versión publicada desde una anterior a la 1.3** (una sola línea): los cambios se separan con «;» y «Autores: ...» puede ir al final de esa misma línea.

### 1q. DigLab 1.3.5: ver los equipos, quitar el kiosco y descargas que insisten (pedido del usuario, 2026-11-16; db/30)

- **Mantenimiento (Laboratorios: doble clic en uno o el botón «Mantenimiento...»; 2026-11-16, a pedido: «todo lo que tenga que ver con manipulación de computadoras»):** reúne lo que antes eran cuatro botones («Apagar equipos...», «Versión de DigLab...», «Memorias de emergencia...» y «Sus equipos...»). Arriba, ◀ laboratorio ▶ (o ← →) para pasar de uno a otro sin cerrarla. Abajo, en dos renglones: «Este laboratorio» (Actualizar ya, Apagar sus equipos...) y «Todos los laboratorios» (Versión de DigLab..., Memorias de emergencia..., Apagar todos...). La lista de Laboratorios tiene la columna «Encendidos» («9 de 12») y en Estado dice «Sin kiosco» en naranja. Antes, el doble clic cambiaba el nombre (sigue en su botón). En la ventana, cada equipo del laboratorio elegido con lo que dejó su vigilante en `equipos_estado`: encendido (lo dejó hace menos de 200 s) o apagado, visto hace cuánto, su versión (en naranja si es anterior a la vigente), qué hace (libre, en uso hasta las HH:mm, escritorio sin kiosco, acceso de emergencia, apagándose), cómo va su actualización y la última orden que cumplió. Se lee sola cada 20 s. Desde ahí, para ese laboratorio y con la contraseña: quitar o volver a poner el kiosco, «Actualizar ya» y apagar. La persona responsable solo mira. Solo aparecen los equipos con 1.3.5 o más nueva.
- **El estado lo deja el vigilante** en la misma conexión con que ya revisaba las órdenes cada minuto (`DigLab.exe --revisar-ordenes --estado ... --en-uso ... --cumplida ...`): no agrega conexiones. La revisión se reparte con 0 a 20 s al azar para que los equipos no lleguen todos a la vez, y ahora también atiende «Actualizar ya» (sin depender de la pantalla de inicio de sesión).
- **Quitar el kiosco** (`laboratorios_kiosco`): en la base y no en Windows, porque con Deep Freeze un cambio en el equipo se pierde al reiniciar. Los kioscos libres de ese laboratorio abren el escritorio sin bitácora en el siguiente minuto (y al encender, directamente); quien registró la suya sigue igual. Al volver a ponerlo, el vigilante reinicia con 2 minutos de aviso los que tienen el escritorio abierto por eso (`%ProgramData%\DigLab\escritorio_libre.txt`, que también marca el acceso de emergencia). Sin servidor, el kiosco se queda (lo seguro). Queda en el historial («Se quitó el kiosco», «Se volvió a poner el kiosco»).
- **Descargas que insisten:** la descarga sigue desde el último trozo bajado (`.parcial` y `.parcial.txt` con huella, trozos y bytes), reintenta cada trozo 3 veces con otra conexión, y si falla el vigilante vuelve a buscar a los 2 minutos (antes, 10). Una instalación que no quedó se reintenta a los 30 minutos (antes, 6 horas), y tras 3 intentos, a las 6 horas. El avance («Descargando la 1.3.5: 45 %») va a `C:\DigLab\estado_actualizacion.txt` (solo SYSTEM escribe ahí), lo ve la administración en Mantenimiento y el botón naranja del kiosco dice «Descargando 45 %». Probado en la copia local: una descarga cortada en el trozo 13 de 23 siguió desde ahí y la huella coincidió.
- **Instalaciones que no se cancelan (visto en la VM el 2026-11-16):** el vigilante 1.3.0 bajó la 1.3.5 y lanzó el Setup, pero este se canceló con «DeleteFile falló; código 5» en `C:\DigLab\DigLab.exe`: «preparar» cierra la sesión del kiosco, Windows vuelve a entrar solo con la cuenta del laboratorio y DigLab se abre otra vez antes de copiarlo. El Setup deshizo todo, el equipo siguió en 1.3.0 y el vigilante quedó DETENIDO (sin actualizaciones ni órdenes hasta reiniciar). Además, al reiniciar, Windows esperó 45 s al vigilante (error 7009) y no lo volvió a intentar. Corregido en el Setup y el configurador de la 1.3.5: los archivos en uso se reemplazan al reiniciar (`restartreplace`) en vez de cancelar; si la instalación se cancela después de «preparar», el Setup vuelve a arrancar el vigilante (`DeinitializeSetup`); y el servicio se crea con inicio retrasado (`delayed-auto`) y con reintentos también cuando se detiene con error (`failureflag`). Lo corrige el Setup nuevo, así que sirve ya en la primera actualización desde 1.3.0 o 1.3.4. El vigilante 1.3.0 no reintenta la misma versión en 6 horas: para no esperar, «Actualizar ya» o el botón naranja del kiosco. Al actualizar encima, el configurador también le pone al servicio que ya existe el inicio retrasado y los reintentos (`AjustarArranque`). Comprobado en la VM con una 1.3.5.1 de prueba: «AUTO_START (DELAYED)», reintentos a los 5, 30 y 60 s también con errores de no bloqueo, y en dos reinicios el vigilante arrancó 2 min 20 s después de Windows, sin errores 7000/7009. La prueba completa de la 1.3.5 en la VM pasó: «Actualizar ya» desde 1.3.0 (unos 3 min), quitar el kiosco (escritorio en unos 20 s), volver a ponerlo (aviso y reinicio al kiosco) y apagar (unos 20 s, con la orden cumplida en la base).
- **Conexiones:** cada conexión de DigLab pide `wait_timeout = 600`: una conexión abandonada (un kiosco que se reinicia sin cerrarla) se libera a los 10 minutos y no a las 8 horas. En la escuela el servidor (MariaDB 5.5, `max_connections` 151, `thread_cache_size` 0) ya llegó al tope y lo comparte otro sistema que abre unas 136 conexiones por minuto; subir `thread_cache_size` y el límite le toca a quien lo administra.
- **Copia de pruebas en el servidor de la escuela (2026-11-23, a pedido):** `docs/copia-de-pruebas.md` explica cómo el profe, con root, copia `teschi_otru` a `teschi_pruebas` en el mismo servidor y crea el usuario `teschi_observa`. Ese usuario solo lee la base real y en la copia puede todo, para ensayar migraciones como la db/30 y probar DigLab con datos reales sin tocarlos. Para que DigLab funcione con una base de otro nombre, las dos consultas de `Consultas.cs` que tenían `teschi_otru.` escrito (los datos del usuario y el nombre del profesor) ya usan la base de la conexión.
- **Grupos de laboratorios por administrador:** se platicó y se hizo el 2026-11-23 (ver 1r).

### 1r. Lo que pidió el profe el 2026-11-23 (sin commit)

- **Bitácora mejor presentada (aprobada por el usuario con un ejemplo de datos inventados):**
  - Arriba van cuatro recuadros: cuántos registraron, cuántos sin novedad, fallas por resolver y equipos sin internet.
  - El encabezado de las tablas va en verde y se repite en cada hoja; las rayas son finas, los renglones alternan color y «Sin novedad» sale en gris.
  - Los equipos sin internet van en una tabla en lugar del párrafo.
  - Al pie de cada hoja: el laboratorio, la fecha y «Página X de Y».
  - La nota final separa las fallas de los avisos.
  - Está en `TablaAlumnosPdf.cs`. El pie de página es el de la auditoría, ahora `internal`.
- **Conexiones intermitentes** («no deben de estar sujetas a la base de datos»):
  - Causa: MySql.Data guardaba cada conexión cerrada 3 minutos y los paneles consultan cada 30 a 60 s, así que cada DigLab abierto ocupaba una conexión todo el día.
  - Arreglo: `Conexion.cs` vacía el pool a los 10 s sin usar ninguna.
  - Medido con la base local: antes, 2 conexiones abiertas siempre; ahora, 0, o 1 durante unos segundos tras cada consulta.
- **Suspender en lugar de reiniciar al terminar la clase, por laboratorio:**
  - En la base: columna `al_terminar` de `laboratorios_kiosco` (db/30; se aplica otra vez donde ya estaba).
  - En Mantenimiento: una franja nueva para elegir, que queda en el historial.
  - El vigilante la recibe con las órdenes (`AL_TERMINAR`) y la deja en `C:\DigLab\al_terminar_la_clase.txt` para DigLab.
  - Con «suspender», al terminar la clase se cierra la sesión del estudiante y, a los 45 s, el equipo se suspende con `SetSuspendState`, salvo que alguien registre su bitácora antes.
  - Probado con la base local (migración repetible, `--revisar-ordenes`, la ventana). Falta probar la suspensión real en un equipo; VirtualBox quizá no suspende.
  - Con Deep Freeze, lo que el estudiante guardó se queda hasta reiniciar.
- **SQL Server «modo desarrollador»:** el usuario dice que el servidor lo maneja así. Hoy `sql.teschi.edu.mx` es MariaDB 5.5. Antes de decidir hay que preguntar al profe versión, edición y fecha, y si se pasan los datos.
  - El cambio es grande: 64 archivos con 539 consultas (unas 400 propias de MySQL), las 30 migraciones, la API PHP y los respaldos.
  - La edición Developer no se puede usar en producción; la gratuita para producción es Express.
  - El profe eligió SQL Server 2019. Falta mandarle el esquema en T-SQL y las preguntas: dónde se instala y qué edición, una base vacía con un login dueño, el puerto 1433, si se pasan los datos y para cuándo.
- **Grupos de laboratorios (master → administradores → laboratorios; db/31):** fases 1 y 2 hechas y probadas en la copia local.
  - **Decisiones del usuario:**
    - Varios administradores pueden compartir un grupo, y entre ellos comparten todo. Los otros grupos no los ven.
    - Con estudiantes solo suspenden, y la suspensión vale solo en los laboratorios de su grupo. Con docentes solo los enlazan con el SIIA. Registrar, editar y dar de baja le toca a la administración general.
    - Los responsables también pertenecen a un grupo y solo ven ese.
  - **En la base:** `grupos_laboratorios`, `laboratorios_grupo`, `usuarios_grupo` y la columna `suspensiones.grupos_idgrupos`. El administrador sin grupo es el master.
  - **Ventana «Grupos y administradores»:**
    - El master crea, renombra y borra grupos, marca sus laboratorios y agrega o registra a sus administradores.
    - Al terminar cada cambio sale un mensaje verde. Antes de borrar o de pasar un laboratorio de un grupo a otro, pregunta. Agregar o quitar a alguien pide la contraseña.
  - **Panel del master:**
    - Sin la cuadrícula de laboratorios. Cuatro tarjetas: Grupos y administradores, Docentes, Estudiantes y Estadísticas.
    - Una columna por grupo con sus administradores, laboratorios, computadoras, cuántas están en línea (punto que parpadea), bitácoras del ciclo, docentes enlazados, clases de ahora y alertas. Cada grupo tiene su color.
    - «Entrar al grupo» abre las secciones de siempre, solo con sus laboratorios: una tabla con la clase de ahora (hora, docente, materia y grupo), la cabecera «Grupo «X»» en su color, «Códigos del grupo» y «Alertas del grupo».
    - Al entrar y al volver, la vista se desliza.
  - **Lo filtra `AlcanceDeSesion`:** bitácoras, estadísticas (su caché va por grupo), horarios, alertas, historial, laboratorios y suspensiones.
  - **Animaciones en todo el programa** (`Infraestructura/Animaciones.cs`):
    - Las ventanas y diálogos aparecen con un desvanecido de 160 ms.
    - Las pestañas de Horarios, Estadísticas y la ficha del docente se deslizan, igual que los pasos de Próximo ciclo.
    - No se anima en el kiosco, ni con los efectos de Windows apagados, ni por escritorio remoto.
  - **Fase 3, Próximo ciclo por grupo (hecha y probada en la copia local):**
    - Cada plantilla de horario es de un grupo: columna `ciclos_preliminares.grupo_labs` en db/31. NULL quiere decir «laboratorios sin grupo», y ahí quedan las de antes de los grupos, con el master.
    - Cada grupo tiene sus plantillas, su horario en preparación y sus aplicadas, y no ve los de otro.
    - Al copiar el horario de hoy, una plantilla o un Excel, solo entra lo de sus laboratorios. Al editar, solo se ponen horas en ellos.
    - Al aplicar (con fechas o «Ahora mismo») solo se terminan las clases del grupo. «Deshacer» las devuelve.
    - Las clases de otros grupos cuentan para los choques y para la regla de no repetir la misma clase.
    - **No dejan aplicar (en rojo):**
      - Una clase que se terminaría y también tiene horas en otro grupo. No se puede partir; decisión del usuario: «No aplicar y avisar». Él espera dos grupos, el de siempre y uno prestado sin maestros, así que no debería pasar.
      - Una plantilla con horas en laboratorios que no son del grupo.
    - La pestaña Clases muestra solo las clases del grupo. Para dar una sesión extra se puede elegir cualquier clase, porque un laboratorio prestado recibe clases de otro grupo.
    - Borrar un grupo pasa sus plantillas a «sin grupo». Si tiene un horario en preparación o uno aplicado que no empieza, no se borra.
    - Probado con la base local: el grupo copió solo sus 3 laboratorios y aplicó terminando sus 13 clases (en toda la escuela serían 27). Las clases de los otros grupos quedaron igual, «Deshacer» dejó todo como antes, y salieron los avisos de la clase compartida y de los laboratorios de otro grupo.
  - **Falta:**
    - Aplicar db/31 en la escuela, igual que la db/30. Ahora también agrega la columna a `ciclos_preliminares`.
    - En el editor de una clase de Horario semanal, una clase con horas en dos grupos deja cambiar las del otro. Por ahora no hay clases así.

### 1s. Auditoría y lo que pidió el usuario el 2026-11-23 (sin commit)

Pedido: «las actualizaciones ya no serán desde ADMIN, será desde el master; el master ya puede crear los administradores y establecerlo; audita la aplicación sin agentes; cambios de UX/UI; busca bugs, deslices y fugas». Lo de SQL Server espera indicaciones del usuario.

- **Versiones desde el master:**
  - El problema: con grupos, nadie podía publicar versiones. El renglón «Todos los laboratorios» de Mantenimiento solo salía con `EsMaster`, y el master ya no entra a Laboratorios fuera de un grupo; dentro de uno, `EsMaster` es falso.
  - Ahora el panel del master tiene la tarjeta «Equipos y versiones» (`DialogoEquiposEscuela`): Versión de DigLab, memorias de emergencia y apagar equipos de toda la escuela.
  - Los administradores de un grupo conservan, para sus laboratorios, el kiosco, «Actualizar ya» y apagar.
- **Administradores:** el master ya los crea y los pone en un grupo («Grupos», «Registrar administrador...»). Quitarlo de su grupo lo vuelve administración general. Un administrador de grupo no tiene ninguna forma de crear cuentas.
- **Permisos en la capa de datos** (`Permisos.ExigirMaster` y `Permisos.ExigirLaboratorio`). Antes bastaba con no ser de solo consulta; por ejemplo, `MandarApagar(null)` apagaba toda la escuela.
  - Solo el master: publicar o retirar versiones, mandar actualizar o apagar todos, y las memorias de emergencia.
  - Solo en los laboratorios del grupo: el kiosco, qué pasa al terminar la clase, «Actualizar ya», apagar, cambiar el nombre, borrar, y habilitar o deshabilitar.
- **Fugas corregidas:**
  - El Login nunca detenía su temporizador de versión. Como `AppContexto` abre un Login nuevo en cada cierre de sesión, cada Login viejo quedaba en memoria consultando la base cada minuto.
  - Oculto (con una sesión abierta encima), el Login seguía preguntando por la versión, la orden de actualizar, el kiosco y la clase de ahora. Ahora solo pregunta si se ve.
  - `RJButton`, el botón del inicio de sesión, cambiaba su región en cada repintado: así se volvía a repintar sin parar. Ahora solo la cambia cuando cambia el tamaño. Además se suscribía al padre otra vez cada vez que se creaba su ventana.
  - En la tabla del grupo se creaba una fuente nueva por cada celda en cada repintado.
- **Errores corregidos:**
  - `AlcanceDeSesion` era un conjunto de campos sueltos que se leían desde hilos en segundo plano. Al entrar o salir de un grupo, una lectura podía mezclar dos grupos. Ahora es una sola foto que no cambia y se reemplaza entera.
  - La fecha del PDF de una sesión se convertía a texto y se volvía a leer: dependía de cómo escribe Windows la hora y fallaba con la columna vacía.
  - El botón «Grupos y administradores...» de Laboratorios salía sin db/31, y solo para decir que faltaba.
- **UX/UI:**
  - Cada ventana de la administración dice, junto al título y en la barra de título, de qué grupo es («Grupo «Edificio A»», en el color del grupo).
  - En el panel del master, la tarjeta «Grupos» se llamaba «Grupos y administradores» y no cabía a 1366. La tarjeta «Estudiantes» del master ahora dice que también registra y edita.
  - En un grupo, «Crear horario nuevo» dice «El horario de hoy en «Edificio A»».
  - Panel del docente con «solo responsables ven los códigos»: sin ninguna clase de la que hablar ya no le dice «Pídele el código...», sino «Cuando tengas clase, el código te lo da la persona responsable del laboratorio».
  - Los paneles del docente y del estudiante se revisaron entrando con el SIIA simulado (127.0.0.1:18443, cuentas falsas).
- **Revisado sin hallazgos:**
  - No hay inyección SQL: los datos van como parámetros, y lo que se concatena son piezas del código o ids enteros.
  - Toda conexión, comando y lector se cierra, y los eventos estáticos se sueltan.
  - No hay controles tocados desde otro hilo, y solo hay 7 `catch` vacíos, todos de limpieza.
  - En los registros no salen contraseñas, y los temporizadores del vigilante atrapan sus errores.
  - `C:\DigLab` solo la escribe SYSTEM o un administrador, y las cachés tienen tope.
- **Quedan, para decidir:**
  - La copia sin conexión del kiosco (`%LOCALAPPDATA%\DigLab\horario_local.xml`) tiene en texto plano el código fijo de cada clase y las matrículas. Tras su bitácora, un estudiante puede leerla. Riesgo bajo: el código fijo lo dicta el docente y dura el semestre. Lo que de verdad lo cierra es la generación de códigos semanales, que no deja secretos en el equipo.
  - Sin conexión se entra solo con la matrícula y el código (decisión de diseño de la fase 4).
  - La pastilla «Alertas» del master cuenta las nuevas; las tarjetas de los grupos, todas.
- **Contraseñas que otro programa podía leer (corregido):** en el inicio de sesión, la accesibilidad de Windows (UI Automation) leía en claro lo que se escribía en la caja de contraseña, aunque tuviera los puntos. Lo comprobé escribiendo `Prueba2026` con teclas simuladas. Un lector de pantalla la habría dicho en voz alta. Ahora `ProtectorDeContrasena` contesta vacío cuando el texto lo pide otro hilo u otro programa. Está en las 12 cajas de contraseña (inicio de sesión, NIP, Mi perfil, recuperar, confirmar como administración, Ajustes, emergencia). Después se volvió a probar: ya no sale, y la persona responsable sigue entrando con su contraseña.
- **Prueba en las VM (2026-11-23 noche; servidor MariaDB 5.5 como la escuela; nunca la base de la escuela):**
  - db/30 y db/31 se aplicaron con la cuenta `teschi_otru` sin errores. Salió el AVISO de permisos de siempre.
  - Actualizar encima:
    - El laboratorio pasó solo de 1.3.5.1 a 1.3.6.1 en unos 10 minutos.
    - La administración pasó de **1.3.0** a 1.3.6.1 con el aviso al abrir y el permiso de Windows, y DigLab se volvió a abrir solo.
  - El master (9999000002) entró a su panel, publicó la 1.3.6.2 desde «Equipos y versiones» y mandó «Actualizar ya». El laboratorio ya la estaba instalando, porque la encontró a los 24 segundos de publicada.
  - **Suspender al terminar la clase:**
    - El vigilante recibió `AL_TERMINAR SUSPENDER` y lo dejó en `C:\DigLab\al_terminar_la_clase.txt`.
    - Un estudiante registró su bitácora, y a la hora de salida se cerró su sesión.
    - A los 45 s se pidió suspender. VirtualBox contesta «error 50, no se admite» (no tiene suspensión), así que el equipo se quedó en el inicio de sesión, como está previsto.
    - En un equipo real con suspensión, ahí se suspende. **Comprobado en la PC del usuario (S3), a su pedido:** con las mismas declaraciones del vigilante (`HabilitarApagado` y `SetSuspendState(false, false, false)`), Windows la suspendió a las 23:58:36 y la despertó a las 23:59:58 (`Kernel-Power` 1 y 107, S3 de firmware). La llamada devolvió true y las VM siguieron corriendo. Falta solo el recorrido completo en un equipo de la escuela (cerrar la sesión, esperar 45 s y suspender). `powercfg /a` en un equipo de allá dice si tiene «Modo de espera (S3)».
    - **Cuidado al suspender esta PC:** al despertar, `docs/pendientes.md` (disco A:, NVMe) estaba lleno de ceros: lo último escrito no llegó al disco antes de suspender. Se recuperó de la copia de Claude Code (`file-history`, v17). Ningún otro archivo del proyecto se dañó. Antes de suspender, guardar y esperar unos segundos.
  - La fase 3 contra MariaDB 5.5 (`prueba_fase3_vm.ps1`): todo el SQL nuevo funciona (grupos, panel del master, preparar, revisar, «Ahora mismo», borrar el grupo).
  - **Con datos reales, 15 de las 29 clases de DESARROLLO DE SOFTWARE también tienen horas en otros laboratorios**, así que ese laboratorio solo en un grupo no puede aplicar. Con el plan del usuario no pasa: un grupo con todos los laboratorios actuales y otro prestado sin maestros. Si un día se parten, cada grupo debe juntar los laboratorios entre los que rotan las clases. **Decisión del usuario (2026-11-23): se deja así (no aplicar y avisar); si llega a pasar, los administradores lo resuelven entre ellos.** No cree que suceda.
  - Una vez, recién actualizada la VM de la administración (un CPU), el primer inicio de sesión dijo «Sin conexión», porque la red de la VM tardó más de 4 s. El segundo intento entró.

### 1t. DigLab 1.4.1: sin correo, administradores con usuario y Grupos más claro (pedido del usuario, 2026-11-24; sin migración)

- **Sin correo en ninguna parte.** La escuela no tiene sistema de correo y el SIIA maneja las cuentas de docentes y estudiantes. Un solo interruptor, `RecuperacionContrasena.HaySistemaDeCorreo = false`, quita el correo de:
  - registrar y editar cuentas, Mi perfil, las listas (columna y búsqueda) y los textos de ayuda;
  - Ajustes: la sección «Recuperar contraseña por correo» y lo que el aviso de privacidad decía de ella.

  «¿Olvidaste tu contraseña?» ya no manda códigos, aunque la base tenga una dirección guardada. El correo que ya tuviera una cuenta se conserva. Si algún día hay sistema de correo, se cambia el interruptor y vuelve todo.
- **Administradores con un usuario libre**, que no depende del SIIA ni es el número de empleado. En «Grupos y administradores», «Editar...» o doble clic cambia su usuario, su nombre o su contraseña.
  - Registrar a uno, o cambiarle el usuario o la contraseña, pide la contraseña del master.
  - El cambio queda en el historial como «Administrador editado».
  - Guardar exige ser master en la capa de datos (`AdministradoresDatos.ExigirPermiso`).
  - Si se le cambia el usuario con la sesión abierta, se avisa que vuelva a entrar.
  - Con una persona responsable, «Editar...» dice dónde se edita (Docentes › «Responsables de laboratorio...»).
- **Grupos y administradores más claro:**
  - líneas que separan los grupos, sus laboratorios y sus cuentas;
  - abajo, de lado a lado, quién es el master y el aviso de lo que salió;
  - la tabla de cuentas con cuatro renglones;
  - quitar un laboratorio del grupo pregunta antes.
- **Auditorías del 2026-11-24.** Hubo dos, y lo que encontraron está arreglado. Se probó en la copia local (MySQL) y en el SQL Server local con la 2.0. En la 2.0 (rama `sql-server`) va lo mismo.
- **Diseño en Figma:** Fig 154, 155 y 165 al día, y Fig 166 nueva (quitar un laboratorio del grupo).

### 1u. DigLab 1.4.4: lo que salió de las pruebas de estrés y de seguridad (2026-12-16, con instalador, sin publicar; sin migración)

**Hecho:**

- **Guardar la bitácora ya no bloquea a los demás equipos.** Antes, el INSERT revisaba en la misma orden si ya existía (`INSERT ... SELECT ... WHERE NOT EXISTS`) y, con 150 equipos a la vez, MariaDB 5.5 cancelaba unos por otros (interbloqueos): más de la mitad pasaba a la cola y la última llegaba al minuto o a los dos. Ahora se revisa con una lectura aparte (Consultas.YaRegistrada) y se inserta directo; la repetida la rechaza la llave única `uq_bitacora_codigo_usuario` (db/03). Igual en ColaBitacoras. Medido con 5 vueltas de cada prueba: 3,905 de 3,905 bitácoras en la base, sin interbloqueos, y la última de los 150 equipos en 1 segundo como mucho.
- **El archivo de la sesión marcado como de solo lectura** (SesionActiva) ya se puede reemplazar y borrar. Antes, si alguien lo marcaba así, el vigilante no se enteraba de la siguiente persona. Los 15 casos del vigilante, bien (simulados).

**Instalador:** `instalador\DigLab-Setup.exe`, armado el 2026-12-16 con Inno Setup 7.1.1 desde una copia limpia del commit. Con el programa que lleva dentro pasaron las seis pruebas de horarios y los 15 casos del vigilante (simulados).

**Probado en las máquinas virtuales (2026-12-16), con ese mismo archivo y la base de prueba:**

- El kiosco pasó solo de la 1.4.2 a la 1.4.4 (la encontró en su revisión de cada 10 minutos, la instaló y se reinició) y conservó su conexión, su laboratorio y la memoria de emergencia. El equipo de administración la ofreció al abrir DigLab, se actualizó y volvió a abrirse.
- **«Suspender al terminar la clase», completo por primera vez:** bitácora, aviso, y a la hora de salida se cierra la sesión y en unos 20 segundos vuelve el inicio de DigLab, sin reiniciar Windows. Lo que no se pudo ver es que el equipo se duerma: una máquina virtual no se suspende (error 50) y se queda en el inicio, como está previsto.
- «Reiniciar» sigue igual: aviso en el último minuto y un solo reinicio a la hora exacta.
- El archivo de la sesión marcado como de solo lectura: DigLab le quitó la marca y lo siguió actualizando.
- Con DigLab cerrado a la fuerza, el vigilante avisó «se cierra sola» 5 minutos antes.

Falta verlo en un equipo de la escuela: que se duerma de verdad y que despierte con el botón de encendido.

**Antes de publicarla:** comprobar, solo leyendo, que la base de la escuela tiene la llave `uq_bitacora_codigo_usuario`: la db/03 no la pone si ya había bitácoras repetidas, y sin ella nada rechaza dos iguales que lleguen en el mismo instante. La 1.4.3 no se publicó, así que la 1.4.4 lleva también sus cambios de horarios.

**Pruebas de los horarios de la 1.4.3** (MariaDB 5.5.68 local, con datos de ejemplo):

- Pasan probar_choques (69), probar_configuraciones (79), probar_falta_asignar (74), probar_aplicar (78) y probar_horarios (31). Las tres últimas se actualizaron: comprobaban reglas o llamadas de antes de la 1.4.0 y la 1.4.3.
- Nueva: deploy/probar_cambios_de_un_dia.ps1 (cancelar en otros laboratorios, la regla de los grupos y mover, alargar o acortar un día). De ahí salieron los dos primeros puntos de abajo.
- En la ventana de Horario semanal, con el ratón simulado: jalar ▼, mover desde el nombre, pasar a otro día, cancelar, soltar donde mismo y un día que ya pasó hacen lo que dicen. Falta probar ese gesto en Próximo ciclo.

**Lo que salió de esas pruebas, ya corregido (2026-12-16, a pedido del usuario):**

- **Una clase alargada a media clase ya no sale como si no se hubiera dado.** Si se alargaba «solo ese día» una clase en curso y después ya nadie más registraba, salía en rojo en Faltas, contaba en Estadísticas y en la ficha del docente, Alertas decía «En curso y nadie ha registrado» y el panel del docente la pintaba dos veces, sin sus bitácoras. Solo se reconocía como la misma clase lo que cae dentro de sus horas de antes. Ahora la regla es una (HorariosDatos.Continua: empieza a la misma hora, o cae dentro) y la usan los cuatro lugares.
- **Antes de tapar una clase que ya tiene bitácoras, se dice cuántas** (y si su docente dio asistencias), en el mismo laboratorio y en otro: al moverla con el ratón, al dar una sesión extra y en «Cambio de un día», que además pregunta aparte (Enter no lo hace). Se puede hacer igual y no se borra nada. También si antes se alargó o se recortó (sus bitácoras están en la sesión de antes). HorariosDatos.QueYaTiene, OcupadoEseDia, CrucesEnOtrosLaboratorios y ObtenerRegistrosDeFranjas.
- **El aviso de respaldo del vigilante** (sale si DigLab no está abierto) dice «se cierra sola» en los laboratorios con «Suspender en lugar de reiniciar», y «el equipo se reinicia» en los demás.

Comprobado: probar_cambios_de_un_dia 88 de 88 (con la versión de antes falla justo en esto), las otras cinco pruebas de horarios completas, los tres avisos en la ventana real (con el ratón simulado) y los 15 casos del vigilante. Sin migración.

**Por decidir:**

- «Cancelar esta clase solo el...» (menú de la clase) y «Cancelar» en Cambios de un día tampoco dicen si la clase ya tiene bitácoras. Es el mismo aviso; no se tocó porque ahí se cancela a propósito.

### 1k. Aviso del SIIA en el inicio de sesión (pedido del usuario, 2026-11-07)

En el kiosco, con la entrada de los estudiantes por el SIIA encendida en Ajustes, en lugar del subtítulo gris sale un recuadro verde: «Entra con tu cuenta del SIIA: la misma matrícula y contraseña con las que consultas tus calificaciones.» En el paso del NIP se quita. Sin el SIIA, todo como antes. En los equipos de la administración y de los docentes no cambia.

### 2. Aviso directo al Ing. Benitez de los cambios de horario y de las faltas (RF133, RNF79)

**Hecho en DigLab (2026-10-14/15, con db/21_historial_cambios.sql):** la tabla `historial_cambios` guarda, en la misma transacción que el cambio, cuándo, quién, qué y lo que decía antes y después: alta, cambio, fin y quitar de franjas y clases (también los cambios «desde una fecha» de db/20), cancelaciones y sesiones extra, correcciones de bitácoras, cambios de laboratorios y de su forma de entrar, y en Docentes la baja «con sus clases» y el cambio de código (sin escribir el código). Alertas tiene el tipo nuevo «Cambio de horario» (lo que hizo otra persona desde la última vez que las viste; entra en la notificación de Windows) y la pastilla los cuenta aparte. La ventana «Historial de cambios» (desde Alertas) filtra por fecha, tipo y persona; el encargado la ve en solo consulta. Desde una alerta «Nadie registró bitácora» hay «Marcar como no dada...» y «Ver en Faltas». Sin db/21 todo sigue como antes. Permisos: digbit_consulta lo lee; digbit_equipo nada.

**Lo que falta:**

- El resumen por correo al Ing. Benítez sin tener DigLab abierto: una acción nueva en la API de api/ (que ya envía correos) con la dirección en Ajustes. Necesita la API en el hosting (punto 20) y considerar RNF80.
- No se anota lo que se carga con deploy/importar_horarios.ps1 ni lo que se cambie desde un DigLab anterior.

### 3. Dictado del código por voz (RF63, RNF14)

**Hecho (2026-10-14):** botón «Escuchar el código» junto al código en el panel del profesor (TarjetaCodigo), en «Mi horario» (CuadroCodigo) y en «Código de esta clase» del administrador (DialogoAccesoClases). DigLab/DictadoCodigo.cs usa System.Speech con una voz en español instalada (es-MX de preferencia), velocidad reducida y pausas, lee el código carácter por carácter con el mismo texto que el deletreo y lo repite una vez; no congela la ventana, se detiene al pulsar otra vez o al cerrar. Sin voz en español o sin bocinas, el botón queda apagado con una ayuda que explica cómo agregar la voz. Nunca en el kiosco ni en la pantalla del alumno. Desde el 2026-10-15 el código se muestra en mayúsculas y el deletreo solo distingue lo que se confunde (no dice «mayúscula» ni «minúscula»: el código no las distingue). Falta probarlo en los equipos de la escuela (Lenovo ThinkCentre M700 y Dell OptiPlex AIO 7410): si solo tienen voces OneCore, el botón saldrá apagado.

### 4. Configurar color: que el profesor vea y elija su color (RNF07)

**Cumplido como está (decisión del usuario, 2026-10-15):** el color de cada docente en Horarios lo elige la administración en Docentes (SelectorColorProfesor: 18 colores con nombre, «Otro...» o automático; db/12, usuarios.color_horario) y se ve en Horarios, Clases, Docentes, el panel «Los laboratorios ahora» y «Mi horario». Lo que el docente configura son sus clases: con db/19 (personalizacion_clases) elige, para cada una, un color, una imagen y un nombre corto que solo cambian lo que se ve en su panel, Mi horario y Mis grupos, y la imagen y el nombre de la clase en la pantalla del estudiante («Personalizar tu clase»); sin elegir, cada materia sale de un color automático. No cambia ningún dato de la clase que hizo la administración. Los colores de la interfaz (verde oscuro y blanco) siguen fijos en el código.

### 5. Acceso de los encargados de laboratorio y del servicio social a las fallas (Stakeholders)

**Hoy (2026-10-15, sin commit):** Ya existe el tipo 4, «encargado de laboratorio» (TiposUsuario.Encargado en DigLab/Infraestructura/Permisos.cs), con su migración db/18_encargados.sql. Entra al panel del administrador en solo consulta (Permisos.Bloquear en cada acción y Permisos.Exigir en la capa de datos) y, en cualquier equipo, su sesión va con la cuenta de MySQL de solo lectura digbit_consulta (DigLab/conexion/CuentaDeConsulta.cs). Tiene «Mi perfil» (desde el 2026-10-14): cambia su correo y su contraseña, escribiendo solo su propia fila con la cuenta del equipo; su nombre lo cambia el administrador. Ve el historial de cambios. La administración los da de alta en Docentes > «Responsables de laboratorio...». Sigue sin haber pantalla para dar de alta a otro administrador.

**Lo que falta:**

- Aplicar db/18 en sql.teschi.edu.mx con root, junto con la 07 (punto 20): sin digbit_consulta los encargados no pueden entrar. Antes, actualizar DigLab en los equipos donde vayan a entrar.
- Recuperación por correo del encargado: api/recuperar.php ya acepta el tipo 4; vale en cuanto la API esté en el hosting (punto 20).
- La marca «Atendida» de las fallas (atendida_por y atendida_en) no se hizo: el encargado no escribe nada en la base. Si se pide, hay que decidir con qué cuenta la guarda.
- «Los docentes no ven los códigos» (2026-10-23, casilla de «Códigos de las clases», configuracion codigos_solo_responsables, sin migración): el docente se lo pide a la persona responsable del laboratorio, que lo ve en «Los laboratorios ahora» y en Horarios. Límite conocido: es solo de las pantallas; digbit_equipo sigue pudiendo leer los códigos (como el secreto de la generación de códigos).

### 6. Cambio de la contraseña propia y perfil del administrador (RF10)

**Hecho (2026-10-14):** «Mi perfil» (editar_Perfil.cs, rehecho con el estilo de DigLab) tiene la sección «Contraseña»: la actual, la nueva y su repetición (Contrasenas.Verificar y Contrasenas.Hash, nunca en el log). Cambiar el correo también pide la contraseña actual (es el canal de recuperación) y tres contraseñas actuales equivocadas cierran la sesión. Siempre edita la cuenta de la sesión. El administrador y el encargado tienen la pastilla «Mi perfil» en la cabecera de su panel. Queda una limitación: desde los equipos de alumnos y profesores (digbit_equipo) no se anulan los códigos de recuperación pendientes, que caducan solos a los 15 minutos; anularlos necesita GRANT UPDATE (usado_en) sobre recuperacion_contrasena.

## Detalles funcionales

### 7. Teclado e indicador de espera en el inicio de sesión, y lista de clases del alumno accesible con Tab (RNF19, RNF20)

**Hecho (2026-10-14):** el inicio de sesión abre con el cursor en USUARIO, Enter inicia sesión (AcceptButton), el orden de Tab es usuario, contraseña, Iniciar sesión, «¿Olvidaste tu contraseña?» y Crear cuenta, «USUARIO» y «CONTRASEÑA» son texto guía, y mientras valida el botón dice «ENTRANDO...», queda desactivado y sale el cursor de espera (la llamada sigue siendo síncrona: sin servidor la ventana no responde hasta el tiempo de espera de la conexión). La lista de clases del alumno tiene una parada de Tab con flechas, sin AcceptButton.

### 8. PDF del horario de un laboratorio (docs/fase6-horarios.md)

**Hecho (2026-10-15):** botón «Imprimir PDF» en la pestaña Horarios: la semana elegida del laboratorio con CuadriculaSemanal sin los códigos de los profesores, con el encabezado institucional, solo las franjas que esa semana se dan, y la hora de generación en el pie. Se abre en el visor (VisorPdf), desde donde se elige si se guarda.

### 9. Constancia de las correcciones de bitácoras (RNF79)

**Hecho (2026-10-14/15):** al corregir un registro, EditarBitacoraAdministrador deja una línea en el registro de diagnóstico (Log.Info, ASCII) con el administrador, la sesión, el alumno y los valores anteriores y nuevos; y, con db/21, un renglón en historial_cambios en la misma transacción (punto 2).

### 10. Reportes PDF: laboratorio en el encabezado y fecha dd/mm/aaaa (RNF62)

**Hecho (2026-10-14):** el PDF de la bitácora (una sola implementación para Bitácoras y para la bitácora de la clase, PdfBitacora en TablaAlumnosPdf.cs) lleva el renglón LABORATORIO y la fecha «Martes 29/09/2026»; PROFESOR y GRUPO van en un renglón y MATERIA a todo lo ancho, sin partir las etiquetas; el título no se encima con los logotipos; una sesión sin nadie dice «Nadie registró su bitácora en esta sesión.». El nombre del archivo es codigo_aaaa-mm-dd_HHmm_laboratorio_profesor.pdf. Al descargar se abre el visor de PDF de DigLab y desde ahí se elige si se guarda y dónde (en el kiosco solo se ve).

### 11. Indicador «(en curso)» de Bitácoras con la hora del servidor (RNF38)

**Hecho (2026-10-14):** Bitácoras lee NOW() del servidor al cargar las sesiones y calcula «(en curso)», «Hoy», «Últimos 7 días» y «Este mes» con la hora del servidor.

### 12. Letra de las tablas de 10 pt (RNF04)

**Hecho (2026-10-15):** EstiloHorarios.CrearGrid usa Century Gothic de 10 pt y la fila elegida en verde claro (ya no el azul de Windows), también en la bitácora de la clase. Queda por ajustar el ancho de algunas columnas largas que a 10 pt se cortan con «...» (Alumnos: Carrera; Profesores: Correo; Bitácoras: Laboratorio y Materia; Alertas: Detalle); el texto entero sale al pasar el ratón.

### 13. Logotipo del TESCHI en el inicio de sesión y en las cabeceras (RNF01)

**Hecho (2026-10-14/15):** el logotipo del TESCHI está en el inicio de sesión (arriba de los campos) y en las cabeceras del alumno, del profesor y del administrador y encargado, junto a «Logos» y con una raya entre ellos, sin tapar la sesión, las pastillas ni la fecha a 1366×768.

### 14. Opción segura por defecto en las confirmaciones de Horarios que faltan (RNF13)

**Hecho (2026-10-15):** en Horarios, las confirmaciones de quitar una franja, desactivar una clase y quitar una cancelación tienen «No» o «Cancelar» por defecto: Enter cancela. Además Esc cierra Horarios (por pasos: primero suelta lo elegido) y F5 actualiza.

### 15. Estilo común en «Mi perfil» y en el diálogo «Acceso de emergencia» (RNF02, RNF03)

**Hecho (2026-10-14):** «Mi perfil» se rehízo con EstiloHorarios y EstiloAdmin (Century Gothic, verde oscuro, sin los RJControls); el diálogo «Acceso de emergencia» tiene el título en verde oscuro y Cancelar con EstiloHorarios.CrearBoton.

### 16. Que Bitácoras y «Mis bitácoras» abran dentro de la pantalla a 1366×768 (RNF08)

**Hecho (2026-10-14):** PantallaAdmin limita el tamaño inicial al área de trabajo de la pantalla, así que Bitácoras, «Mis bitácoras» y Alumnos caben a 1366×768 con la barra de tareas; las columnas de Bitácoras se ajustaron para que «(en curso)» y la fecha no se corten.

### 17. Mensajes de error con causa y acción en lugar del texto técnico (RNF12)

**Hecho (2026-10-14/16):** ningún aviso enseña ya el texto técnico de .NET o de MySQL: dicen qué no se pudo hacer, la causa (sin conexión con el servidor, cuenta o permisos de la base, falta una migración, base ocupada o de solo lectura, un archivo que Windows no deja guardar, o un error inesperado) y qué hacer, con el detalle técnico solo en el log. Lo resuelven AvisoDeFalloAdmin (administración y responsables de laboratorio), AvisoDeFalloDocente (panel docente; en el kiosco dice que avises a la persona responsable del laboratorio), PantallaAdmin.MostrarError y los avisos propios del inicio de sesión, «Mi perfil», el estudiante y el kiosco. Los avisos que escribe DigLab para quien los lee (ErrorDeDatos, AccionNoPermitida y los de HorariosDatos, reconocidos con EstiloHorarios.EsAvisoDeDigLab) se siguen enseñando tal cual; uno de MySql.Data en inglés ya no. «Probar» de la recuperación por correo en Ajustes tampoco enseña la respuesta en inglés de Gmail: la API dice la causa (conexión, cifrado, cuenta, remitente, destinatario...) y qué revisar en su config.php.

**Lo que queda:** sin conexión, una misma causa puede dar varios avisos seguidos al abrir Horarios o «Nueva clase» (ya pasaba antes).

### 18. Fechas y horas que no dependan de la configuración regional de Windows (RNF62)

**Hecho (2026-10-14/15):** Program.cs fija es-MX como cultura de la aplicación al arrancar (sin los cambios regionales del usuario de Windows), en el hilo actual y en los que se creen; los selectores de fecha de Bitácoras y de Horarios usan Format = Custom con «dd/MM/yyyy»; la copia local y las claves de las sesiones sin conexión escriben las fechas sin depender de la cultura.

## Instalación y operación

### 19. Instalar, actualizar y diagnosticar los equipos sin depender de PowerShell (RNF40, RNF44, RNF47)

**Hoy:** DigLab-Instalador.exe instala ejecutando por debajo deploy/configurar_equipo.ps1 (DigLab.Instalador/FormInstalador.cs:810). Su botón «Solo diagnosticar» lanza deploy/diagnostico_equipo.ps1 y muestra la salida en la ventana (FormInstalador.cs:297-300). La lista de laboratorios se consulta con un .ps1 temporal (FormInstalador.cs:655-715), y la opción de montar un servidor usa preparar_bd.ps1 (FormInstalador.cs:1003-1090). No tiene opción de actualizar: la actualización solo existe como deploy/actualizar_diglab.ps1.

**Cómo aplicarlo:**

- Hacer en C#, dentro del propio .exe, los pasos de configurar_equipo.ps1: copiar DigLab a su carpeta y dejarla de solo lectura para la cuenta del laboratorio (System.Security.AccessControl), escribir connections.config y los appSettings, crear la cuenta local (System.DirectoryServices.AccountManagement), poner las claves de Winlogon y las directivas (Microsoft.Win32.Registry), la exclusión de Defender, instalar el vigilante con sus acciones de recuperación y detectar Deep Freeze; la lista de laboratorios, con MySql.Data desde el instalador. Antes, confirmar con el usuario en qué equipos falla y con qué error; los .ps1 quedan como herramientas de desarrollo y diagnóstico.
- Primero, confirmar con el usuario en qué PCs fallan los .ps1 y con qué error. Después, pasar a C# dentro de DigLab.Instalador: los pasos de configurar_equipo.ps1 (permisos de carpeta, claves del registro, cuenta local, inicio automático, exclusión en Defender, servicio vigilante, memoria de emergencia y detección de Deep Freeze); la consulta de laboratorios, con el MySql.Data.dll de la carga; y las comprobaciones que hoy lanza «Solo diagnosticar». Añadir además el modo «Actualizar»: detener DigLab y el vigilante, copiar, conservar connections.config y los appSettings, comprobar el ejecutable y negarse si Deep Freeze está congelado. Los .ps1 quedarían como herramientas de desarrollo.

### 20. Usuarios de MySQL con permisos mínimos en el servidor de la escuela, y la API con el suyo (RNF53 a RNF55)

**Hoy:** La API (api) está escrita y se probó el 2026-10-09 desde la PC de desarrollo con la base y Gmail reales, usando de forma provisional el usuario de base de datos de los equipos; falta alojarla en un hosting con https que llegue a sql.teschi.edu.mx, crear digbit_api y guardar su dirección y clave en Ajustes. Mientras no esté, «¿Olvidaste tu contraseña?» pide acudir al administrador de DigLab (README.md:728-739).

**Cómo aplicarlo:**

- Pedir al responsable del servidor (usuario root) que ejecute db/07_usuarios_minimos.sql con contraseñas nuevas y, en @desde, la IP o el rango desde el que salen los equipos de la escuela; regenerar DigLab-Instalador.exe y volver a configurar los equipos (descongelados): digbit_equipo en las máquinas de laboratorio y de profesores, digbit_admin solo en el equipo del administrador. En la misma visita, que aplique db/18_encargados.sql, db/19_personalizacion_clases.sql y db/21_historial_cambios.sql (la 21 crea la tabla del historial de cambios y le da SELECT a digbit_consulta; no da nada a digbit_equipo): la 18 crea digbit_consulta, sin la que los encargados de laboratorio no pueden entrar (punto 5); la 19 crea la tabla en la que cada profesor personaliza sus clases y da permiso sobre ella a digbit_equipo (la 07 también lo da si la tabla ya está).
- Para que cambiar el horario no reescriba las semanas pasadas (db/20_vigencia_franjas.sql): actualizar DigLab en todos los equipos de la escuela (laboratorios, profesores y administrador), aplicar la 20 (no cambia nada sola ni pide permisos nuevos) y solo entonces encender en Ajustes «Los cambios de horario aplican desde una fecha» (INSTALAR.md, «Migrar una base que ya existe»). Un equipo con un DigLab anterior vería a la vez la franja terminada y la nueva. Antes, revisar con el usuario las clases de la escuela desactivadas que tienen sesiones (activa = 0): esconden su pasado en Faltas y en la asistencia y la base no guarda cuándo se desactivaron; se pueden reactivar con vigente_hasta en su última sesión (o en la baja de su profesor, usuarios.baja_en), pero es una decisión suya. Las franjas que ya se borraron o se editaron en su lugar no se pueden reconstruir.
- Para que el docente pueda dar la asistencia en Mis grupos (db/22_asistencia_dada.sql, punto 1b): solo cuando el usuario lo pida, actualizar DigLab en todos los equipos de la escuela y después aplicar la 22 con root. Crea una tabla nueva y no toca nada más, así que se puede aplicar en horario de clase. Con root da a digbit_equipo leerla, dar y anular (nunca borrar) y a digbit_consulta leerla; con otro usuario lo dice con un AVISO.
- Subir api/ al hosting de la escuela con su config.php (fuera de git), pedir a root que cree digbit_api con la receta de db/13_recuperacion_contrasena.sql:139-162, escribir en Ajustes del administrador la dirección https de recuperar.php y su clave, pulsar «Probar» y «Guardar», y regenerar el instalador para que todos los equipos tengan la versión 1.1.

### 21. Medir las metas cuantitativas en la red de la escuela (RNF11, RNF16, RNF20 a RNF27, RNF30, RNF33, RNF37)

**Hoy:** Las metas siguen en el documento, pero no hay mediciones: no se ha probado la carga de 30 equipos a la vez ni la red y el cortafuegos de la escuela (INSTALAR.md:623-628), y los 260 ms del PBKDF2 se midieron en el equipo de desarrollo (README.md:691-695). Además, horario_local.xml se reescribe completo al arrancar y cada 10 minutos con todos los alumnos activos (DigLab/conexion/CacheHorario.cs:340-364,375-419), lo que puede pesar en RNF27 cuando la base tenga a todos los alumnos.

**Cómo aplicarlo:** En un Lenovo ThinkCentre M700 con DigLab en Release: cronometrar el arranque, el inicio de sesión, la validación del código y el guardado con Stopwatch, escribiendo los tiempos en el registro (Log.Info); medir memoria, CPU y escritura en disco con el Monitor de rendimiento (contadores Working Set, % Processor Time e IO Write Bytes/sec de los procesos DigLab y DigLab.Vigilante) durante una clase de 2 horas; probar la concurrencia con un guion que inserte 120 bitácoras en el mismo minuto contra una copia de la base, nunca contra la de la escuela; comprobar desde un equipo de cada laboratorio la salida a sql.teschi.edu.mx:3306 y al HTTPS de la API; y hacer una prueba de uso cronometrada con alumnos y con un administrador. Si RNF27 no se cumple, reescribir la copia local solo cuando cambie.

## Seguridad

### 22. Que con las credenciales de un equipo no se pueda cambiar la contraseña de otra persona (RNF54)

**Hoy:** Con el usuario de MySQL de los equipos, cuya contraseña está en claro en connections.config y el alumno puede leer, se puede leer la tabla usuarios y cambiar la contraseña de cualquier alumno, profesor o encargado de laboratorio para entrar como él (README.md:856-875); el disparador solo protege a los administradores.

**Cómo aplicarlo:** Pasar el inicio de sesión y el cambio de contraseña a procedimientos almacenados, como propone README.md:863-864, de modo que digbit_equipo deje de leer y escribir directamente la columna password (los procedimientos devolverían la sal y verificarían el hash calculado por DigLab); conservar un camino aparte para la migración desde MD5 y el restablecimiento del administrador.

### 23. Contraseña del inicio automático en claro y salida por el modo seguro (RNF56, RNF57)

**Hoy:** deploy/configurar_equipo.ps1:882 guarda la contraseña de la cuenta del laboratorio en el valor DefaultPassword de Winlogon, en claro (INSTALAR.md:388-391: el secreto de LSA está diseñado pero sin escribir), y deploy/diagnostico_equipo.ps1:421-425 marca como PENDIENTE que en modo seguro Windows usa cmd.exe como shell, con lo que esa contraseña da un símbolo del sistema sin DigLab.

**Cómo aplicarlo:** Guardar la contraseña del inicio automático como secreto de LSA (LsaStorePrivateData, como hace la herramienta Autologon de Sysinternals) en lugar del valor del registro. Cerrar el modo seguro para la cuenta del laboratorio, por ejemplo cambiando el shell alterno de SafeBoot o restringiendo las opciones de arranque. Fijar SYSTEM como dueño de la clave Winlogon de esa cuenta: hoy configurar_equipo.ps1:815-869 solo cambia sus permisos, y diagnostico_equipo.ps1:337-344 solo comprueba el dueño. Añadir al diagnóstico las comprobaciones que falten.

### 24. Firmar los ejecutables y retirar la exclusión del antivirus (RNF57)

**Hoy:** DigLab.exe no está firmado y Microsoft Defender lo marca como falso positivo, por lo que el instalador excluye C:/DigLab del antivirus (INSTALAR.md:630-632; deploy/diagnostico_equipo.ps1:254-259).

**Cómo aplicarlo:** Conseguir un certificado de firma de código de la institución, firmar DigLab.exe, DigLab.Vigilante.exe y DigLab-Instalador.exe con signtool como último paso de crear_instalador.ps1 y, cuando Defender deje de marcarlos, quitar la exclusión de la carpeta y de los procesos.

### 25. Limpiar datos sensibles del historial de git y renovar la contraseña de aplicación de Gmail (RNF60)

**Hoy:** Los archivos de código muerto con una conexión antigua de desarrollo se borraron del árbol en el commit a5d24cf, pero siguen en el historial desde el commit inicial 94b46e2. También están en el repositorio público antiguo: la rama main del remoto publico-antiguo es justo 94b46e2. Los commits locales de 3bd3d15 a 2d52ff9, aún sin subir, conservan la matrícula de un alumno real en deploy/probar_esquema_teschi.ps1; el árbol de trabajo ya no la tiene. Cinco de esos commits (3bd3d15 a 7a5a99c) están también en la rama main local, que va 5 commits por delante de origin/main. Según la nota del 2026-10-09, la contraseña de aplicación de Gmail apareció en una captura del chat.

**Cómo aplicarlo:** Antes de subir cualquiera de las dos ramas (rediseno-y-instalador o main), reescribir esos commits en ambas (con git filter-repo o un rebase) para quitar la matrícula, y pedir a ese alumno que cambie su contraseña. Confirmar que la contraseña de desarrollo del historial no se usa en ningún servidor. Generar una contraseña de aplicación nueva en la cuenta de Gmail del sistema y ponerla solo en el config.php del hosting.

### 26. Retirar las contraseñas heredadas en MD5 (RNF51)

**Hoy:** Toda contraseña nueva o cambiada se guarda con PBKDF2, pero las del sistema anterior siguen en MD5 hasta que su dueño entra (DigLab/conexion/Contrasenas.cs:117-130); README.md:706-710 deja pendiente borrar ese camino.

**Cómo aplicarlo:** Al cierre del semestre, contar con la consulta final de db/06_migracion_contrasenas.sql cuántas cuentas siguen en MD5; a esas, asignarles una contraseña provisional desde Alumnos o Profesores (que ya guarda PBKDF2) o pedirles la recuperación por correo, y cuando la cuenta llegue a cero, borrar el camino MD5 de Contrasenas.cs.

## Datos personales y aspectos legales

### 27. Aviso de privacidad del TESCHI en el sistema (RNF72)

**Hecho el mecanismo (2026-10-15/16):** en Ajustes, «Aviso de privacidad» → «Configurar...» guarda el aviso simplificado (hasta 5 000 caracteres, en trozos de la tabla configuracion, sin migración nueva) y la dirección del aviso integral, con una vista previa de cómo se verá. Con texto guardado, «Crear cuenta» lo muestra con la casilla obligatoria «Leí el aviso de privacidad» (sin marcarla no se crea la cuenta; queda constancia en el log) y el enlace al integral, y «¿Olvidaste tu contraseña?» dice que los datos se tratan conforme al aviso, con el mismo enlace. En los equipos del laboratorio el enlace no abre el navegador: enseña la dirección. El correo de recuperación lleva un pie con el enlace si el config.php de la API tiene aviso_privacidad_url (api/config.example.php y api/LEEME.md; la dirección se escribe en los dos sitios, porque la cuenta de la API no puede leer la tabla configuracion). Sin aviso guardado, todo queda como antes.

**Lo que falta:** que la Unidad de Transparencia del TESCHI dé el texto (simplificado e integral), que mencione que la base se aloja en Google Cloud, que el código de recuperación se envía por Gmail y el plazo de 30 días de las solicitudes de recuperación (api/LEEME.md lista los datos que se guardan); cargarlo en Ajustes y en el config.php de la API, e incluirlo en el manual de usuario.

### 28. Atención de derechos ARCO desde el panel del administrador (RNF74)

**Hecho en parte (2026-10-15/16):** en Estudiantes y en Docentes, «Datos personales...» ofrece:

- «Exportar sus datos (CSV)...»: el perfil y, del estudiante, sus bitácoras; del docente, sus clases con horario y vigencia, sus sesiones (cuántas bitácoras, sin nombres de estudiantes) y, con db/15, las fallas que reportó. Con db/22, el del estudiante lleva también las asistencias que le dio su docente sin bitácora (también las anuladas) y el del docente, cuántas dio en cada sesión. No en el kiosco. Queda en el log quién lo exportó, sin datos de la persona. También desde «Ver sus bitácoras» → «Exportar sus datos...».
- «Anonimizar la cuenta...» de una cuenta dada de baja (cancelación u oposición): pide otra vez la contraseña de la administración (tres fallos cierran la sesión) y deja «Persona ANON-<id>», sin apellido materno ni correo y con una contraseña que ya no sirve; anula sus códigos de recuperación pendientes. Sus bitácoras, sesiones y clases se conservan por id; con db/22, también las asistencias que le dio su docente, sin el detalle que este escribió. La cuenta anonimizada no se reactiva ni se edita. Un docente con clases que siguen después de hoy no se anonimiza. Constancia en el historial de cambios, tipo «Cuentas anonimizadas» (sin db/21, solo en el log). La persona responsable de laboratorio no tiene estas acciones.

**Lo que falta:** la constancia de las solicitudes ARCO (quién pidió qué y cuándo, y cómo se atendió). El historial de cambios de antes de anonimizar a alguien puede seguir nombrándole: solo se añade, no se reescribe.

### 29. Menos datos personales en las máquinas del laboratorio (RNF71, RNF73)

**Hecho (2026-10-14):** la copia local (CacheHorario) guarda de los alumnos solo el id y la matrícula; una copia anterior con nombres se sigue leyendo y los pierde en cuanto se refresca con servidor; sin conexión, la pantalla del alumno muestra su matrícula. Queda el riesgo de que la lista de id y matrícula siga legible para la cuenta del laboratorio (documentarlo en el manual técnico). Con Deep Freeze y la carpeta de datos fuera del ThawSpace, una copia vieja con nombres vuelve en cada reinicio: actualizar el equipo descongelado y dejar que DigLab refresque la copia antes de congelarlo.

### 30. Depurar las solicitudes de recuperación antiguas (RNF73)

**Hecho (2026-10-14):** api/recuperar.php borra, al atender una solicitud, las filas de recuperacion_contrasena con más de 30 días. La cuenta de la API necesita DELETE sobre esa tabla: la receta de db/13_recuperacion_contrasena.sql ya lo incluye; mientras no lo tenga, la recuperación funciona igual y «Probar» de Ajustes muestra el GRANT que falta. Falta indicar el plazo en el aviso de privacidad (punto 27).

### 31. Correo de recuperación por un servicio externo (Gmail) (RNF80)

**Hoy:** La API de recuperación (carpeta api/, en el hosting de la escuela) envía el código por el SMTP de Gmail con la cuenta de Gmail del sistema (smtp_servidor = smtp.gmail.com en api/config.example.php): el nombre, el correo del usuario y el código pasan por un servicio externo a la red institucional, lo que RNF80 no permite tal como está redactado.

**Cómo aplicarlo:**

- Configurar en api/config.php el servidor de correo institucional del TESCHI (smtp_servidor, smtp_puerto, smtp_usuario y remitente) o dejar smtp_servidor vacío para enviar con mail() del hosting de la escuela; si la institución autoriza la cuenta de Gmail del proyecto, ajustar la redacción de RNF80 para registrarla como excepción aprobada.
- Cambiar en el config.php de la API smtp_servidor, smtp_usuario y remitente por los del correo institucional @teschi.edu.mx (ya son configurables), o ajustar la redacción de RNF80 para admitir el servicio de correo que autorice la institución.

### 32. Licencias de bibliotecas (AGPL y GPL), licencia de Deep Freeze y autoría (RNF76, RNF77, RNF78)

**Hoy:** AssemblyCompany vacío y «Copyright © 2024» sin autores (DigLab/Properties/AssemblyInfo.cs:11-13; DigLab.Vigilante/Properties/AssemblyInfo.cs:7); el instalador no declara copyright; no hay LICENSE, AUTORES ni pantalla «Acerca de»; el código está en un repositorio privado personal (github.com/Alexsandro215/DigBit-2.0).

**Cómo aplicarlo:**

- Decidir con la institución entre publicar el código con una licencia compatible y ponerlo a disposición de los usuarios, comprar las licencias comerciales, o sustituir iTextSharp por una biblioteca de licencia permisiva (por ejemplo, PDFsharp/MigraDoc, MIT) y MySql.Data por MySqlConnector; documentar la decisión en el manual técnico.
- Que el área responsable de los laboratorios adquiera o renueve la licencia de Faronics Deep Freeze, o lo retire: DigLab no depende de Deep Freeze (solo exige la carpeta de datos cuando lo detecta). Mientras tanto, no dar por cubierta ninguna defensa del kiosco con el argumento de que «un reinicio lo arregla».
- Llenar AssemblyCompany («Tecnológico de Estudios Superiores de Chimalhuacán») y AssemblyCopyright con los autores y el año en los tres AssemblyInfo.cs; agregar AUTORES.md con los residentes, los asesores y el reconocimiento al sistema base BitLab, y un apartado «Acerca de DigLab» (por ejemplo, en Ajustes); acordar con el Ing. Oscar Fernández Trujano la cesión o licencia al TESCHI, entregarle el repositorio y valorar el registro ante INDAUTOR.

### 33. Lenguaje incluyente en los textos del sistema (RNF64)

**Hecho (2026-10-15/16):** los textos de pantallas, mensajes, PDF, el correo de recuperación, README.md e INSTALAR.md usan formas incluyentes, con el trato en segunda persona: «estudiante(s)», «docente(s)» y «personal docente», «la administración (de DigLab)» y «la persona responsable del laboratorio». Las ventanas principales se llaman «DigLab - Estudiante», «DigLab - Docente», «DigLab - Administración» y «DigLab - Responsable de laboratorio», y las secciones «Estudiantes», «Docentes» y «Responsables de laboratorio». No se cambiaron los comentarios del código, el log, los nombres de tablas y columnas ni los valores guardados.

**Lo que falta:** el instalador (DigLab-Instalador.exe) sigue diciendo «Administrador / Maestro / Alumno»; se cambia al rehacerlo sin PowerShell (punto 19). Revisarlo con la política de igualdad de género del TESCHI si la tiene por escrito.

## Documentación y pruebas

### 34. Manual de usuario de la versión 1.1 y manual técnico actualizado; Bitácoras en README.md (RNF49)

**Hoy:** Hay guía de instalación (INSTALAR.md), descripción técnica (README.md), diseño por fase (docs) y guía de la API (api/LEEME.md), pero no hay manual de usuario de la 1.1. Los de «ANTIGUOS MANUALES» son del sistema anterior y están fuera de git porque llevan la contraseña del servidor (.gitignore:54-58). El README está desfasado en varios puntos: README.md:1078-1082 todavía dice que hay archivos con credenciales por borrar, y ya se borraron en el commit a5d24cf; su lista «Estado del proyecto» no recoge la versión 1.1; su «Estructura del repositorio» no menciona DigLab.Instalador, crear_instalador.ps1, empaquetar.ps1 ni los guiones importar_horarios, preparar_bd, limpiar_equipo, probar_modos y probar_esquema_teschi (README.md:902); describe probar_horarios.ps1 como «sin base de datos» (README.md:940), aunque necesita una base de desarrollo; y README.md:69 pide aplicar las migraciones «cada una una sola vez», aunque son repetibles.

**Cómo aplicarlo:**

- Escribir un manual de usuario por rol, con capturas de la 1.1: alumno (iniciar sesión, «Crear cuenta», «¿Olvidaste tu contraseña?», registrar la bitácora, equipo propio), profesor (panel, código de la clase, Mi horario, Mis bitácoras y PDF), administrador (secciones, Horarios y Faltas, Códigos de las clases, Alertas y Ajustes) y encargado o prestador de servicio social (su panel en solo consulta, llave de emergencia, diagnóstico y actualización), incluyendo el aviso de privacidad (RNF72). Armar el manual técnico con README, INSTALAR, docs y api/LEEME (arquitectura, base de datos y migraciones, despliegue y mantenimiento) y corregir los párrafos desfasados del README.
- Reescribir ese párrafo con la pantalla actual (filtros por periodo, laboratorio y "Solo con fallas"; columnas Fallas y Sin internet; botones "PDF de esta sesión", "PDF de las N sesiones" y "Corregir registro"; acceso desde las alertas) antes de usarlo como fuente del manual.

### 35. Pruebas de la API de recuperación y de los permisos de MySQL en el repositorio (RNF48)

**Hoy:** Las pruebas de la API, de los permisos de MySQL (MySQL 8 y MariaDB 5.5) y de DigLab con la recuperación se hicieron con guiones de la carpeta temporal de la sesión (C:/Users/Usuario/AppData/Local/Temp/claude/a--Digbit-2-0-Produccion/a367f222-a048-4689-bee2-1427e868f141/scratchpad/api_prueba), que no están en el repositorio. En esa misma carpeta hay otras 35 pruebas probar_*.ps1 (alertas, códigos generados, PDF, arranque, cierre por contraseña, horarios, paso 3...) que tampoco están. En el repositorio solo está api/probar_correo.php, que envía a mano un correo de ejemplo. deploy/probar_horarios.ps1 y deploy/probar_modos.ps1 se niegan a correr contra el servidor de la escuela, igual que deploy/probar_esquema_teschi.ps1:68-70.

**Cómo aplicarlo:** Pasar esos guiones, sin contraseñas ni datos reales, a deploy/ o a api/pruebas/, documentarlos en el README y añadir a probar_horarios.ps1 la misma comprobación de teschi.edu.mx.

## De la auditoría de uso (2026-10-14) que sigue sin hacer

Se hicieron casi todas sus propuestas (cierre por inactividad en el laboratorio, bandeja que dice hasta qué hora es el equipo, Mi horario por semanas, código en mayúsculas, «16 de 24 estudiantes», «Copiar la lista» y «Guardar en Excel (CSV)...» en Mis grupos, «Ayer» y «Mañana» del panel docente que saltan los días sin clases (con su fecha cuando no son ayer o mañana), Faltas que de entrada no cuenta los laboratorios que aún no usan DigLab, fallas del profesor a la vista en la bitácora de la clase, pulsar una clase en «Los laboratorios ahora», historial de cada alumno, «Ver sus bitácoras» en Docentes, Ajustes a 1366×768, nombres únicos de las formas de entrar, acentos y separadores). Quedan:

- **Mis grupos:** guardar la lista en PDF con el membrete (en CSV ya se puede; en el kiosco no se ofrece ninguna de las dos).
- **T3:** «Cerrar» y «Actualizar» siempre en el mismo sitio y con el mismo tamaño en todas las ventanas.
- **Detalles:** el enlace del alumno dice «Mi perfil (nombre, correo y contraseña)» sin la carrera, porque no cabe; la caja del código de un profesor en «Editar profesor» no pasa a mayúsculas; «Mi horario» hace una consulta más por clase al abrirse.
