using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DigLab.conexion;
using MySql.Data.MySqlClient;

namespace DigLab.Infraestructura
{
    /// <summary>
    /// Entrar a un equipo del laboratorio que no arranca (sin servidor, o sin laboratorio) con
    /// la contrasena de un administrador (pedido del 2026-11-13, DigLab 1.3.2: "deja ingresar
    /// con solo conectar la memoria o la contrasena del admin quien mando la update"). Abre el
    /// escritorio como el acceso de emergencia, para poder reinstalar o revisar el equipo.
    ///
    /// Con servidor vale cualquier administrador de la base. Sin servidor vale el que publico la
    /// version que se instala (db/29): su numero y la huella de su contrasena (la misma PBKDF2 de
    /// la base, nunca la contrasena) se copian a admin_emergencia.txt, junto a DigLab.exe, con
    /// "DigLab.exe --memorias-emergencia" (el vigilante cada 10 minutos y el instalador, como
    /// SYSTEM o administrador: en C:\DigLab un estudiante no puede escribir ni plantar una suya).
    /// Esa huella ya la puede leer cualquier equipo con su cuenta de la base: copiarla no expone
    /// nada nuevo.
    /// </summary>
    internal static class AdminDeEmergencia
    {
        public const string ArchivoCopia = "admin_emergencia.txt";

        public static string RutaCopia
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ArchivoCopia); }
        }

        /// <summary>
        /// Copia al equipo el administrador que publico la version vigente. Nunca lanza; dice lo
        /// que paso en "detalle". Sin version publicada (o sin db/29) deja la copia como estaba.
        /// </summary>
        public static bool CopiarAlEquipo(out string detalle)
        {
            string numero;
            string huella;
            try
            {
                using (MySqlConnection conexion = new Conexion().GetConexion())
                using (MySqlCommand comando = new MySqlCommand(
                    @"SELECT u.numero_identificador, u.password
                      FROM actualizaciones a JOIN usuarios u ON u.idusuarios = a.publicada_por
                      WHERE a.completa = 1 AND a.retirada_en IS NULL AND u.fk_tipo_usuario = @Admin
                      ORDER BY a.idactualizaciones DESC LIMIT 1", conexion))
                {
                    comando.Parameters.AddWithValue("@Admin", TiposUsuario.Administrador);
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        if (!lector.Read() || lector.IsDBNull(0) || lector.IsDBNull(1))
                        {
                            detalle = "Administrador de emergencia: no hay version publicada por un administrador; la copia se queda como estaba.";
                            return false;
                        }

                        numero = lector.GetString(0).Trim();
                        huella = lector.GetString(1).Trim();
                    }
                }
            }
            catch (Exception ex)
            {
                detalle = "Administrador de emergencia: no se pudo leer de la base (" + ex.Message + ").";
                return false;
            }

            try
            {
                string temporal = RutaCopia + ".nuevo";
                File.WriteAllText(temporal, numero + "\t" + huella + Environment.NewLine, new UTF8Encoding(false));
                if (File.Exists(RutaCopia))
                {
                    File.Replace(temporal, RutaCopia, null);
                }
                else
                {
                    File.Move(temporal, RutaCopia);
                }
            }
            catch (Exception ex)
            {
                detalle = "Administrador de emergencia: no se pudo escribir " + RutaCopia + " (" + ex.Message + ").";
                return false;
            }

            detalle = "Administrador de emergencia copiado (el que publico la version vigente).";
            return true;
        }

        /// <summary>
        /// Si ese numero y esa contrasena son de un administrador: en la base o, sin servidor, el
        /// de la copia del equipo. Lento (PBKDF2 y quiza la espera del servidor): fuera del hilo
        /// de la pantalla. Nunca lanza. La contrasena no va al log.
        /// </summary>
        public static bool Verificar(string numero, string contrasena, out string origen)
        {
            numero = (numero ?? "").Trim();
            origen = "";
            if (numero.Length == 0 || string.IsNullOrEmpty(contrasena))
            {
                return false;
            }

            try
            {
                using (MySqlConnection conexion = new Conexion().GetConexion())
                using (MySqlCommand comando = new MySqlCommand(
                    "SELECT fk_tipo_usuario, password FROM usuarios WHERE numero_identificador = @Numero", conexion))
                {
                    comando.Parameters.AddWithValue("@Numero", numero);
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        origen = "la base";
                        if (!lector.Read() || lector.IsDBNull(1)
                            || Convert.ToInt32(lector.GetValue(0), CultureInfo.InvariantCulture) != TiposUsuario.Administrador)
                        {
                            return false;
                        }

                        bool rehash;
                        return Contrasenas.Verificar(contrasena, lector.GetString(1), out rehash);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Aviso("Administrador de emergencia: la base no respondio (" + ex.Message + "); vale la copia de este equipo.");
            }

            origen = "la copia de este equipo";
            foreach (KeyValuePair<string, string> guardado in LeerCopia())
            {
                bool rehash;
                if (string.Equals(guardado.Key, numero, StringComparison.OrdinalIgnoreCase)
                    && Contrasenas.Verificar(contrasena, guardado.Value, out rehash))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Si el equipo tiene la copia (para decirlo en la pantalla).</summary>
        public static bool HayCopia
        {
            get { return LeerCopia().Count > 0; }
        }

        private static List<KeyValuePair<string, string>> LeerCopia()
        {
            List<KeyValuePair<string, string>> guardados = new List<KeyValuePair<string, string>>();
            try
            {
                if (!File.Exists(RutaCopia))
                {
                    return guardados;
                }

                foreach (string linea in File.ReadAllLines(RutaCopia, Encoding.UTF8))
                {
                    int tab = linea.IndexOf('\t');
                    if (tab > 0 && tab < linea.Length - 1)
                    {
                        guardados.Add(new KeyValuePair<string, string>(linea.Substring(0, tab).Trim(), linea.Substring(tab + 1).Trim()));
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Aviso("Administrador de emergencia: no se pudo leer la copia (" + ex.Message + ").");
            }

            return guardados;
        }
    }
}
