using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DigLab.Infraestructura;
using Microsoft.Win32;

namespace DigLab.Vigilante
{
    /// <summary>
    /// El bucle del vigilante. Corre como SYSTEM en la sesion 0, donde el alumno
    /// no lo puede matar, y reinicia el equipo cuando vence la hora de salida del
    /// codigo con el que el alumno libero el equipo: el fin de su clase (si no puede,
    /// cierra la sesion de Windows). Lo usan el servicio (VigilanteService) y el modo
    /// consola (Program).
    /// </summary>
    internal sealed class Vigilante : IDisposable
    {
        private static readonly TimeSpan Periodo = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan AvisoAntes = TimeSpan.FromMinutes(5);

        // La copia de las memorias de emergencia (CopiarMemorias): poco despues de
        // arrancar, cada 10 minutos, y a los 2 si no se pudo (la red tarda al encender).
        private static readonly TimeSpan PrimeraCopia = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan PeriodoCopia = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan ReintentoCopia = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan EsperaCopia = TimeSpan.FromSeconds(90);

        // La version nueva publicada en la base (db/29, BuscarVersion): a los 2 minutos de
        // arrancar y cada 10; la descarga puede tardar con una red lenta. Si no se pudo (sin red,
        // una descarga cortada), a los 2 minutos, y sigue desde donde se quedo (pedido del
        // 2026-11-16: "aplicar insistencia cuando se aplica una actualizacion").
        private static readonly TimeSpan PrimeraBusqueda = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan PeriodoBusqueda = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan ReintentoBusqueda = TimeSpan.FromMinutes(2);
        // Descargada pero con alguien usando el equipo: se vuelve a mirar en 5 minutos.
        private static readonly TimeSpan EsperaOcupado = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan EsperaBusqueda = TimeSpan.FromMinutes(15);
        // Si una version no quedo instalada, se reintenta a los 30 minutos; tras 3 intentos, a las
        // 6 horas: un instalador que falla no debe dejar al equipo reiniciandose sin parar.
        private static readonly TimeSpan EntreIntentos = TimeSpan.FromMinutes(30);
        private static readonly TimeSpan TrasVariosIntentos = TimeSpan.FromHours(6);
        private const int IntentosSeguidos = 3;
        private const string ArgumentoBuscar = "--buscar-actualizacion";
        private const int CodigoLista = 10;

        // Las ordenes de la administracion y el estado de este equipo (OrdenesEquiposDatos de
        // DigLab): cada minuto, mas unos segundos al azar para que los equipos de un laboratorio
        // no lleguen al servidor en el mismo instante. Con quien usa el equipo, Windows avisa 2
        // minutos antes de apagarlo.
        private static readonly TimeSpan PrimeraOrden = TimeSpan.FromSeconds(75);
        private static readonly TimeSpan PeriodoOrdenes = TimeSpan.FromMinutes(1);
        private const int AzarOrdenesSegundos = 20;
        private static readonly TimeSpan EsperaOrdenes = TimeSpan.FromSeconds(40);
        private const string ArgumentoOrdenes = "--revisar-ordenes";
        private const int CodigoApagar = 20;
        // "Reiniciar sus equipos..." / "Reiniciar todos..." (DigLab 1.4.2).
        private const int CodigoReiniciar = 21;
        private const int SegundosAvisoEnUso = 120;
        private const int SegundosAvisoLibre = 15;
        private static readonly Random Azar = new Random();

        private readonly bool simular;
        private readonly object candado = new object();
        private Timer temporizador;
        private Timer temporizadorCopia;
        private Timer temporizadorVersion;
        private Timer temporizadorOrdenes;
        private int copiando;
        private int buscando;
        private int revisandoOrdenes;
        private string ultimaCopia;
        private string ultimaBusqueda;
        private string ultimaOrden;
        // La ultima orden de "actualizar ya" atendida (para no atenderla cada minuto).
        private string ultimaActualizarYa;
        // Ya se pidio reiniciar porque se volvio a poner el kiosco.
        private bool reiniciandoPorKiosco;
        // Lo que eligio la administracion para este laboratorio en Mantenimiento (db/30,
        // 2026-11-23): al terminar cada clase, cerrar la sesion y suspender en lugar de
        // reiniciar. Llega con las ordenes, cada minuto; mientras no llega, se reinicia.
        private volatile bool suspenderAlTerminar;
        // Una orden de suspender de la administracion (DigLab 1.4.3) que este equipo aun no cumple
        // porque alguien lo usa: se cumple al quedar libre o al terminar la clase (en lugar de
        // reiniciar). Null si no hay.
        private volatile string ordenSuspender;
        // Ya hay una suspension esperando a que el equipo vuelva al inicio de sesion.
        private int suspendiendo;

        /// <summary>Al terminar la clase se cierra la sesion y se suspende: lo eligio la administracion para el laboratorio, o mando suspender.</summary>
        private bool SuspenderAlTerminarAhora
        {
            get { return suspenderAlTerminar || ordenSuspender != null; }
        }

        // Lo que el vigilante RECUERDA de la sesion vigente. El archivo lo puede
        // tocar el alumno (tiene permiso de escritura sobre la carpeta): si lo
        // borra o alarga la hora de salida, manda lo recordado.
        private SesionActiva recordada;
        private bool avisada;
        private string ultimoMotivoIgnorado;
        private string anomaliaAvisada;

        public Vigilante(bool simular)
        {
            this.simular = simular;
        }

        public void Iniciar()
        {
            AsegurarCarpeta();
            AsegurarReinicioDelShell();
            Log.Info("Vigilante iniciado" + (simular ? " en modo SIMULACION (no cierra sesion ni avisa)" : "") + ". Traspaso: " + SesionActiva.Ruta);
            temporizador = new Timer(estado => Revisar(), null, TimeSpan.Zero, Periodo);
            temporizadorCopia = new Timer(estado => CopiarMemorias(), null, PrimeraCopia, Timeout.InfiniteTimeSpan);
            temporizadorVersion = new Timer(estado => BuscarVersion(), null, PrimeraBusqueda, Timeout.InfiniteTimeSpan);
            temporizadorOrdenes = new Timer(estado => RevisarOrdenes(), null, PrimeraOrden + ConAzar(), Timeout.InfiniteTimeSpan);
        }

        public void Detener()
        {
            if (temporizadorOrdenes != null)
            {
                temporizadorOrdenes.Dispose();
                temporizadorOrdenes = null;
            }

            if (temporizadorVersion != null)
            {
                temporizadorVersion.Dispose();
                temporizadorVersion = null;
            }

            if (temporizadorCopia != null)
            {
                temporizadorCopia.Dispose();
                temporizadorCopia = null;
            }

            if (temporizador != null)
            {
                temporizador.Dispose();
                temporizador = null;
                Log.Info("Vigilante detenido.");
            }
        }

        // --- Memorias de emergencia ---------------------------------------------

