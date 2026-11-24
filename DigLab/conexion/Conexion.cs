using System;
using System.Configuration;
using System.Data;
using System.Data.Common;
using System.Data.SqlClient;
using System.Text.RegularExpressions;
using System.Threading;
using DigLab.Infraestructura;

namespace DigLab
{
    internal class Conexion
    {
        // Entrada de <connectionStrings>; los datos reales viven en connections.config.
        private const string NombreConexion = "DigLab";

        // Permite sobrescribir la cadena sin editar archivos (util para despliegues).
        private const string VariableEntorno = "DIGLAB_CONNECTION_STRING";

        private const string Ayuda = "Copia 'connections.config.example' como 'connections.config' " +
            "junto al ejecutable y coloca ahi los datos de la base de datos.";

        // SqlClient espera 15 s por defecto antes de rendirse, y todas las consultas
        // van en el hilo de interfaz: con el servidor caido la ventana se congela ese
        // tiempo en cada consulta. En una red local 5 s es de sobra. Si la cadena ya
        // trae su propio timeout, se respeta.
        private const int TimeoutConexionSegundos = 5;

        // Las decisiones de horario usan el reloj del servidor, no el de la PC, en
        // la hora del centro de Mexico aunque el servidor este en UTC: lo hacen
        // Bd.Ahora, Bd.Hoy y Bd.HoraActual en cada consulta (en MySQL era el
        // SET time_zone de cada conexion). Esto solo es para el log.
        private const string ZonaHoraria = "-06:00";

        // Por encima de esto se avisa en el log: el modo sin conexion usa el
        // reloj de la PC y no cuadraria con el horario.
        private const int DesfaseRelojAvisoSegundos = 300;

        private readonly string sCadenaConexion;

        // La sesion de un encargado de laboratorio (solo consulta): mientras dura,
        // todo GetConexion va con la cuenta de solo lectura (CuentaDeConsulta), en
        // cualquier equipo. El envio de la cola sigue con la cuenta del equipo: es
        // trabajo del equipo, no de quien entro.
        private static volatile string cadenaDeSesion;

        public Conexion()
        {
            sCadenaConexion = AplicarAjustesPorDefecto(ObtenerCadenaConexion());
        }

        public ConexionBd GetConexion()
        {
            return Abrir(cadenaDeSesion ?? sCadenaConexion, 0);
        }

        /// <summary>Desde ahora, hasta cerrar la sesion, todo se lee con esta cadena (la de solo consulta).</summary>
        public static void UsarCuentaDeSesion(string cadena)
        {
            cadenaDeSesion = string.IsNullOrEmpty(cadena) ? null : AplicarAjustesPorDefecto(cadena);
        }

        /// <summary>Otra vez la cuenta del equipo (al cerrar la sesion o al entrar otro).</summary>
        public static void UsarCuentaDelEquipo()
        {
            cadenaDeSesion = null;
        }

        /// <summary>La sesion va con una cuenta propia (la de solo consulta).</summary>
        public static bool ConCuentaDeSesion
        {
            get { return cadenaDeSesion != null; }
        }

        /// <summary>Para quien arma otra cadena con el mismo servidor y la misma base (CuentaDeConsulta).</summary>
        internal static string CadenaDelEquipo()
        {
            return AplicarAjustesPorDefecto(ObtenerCadenaConexion());
        }

        /// <summary>Abre una cadena cualquiera con los ajustes de siempre (para probar la de solo consulta).</summary>
        internal static ConexionBd AbrirCadena(string cadena)
        {
            return Abrir(AplicarAjustesPorDefecto(cadena), 0);
        }

        /// <summary>
        /// Para el envio de la cola en segundo plano: ademas del tiempo de
        /// conexion, cada orden se rinde a los 15 s (el driver espera 30 por
        /// defecto). Asi un corte a media subida no deja el envio colgado.
        /// </summary>
        public ConexionBd GetConexionParaEnvio()
        {
            return Abrir(sCadenaConexion, 15);
        }

        private static ConexionBd Abrir(string cadena, int segundosPorOrden)
        {
            ConexionBd conexion = new ConexionBd(cadena);
            if (segundosPorOrden > 0)
            {
                conexion.TiempoDeComando = segundosPorOrden;
            }

            Vigilar(conexion);
            try
            {
                conexion.Open();
            }
            catch
            {
                conexion.Dispose();
                throw;
            }

            return conexion;
        }

        // ---------------------------------------------------------------------
        // Conexiones intermitentes (pedido del 2026-11-23: "las conexiones no deben
        // de estar sujetas a la base de datos, sino intermitentes")
        // ---------------------------------------------------------------------
        // Cerrar una conexion (el using de cada consulta) no la cierra en el servidor:
        // SqlClient la guarda en su pool para la siguiente y la suelta entre 4 y 8
        // minutos sin uso. Como el inicio de sesion del kiosco, el panel del
        // estudiante, el del docente y el de la administracion consultan cada 30 a 60
        // s, cada DigLab abierto se quedaria con una conexion todo el dia (en la
        // escuela, decenas de equipos). Ahora, a los SegundosParaSoltar sin usar
        // ninguna, se cierran las del pool: entre una revision y otra el equipo no
        // ocupa ninguna. Las consultas seguidas de una ventana que carga siguen usando
        // la misma, sin volver a conectarse cada vez.

