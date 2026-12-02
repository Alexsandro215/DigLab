using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DigLab.Api.Datos
{
    /// <summary>
    /// Los nombres con que se registraron los equipos (registros_bitacoras.numero_computadora), listos
    /// para el paso 3 del kiosco sin conexión. Lo mismo que Consultas.LimpiarEquiposRegistrados y
    /// Consultas.MismoEquipo de DigLab: si cambia allá, cambia aquí.
    /// </summary>
    internal static class NombresDeEquipos
    {
        // Letras, cifras, espacio, punto, guion y guion bajo, empezando por letra o cifra, hasta 30.
        private static readonly Regex NombreDeEquipoRegistrado = new Regex(@"^[\p{L}\p{Nd}][\p{L}\p{Nd} ._\-]{0,29}\z");
        // Los que pone Windows si nadie fijó el número: no dicen qué máquina es.
        private static readonly Regex NombreDeWindows = new Regex(@"^(DESKTOP|LAPTOP|WIN)-", RegexOptions.IgnoreCase);
        private static readonly Regex NumeroConPrefijo = new Regex(@"^(.*?)(\d+)$");

        /// <summary>
        /// Sin los nombres que no se podrían guardar en un aviso ni los de Windows, con las formas de
        /// llamar a la misma máquina juntas (queda la más reciente) y en orden (PC-2 antes que PC-10).
        /// </summary>
        public static List<string> Limpiar(IEnumerable<KeyValuePair<string, long>> leidos)
        {
            List<string> quedan = new List<string>();
            foreach (KeyValuePair<string, long> leido in leidos
                .Select(l => new KeyValuePair<string, long>((l.Key ?? "").Trim(), l.Value))
                .Where(l => NombreDeEquipoRegistrado.IsMatch(l.Key) && !NombreDeWindows.IsMatch(l.Key))
                .OrderByDescending(l => l.Value)
                .ThenBy(l => l.Key, StringComparer.Ordinal))
            {
                if (!quedan.Any(q => MismoEquipo(q, leido.Key)))
                {
                    quedan.Add(leido.Key);
                }
            }

            return quedan
                .OrderBy(Orden)
                .ThenBy(e => e, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static bool MismoEquipo(string uno, string otro)
        {
            if (string.IsNullOrWhiteSpace(uno) || string.IsNullOrWhiteSpace(otro))
            {
                return false;
            }

            if (Clave(uno) == Clave(otro))
            {
                return true;
            }

            Match a = NumeroConPrefijo.Match(uno.Trim());
            Match b = NumeroConPrefijo.Match(otro.Trim());
            if (!a.Success || !b.Success || SinCeros(a.Groups[2].Value) != SinCeros(b.Groups[2].Value))
            {
                return false;
            }

            string prefijoA = a.Groups[1].Value;
            string prefijoB = b.Groups[1].Value;
            return (prefijoA.Length == 0 && !prefijoB.Any(char.IsDigit)) || (prefijoB.Length == 0 && !prefijoA.Any(char.IsDigit));
        }

        private static string Clave(string equipo)
        {
            string limpio = (equipo ?? "").Trim();
            Match partes = NumeroConPrefijo.Match(limpio);
            return partes.Success
                ? SoloLetrasYCifras(partes.Groups[1].Value) + "|" + SinCeros(partes.Groups[2].Value)
                : SoloLetrasYCifras(limpio);
        }

        private static Tuple<string, long> Orden(string equipo)
        {
            Match partes = NumeroConPrefijo.Match(equipo ?? "");
            long numero;
            return partes.Success && long.TryParse(SinCeros(partes.Groups[2].Value), out numero)
                ? Tuple.Create(SoloLetrasYCifras(partes.Groups[1].Value), numero)
                : Tuple.Create(SoloLetrasYCifras(equipo ?? ""), -1L);
        }

        private static string SoloLetrasYCifras(string texto)
        {
            return new string(texto.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        }

        private static string SinCeros(string cifras)
        {
            string numero = cifras.TrimStart('0');
            return numero.Length == 0 ? "0" : numero;
        }
    }
}
