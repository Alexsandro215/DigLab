using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Hosting;
using DigLab.Api.Contrato;
using DigLab.Api.Infraestructura;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Datos
{
    /// <summary>El instalador de una versión, ya armado en el disco de la API.</summary>
    internal sealed class ArchivoDeInstalador
    {
        public string Ruta;
        public string Nombre;
        public string Huella;
    }

    /// <summary>
    /// Las versiones de DigLab publicadas en la base (db/29, ActualizacionesDatos de DigLab). El
    /// instalador vive en la base partido en trozos: la API lo arma una vez en App_Data\instaladores
    /// (con su SHA-256 como nombre) y desde ahí lo sirve, en lugar de leer los trozos para cada equipo.
    /// </summary>
    internal static class VersionesDatos
    {
        private const string PrefijoAutores = "Autores:";
        private static readonly Regex HuellaValida = new Regex("^[0-9a-f]{64}$");
        private static readonly object Armando = new object();

        /// <summary>La vigente más alta (completa y sin retirar), o null si no hay ninguna.</summary>
        public static VersionVigente Vigente(MySqlConnection conexion)
        {
            VersionVigente mejor = null;
            Version mejorNumero = null;
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT idactualizaciones, version, archivo, tamano, huella_sha256, notas, publicada_en
                FROM actualizaciones WHERE completa = 1 AND retirada_en IS NULL", conexion))
            using (MySqlDataReader lector = comando.ExecuteReader())
            {
                while (lector.Read())
                {
                    Version numero;
                    if (!Version.TryParse(lector.GetString(1).Trim(), out numero) || (mejorNumero != null && numero <= mejorNumero))
                    {
                        continue;
                    }

                    string notas = Formatos.Texto(lector, "notas");
                    mejorNumero = numero;
                    mejor = new VersionVigente
                    {
                        Id = lector.GetInt32(0),
                        Version = lector.GetString(1).Trim(),
                        Archivo = lector.GetString(2),
                        Tamano = Convert.ToInt64(lector.GetValue(3), CultureInfo.InvariantCulture),
                        Sha256 = lector.GetString(4).Trim().ToLowerInvariant(),
                        Cambios = Cambios(notas),
                        Autores = Autores(notas),
                        PublicadaEn = new DateTimeOffset(DateTime.SpecifyKind(lector.GetDateTime(6), DateTimeKind.Unspecified), BaseDeDatos.ZonaHoraria)
                    };
                }
            }

            return mejor;
        }

        /// <summary>
        /// El instalador de una versión vigente, armado en el disco si aún no lo está (comprobando su
        /// tamaño y su SHA-256). 404 si no hay una versión vigente con ese id.
        ///
        /// Se guarda un minuto: cuando sale una versión, los equipos la piden casi a la vez, y solo
        /// el primero va a la base; los demás esperan sin ocupar una conexión.
        /// </summary>
        public static ArchivoDeInstalador Instalador(int id)
        {
            return CacheCorta.Obtener("instalador|" + id.ToString(CultureInfo.InvariantCulture), TimeSpan.FromMinutes(1), () => Preparar(id));
        }

        private static ArchivoDeInstalador Preparar(int id)
        {
            string archivo;
            long tamano;
            string huella;
            int trozos;
            using (MySqlConnection conexion = BaseDeDatos.Abrir())
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT archivo, tamano, huella_sha256, trozos FROM actualizaciones
                WHERE idactualizaciones = @Id AND completa = 1 AND retirada_en IS NULL", conexion))
            {
                comando.Parameters.AddWithValue("@Id", id);
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    if (!lector.Read())
                    {
                        throw new ErrorDeApi(HttpStatusCode.NotFound, "No hay una versión vigente con el número " + id.ToString(CultureInfo.InvariantCulture)
                            + " (no existe, está incompleta o se retiró).");
                    }

                    archivo = lector.GetString(0);
                    tamano = Convert.ToInt64(lector.GetValue(1), CultureInfo.InvariantCulture);
                    huella = lector.GetString(2).Trim().ToLowerInvariant();
                    trozos = Convert.ToInt32(lector.GetValue(3), CultureInfo.InvariantCulture);
                }
            }

            if (!HuellaValida.IsMatch(huella))
            {
                throw new InvalidOperationException("La versión " + id + " tiene una huella que no es SHA-256.");
            }

            string carpeta = HostingEnvironment.MapPath("~/App_Data/instaladores")
                ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "instaladores");
            string ruta = Path.Combine(carpeta, huella + ".exe");
            if (!File.Exists(ruta))
            {
                // Uno a la vez: armar lee varios MB de la base.
                lock (Armando)
                {
                    if (!File.Exists(ruta))
                    {
                        Directory.CreateDirectory(carpeta);
                        using (MySqlConnection conexion = BaseDeDatos.Abrir())
                        {
                            Armar(conexion, id, trozos, tamano, huella, ruta);
                        }
                    }
                }
            }

            return new ArchivoDeInstalador { Ruta = ruta, Nombre = archivo, Huella = huella };
        }

        private static void Armar(MySqlConnection conexion, int id, int trozos, long tamano, string huella, string ruta)
        {
            string temporal = ruta + ".armando";
            try
            {
                using (FileStream destino = new FileStream(temporal, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    for (int numero = 0; numero < trozos; numero++)
                    {
                        using (MySqlCommand comando = new MySqlCommand(
                            "SELECT datos FROM actualizaciones_trozos WHERE idactualizaciones = @Id AND numero = @Numero", conexion))
                        {
                            comando.CommandTimeout = 180;
                            comando.Parameters.AddWithValue("@Id", id);
                            comando.Parameters.AddWithValue("@Numero", numero);
                            byte[] datos = comando.ExecuteScalar() as byte[];
                            if (datos == null)
                            {
                                throw new ErrorDeApi(HttpStatusCode.NotFound, "A la versión le falta un trozo en la base (¿la retiraron mientras se armaba?).");
                            }

                            destino.Write(datos, 0, datos.Length);
                        }
                    }
                }

                FileInfo armado = new FileInfo(temporal);
                string calculada;
                using (SHA256 sha = SHA256.Create())
                using (FileStream leido = File.OpenRead(temporal))
                {
                    StringBuilder hex = new StringBuilder(64);
                    foreach (byte b in sha.ComputeHash(leido))
                    {
                        hex.Append(b.ToString("x2"));
                    }

                    calculada = hex.ToString();
                }

                if (armado.Length != tamano || calculada != huella)
                {
                    throw new InvalidOperationException("El instalador de la versión " + id + " no coincide con su huella al armarlo.");
                }

                File.Move(temporal, ruta);
            }
            finally
            {
                if (File.Exists(temporal))
                {
                    File.Delete(temporal);
                }
            }
        }

        /// <summary>Qué cambia, un renglón por cosa, sin el de los autores (VersionPublicada.Cambios de DigLab).</summary>
        private static List<string> Cambios(string notas)
        {
            List<string> cambios = new List<string>();
            foreach (string renglon in (notas ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                foreach (string parte in renglon.Split(';'))
                {
                    string cambio = parte.Trim().TrimStart('-', '*', '•', '·').Trim();
                    if (cambio.Length > 0 && !cambio.StartsWith(PrefijoAutores, StringComparison.OrdinalIgnoreCase))
                    {
                        cambios.Add(char.ToUpper(cambio[0], CultureInfo.CurrentCulture) + cambio.Substring(1));
                    }
                }
            }

            return cambios;
        }

        /// <summary>Quién hizo los cambios («Autores: …» al final de las notas); null si no se dijo.</summary>
        private static string Autores(string notas)
        {
            foreach (string renglon in (notas ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                foreach (string parte in renglon.Split(';'))
                {
                    string limpio = parte.Trim().TrimStart('-', '*', '•', '·').Trim();
                    if (limpio.StartsWith(PrefijoAutores, StringComparison.OrdinalIgnoreCase))
                    {
                        string autores = limpio.Substring(PrefijoAutores.Length).Trim().TrimEnd('.');
                        return autores.Length > 0 ? autores : null;
                    }
                }
            }

            return null;
        }
    }
}