        /// <summary>Lo que se espera sin consultas antes de soltar las conexiones guardadas.</summary>
        private const int SegundosParaSoltar = 10;

        // Cuando se abrio o se cerro la ultima (ticks UTC); 0: ya se soltaron.
        private static long ultimoUso;

        // Revisa cada 5 s, desde la primera conexion. Corre en un hilo del sistema,
        // nunca en el de la pantalla.
        private static Timer soltador;

        /// <summary>Anota el uso al abrirla y al cerrarla: lo que cuenta es cuanto lleva callada.</summary>
        private static void Vigilar(ConexionBd conexion)
        {
            MarcarUso();
            conexion.StateChange += (origen, cambio) =>
            {
                if (cambio.CurrentState == ConnectionState.Closed)
                {
                    MarcarUso();
                }
            };
        }

        private static void MarcarUso()
        {
            Interlocked.Exchange(ref ultimoUso, DateTime.UtcNow.Ticks);
            if (soltador == null)
            {
                Timer nuevo = new Timer(SoltarSiCallada, null, 5000, 5000);
                if (Interlocked.CompareExchange(ref soltador, nuevo, null) != null)
                {
                    nuevo.Dispose();
                }
            }
        }

        /// <summary>
        /// Si nadie abrio ni cerro una conexion en SegundosParaSoltar, cierra las que el
        /// pool guarda calladas. Las que estan en uso no se tocan: al cerrarlas se
        /// descartan en lugar de guardarse.
        /// </summary>
        private static void SoltarSiCallada(object estado)
        {
            long ultimo = Interlocked.Read(ref ultimoUso);
            if (ultimo == 0 || DateTime.UtcNow.Ticks - ultimo < SegundosParaSoltar * TimeSpan.TicksPerSecond)
            {
                return;
            }

            // Si alguien la uso justo ahora, se deja para la siguiente revision.
            if (Interlocked.CompareExchange(ref ultimoUso, 0, ultimo) != ultimo)
            {
                return;
            }

            try
            {
                ConexionBd.ClearAllPools();
            }
            catch (Exception ex)
            {
                Log.Aviso("No se pudieron soltar las conexiones guardadas: " + ex.Message);
            }
        }

        /// <summary>
        /// Abre y cierra una conexion de prueba. Si algo falla (configuracion,
        /// red, credenciales, base inexistente) deja pasar la excepcion original
        /// para que el arranque la muestre con contexto.
        /// </summary>
        public static void Probar()
        {
            Probar(true);
        }

        /// <summary>
        /// Con anotar = false no deja la linea "Probando conexion" en el log: la
        /// vigilancia sin conexion prueba cada minuto, y eso llenaba el log.
        /// </summary>
        public static void Probar(bool anotar)
        {
            string cadena = AplicarAjustesPorDefecto(ObtenerCadenaConexion());
            if (anotar)
            {
                Log.Info("Probando conexion: " + DescribirSinSecretos(cadena));
            }

            using (ConexionBd conexion = Abrir(cadena, 0))
            using (ComandoBd comando = new ComandoBd("SELECT " + Bd.Ahora, conexion))
            {
                DateTime servidor = Convert.ToDateTime(comando.ExecuteScalar());
                TimeSpan desfase = DateTime.Now - servidor;
                string mensaje = "Hora del servidor (UTC" + ZonaHoraria + "): " + servidor.ToString("yyyy-MM-dd HH:mm:ss")
                    + "; el reloj de este equipo va " + DescribirDesfase(desfase) + ".";
                if (Math.Abs(desfase.TotalSeconds) > DesfaseRelojAvisoSegundos)
                {
                    Log.Aviso(mensaje + " Sin conexion, el horario se decidiria con ese reloj.");
                }
                else
                {
                    Log.Info(mensaje);
                }
            }
        }

        private static string DescribirDesfase(TimeSpan desfase)
        {
            double segundos = Math.Abs(desfase.TotalSeconds);
            if (segundos < 2)
            {
                return "en hora";
            }

            string cuanto = segundos < 120 ? (int)segundos + " s" : (int)(segundos / 60) + " min";
            return (desfase.Ticks > 0 ? "adelantado " : "atrasado ") + cuanto;
        }

        // Para el log: servidor, base, usuario y ajustes efectivos; nunca la contrasena.
        private static string DescribirSinSecretos(string cadena)
        {
            try
            {
                SqlConnectionStringBuilder c = new SqlConnectionStringBuilder(cadena);
                return "server=" + c.DataSource + " database=" + c.InitialCatalog
                    + " user=" + (c.IntegratedSecurity ? "(cuenta de Windows)" : c.UserID) + " timeout=" + c.ConnectTimeout
                    + "s encrypt=" + c.Encrypt;
            }
            catch (Exception)
            {
                return "(cadena no interpretable por el driver)";
            }
        }

