using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Web.Http;

namespace DigLab.Api.Controladores
{
    /// <summary>
    /// GET contrato: el openapi.yaml con el que se compilo esta version (va dentro de la DLL). Lo lee la
    /// pagina de Swagger (swagger\index.html). No es parte del contrato: es el contrato.
    /// </summary>
    [Infraestructura.SinClaveDeEquipos]
    public class ContratoController : ApiController
    {
        [HttpGet]
        [Route("contrato")]
        public HttpResponseMessage Get()
        {
            using (Stream recurso = typeof(ContratoController).Assembly.GetManifestResourceStream("DigLab.Api.openapi.yaml"))
            {
                if (recurso == null)
                {
                    return Request.CreateResponse(HttpStatusCode.NotFound);
                }

                using (StreamReader lector = new StreamReader(recurso, Encoding.UTF8))
                {
                    HttpResponseMessage respuesta = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(lector.ReadToEnd(), Encoding.UTF8)
                    };
                    respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/yaml") { CharSet = "utf-8" };
                    return respuesta;
                }
            }
        }
    }
}
