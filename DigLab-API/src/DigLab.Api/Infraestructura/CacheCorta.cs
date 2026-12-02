using System;
using System.Runtime.Caching;
using System.Threading;

namespace DigLab.Api.Infraestructura
{
    /// <summary>
    /// Lo que piden muchos equipos a la vez, armado una vez y compartido unos segundos: la situación
    /// de cada laboratorio, su copia sin conexión, las huellas de emergencia. Si dos peticiones lo
    /// piden al mismo tiempo, solo una va a la base (Lazy). Un error no se guarda.
    /// </summary>
    internal static class CacheCorta
    {
        private static readonly MemoryCache Memoria = new MemoryCache("DigLab.Api");

        public static T Obtener<T>(string clave, TimeSpan vida, Func<T> armar) where T : class
        {
            Lazy<T> nuevo = new Lazy<T>(armar, LazyThreadSafetyMode.ExecutionAndPublication);
            Lazy<T> guardado = Memoria.AddOrGetExisting(clave, nuevo, DateTimeOffset.UtcNow + vida) as Lazy<T> ?? nuevo;
            try
            {
                return guardado.Value;
            }
            catch
            {
                Memoria.Remove(clave);
                throw;
            }
        }

        public static void Olvidar(string clave)
        {
            Memoria.Remove(clave);
        }
    }
}
