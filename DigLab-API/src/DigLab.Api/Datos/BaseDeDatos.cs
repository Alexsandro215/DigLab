using System;
using System.Configuration;
using System.Threading;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Datos
{
    /// <summary>
    /// Las conexiones de la API a MariaDB (la base de la escuela, MariaDB 5.5). Todas pasan por aqui:
    /// un pool de como mucho <see cref="MaximoConexiones"/>, sin importar cuantos equipos haya (con ~50
    /// equipos, DigLab llego a 59 conexiones; el servidor admite 151, compartidas con otros sistemas).
    ///
    /// La cadena sale de connections.config (junto a Web.config; en el servidor la escribe quien lo
    /// administra, nunca va al repositorio). Para probar en una computadora, sin tocar ese archivo:
    /// - DIGLAB_API_BD_CONTRASENA reemplaza la contrasena (probar_local.ps1 -ConBase la pide en la
    ///   ventana y solo vive en la memoria de esa prueba).
    /// - DIGLAB_API_BD_CADENA reemplaza la cadena entera (probar_local.ps1 -Local: la base de prueba
    ///   de esta computadora, herramientas\base_local.ps1).
    /// </summary>
    internal static class BaseDeDatos
    {
        /// <summary>Lo mas que la API tiene abierto a la vez contra el servidor.</summary>
        public const int MaximoConexiones = 20;

        /// <summary>La zona de DigLab, como DigLab\conexion\Conexion.cs.</summary>
        public static readonly TimeSpan ZonaHoraria = TimeSpan.FromHours(-6);

        /// <summary>Lo que espera el servidor a una conexion callada (8 h por omision en la escuela).</summary>
        private const int SegundosSinUso = 600;

        private const string VariableContrasena = "DIGLAB_API_BD_CONTRASENA";
        private const string VariableCadena = "DIGLAB_API_BD_CADENA";

        // PublicationOnly: si connections.config esta mal, se vuelve a intentar en la siguiente peticion
        // en lugar de recordar el error hasta reiniciar la aplicacion.
        private static readonly Lazy<string> cadena = new Lazy<string>(Armar, LazyThreadSafetyMode.PublicationOnly);

        private static string Armar()
        {
            string deLaPrueba = Environment.GetEnvironmentVariable(VariableCadena);
            ConnectionStringSettings ajuste = ConfigurationManager.ConnectionStrings["DigLab"];
            if (string.IsNullOrWhiteSpace(deLaPrueba) && (ajuste == null || string.IsNullOrWhiteSpace(ajuste.ConnectionString)))
            {
                throw new ConfigurationErrorsException("Falta la cadena \"DigLab\" en connections.config.");
            }

            MySqlConnectionStringBuilder constructor = new MySqlConnectionStringBuilder(
                string.IsNullOrWhiteSpace(deLaPrueba) ? ajuste.ConnectionString : deLaPrueba)
            {
                Pooling = true,
                MaximumPoolSize = MaximoConexiones,
                ConnectionTimeout = 10,
                DefaultCommandTimeout = 30,
                CharacterSet = "utf8mb4"
            };

            string contrasena = Environment.GetEnvironmentVariable(VariableContrasena);
            if (!string.IsNullOrEmpty(contrasena))
            {
                constructor.Password = contrasena;
            }

            return constructor.ConnectionString;
        }

        /// <summary>Una conexion abierta, con la zona horaria de DigLab. Quien la pide la cierra (using).</summary>
        public static MySqlConnection Abrir()
        {
            MySqlConnection conexion = new MySqlConnection(cadena.Value);
            AbrirSinContexto(conexion);
            try
            {
                using (MySqlCommand comando = new MySqlCommand(
                    "SET time_zone = '-06:00', SESSION wait_timeout = " + SegundosSinUso, conexion))
                {
                    comando.ExecuteNonQuery();
                }
            }
            catch
            {
                conexion.Dispose();
                throw;
            }

            return conexion;
        }

        /// <summary>Una hora de la base (sin zona) como hora de DigLab (-06:00).</summary>
        public static DateTimeOffset HoraDeDigLab(DateTime deLaBase)
        {
            return new DateTimeOffset(DateTime.SpecifyKind(deLaBase, DateTimeKind.Unspecified), ZonaHoraria);
        }

        /// <summary>
        /// Open() sin el contexto de sincronizacion de ASP.NET. En MySql.Data 8.2, Open() es la version
        /// asincrona esperada a la fuerza y espera el semaforo de los pools sin ConfigureAwait(false):
        /// con un contexto (el de WinForms en DigLab, el de ASP.NET aqui) se puede quedar colgado para
        /// siempre. Lo mismo que Conexion.AbrirSinContexto de DigLab.
        /// </summary>
        private static void AbrirSinContexto(MySqlConnection conexion)
        {
            SynchronizationContext previo = SynchronizationContext.Current;
            if (previo == null)
            {
                conexion.Open();
                return;
            }

            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                conexion.Open();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previo);
            }
        }
    }
}
