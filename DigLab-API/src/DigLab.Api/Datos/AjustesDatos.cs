using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DigLab.Api.Contrato;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Datos
{
    /// <summary>
    /// Los ajustes de la escuela (tabla configuracion, db/13), como DigLab\conexion\AjustesDatos.cs:
    /// un valor de más de 500 caracteres va partido en «clave#2», «clave#3»… y aquí se une.
    /// </summary>
    internal static class AjustesDatos
    {
        private const string SiiaDocentes = "siia_docentes";
        private const string SiiaEstudiantes = "siia_estudiantes";
        private const string SiiaRecuperarUrl = "siia_recuperar_url";
        private const string SiiaPaginaUrl = "siia_pagina_url";
        private const string AvisoTexto = "aviso_privacidad_texto";
        private const string AvisoUrl = "aviso_privacidad_url";
        private const int TrozosMaximos = 10;

        // Las de por omisión de InicioConSiia, si no hay otra guardada (o no es https).
        private const string RecuperarPorOmision = "https://siia.teschi.edu.mx/Teschi/recuperarPass.aspx";
        private const string PaginaPorOmision = "https://siia.teschi.edu.mx/Teschi/";

        /// <summary>
        /// Lo que necesitan las pantallas sin sesión, y nada más: una lista cerrada, sin claves
        /// secretas (la de recuperación por correo o el secreto de los códigos nunca salen de aquí).
        /// </summary>
        public static AjustesPublicos Publicos(MySqlConnection conexion)
        {
            Dictionary<string, string> valores = Leer(conexion, SiiaDocentes, SiiaEstudiantes, SiiaRecuperarUrl, SiiaPaginaUrl, AvisoTexto, AvisoUrl);
            Func<string, string> valor = clave =>
            {
                string v;
                return valores.TryGetValue(clave, out v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
            };

            return new AjustesPublicos
            {
                SiiaDocentes = valor(SiiaDocentes) == "1",
                SiiaEstudiantes = valor(SiiaEstudiantes) == "1",
                SiiaRecuperarUrl = EsPaginaHttps(valor(SiiaRecuperarUrl)) ? valor(SiiaRecuperarUrl) : RecuperarPorOmision,
                SiiaPaginaUrl = EsPaginaHttps(valor(SiiaPaginaUrl)) ? valor(SiiaPaginaUrl) : PaginaPorOmision,
                AvisoPrivacidadTexto = valor(AvisoTexto),
                AvisoPrivacidadUrl = valor(AvisoUrl)
            };
        }

        private static bool EsPaginaHttps(string direccion)
        {
            Uri uri;
            return !string.IsNullOrWhiteSpace(direccion)
                && Uri.TryCreate(direccion.Trim(), UriKind.Absolute, out uri)
                && uri.Scheme == Uri.UriSchemeHttps;
        }

        /// <summary>Los ajustes con esas claves (los que no están, no salen), con sus trozos ya unidos.</summary>
        private static Dictionary<string, string> Leer(MySqlConnection conexion, params string[] claves)
        {
            List<string> buscadas = new List<string>();
            foreach (string clave in claves)
            {
                buscadas.Add(clave);
                for (int trozo = 2; trozo <= TrozosMaximos; trozo++)
                {
                    buscadas.Add(clave + "#" + trozo.ToString(CultureInfo.InvariantCulture));
                }
            }

            Dictionary<string, string> leidos = new Dictionary<string, string>(StringComparer.Ordinal);
            using (MySqlCommand comando = new MySqlCommand(
                "SELECT clave, valor FROM configuracion WHERE clave IN (" + string.Join(", ", buscadas.Select((c, i) => "@C" + i)) + ")", conexion))
            {
                for (int i = 0; i < buscadas.Count; i++)
                {
                    comando.Parameters.AddWithValue("@C" + i, buscadas[i]);
                }

                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        if (!lector.IsDBNull(1))
                        {
                            leidos[lector.GetString(0)] = lector.GetString(1);
                        }
                    }
                }
            }

            Dictionary<string, string> valores = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string clave in claves)
            {
                string valor;
                if (!leidos.TryGetValue(clave, out valor))
                {
                    continue;
                }

                string resto;
                for (int trozo = 2; trozo <= TrozosMaximos && leidos.TryGetValue(clave + "#" + trozo.ToString(CultureInfo.InvariantCulture), out resto); trozo++)
                {
                    valor += resto;
                }

                valores[clave] = valor;
            }

            return valores;
        }
    }
}
