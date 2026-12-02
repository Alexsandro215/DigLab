using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;
using System.Web.Http.Filters;
using Newtonsoft.Json;

namespace DigLab.Api.Infraestructura
{
    /// <summary>
    /// ETag y 304 (el contrato los pide en situación, copia local y emergencia): el equipo manda en
    /// If-None-Match la firma de lo último que recibió y, si no cambió, la respuesta va vacía. Es lo
    /// que hace que 130 equipos preguntando cada minuto casi no pesen.
    /// </summary>
    internal static class Etiquetas
    {
        private const string Clave = "DigLab.Etiqueta";

        /// <summary>La firma de un contenido: SHA-256 de su JSON, entre comillas (formato de ETag).</summary>
        public static string De(object contenido)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(contenido)));
                StringBuilder texto = new StringBuilder("\"", 34);
                for (int i = 0; i < 16; i++)
                {
                    texto.Append(hash[i].ToString("x2"));
                }

                return texto.Append('"').ToString();
            }
        }

        /// <summary>
        /// Si quien llama ya tiene esa firma, corta con 304 (sin cuerpo). Si no, la deja para que
        /// <see cref="FiltroDeEtiquetas"/> la ponga en la respuesta.
        /// </summary>
        public static void Responder(HttpRequestMessage peticion, string etiqueta)
        {
            if (peticion.Headers.IfNoneMatch.Any(t => t.Tag == etiqueta || t.Tag == "*"))
            {
                HttpResponseMessage noCambio = new HttpResponseMessage(HttpStatusCode.NotModified);
                noCambio.Headers.ETag = new EntityTagHeaderValue(etiqueta);
                noCambio.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
                throw new HttpResponseException(noCambio);
            }

            peticion.Properties[Clave] = etiqueta;
        }

        /// <summary>Pone en la respuesta la firma que dejó <see cref="Responder"/>.</summary>
        internal static void Poner(HttpRequestMessage peticion, HttpResponseMessage respuesta)
        {
            object etiqueta;
            if (respuesta != null && peticion.Properties.TryGetValue(Clave, out etiqueta))
            {
                respuesta.Headers.ETag = new EntityTagHeaderValue((string)etiqueta);
                respuesta.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            }
        }
    }

    internal sealed class FiltroDeEtiquetas : ActionFilterAttribute
    {
        public override void OnActionExecuted(HttpActionExecutedContext contexto)
        {
            Etiquetas.Poner(contexto.Request, contexto.Response);
        }
    }
}
