using System;
using System.Collections.Generic;
using System.Linq;

namespace DigLab.Api.Infraestructura
{
    /// <summary>
    /// Los intentos fallidos del acceso de emergencia (0.2.2, tras la auditoría): tras
    /// <see cref="Maximo"/> en <see cref="Ventana"/> con el mismo número, o desde la misma dirección, se
    /// bloquea <see cref="Ventana"/> desde el último. Así no se pueden probar contraseñas a ciegas, ni
    /// mandando muchas a la vez (el segundo de espera por fallo solo frenaba de una en una).
    /// En memoria: al reiniciarse la aplicación empieza de cero, y está bien.
    /// </summary>
    internal static class IntentosFallidos
    {
        public const int Maximo = 5;
        public static readonly TimeSpan Ventana = TimeSpan.FromMinutes(15);

        /// <summary>Lo más que se recuerda, por si alguien manda números inventados sin fin.</summary>
        private const int ClavesRecordadas = 5000;

        private static readonly object Candado = new object();
        private static readonly Dictionary<string, List<DateTime>> Fallos = new Dictionary<string, List<DateTime>>(StringComparer.Ordinal);

        public static string DelNumero(string numero)
        {
            return "numero|" + (numero ?? "").Trim().ToUpperInvariant();
        }

        public static string DeLaDireccion(string direccion)
        {
            return "ip|" + (direccion ?? "?");
        }

        /// <summary>Cuántos segundos faltan para poder intentar otra vez con alguna de esas claves; 0 si se puede ya.</summary>
        public static int SegundosBloqueado(params string[] claves)
        {
            DateTime ahora = DateTime.UtcNow;
            lock (Candado)
            {
                double espera = 0;
                foreach (string clave in claves)
                {
                    List<DateTime> lista;
                    if (!Fallos.TryGetValue(clave, out lista))
                    {
                        continue;
                    }

                    lista.RemoveAll(f => ahora - f >= Ventana);
                    if (lista.Count >= Maximo)
                    {
                        espera = Math.Max(espera, (lista.Max() + Ventana - ahora).TotalSeconds);
                    }
                }

                return (int)Math.Ceiling(espera);
            }
        }

        public static void AnotarFallo(params string[] claves)
        {
            DateTime ahora = DateTime.UtcNow;
            lock (Candado)
            {
                if (Fallos.Count > ClavesRecordadas)
                {
                    foreach (string vieja in Fallos.Where(f => f.Value.All(d => ahora - d >= Ventana)).Select(f => f.Key).ToList())
                    {
                        Fallos.Remove(vieja);
                    }

                    if (Fallos.Count > ClavesRecordadas)
                    {
                        Fallos.Clear();
                    }
                }

                foreach (string clave in claves)
                {
                    List<DateTime> lista;
                    if (!Fallos.TryGetValue(clave, out lista))
                    {
                        lista = new List<DateTime>();
                        Fallos[clave] = lista;
                    }

                    lista.Add(ahora);
                }
            }
        }

        /// <summary>Al entrar bien, se olvidan los fallos de ese número (los de la dirección siguen contando).</summary>
        public static void Olvidar(string clave)
        {
            lock (Candado)
            {
                Fallos.Remove(clave);
            }
        }
    }
}
