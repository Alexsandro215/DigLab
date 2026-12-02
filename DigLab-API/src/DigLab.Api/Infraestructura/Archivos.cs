using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Web.Http.Filters;
using DigLab.Api.Contrato;

namespace DigLab.Api.Infraestructura
{
    /// <summary>
    /// Un archivo del disco como respuesta (FileResponse del contrato, el que NSwag pone en las
    /// operaciones que devuelven binario). Web API lo serializaría como JSON: <see cref="FiltroDeArchivos"/>
    /// lo cambia por el archivo, con Range.
    /// </summary>
    internal static class Archivos
    {
        public static FileResponse Desde(string ruta, string nombre, string etiqueta)
        {
            FileStream flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.SequentialScan);
            Dictionary<string, IEnumerable<string>> cabeceras = new Dictionary<string, IEnumerable<string>>(StringComparer.OrdinalIgnoreCase)
            {
                { "ETag", new[] { etiqueta } },
                { "Content-Disposition", new[] { "attachment; filename=\"" + (nombre ?? "archivo").Replace("\"", "") + "\"" } }
            };
            return new FileResponse((int)HttpStatusCode.OK, cabeceras, flujo, null, null);
        }
    }

    /// <summary>
    /// Cambia un FileResponse devuelto por una acción por la respuesta con el archivo: 200 completo,
    /// o 206 con la parte pedida en Range (para seguir una descarga cortada), o 416 si no se puede.
    /// </summary>
    internal sealed class FiltroDeArchivos : ActionFilterAttribute
    {
        private static readonly MediaTypeHeaderValue Binario = new MediaTypeHeaderValue("application/octet-stream");

        public override void OnActionExecuted(HttpActionExecutedContext contexto)
        {
            ObjectContent contenido = contexto.Response == null ? null : contexto.Response.Content as ObjectContent;
            FileResponse archivo = contenido == null ? null : contenido.Value as FileResponse;
            if (archivo == null)
            {
                return;
            }

            HttpRequestMessage peticion = contexto.Request;
            HttpResponseMessage respuesta = null;
            RangeHeaderValue rango = peticion.Headers.Range;
            // Un solo rango (0.2.2): con miles («bytes=0-,0-,...») se mandaba el archivo miles de
            // veces en una respuesta. Un equipo solo pide uno, para seguir su descarga.
            if (rango != null && rango.Ranges.Count == 1)
            {
                try
                {
                    respuesta = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteRangeStreamContent(archivo.Stream, rango, Binario) };
                }
                catch (InvalidByteRangeException ex)
                {
                    archivo.Dispose();
                    HttpResponseMessage fuera = peticion.CreateResponse(HttpStatusCode.RequestedRangeNotSatisfiable,
                        new Error { Motivo = "Esa parte del archivo no existe (el archivo es más corto)." });
                    fuera.Content.Headers.ContentRange = ex.ContentRange;
                    contexto.Response = fuera;
                    return;
                }
                catch (ArgumentException)
                {
                    // Un Range que no es de bytes: se manda completo.
                    archivo.Stream.Position = 0;
                }
            }

            if (respuesta == null)
            {
                respuesta = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(archivo.Stream, 64 * 1024) };
                respuesta.Content.Headers.ContentType = Binario;
                respuesta.Content.Headers.ContentLength = archivo.Stream.Length;
            }

            respuesta.Headers.AcceptRanges.Add("bytes");
            foreach (KeyValuePair<string, IEnumerable<string>> cabecera in archivo.Headers)
            {
                if (!respuesta.Headers.TryAddWithoutValidation(cabecera.Key, cabecera.Value))
                {
                    respuesta.Content.Headers.TryAddWithoutValidation(cabecera.Key, cabecera.Value);
                }
            }

            contexto.Response = respuesta;
        }
    }
}
