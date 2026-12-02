using System;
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

        // Con BOM (solo al crear el archivo): así lo leen bien el Bloc de notas y Get-Content de PowerShell 5.1.
        private static readonly Encoding Utf8 = new UTF8Encoding(true);
        private static readonly object Candado = new object();
        private static string carpeta;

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
            string renglon = ahora.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + nivel + " "
                + (mensaje ?? "").Replace("\r", " ").Replace("\n", " ") + Environment.NewLine;
            try
            {
                lock (Candado)
                {
                    Directory.CreateDirectory(carpeta);
                    File.AppendAllText(Path.Combine(carpeta, "api-" + ahora.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".log"), renglon, Utf8);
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
