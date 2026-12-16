using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// La información general de un ensamblado se controla mediante el siguiente 
// conjunto de atributos. Cambie estos valores de atributo para modificar la información
// asociada con un ensamblado.
[assembly: AssemblyTitle("DigLab")]
[assembly: AssemblyDescription("")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("")]
[assembly: AssemblyProduct("DigLab")]
[assembly: AssemblyCopyright("Copyright ©  2024")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]

// Si establece ComVisible en false, los tipos de este ensamblado no estarán visibles 
// para los componentes COM.  Si es necesario obtener acceso a un tipo en este ensamblado desde 
// COM, establezca el atributo ComVisible en true en este tipo.
[assembly: ComVisible(false)]

// El siguiente GUID sirve como id. de typelib si este proyecto se expone a COM.
[assembly: Guid("35eb3151-bf24-46e9-8bf5-384a8a0df1b3")]

// La información de versión de un ensamblado consta de los cuatro valores siguientes:
//
//      Versión principal
//      Versión secundaria
//      Número de compilación
//      Revisión
//
// Puede especificar todos los valores o usar los valores predeterminados de número de compilación y de revisión
// utilizando el carácter "*", como se muestra a continuación:
// [assembly: AssemblyVersion("1.0.*")]
// 1.1: modos de acceso a las clases (db/11). deploy\diagnostico_equipo.ps1 avisa
// de los equipos con una anterior, que pediria siempre el codigo fijo.
// 1.2: memorias de emergencia en la base (db/28), reinicio al terminar la clase, conexion cifrada,
// lista en Excel, fallas resueltas (db/26) y suspensiones (db/27).
// 1.2.1: el horario en Excel (cuadricula con lista desplegable y color del docente) y sin
// "Dar de baja el horario actual". Sin migracion.
// 1.2.3: actualizar los equipos desde la base (db/29): "Version de DigLab..." en Laboratorios,
// aviso al abrir DigLab, boton en el kiosco y el vigilante que la instala solo.
// 1.3.0: apagar los equipos desde Laboratorios (ordenes_equipos), indicador de internet y
// version a la vista en el kiosco, sin "Crear cuenta" ni contrasena o correo de estudiantes
// en la administracion, suspension hasta el inicio del dia, los cambios de cada version con
// sus autores, y Bitacoras ya no pinta de verde una sesion con avisos de estudiantes pendientes.
// 1.3.1: en el kiosco, bajo la hora, la clase de ahora (materia, grupo, docente y lo que
// queda). Sin migracion.
// 1.3.2: "Reinstalar este equipo" en Version de DigLab (asistente completo, /REINSTALAR), la
// memoria de emergencia se reconoce con solo conectarla, y si DigLab es el shell de la cuenta
// arranca como kiosco aunque falte ModoKiosco. Sin migracion.
// 1.3.3: la pantalla de arranque del kiosco (sin servidor o sin laboratorio) ya no solo
// reintenta: se entra con una memoria de emergencia o con la contrasena de un administrador
// (sin servidor, el que publico la version: admin_emergencia.txt). Sin migracion.
// 1.3.4: los ajustes de cada equipo van en equipo.config (el Setup no lo trae: una instalacion
// cortada ya no los borra), y si al instalar el kiosco no queda usable (sin ModoKiosco,
// laboratorio o conexion) se quita en vez de dejar la pantalla negra. Sin migracion.
// 1.3.5: Mantenimiento en Laboratorios (doble clic: cada equipo deja su version y estado en la base, db/30),
// quitar o volver a poner el kiosco por laboratorio, la descarga de una version sigue desde donde se
// quedo y se reintenta, y las conexiones calladas se cierran a los 10 minutos.
// 1.4.0: grupos de laboratorios con sus administradores y el panel del master (db/31), Proximo ciclo por
// grupo, "Equipos y versiones" (versiones de DigLab solo desde el master), suspender en lugar de reiniciar
// al terminar la clase (al_terminar en db/30), conexiones que se sueltan a los 10 s, bitacora en PDF nueva,
// contrasenas que otro programa no puede leer, animaciones y lo que encontro la auditoria del 2026-11-23.
// 1.4.1: sin correo en ninguna parte (no hay sistema de correo: RecuperacionContrasena.HaySistemaDeCorreo), los
// administradores con un usuario libre y "Editar..." en Grupos (con la contrasena del master y su renglon en el
// historial), Grupos con lineas que separan cada cuadro y pregunta antes de quitar un laboratorio. Sin migracion.
// 1.4.2: el master es una lista (Grupos > "Masters...", configuracion.cuentas_master) y no cualquier administrador sin
// grupo: uno sin grupo que no es master no entra; "Reiniciar el equipo" en el inicio de sesion del kiosco, y reiniciar los
// equipos desde Mantenimiento ("Reiniciar sus equipos...", "Reiniciar todos...") y Equipos y versiones (orden "reiniciar"), y los
// laboratorios deshabilitados ya no salen en el panel del master (siguen en Grupos y, al entrar al grupo, en Laboratorios). Sin migracion.
// 1.4.3: suspender los equipos desde Mantenimiento ("Suspender sus equipos...", "Suspender todos...") y Equipos y versiones
// (orden "suspender": los libres ya, los que estan en uso al terminar su clase); al poner o cambiar una clase, lo de la
// misma clase, persona docente o grupo en otro laboratorio se quita con aviso en lugar de no dejar (todas las semanas: queda
// en "Falta asignar"; un dia: se cancela ese dia); y en Horarios y Proximo ciclo, jalar la flecha de abajo de una clase la
// alarga o acorta, y arrastrarla desde su nombre la mueve (solo ese dia o todas las semanas). Sin migracion.
// 1.4.4: de las pruebas de estres y de seguridad del 2026-12-15: guardar la bitacora ya no bloquea a los demas equipos (se
// revisa sin bloquear y la llave unica de db/03 rechaza la repetida), y el archivo de la sesion marcado como de solo lectura
// se puede reemplazar y borrar (el vigilante no se quedaba con la siguiente persona). De las pruebas de los horarios: una
// clase alargada ya empezada cuenta con sus bitacoras (Faltas, Alertas, Estadisticas y el panel del docente), se avisa
// cuantas tiene una clase antes de taparla con otra, y el aviso del vigilante dice si se reinicia o se cierra. Sin migracion.
[assembly: AssemblyVersion("1.4.4.0")]
[assembly: AssemblyFileVersion("1.4.4.0")]