        /// <summary>
        /// Lo que DigLab pone si la cadena no lo dice: 5 s para conectar, la conexion cifrada (con el
        /// certificado que tenga el servidor, aunque sea el que SQL Server se hace solo) y el nombre
        /// del programa, para que en el servidor se vea que conexiones son de DigLab.
        /// </summary>
        private static string AplicarAjustesPorDefecto(string cadena)
        {
            try
            {
                SqlConnectionStringBuilder constructor = new SqlConnectionStringBuilder(cadena);
                if (!Regex.IsMatch(cadena, @"connect(ion)?\s*timeout", RegexOptions.IgnoreCase))
                {
                    constructor.ConnectTimeout = TimeoutConexionSegundos;
                }

                if (!Regex.IsMatch(cadena, @"(^|;)\s*encrypt\s*=", RegexOptions.IgnoreCase))
                {
                    constructor.Encrypt = true;
                    constructor.TrustServerCertificate = true;
                }

                if (!Regex.IsMatch(cadena, @"(^|;)\s*app(lication name)?\s*=", RegexOptions.IgnoreCase))
                {
                    constructor.ApplicationName = "DigLab";
                }

                return constructor.ConnectionString;
            }
            catch (ArgumentException)
            {
                // Cadena que el constructor no entiende: se deja tal cual para que
                // Open() de el error real en vez de uno de sintaxis aqui.
                return cadena;
            }
        }

        internal static string ObtenerCadenaConexion()
        {
            string desdeEntorno = Environment.GetEnvironmentVariable(VariableEntorno);
            if (!string.IsNullOrEmpty(desdeEntorno))
            {
                return RevisarQueSeaDeSqlServer(desdeEntorno);
            }

            ConnectionStringSettings ajuste;
            try
            {
                // Un connections.config de antes sigue diciendo el nombre que tenia el programa.
                ajuste = ConfigurationManager.ConnectionStrings[NombreConexion]
                    ?? ConfigurationManager.ConnectionStrings[NombreAnterior.Nombre];
            }
            catch (ConfigurationErrorsException ex)
            {
                throw new ConfigurationErrorsException("No se pudo leer la configuracion de conexion. " + Ayuda, ex);
            }

            if (ajuste == null || string.IsNullOrEmpty(ajuste.ConnectionString))
            {
                throw new ConfigurationErrorsException(
                    "Falta la cadena de conexion '" + NombreConexion + "'. " + Ayuda);
            }

            return RevisarQueSeaDeSqlServer(EnClaro(ajuste.ConnectionString));
        }

        /// <summary>
        /// Una cadena de antes, de MySQL (Port=3306, SslMode...), no le sirve a SQL Server: en lugar
        /// de "Keyword not supported: 'port'" se dice que hacer.
        /// </summary>
        private static string RevisarQueSeaDeSqlServer(string cadena)
        {
            DbConnectionStringBuilder leida = new DbConnectionStringBuilder();
            try
            {
                leida.ConnectionString = cadena;
            }
            catch (ArgumentException)
            {
                return cadena;
            }

            foreach (string clave in new[] { "port", "sslmode", "allowpublickeyretrieval", "charset", "treattinyasboolean", "convertzerodatetime" })
            {
                if (leida.ContainsKey(clave))
                {
                    throw new ConfigurationErrorsException("La conexion de este equipo es de la base de antes (MySQL). Desde la version 2, "
                        + "DigLab usa SQL Server: vuelve a instalar este equipo con DigLab-Setup.exe y los datos del servidor nuevo.");
                }
            }

            return cadena;
        }

        // La ultima cadena cifrada y su descifrado: cada consulta pide la cadena, y DPAPI
        // no es gratis. Se guardan juntas para que nunca se mezclen.
        private static Tuple<string, string> ultimaDescifrada;

        /// <summary>
        /// La cadena de connections.config en claro: el instalador la escribe cifrada
        /// para este equipo (CadenaCifrada); una sin cifrar va tal cual. Si no se puede
        /// descifrar aqui (se copio de otro equipo, o se dano), lo dice como un problema
        /// de la configuracion: la pantalla de arranque pide volver a instalar.
        /// </summary>
        private static string EnClaro(string valor)
        {
            if (!CadenaCifrada.EstaCifrada(valor))
            {
                return valor;
            }

            Tuple<string, string> guardada = ultimaDescifrada;
            if (guardada != null && guardada.Item1 == valor)
            {
                return guardada.Item2;
            }

            try
            {
                string cadena = CadenaCifrada.Descifrar(valor);
                ultimaDescifrada = Tuple.Create(valor, cadena);
                return cadena;
            }
            catch (System.Security.Cryptography.CryptographicException ex)
            {
                throw new ConfigurationErrorsException("La conexion de connections.config esta cifrada y no se puede descifrar en este equipo "
                    + "(se cifro en otra computadora, o el archivo se dano). Vuelve a instalar este equipo con DigLab-Setup.exe.", ex);
            }
        }
    }
}