        /// <summary>
        /// Renueva la copia de las memorias de emergencia de este equipo
        /// (C:\DigLab\memorias_emergencia.txt) lanzando DigLab.exe --memorias-emergencia:
        /// DigLab ya sabe leer la base, y asi el vigilante no necesita MySQL. Lo hace el
        /// vigilante porque corre como SYSTEM: en C:\DigLab un estudiante no puede
        /// escribir, y por eso no puede anadir su propia memoria a la lista con la que
        /// el equipo se abre sin servidor. Al log, solo cuando cambia lo que pasa.
        /// </summary>
        internal void CopiarMemorias()
        {
            if (Interlocked.Exchange(ref copiando, 1) == 1)
            {
                return;
            }

            bool bien = false;
            try
            {
                if (simular)
                {
                    Anotar("SIMULACION: no se copian las memorias de emergencia.", true);
                    return;
                }

                int codigo;
                string resultado = LanzarCopia(RutaDigLab(), EsperaCopia, out codigo);
                bien = codigo == 0;
                Anotar("Memorias de emergencia: " + resultado, bien);
            }
            catch (Exception ex)
            {
                Anotar("Memorias de emergencia: no se pudo lanzar la copia (" + ex.Message + ").", false);
            }
            finally
            {
                Interlocked.Exchange(ref copiando, 0);
                try
                {
                    Timer copia = temporizadorCopia;
                    if (copia != null)
                    {
                        copia.Change(bien || simular ? PeriodoCopia : ReintentoCopia, Timeout.InfiniteTimeSpan);
                    }
                }
                catch (ObjectDisposedException)
                {
                    // Se detuvo el vigilante mientras tanto.
                }
            }
        }

        private void Anotar(string texto, bool bien)
        {
            if (texto == ultimaCopia)
            {
                return;
            }

            ultimaCopia = texto;
            if (bien)
            {
                Log.Info(texto);
            }
            else
            {
                Log.Aviso(texto);
            }
        }

        /// <summary>DigLab.exe, en la carpeta de arriba de la del vigilante (C:\DigLab\Vigilante\..).</summary>
        internal static string RutaDigLab()
        {
            string carpeta = Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            return Path.Combine(carpeta ?? "", "DigLab.exe");
        }

        /// <summary>
        /// Lanza DigLab.exe --memorias-emergencia y espera hasta "espera". Devuelve lo que
        /// dijo, y en codigo su codigo de salida (-1 si no termino o no esta).
        /// </summary>
        internal static string LanzarCopia(string exe, TimeSpan espera, out int codigo)
        {
            string dicho;
            string resultado = LanzarDigLab(exe, "--memorias-emergencia", espera, out codigo, out dicho);
            return resultado;
        }

        /// <summary>
        /// Lanza DigLab.exe con ese argumento, sin ventana, y espera hasta "espera". Devuelve lo
        /// que dijo con su codigo para el log; en dicho, solo lo que dijo; en codigo, su codigo de
        /// salida (-1 si no termino o no esta).
        /// </summary>
        internal static string LanzarDigLab(string exe, string argumento, TimeSpan espera, out int codigo, out string dicho)
        {
            codigo = -1;
            dicho = "";
            if (!File.Exists(exe))
            {
                return "no esta " + exe + ".";
            }

            ProcessStartInfo info = new ProcessStartInfo(exe, argumento)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = new UTF8Encoding(false),
                WorkingDirectory = Path.GetDirectoryName(exe) ?? ""
            };
            using (Process proceso = Process.Start(info))
            {
                Task<string> salida = proceso.StandardOutput.ReadToEndAsync();
                if (!proceso.WaitForExit((int)espera.TotalMilliseconds))
                {
                    try
                    {
                        proceso.Kill();
                    }
                    catch (Exception)
                    {
                        // Ya termino, o no se deja: la siguiente vuelta lo intenta otra vez.
                    }

                    return "DigLab.exe no termino en " + (int)espera.TotalSeconds + " s; se detuvo.";
                }

                codigo = proceso.ExitCode;
                string texto = salida.Wait(5000) ? salida.Result.Trim() : "";
                dicho = texto;
                return (texto.Length > 0 ? texto : "sin mensaje") + " (codigo " + codigo + ")";
            }
        }

        // --- Version nueva de DigLab (db/29) ---------------------------------------

