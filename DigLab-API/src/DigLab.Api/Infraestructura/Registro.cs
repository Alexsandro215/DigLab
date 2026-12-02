using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Web;

namespace DigLab.Api.Infraestructura
{
    /// <summary>
    /// El registro de la API: un archivo por día en App_Data\registro (api-aaaammdd.log), con los
    /// errores, las bases caídas y los accesos de emergencia. App_Data no se sirve por web. Nunca
    /// lleva contraseñas.
    ///
    /// No usa Trace a propósito: MySql.Data escribe ahí sus propios errores, que saldrían repetidos.
    /// </summary>
    internal static class Registro
    {
        /// <summary>Los días que se guardan.</summary>
        private const int DiasGuardados = 90;

        /// <summary>
        /// Lo más que crece el archivo de un día (0.2.2): el disco del servidor lo comparte el SIIA, y
        /// alguien mandando peticiones que fallan no debe poder llenarlo. Al llegar, se anota una vez y
        /// no se escribe más hasta el día siguiente.
        /// </summary>
        private const long TopeDiario = 20L * 1024 * 1024;

        /// <summary>Lo más largo de un renglón (un error con toda su pila cabe de sobra).</summary>
        private const int LargoMaximoRenglon = 8000;

        // Con BOM (solo al crear el archivo): así lo leen bien el Bloc de notas y Get-Content de PowerShell 5.1.
        private static readonly Encoding Utf8 = new UTF8Encoding(true);
        private static readonly object Candado = new object();
        private static readonly ConcurrentDictionary<string, DateTime> UltimosAvisos = new ConcurrentDictionary<string, DateTime>(StringComparer.Ordinal);
        private static string carpeta;
        private static string diaConElTope;

        /// <summary>Al arrancar la aplicación: dónde escribir, y borra los días que ya no se guardan.</summary>
        public static void Iniciar(string carpetaDelRegistro)
        {
            carpeta = carpetaDelRegistro;
            BorrarViejos();
        }

        public static void Info(string mensaje)
        {
            Escribir("INFO ", mensaje);
        }

        public static void Aviso(string mensaje)
        {
            Escribir("AVISO", mensaje);
        }

        public static void Error(string mensaje)
        {
            Escribir("ERROR", mensaje);
        }

        /// <summary>
        /// Un aviso que se anota como mucho una vez cada tanto por clave (0.2.2): lo que se repite en
        /// cada petición (una dirección sin la clave de los equipos, la clave sin poner) no llena el registro.
        /// </summary>
        public static void AvisoCadaTanto(string clave, TimeSpan cada, string mensaje)
        {
            if (UltimosAvisos.Count > 10000)
            {
                UltimosAvisos.Clear();
            }

            DateTime ahora = DateTime.UtcNow;
            bool toca = false;
            UltimosAvisos.AddOrUpdate(clave ?? "", k => { toca = true; return ahora; }, (k, antes) =>
            {
                if (ahora - antes < cada)
                {
                    return antes;
                }

                toca = true;
                return ahora;
            });
            if (toca)
            {
                Aviso(mensaje);
            }
        }

        /// <summary>De dónde vino una petición (la IP del equipo), para el registro.</summary>
        public static string Origen(HttpRequestMessage peticion)
        {
            object contexto;
            HttpContextBase http = peticion != null && peticion.Properties.TryGetValue("MS_HttpContext", out contexto) ? contexto as HttpContextBase : null;
            return http == null ? "?" : http.Request.UserHostAddress;
        }

        private static void Escribir(string nivel, string mensaje)
        {
            if (carpeta == null)
            {
                return;
            }

            DateTime ahora = DateTime.Now;
            string texto = (mensaje ?? "").Replace("\r", " ").Replace("\n", " ");
            if (texto.Length > LargoMaximoRenglon)
            {
                texto = texto.Substring(0, LargoMaximoRenglon) + "… (recortado)";
            }

            string marca = ahora.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            string dia = ahora.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            try
            {
                lock (Candado)
                {
                    Directory.CreateDirectory(carpeta);
                    string archivo = Path.Combine(carpeta, "api-" + dia + ".log");
                    FileInfo info = new FileInfo(archivo);
                    if (info.Exists && info.Length >= TopeDiario)
                    {
                        if (diaConElTope != dia)
                        {
                            diaConElTope = dia;
                            File.AppendAllText(archivo, marca + " AVISO El registro de hoy llegó a " + (TopeDiario / (1024 * 1024))
                                + " MB: no se anota nada más hasta mañana." + Environment.NewLine, Utf8);
                        }

                        return;
                    }

                    File.AppendAllText(archivo, marca + " " + nivel + " " + texto + Environment.NewLine, Utf8);
                }
            }
            catch (Exception)
            {
                // Sin permiso para escribir en App_Data: la API sigue, sin registro.
            }
        }

        private static void BorrarViejos()
        {
            try
            {
                if (!Directory.Exists(carpeta))
                {
                    return;
                }

                foreach (string archivo in Directory.GetFiles(carpeta, "api-*.log"))
                {
                    if (File.GetLastWriteTime(archivo) < DateTime.Now.AddDays(-DiasGuardados))
                    {
                        File.Delete(archivo);
                    }
                }
            }
            catch (Exception)
            {
                // No es grave: se intenta otra vez al reiniciar la aplicación.
            }
        }
    }
}