        /// <summary>
        /// Si la administracion publico una version nueva en la base (db/29), la instala en
        /// silencio cuando nadie usa el equipo. DigLab.exe --buscar-actualizacion (como SYSTEM)
        /// la deja descargada y comprobada en C:\DigLab\Actualizacion, donde un estudiante no
        /// puede escribir; aqui se vuelve a comprobar su huella y se corre el instalador, que
        /// al terminar reinicia el equipo para que vuelva a ser kiosco.
        /// </summary>
        internal void BuscarVersion()
        {
            if (Interlocked.Exchange(ref buscando, 1) == 1)
            {
                return;
            }

            bool instalando = false;
            TimeSpan siguiente = PeriodoBusqueda;
            try
            {
                if (simular)
                {
                    AnotarVersion("SIMULACION: no se busca una version nueva de DigLab.", true);
                    return;
                }

                int codigo;
                string dicho;
                string resultado = LanzarDigLab(RutaDigLab(), ArgumentoBuscar, EsperaBusqueda, out codigo, out dicho);
                if (codigo != CodigoLista)
                {
                    // Sin servidor (1), una descarga que no termino (2) o que no respondio (-1): en 2
                    // minutos, y la descarga sigue desde donde se quedo. El estado ya lo dejo DigLab.
                    if (codigo != 0 && codigo != 3)
                    {
                        siguiente = ReintentoBusqueda;
                        if (codigo == -1)
                        {
                            EscribirEstado("La búsqueda de la versión nueva no terminó a tiempo; se vuelve a intentar en 2 minutos.");
                        }
                    }

                    AnotarVersion("Version de DigLab: " + resultado, codigo == 0 || codigo == 3);
                    return;
                }

                // "LISTA version huella ruta": la ruta al final, por si lleva espacios.
                string[] partes = dicho.Split(new[] { ' ' }, 4);
                if (partes.Length < 4 || partes[0] != "LISTA")
                {
                    AnotarVersion("Version de DigLab: respuesta que no se entiende: " + dicho, false);
                    siguiente = ReintentoBusqueda;
                    return;
                }

                string version = partes[1];
                string huella = partes[2].ToLowerInvariant();
                string ruta = partes[3].Trim();
                string mostrada = Mostrar(version);

                string porQue;
                if (!EquipoLibre(out porQue))
                {
                    AnotarVersion("DigLab " + version + " esta lista; se instalara cuando nadie use el equipo (" + porQue + ").", true);
                    EscribirEstado("Descargada la " + mostrada + ": se instala en cuanto nadie use el equipo (" + porQue + ").");
                    siguiente = EsperaOcupado;
                    return;
                }

                int veces;
                DateTime cuando;
                if (IntentoAnterior(version, out cuando, out veces))
                {
                    TimeSpan espera = veces >= IntentosSeguidos ? TrasVariosIntentos : EntreIntentos;
                    if (DateTime.UtcNow - cuando < espera)
                    {
                        DateTime otraVez = (cuando + espera).ToLocalTime();
                        AnotarVersion("DigLab " + version + " no quedo instalada (intento " + veces + "); se reintenta a las " + otraVez.ToString("HH:mm") + ".", false);
                        EscribirEstado("La instalación de la " + mostrada + " no quedó (" + (veces == 1 ? "1 intento" : veces + " intentos")
                            + "); se vuelve a intentar a las " + otraVez.ToString("HH:mm") + "."
                            + (veces >= IntentosSeguidos ? " Revisa su registro en " + Path.Combine(SesionActiva.Carpeta, "logs") + "." : ""));
                        siguiente = EsperaOcupado;
                        return;
                    }
                }

                if (!File.Exists(ruta) || HuellaDe(ruta) != huella)
                {
                    AnotarVersion("El instalador de DigLab " + version + " no coincide con su huella: no se instala; se descarga de nuevo.", false);
                    EscribirEstado("El instalador descargado de la " + mostrada + " no coincide con el publicado; se descarga de nuevo.");
                    BorrarSinFallar(ruta);
                    siguiente = ReintentoBusqueda;
                    return;
                }

                MarcarIntento(version);
                string registro = Path.Combine(SesionActiva.Carpeta, "logs", "actualizacion-" + version + "-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".log");
                Log.Info("Se instala DigLab " + version + " en silencio (" + ruta + "); al terminar, el equipo se reinicia. Registro: " + registro);
                EscribirEstado("Instalando la " + mostrada + "; al terminar, el equipo se reinicia.");
                ProcessStartInfo info = new ProcessStartInfo(ruta, "/VERYSILENT /SUPPRESSMSGBOXES /LOG=\"" + registro + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(ruta) ?? ""
                };
                using (Process.Start(info))
                {
                    // No se espera: el instalador detiene este servicio para reemplazarlo.
                }

                instalando = true;
            }
            catch (Exception ex)
            {
                AnotarVersion("Version de DigLab: no se pudo buscar o instalar (" + ex.Message + ").", false);
                siguiente = ReintentoBusqueda;
            }
            finally
            {
                Interlocked.Exchange(ref buscando, 0);
                try
                {
                    Timer version = temporizadorVersion;
                    if (version != null && !instalando)
                    {
                        version.Change(siguiente, Timeout.InfiniteTimeSpan);
                    }
                }
                catch (ObjectDisposedException)
                {
                    // Se detuvo el vigilante mientras tanto.
                }
            }
        }

        /// <summary>"1.3.5.0" como lo ve la gente: "1.3.5".</summary>
        private static string Mostrar(string version)
        {
            return version != null && version.EndsWith(".0", StringComparison.Ordinal) && version.Split('.').Length == 4
                ? version.Substring(0, version.Length - 2) : version;
        }

        /// <summary>
        /// Como va la actualizacion, para Mantenimiento y el boton del kiosco (lo lee
        /// DigLab.exe --revisar-ordenes): junto a DigLab.exe, donde un estudiante no escribe.
        /// </summary>
        private static void EscribirEstado(string texto)
        {
            try
            {
                string carpeta = Path.GetDirectoryName(RutaDigLab()) ?? "";
                File.WriteAllText(Path.Combine(carpeta, "estado_actualizacion.txt"), texto, new UTF8Encoding(false));
            }
            catch (Exception)
            {
                // Solo informa.
            }
        }

        private static void BorrarSinFallar(string ruta)
        {
            try
            {
                if (File.Exists(ruta))
                {
                    File.Delete(ruta);
                }
            }
            catch (Exception)
            {
                // La siguiente descarga lo reemplaza.
            }
        }

        /// <summary>
        /// "Actualizar a la ..." del inicio de sesion del kiosco (Actualizador.PedirInstalarAhora):
        /// se busca e instala ya, sin esperar los 10 minutos. Vale tambien para reintentar una
        /// version que no quedo: lo pidio una persona frente al equipo.
        /// </summary>
        private void AtenderPedidoDeActualizar()
        {
            string pedido = Path.Combine(SesionActiva.Carpeta, ArchivoPedido);
            if (simular || !File.Exists(pedido))
            {
                return;
            }

            try
            {
                File.Delete(pedido);
            }
            catch (Exception ex)
            {
                Log.Aviso("No se pudo borrar el pedido de actualizar: " + ex.Message);
                return;
            }

            Log.Info("Desde el kiosco pidieron instalar ya la version nueva de DigLab.");
            OlvidarIntento();
            ultimaBusqueda = null;
            Task.Run(() => BuscarVersion());
        }

        private const string ArchivoPedido = "actualizar_ahora.txt";

        private static void OlvidarIntento()
        {
            try
            {
                using (RegistryKey equipo = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey clave = equipo.OpenSubKey(ClaveDigLab, true))
                {
                    if (clave != null)
                    {
                        clave.DeleteValue(ValorIntento, false);
                    }
                }
            }
            catch (Exception)
            {
                // Si no se puede, vale la espera de siempre.
            }
        }

        private void AnotarVersion(string texto, bool bien)
        {
            if (texto == ultimaBusqueda)
            {
                return;
            }

            ultimaBusqueda = texto;
            if (bien)
            {
                Log.Info(texto);
            }
            else
            {
                Log.Aviso(texto);
            }
        }

        /// <summary>
        /// Nadie usa el equipo: ningun estudiante con su sesion liberada (la hora de salida que
        /// recuerda el vigilante) y sin escritorio abierto en la consola (explorer.exe corre
        /// solo tras la bitacora o el acceso de emergencia; en el inicio de sesion del kiosco,
        /// la pantalla es DigLab).
        /// </summary>
        private bool EquipoLibre(out string porQue)
        {
            lock (candado)
            {
                if (recordada != null)
                {
                    porQue = "lo usa " + recordada.Usuario + " hasta las " + recordada.FinLocal.ToString("HH:mm");
                    return false;
                }
            }

            if (HayEscritorioEnConsola())
            {
                porQue = "hay un escritorio abierto";
                return false;
            }

            porQue = "";
            return true;
        }

        /// <summary>explorer.exe corre en la sesion de la consola: alguien tiene el escritorio abierto.</summary>
        private static bool HayEscritorioEnConsola()
        {
            int consola = SesionConsolaActiva();
            bool hay = false;
            foreach (Process explorador in Process.GetProcessesByName("explorer"))
            {
                using (explorador)
                {
                    hay |= explorador.SessionId == consola;
                }
            }

            return hay;
        }

        // --- Apagar desde la administracion (ordenes_equipos, db/29) ----------------

        /// <summary>
        /// Cada minuto (mas unos segundos al azar): DigLab.exe --revisar-ordenes (como SYSTEM)
        /// deja en la base el estado de este equipo (db/30, Mantenimiento) y dice, una linea
        /// por cosa, las ordenes de la administracion para su laboratorio:
        ///   APAGAR id      se apaga con shutdown.exe y el aviso de Windows: 2 minutos si alguien
        ///                  usa el equipo, unos segundos si esta libre. Cada orden se cumple una
        ///                  vez (HKLM\SOFTWARE\DigLab\OrdenCumplida) y queda en su estado.
        ///   REINICIAR id   lo mismo, pero se reinicia (1.4.2).
        ///   SUSPENDER id   se suspende si esta libre; si alguien lo usa, al terminar su clase
        ///                  (cerrando su sesion, en lugar de reiniciar). Una vez por orden (1.4.3).
        ///   ACTUALIZAR id  "Actualizar ya": se busca e instala la version nueva sin esperar.
        ///   KIOSCO SI|NO   si se volvio a poner el kiosco y este equipo lo tenia quitado (el
        ///                  escritorio abierto sin bitacora), se reinicia con aviso.
        ///   AL_TERMINAR REINICIAR|SUSPENDER  que hacer al terminar cada clase (Mantenimiento).
        /// Todo en la conexion que ya abria: no agrega conexiones (pedido del 2026-11-16).
        /// </summary>
        internal void RevisarOrdenes()
        {
            if (Interlocked.Exchange(ref revisandoOrdenes, 1) == 1)
            {
                return;
            }

            bool sinTabla = false;
            try
            {
                int codigo;
                string dicho;
                string resultado = LanzarDigLab(RutaDigLab(), ArgumentoOrdenes + ArgumentosDeEstado(), EsperaOrdenes, out codigo, out dicho);
                // La base sin db/29 (codigo 3): se vuelve a mirar en 10 minutos, no cada minuto.
                sinTabla = codigo == 3;
                // Al log solo cuando cambia: cada minuto, "Sin ordenes" lo llenaria.
                AnotarOrden("Ordenes de la administracion: " + resultado.Replace('\n', ' ').Replace('\r', ' '),
                    codigo == 0 || codigo == 3 || codigo == CodigoApagar || codigo == CodigoReiniciar);
                if (codigo != 0 && codigo != CodigoApagar && codigo != CodigoReiniciar)
                {
                    return;
                }

                bool conSuspender = false;
                foreach (string linea in dicho.Split('\n'))
                {
                    string[] partes = linea.Trim().Split(' ');
                    if (partes.Length != 2)
                    {
                        continue;
                    }

                    switch (partes[0])
                    {
                        case "APAGAR":
                            AtenderApagar(partes[1]);
                            break;
                        case "REINICIAR":
                            AtenderApagar(partes[1], true);
                            break;
                        case "SUSPENDER":
                            conSuspender = true;
                            AtenderSuspender(partes[1]);
                            break;
                        case "ACTUALIZAR":
                            AtenderActualizarYa(partes[1]);
                            break;
                        case "KIOSCO":
                            AtenderKiosco(partes[1] == "SI");
                            break;
                        case "AL_TERMINAR":
                            AtenderAlTerminar(partes[1] == "SUSPENDER");
                            break;
                    }
                }

                // La orden de suspender caduco (o la de apagar o reiniciar la tapa): ya no se espera.
                if (!conSuspender && ordenSuspender != null)
                {
                    Log.Info("La orden de suspender " + ordenSuspender + " ya no esta vigente: este equipo ya no la espera.");
                    ordenSuspender = null;
                    EscribirAlTerminar();
                }
            }
            catch (Exception ex)
            {
                AnotarOrden("Ordenes de la administracion: no se pudieron revisar (" + ex.Message + ").", false);
            }
            finally
            {
                Interlocked.Exchange(ref revisandoOrdenes, 0);
                try
                {
                    Timer ordenes = temporizadorOrdenes;
                    if (ordenes != null)
                    {
                        ordenes.Change(sinTabla ? PeriodoBusqueda : PeriodoOrdenes + ConAzar(), Timeout.InfiniteTimeSpan);
                    }
                }
                catch (ObjectDisposedException)
                {
                    // Se detuvo el vigilante mientras tanto.
                }
            }
        }

        private static TimeSpan ConAzar()
        {
            lock (Azar)
            {
                return TimeSpan.FromSeconds(Azar.Next(0, AzarOrdenesSegundos + 1));
            }
        }

        /// <summary>
        /// Lo que se le pasa a DigLab.exe --revisar-ordenes sobre este equipo: " --estado en_uso
        /// --en-uso 1800" (con su bitacora, hasta su hora de salida), " --estado sin_kiosco" o
        /// " --estado emergencia" (el escritorio abierto sin bitacora), " --estado escritorio"
        /// (hay escritorio y no se sabe por que) o " --estado libre".
        /// </summary>
        private string ArgumentosDeEstado()
        {
            lock (candado)
            {
                if (recordada != null)
                {
                    int segundos = (int)Math.Max(0, (recordada.FinLocal - DateTime.Now).TotalSeconds);
                    return " --estado en_uso --en-uso " + segundos;
                }
            }

            string motivo = SesionActiva.EscritorioLibre();
            if (motivo != null)
            {
                return " --estado " + motivo;
            }

            return " --estado " + (HayEscritorioEnConsola() ? "escritorio" : "libre");
        }

        /// <summary>Una orden de apagar (o de reiniciar, 1.4.2) de la administracion, una sola vez.</summary>
        private void AtenderApagar(string orden, bool reiniciar = false)
        {
            if (OrdenYaCumplida(orden))
            {
                return;
            }

            string verbo = reiniciar ? "reiniciaria" : "apagaria";
            string porQue;
            bool libre = EquipoLibre(out porQue);
            int segundos = libre ? SegundosAvisoLibre : SegundosAvisoEnUso;
            if (simular)
            {
                Log.Aviso("SIMULACION: aqui se " + verbo + " el equipo (orden " + orden + " de la administracion, en " + segundos + " s"
                    + (libre ? "" : "; " + porQue) + ").");
                MarcarOrdenCumplida(orden);
                return;
            }

            Log.Info("La administracion mando " + (reiniciar ? "reiniciar" : "apagar") + " los equipos (orden " + orden + "): se "
                + (reiniciar ? "reinicia" : "apaga") + " en " + segundos + " s" + (libre ? "." : " (" + porQue + "; Windows le avisa)."));
            MarcarOrdenCumplida(orden);
            if (!EjecutarShutdown(reiniciar ? ArgumentosDeReinicioPorOrden(segundos) : ArgumentosDeApagado(segundos)))
            {
                // Que se reintente en la siguiente vuelta.
                OlvidarOrdenCumplida();
                return;
            }

            // En su estado, para Mantenimiento: la cumplio y se esta apagando (o reiniciando). Una
            // conexion mas, una sola vez por orden.
            int codigo;
            string dicho;
            LanzarDigLab(RutaDigLab(), ArgumentoOrdenes + " --estado " + (reiniciar ? "reiniciando" : "apagando") + " --cumplida " + orden,
                EsperaOrdenes, out codigo, out dicho);
        }

        /// <summary>
        /// Una orden de suspender de la administracion (1.4.3), una sola vez: si nadie usa el equipo,
        /// se suspende ya; si alguien lo usa, se espera a que termine su clase (AlTerminarLaClase
        /// cierra su sesion y suspende, en lugar de reiniciar) o a que quede libre (cada minuto se
        /// vuelve a mirar). A nadie se le corta.
        /// </summary>
        private void AtenderSuspender(string orden)
        {
            if (SuspensionYaCumplida(orden))
            {
                if (ordenSuspender != null)
                {
                    ordenSuspender = null;
                    EscribirAlTerminar();
                }

                return;
            }

            bool nueva = ordenSuspender != orden;
            ordenSuspender = orden;
            if (nueva)
            {
                // Para que DigLab, en la sesion del estudiante, no reinicie al terminar la clase.
                EscribirAlTerminar();
            }

            string porQue;
            if (!EquipoLibre(out porQue))
            {
                if (nueva)
                {
                    Log.Info("La administracion mando suspender los equipos (orden " + orden + "): " + porQue
                        + "; se suspende al terminar su clase o al quedar libre.");
                }

                return;
            }

            if (simular)
            {
                Log.Aviso("SIMULACION: aqui se suspenderia el equipo (orden " + orden + " de la administracion).");
                MarcarSuspensionCumplida(orden);
                ordenSuspender = null;
                EscribirAlTerminar();
                return;
            }

            Log.Info("La administracion mando suspender los equipos (orden " + orden + "): este equipo esta libre, se suspende.");
            ProgramarSuspension(EsperaParaSuspenderLibre);
        }

        /// <summary>"Actualizar ya" de la administracion: se busca e instala ya (si nadie usa el equipo), una vez por orden.</summary>
        private void AtenderActualizarYa(string orden)
        {
            if (orden == ultimaActualizarYa || simular)
            {
                return;
            }

            ultimaActualizarYa = orden;
            Log.Info("La administracion mando actualizar ya (orden " + orden + "): se busca la version nueva de DigLab.");
            OlvidarIntento();
            ultimaBusqueda = null;
            Task.Run(() => BuscarVersion());
        }

        /// <summary>
        /// Si la administracion volvio a poner el kiosco y este equipo tiene el escritorio
        /// abierto porque se lo habia quitado (sin bitacora de nadie), se reinicia con 2
        /// minutos de aviso y vuelve al inicio de sesion. Una vez por arranque.
        /// </summary>
        private void AtenderKiosco(bool kioscoPuesto)
        {
            if (!kioscoPuesto || reiniciandoPorKiosco || SesionActiva.EscritorioLibre() != SesionActiva.MotivoSinKiosco)
            {
                return;
            }

            lock (candado)
            {
                if (recordada != null)
                {
                    return;
                }
            }

            reiniciandoPorKiosco = true;
            if (simular)
            {
                Log.Aviso("SIMULACION: aqui se reiniciaria el equipo porque la administracion volvio a poner el kiosco.");
                return;
            }

            Log.Info("La administracion volvio a poner el kiosco: este equipo (con el escritorio abierto sin bitacora) se reinicia en "
                + SegundosAvisoEnUso + " s.");
            if (EjecutarShutdown("/r /f /t " + SegundosAvisoEnUso + " /d p:0:0 /c \"DigLab: La administración volvió a poner el kiosco. "
                + "Guarda tu trabajo: este equipo se reinicia en " + (SegundosAvisoEnUso / 60) + " minutos.\""))
            {
                SesionActiva.BorrarEscritorioLibre();
            }
            else
            {
                reiniciandoPorKiosco = false;
            }
        }

        /// <summary>
        /// Lo que se le pasa a shutdown.exe: apagar (/s) en esos segundos, cerrando los
        /// programas (/f), como apagado planeado y con el porque, que Windows ensena a quien
        /// usa el equipo, con sus acentos.
        /// </summary>
        internal static string ArgumentosDeApagado(int segundos)
        {
            string mensaje = segundos >= 60
                ? "La administración apaga los equipos del laboratorio. Guarda tu trabajo: este equipo se apaga en "
                  + (segundos / 60) + " minutos."
                : "La administración apaga los equipos del laboratorio.";
            return "/s /f /t " + segundos + " /d p:0:0 /c \"DigLab: " + mensaje + "\"";
        }

        /// <summary>Como ArgumentosDeApagado, pero reiniciar (/r): "Reiniciar sus equipos..." de la administracion (1.4.2).</summary>
        internal static string ArgumentosDeReinicioPorOrden(int segundos)
        {
            string mensaje = segundos >= 60
                ? "La administración reinicia los equipos del laboratorio. Guarda tu trabajo: este equipo se reinicia en "
                  + (segundos / 60) + " minutos."
                : "La administración reinicia los equipos del laboratorio.";
            return "/r /f /t " + segundos + " /d p:0:0 /c \"DigLab: " + mensaje + "\"";
        }

        /// <summary>shutdown.exe con esos argumentos. True si quedo en marcha (o ya habia uno en marcha).</summary>
        private static bool EjecutarShutdown(string argumentos)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), argumentos)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process proceso = Process.Start(info))
                {
                    if (!proceso.WaitForExit(30000))
                    {
                        Log.Aviso("shutdown.exe no termino en 30 s.");
                        return false;
                    }

                    if (proceso.ExitCode == 0 || proceso.ExitCode == ErrorApagadoEnCurso)
                    {
                        return true;
                    }

                    Log.Aviso("shutdown.exe " + argumentos.Substring(0, Math.Min(8, argumentos.Length)) + " salio con el codigo " + proceso.ExitCode + ".");
                    return false;
                }
            }
            catch (Exception ex)
            {
                Log.Error("shutdown.exe por orden de la administracion", ex);
                return false;
            }
        }

        private void AnotarOrden(string texto, bool bien)
        {
            if (texto == ultimaOrden)
            {
                return;
            }

            ultimaOrden = texto;
            if (bien)
            {
                Log.Info(texto);
            }
            else
            {
                Log.Aviso(texto);
            }
        }

        private const string ValorOrden = "OrdenCumplida";

        private static bool OrdenYaCumplida(string orden)
        {
            try
            {
                using (RegistryKey equipo = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey clave = equipo.OpenSubKey(ClaveDigLab))
                {
                    return clave != null && Convert.ToString(clave.GetValue(ValorOrden)) == orden;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void MarcarOrdenCumplida(string orden)
        {
            try
            {
                using (RegistryKey equipo = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey clave = equipo.CreateSubKey(ClaveDigLab))
                {
                    clave.SetValue(ValorOrden, orden, RegistryValueKind.String);
                }
            }
            catch (Exception ex)
            {
                Log.Aviso("No se pudo anotar la orden " + orden + " como cumplida: " + ex.Message);
            }
        }

        private static void OlvidarOrdenCumplida()
        {
            try
            {
                using (RegistryKey equipo = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey clave = equipo.OpenSubKey(ClaveDigLab, true))
                {
                    if (clave != null)
                    {
                        clave.DeleteValue(ValorOrden, false);
                    }
                }
            }
            catch (Exception)
            {
                // Se intentara con la marca puesta: la orden caduca sola.
            }
        }

        // Aparte de OrdenCumplida: una orden de suspender vale todo el dia y el equipo sigue encendido
        // (no se reinicia), asi que si la marca la pisara una de apagar, al despertar se volveria a suspender.
        private const string ValorSuspension = "SuspensionCumplida";

        private static bool SuspensionYaCumplida(string orden)
        {
            try
            {
                using (RegistryKey equipo = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey clave = equipo.OpenSubKey(ClaveDigLab))
                {
                    return clave != null && Convert.ToString(clave.GetValue(ValorSuspension)) == orden;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void MarcarSuspensionCumplida(string orden)
        {
            try
            {
                using (RegistryKey equipo = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey clave = equipo.CreateSubKey(ClaveDigLab))
                {
                    clave.SetValue(ValorSuspension, orden, RegistryValueKind.String);
                }
            }
            catch (Exception ex)
            {
                Log.Aviso("No se pudo anotar la orden de suspender " + orden + " como cumplida: " + ex.Message);
            }
        }

        private const string ClaveDigLab = @"SOFTWARE\DigLab";
        private const string ValorIntento = "ActualizacionIntentada";

        /// <summary>
        /// Si ya se intento instalar esa version y sigue aqui (no quedo): cuando fue el ultimo
        /// intento (UTC) y cuantos van. HKLM\SOFTWARE\DigLab\ActualizacionIntentada =
        /// "version|ticks|veces" (las de antes de 1.3.5 no traen veces: cuentan como 1).
        /// </summary>
        private static bool IntentoAnterior(string version, out DateTime cuando, out int veces)
        {
            cuando = DateTime.MinValue;
            veces = 0;
            try
            {
                using (RegistryKey equipo = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey clave = equipo.OpenSubKey(ClaveDigLab))
                {
                    string[] valor = Convert.ToString(clave == null ? null : clave.GetValue(ValorIntento)).Split('|');
                    long marca;
                    if (valor.Length < 2 || valor[0] != version || !long.TryParse(valor[1], out marca))
                    {
                        return false;
                    }

                    cuando = new DateTime(marca, DateTimeKind.Utc);
                    if (valor.Length < 3 || !int.TryParse(valor[2], out veces) || veces < 1)
                    {
                        veces = 1;
                    }

                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void MarcarIntento(string version)
        {
            DateTime cuando;
            int veces;
            int estas = IntentoAnterior(version, out cuando, out veces) ? veces + 1 : 1;
            try
            {
                using (RegistryKey equipo = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey clave = equipo.CreateSubKey(ClaveDigLab))
                {
                    clave.SetValue(ValorIntento, version + "|" + DateTime.UtcNow.Ticks + "|" + estas, RegistryValueKind.String);
                }
            }
            catch (Exception ex)
            {
                Log.Aviso("No se pudo anotar el intento de instalar DigLab " + version + ": " + ex.Message);
            }
        }

        private static string HuellaDe(string ruta)
        {
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            using (FileStream archivo = File.OpenRead(ruta))
            {
                StringBuilder texto = new StringBuilder(64);
                foreach (byte b in sha.ComputeHash(archivo))
                {
                    texto.Append(b.ToString("x2"));
                }

                return texto.ToString();
            }
        }

        public void Dispose()
        {
            Detener();
        }

        internal void Revisar()
        {
            // Si la revision anterior sigue en curso (p. ej. WTSSendMessage lento),
            // esta se salta; la siguiente llega en 10 s.
            if (!Monitor.TryEnter(candado))
            {
                return;
            }

            try
            {
                RevisarInterno();
            }
            catch (Exception ex)
            {
                Log.Error("Revision del vigilante", ex);
            }
            finally
            {
                Monitor.Exit(candado);
            }
        }

        private void RevisarInterno()
        {
            AtenderPedidoDeActualizar();
            DateTime ahora = DateTime.Now;
            DateTime arranque = SesionActiva.ArranqueActual();
            int sesionConsola = SesionConsolaActiva();

            SesionActiva sesion = Elegir(SesionActiva.Leer(), ahora, arranque, sesionConsola);
            if (sesion == null)
            {
                return;
            }

            if (ahora >= sesion.FinLocal)
            {
                AlTerminarLaClase(sesion);
                return;
            }

            // DigLab avisa con su propia ventana mientras vive; el vigilante solo
            // avisa si DigLab ya no esta (latido viejo).
            if (!avisada && ahora >= sesion.FinLocal - AvisoAntes && !sesion.LatidoReciente(ahora))
            {
                avisada = true;
                EnviarAviso(sesion);
            }
        }

        /// <summary>
        /// Decide con que sesion se trabaja: la del archivo si es vigente y no
        /// contradice a la recordada; la recordada si el archivo desaparecio o
        /// fue alargado. Devuelve null si no hay nada que vigilar.
        /// </summary>
        private SesionActiva Elegir(SesionActiva enArchivo, DateTime ahora, DateTime arranque, int sesionConsola)
        {
            if (recordada != null && recordada.Evaluar(ahora, arranque, sesionConsola) != SesionActiva.Vigencia.Vigente)
            {
                Log.Info("La sesion recordada de " + recordada.Usuario + " ya no aplica; se olvida.");
                Olvidar();
            }

            if (enArchivo == null)
            {
                if (recordada != null && ultimoMotivoIgnorado != "sin-archivo")
                {
                    ultimoMotivoIgnorado = "sin-archivo";
                    Log.Aviso("El traspaso desaparecio o no se puede leer antes de la hora de salida; se mantiene la sesion recordada de "
                        + recordada.Usuario + " hasta " + recordada.FinLocal.ToString("HH:mm") + ".");
                }

                return recordada;
            }

            SesionActiva.Vigencia vigencia = enArchivo.Evaluar(ahora, arranque, sesionConsola);
            if (vigencia != SesionActiva.Vigencia.Vigente)
            {
                string motivo = vigencia.ToString();
                if (ultimoMotivoIgnorado != motivo)
                {
                    ultimoMotivoIgnorado = motivo;
                    Log.Info("Traspaso ignorado (" + motivo + "): " + enArchivo.Usuario + " hasta " + enArchivo.FinLocal.ToString("dd/MM HH:mm")
                        + ", sesion Windows " + enArchivo.SesionWindows + " (consola activa: " + sesionConsola + ").");
                }

                if (vigencia == SesionActiva.Vigencia.Caducada || vigencia == SesionActiva.Vigencia.DeOtroArranque)
                {
                    SesionActiva.Borrar();
                }

                return recordada;
            }

            ultimoMotivoIgnorado = null;

            if (recordada == null)
            {
                recordada = enArchivo;
                avisada = false;
                anomaliaAvisada = null;
                Log.Info("Sesion liberada: " + enArchivo.Usuario + " con el codigo " + enArchivo.Codigo + " hasta "
                    + enArchivo.FinLocal.ToString("HH:mm") + " (sesion Windows " + enArchivo.SesionWindows + ").");
                return recordada;
            }

            // Ya hay una sesion recordada en esta misma sesion de Windows. Se toma
            // el latido nuevo y la hora de salida solo puede ACORTARSE, nunca
            // alargarse, ni con el mismo codigo ni con otro. Un alumno distinto
            // llega siempre tras un cierre de sesion de Windows, y ese cierre
            // olvida la recordada (SesionCambio, o cambia el id de sesion); un
            // archivo con otro usuario/codigo sin cierre de por medio solo puede
            // ser el archivo manipulado.
            recordada.Latido = enArchivo.Latido;
            if (enArchivo.FinLocal < recordada.FinLocal)
            {
                Log.Info("La hora de salida se adelanto a " + enArchivo.FinLocal.ToString("HH:mm") + ".");
                recordada.FinLocal = enArchivo.FinLocal;
            }

            string anomalia = null;
            if (!recordada.EsLaMisma(enArchivo))
            {
                anomalia = "El traspaso cambio a " + enArchivo.Usuario + " / " + enArchivo.Codigo + " (hasta "
                    + enArchivo.FinLocal.ToString("HH:mm") + ") sin cierre de sesion de Windows de por medio";
            }
            else if (enArchivo.FinLocal > recordada.FinLocal)
            {
                anomalia = "El traspaso intenta alargar la hora de salida a " + enArchivo.FinLocal.ToString("HH:mm");
            }

            if (anomalia != null && anomalia != anomaliaAvisada)
            {
                anomaliaAvisada = anomalia;
                Log.Aviso(anomalia + "; se mantiene la sesion recordada de " + recordada.Usuario
                    + " hasta " + recordada.FinLocal.ToString("HH:mm") + ".");
            }

            return recordada;
        }

        private void Olvidar()
        {
            recordada = null;
            avisada = false;
            ultimoMotivoIgnorado = null;
            anomaliaAvisada = null;
        }

        /// <summary>
        /// Windows cerro o abrio una sesion (lo notifica el servicio; en modo
        /// consola no llega). Si es la sesion recordada, se olvida y se borra su
        /// traspaso: el siguiente alumno llega siempre por aqui.
        /// </summary>
        public void SesionCambio(int sesionWindows, string motivo)
        {
            lock (candado)
            {
                if (recordada != null && recordada.SesionWindows == sesionWindows)
                {
                    // Con "suspender", DigLab cierra la sesion al terminar la clase (no reinicia);
                    // si se adelanto al vigilante, el equipo se suspende igual.
                    bool alTerminar = SuspenderAlTerminarAhora && motivo == "SessionLogoff"
                        && DateTime.Now >= recordada.FinLocal - TimeSpan.FromSeconds(30);
                    Log.Info("Sesion de Windows " + sesionWindows + " (" + motivo + "): se olvida la sesion recordada de "
                        + recordada.Usuario + " y se borra su traspaso.");
                    SesionActiva.Borrar();
                    Olvidar();
                    if (alTerminar && !simular)
                    {
                        Log.Info("Termino la clase y DigLab cerro la sesion: el equipo se suspende al volver al inicio de sesion.");
                        ProgramarSuspension(EsperaParaSuspender);
                    }
                }
            }
        }

        /// <summary>
        /// La hora de salida es el fin de la clase con la que el alumno registro: se
        /// REINICIA el equipo (pedido del 2026-11-07: "cuando acabe una clase se reinicie
        /// la pc. No por hora, debe ser por clase"); con Deep Freeze vuelve limpio para la
        /// siguiente. Si Windows no acepta el reinicio, se cierra la sesion, como antes; si
        /// tampoco, se reintenta en la siguiente revision.
        /// </summary>
        private void AlTerminarLaClase(SesionActiva sesion)
        {
            if (simular)
            {
                Log.Aviso("SIMULACION: aqui se " + (SuspenderAlTerminarAhora ? "cerraria la sesion y se suspenderia" : "reiniciaria")
                    + " el equipo (termino la clase de " + sesion.Usuario + ", sesion de Windows " + sesion.SesionWindows + ").");
            }
            else if (SuspenderAlTerminarAhora && CerrarParaSuspender(sesion))
            {
                ProgramarSuspension(EsperaParaSuspender);
            }
            else
            {
                Log.Info("Hora de salida: termino la clase de " + sesion.Usuario + "; se reinicia el equipo.");
                if (!Reiniciar())
                {
                    Log.Aviso("No se pudo reiniciar: se cierra la sesion de Windows " + sesion.SesionWindows + ".");
                    if (!WTSLogoffSession(IntPtr.Zero, sesion.SesionWindows, false))
                    {
                        Log.Aviso("WTSLogoffSession fallo con el error " + Marshal.GetLastWin32Error() + "; se reintentara.");
                        return;
                    }
                }
            }

            SesionActiva.Borrar();
            Olvidar();
        }

        /// <summary>
        /// Lo que se le pasa a shutdown.exe: reiniciar (/r) ya (/t 0), cerrando los
        /// programas sin preguntar (/f; si no, uno con un documento sin guardar pararia el
        /// reinicio y el alumno lo podria cancelar), como reinicio planeado.
        /// </summary>
        internal const string ArgumentosDeReinicio = "/r /f /t 0 /d p:0:0 /c \"DigLab: termin\u00f3 la clase.\"";

        // shutdown.exe cuando ya hay un apagado o reinicio en marcha (DigLab lo pidio antes).
        private const int ErrorApagadoEnCurso = 1115;

        /// <summary>Pide el reinicio con shutdown.exe, de Windows. True si quedo en marcha.</summary>
        private static bool Reiniciar()
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), ArgumentosDeReinicio)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process proceso = Process.Start(info))
                {
                    if (!proceso.WaitForExit(30000))
                    {
                        Log.Aviso("shutdown.exe no termino en 30 s.");
                        return false;
                    }

                    if (proceso.ExitCode == 0 || proceso.ExitCode == ErrorApagadoEnCurso)
                    {
                        return true;
                    }

                    Log.Aviso("shutdown.exe /r salio con el codigo " + proceso.ExitCode + ".");
                    return false;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Reiniciar el equipo al terminar la clase", ex);
                return false;
            }
        }

        // --- Suspender al terminar la clase (Mantenimiento, db/30, 2026-11-23) ------------

        /// <summary>
        /// Junto a DigLab.exe (donde un estudiante no escribe): "suspender" o "reiniciar". Lo lee
        /// DigLab en la sesion del estudiante, que al terminar la clase reinicia el equipo como
        /// respaldo del vigilante; con "suspender" solo cierra la sesion.
        /// </summary>
        private const string ArchivoAlTerminar = "al_terminar_la_clase.txt";

        // Lo que tarda en cerrarse la sesion del estudiante y en volver el inicio de sesion del
        // kiosco (el inicio automatico de Windows) antes de suspender.
        private static readonly TimeSpan EsperaParaSuspender = TimeSpan.FromSeconds(45);

        // Con la orden de suspender y el equipo libre: casi ya.
        private static readonly TimeSpan EsperaParaSuspenderLibre = TimeSpan.FromSeconds(5);

        /// <summary>Lo que eligio la administracion para este laboratorio, en memoria y en el archivo para DigLab.</summary>
        private void AtenderAlTerminar(bool suspender)
        {
            if (suspender != suspenderAlTerminar)
            {
                Log.Info("Al terminar cada clase, este equipo " + (suspender ? "cierra la sesion del estudiante y se suspende" : "se reinicia")
                    + " (lo eligio la administracion en Mantenimiento).");
            }

            suspenderAlTerminar = suspender;
            EscribirAlTerminar();
        }

        /// <summary>
        /// Deja a DigLab, junto a DigLab.exe, que hacer al terminar la clase: "suspender" si lo eligio
        /// la administracion o si hay una orden de suspender pendiente; si no, "reiniciar".
        /// </summary>
        private void EscribirAlTerminar()
        {
            try
            {
                string ruta = Path.Combine(Path.GetDirectoryName(RutaDigLab()) ?? "", ArchivoAlTerminar);
                string texto = SuspenderAlTerminarAhora ? "suspender" : "reiniciar";
                if (!File.Exists(ruta) || File.ReadAllText(ruta).Trim() != texto)
                {
                    File.WriteAllText(ruta, texto, new UTF8Encoding(false));
                }
            }
            catch (Exception ex)
            {
                AnotarOrden("No se pudo dejar a DigLab lo que hace al terminar la clase (" + ex.Message + ").", false);
            }
        }

        /// <summary>
        /// Al terminar la clase con "suspender": cierra la sesion de Windows del estudiante (sus
        /// programas se cierran sin preguntar, como al reiniciar). False si Windows no la cierra:
        /// entonces se reinicia, como siempre.
        /// </summary>
        private static bool CerrarParaSuspender(SesionActiva sesion)
        {
            Log.Info("Hora de salida: termino la clase de " + sesion.Usuario + "; se cierra su sesion y el equipo se suspende "
                + "(lo eligio la administracion).");
            if (WTSLogoffSession(IntPtr.Zero, sesion.SesionWindows, false))
            {
                return true;
            }

            Log.Aviso("WTSLogoffSession fallo con el error " + Marshal.GetLastWin32Error() + "; se reinicia, como siempre.");
            return false;
        }

        /// <summary>
        /// Espera a que el equipo vuelva al inicio de sesion y lo suspende, si mientras tanto nadie
        /// registro su bitacora ni abrio el escritorio. Si Windows no lo suspende (un equipo sin
        /// suspension, o con la "espera moderna"), se queda en el inicio de sesion: la sesion del
        /// estudiante ya se cerro. Antes deja en su estado "suspendido" (y la orden de suspender que
        /// cumple, si la hay), para Mantenimiento.
        /// </summary>
        private void ProgramarSuspension(TimeSpan espera)
        {
            if (Interlocked.Exchange(ref suspendiendo, 1) == 1)
            {
                return;
            }

            Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(espera).ConfigureAwait(false);
                    lock (candado)
                    {
                        if (recordada != null || SesionActiva.Leer() != null)
                        {
                            Log.Info("Alguien registro su bitacora antes de suspender: el equipo no se suspende.");
                            return;
                        }
                    }

                    string porQue;
                    if (!EquipoLibre(out porQue))
                    {
                        Log.Info("Antes de suspender, " + porQue + ": el equipo no se suspende.");
                        return;
                    }

                    // La orden que cumple (si la hay), una sola vez: al despertar no se vuelve a suspender.
                    string orden = ordenSuspender;
                    if (orden != null)
                    {
                        MarcarSuspensionCumplida(orden);
                        ordenSuspender = null;
                        EscribirAlTerminar();
                    }

                    int codigo;
                    string dicho;
                    LanzarDigLab(RutaDigLab(), ArgumentoOrdenes + " --estado suspendido" + (orden != null ? " --cumplida " + orden : ""),
                        EsperaOrdenes, out codigo, out dicho);
                    Suspender();
                }
                catch (Exception ex)
                {
                    Log.Error("Suspender el equipo al terminar la clase", ex);
                }
                finally
                {
                    Interlocked.Exchange(ref suspendiendo, 0);
                }
            });
        }

        private static void Suspender()
        {
            if (!HabilitarApagado())
            {
                Log.Aviso("Sin el privilegio de apagar no se puede suspender: el equipo se queda en el inicio de sesion.");
                return;
            }

            Log.Info("Se suspende el equipo.");
            // Vuelve cuando el equipo despierta.
            if (!SetSuspendState(false, false, false))
            {
                Log.Aviso("Windows no suspendio el equipo (error " + Marshal.GetLastWin32Error() + "): se queda en el inicio de sesion.");
                return;
            }

            Log.Info("El equipo desperto de la suspension.");
        }

        /// <summary>El servicio (SYSTEM) tiene el privilegio de apagar, pero deshabilitado: hay que pedirlo para suspender.</summary>
        private static bool HabilitarApagado()
        {
            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out token))
                {
                    return false;
                }

                LUID luid;
                if (!LookupPrivilegeValue(null, "SeShutdownPrivilege", out luid))
                {
                    return false;
                }

                TOKEN_PRIVILEGES privilegios = new TOKEN_PRIVILEGES
                {
                    PrivilegeCount = 1,
                    Privilegio = new LUID_AND_ATTRIBUTES { Luid = luid, Attributes = SE_PRIVILEGE_ENABLED }
                };

                // Devuelve true aunque no lo asigne: el ultimo error dice si de verdad se activo.
                bool llamada = AdjustTokenPrivileges(token, false, ref privilegios, Marshal.SizeOf(typeof(TOKEN_PRIVILEGES)), IntPtr.Zero, IntPtr.Zero);
                return llamada && Marshal.GetLastWin32Error() != ERROR_NOT_ALL_ASSIGNED;
            }
            finally
            {
                if (token != IntPtr.Zero)
                {
                    CloseHandle(token);
                }
            }
        }

        private const int TOKEN_ADJUST_PRIVILEGES = 0x0020;
        private const int TOKEN_QUERY = 0x0008;
        private const uint SE_PRIVILEGE_ENABLED = 0x00000002;
        private const int ERROR_NOT_ALL_ASSIGNED = 1300;

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID_AND_ATTRIBUTES
        {
            public LUID Luid;
            public uint Attributes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID_AND_ATTRIBUTES Privilegio;
        }

        // BOOLEAN de un byte, no BOOL: sin MarshalAs, la respuesta se leeria mal.
        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SetSuspendState([MarshalAs(UnmanagedType.I1)] bool hibernar,
            [MarshalAs(UnmanagedType.I1)] bool forzar, [MarshalAs(UnmanagedType.I1)] bool sinEventosParaDespertar);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr objeto);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr proceso, int acceso, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string sistema, string nombre, out LUID luid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr token, bool quitarTodos,
            ref TOKEN_PRIVILEGES nuevas, int tamano, IntPtr anteriores, IntPtr devuelto);

        /// <summary>
        /// Lo que lee la persona, con su acento (escrito \u00f3 porque este archivo es ASCII); el log, en
        /// ASCII. Con "Suspender" en Mantenimiento no se reinicia: se cierra su sesion (AlTerminarLaClase),
        /// como lo dice DigLab.
        /// </summary>
        private static string TextoDelAviso(string hora, bool suspender)
        {
            return "Tu sesi\u00f3n en este equipo termina a las " + hora + " y entonces "
                + (suspender ? "se cierra sola. " : "el equipo se reinicia. ") + "Guarda tu trabajo y cierra tus programas.";
        }

        private void EnviarAviso(SesionActiva sesion)
        {
            string titulo = "DigLab";
            string hora = sesion.FinLocal.ToString("HH:mm");
            bool suspender = SuspenderAlTerminarAhora;
            string mensaje = TextoDelAviso(hora, suspender);

            if (simular)
            {
                Log.Aviso("SIMULACION: aqui se avisaria en la sesion " + sesion.SesionWindows + " que la suya termina a las " + hora
                    + (suspender ? " y se cierra sola." : " y el equipo se reinicia."));
                return;
            }

            int respuesta;
            bool enviado = WTSSendMessage(IntPtr.Zero, sesion.SesionWindows, titulo, titulo.Length * 2, mensaje, mensaje.Length * 2,
                MB_OK | MB_ICONWARNING | MB_SETFOREGROUND | MB_TOPMOST, 0, out respuesta, false);
            if (enviado)
            {
                Log.Info("Aviso enviado a la sesion " + sesion.SesionWindows + " (DigLab no estaba para avisar).");
            }
            else
            {
                Log.Aviso("WTSSendMessage fallo con el error " + Marshal.GetLastWin32Error() + ".");
            }
        }

        /// <summary>
        /// Crea %ProgramData%\DigLab (y logs) y da permiso de Modificar a Usuarios:
        /// la cuenta de laboratorio es estandar y tiene que poder escribir el
        /// traspaso. Si no se puede (consola sin admin) se registra y se sigue.
        /// </summary>
        private static void AsegurarCarpeta()
        {
            try
            {
                DirectoryInfo carpeta = Directory.CreateDirectory(SesionActiva.Carpeta);
                Directory.CreateDirectory(Path.Combine(SesionActiva.Carpeta, "logs"));

                DirectorySecurity seguridad = carpeta.GetAccessControl();
                seguridad.AddAccessRule(new FileSystemAccessRule(
                    new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
                    FileSystemRights.Modify,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None,
                    AccessControlType.Allow));
                carpeta.SetAccessControl(seguridad);
            }
            catch (Exception ex)
            {
                Log.Aviso("No se pudo preparar " + SesionActiva.Carpeta + " con permiso para Usuarios: " + ex.Message);
            }
        }

        /// <summary>
        /// Para actualizar desde la propia cuenta del kiosco, el instalador le pide a Windows que
        /// no vuelva a abrir DigLab (AutoRestartShell=0) y lo devuelve al terminar. Si esa
        /// instalacion se cancela a medias, nadie lo devuelve: aqui, al arrancar, se repara.
        /// </summary>
        private void AsegurarReinicioDelShell()
        {
            if (simular)
            {
                return;
            }

            try
            {
                using (RegistryKey equipo = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey winlogon = equipo.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", true))
                {
                    if (winlogon != null && Convert.ToString(winlogon.GetValue("AutoRestartShell")) == "0")
                    {
                        winlogon.SetValue("AutoRestartShell", 1, RegistryValueKind.DWord);
                        Log.Aviso("AutoRestartShell estaba apagado (una actualizacion que no termino): se vuelve a encender.");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Aviso("No se pudo revisar AutoRestartShell: " + ex.Message);
            }
        }

        // --- Windows ------------------------------------------------------------

        private const int MB_OK = 0x00000000;
        private const int MB_ICONWARNING = 0x00000030;
        private const int MB_SETFOREGROUND = 0x00010000;
        private const int MB_TOPMOST = 0x00040000;

        [DllImport("kernel32.dll")]
        private static extern int WTSGetActiveConsoleSessionId();

        [DllImport("wtsapi32.dll", SetLastError = true)]
        private static extern bool WTSLogoffSession(IntPtr hServer, int sessionId, bool bWait);

        [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool WTSSendMessage(IntPtr hServer, int sessionId, string pTitle, int titleLength,
            string pMessage, int messageLength, int style, int timeout, out int pResponse, bool bWait);

        private static int SesionConsolaActiva()
        {
            return WTSGetActiveConsoleSessionId();
        }
    }
}
