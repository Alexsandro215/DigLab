using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Formatting;
using System.Web.Http;
using System.Web.Http.Controllers;
using System.Web.Http.Routing;
using DigLab.Api.Infraestructura;

namespace DigLab.Api
{
    /// <summary>
    /// Las rutas salen del contrato: NSwag las pone en los controladores base generados
    /// (Generado\Contrato.g.cs) y cada controlador de Controladores\ hereda de uno. Solo JSON, y nunca
    /// el detalle de un error interno a quien llama: ese va al registro del servidor.
    ///
    /// 0.2.2 (auditoría): sin los lectores de formularios (x-www-form-urlencoded), que dejaban a una
    /// página web cualquiera, abierta en un navegador de la escuela, mandar latidos o intentos de
    /// emergencia; y la clave de los equipos (FiltroDeClave) antes de todo lo de Equipos y Versiones.
    /// </summary>
    public static class Rutas
    {
        public static void Registrar(HttpConfiguration config)
        {
            config.MapHttpAttributeRoutes(new RutasHeredadas());
            config.Formatters.Remove(config.Formatters.XmlFormatter);
            foreach (MediaTypeFormatter deFormularios in config.Formatters.OfType<FormUrlEncodedMediaTypeFormatter>().ToList())
            {
                config.Formatters.Remove(deFormularios);
            }

            config.IncludeErrorDetailPolicy = IncludeErrorDetailPolicy.Never;
            config.Filters.Add(new FiltroDeClave());
            config.Filters.Add(new FiltroDeErrores());
            config.Filters.Add(new FiltroDeModelo());
            config.Filters.Add(new FiltroDeEtiquetas());
            config.Filters.Add(new FiltroDeArchivos());
        }

        /// <summary>
        /// Web API 2 no hereda los [Route] de una clase base. Sin esto, las rutas que NSwag genera en
        /// los controladores base no llegarian a los controladores que las implementan.
        /// </summary>
        private sealed class RutasHeredadas : DefaultDirectRouteProvider
        {
            protected override IReadOnlyList<IDirectRouteFactory> GetActionRouteFactories(HttpActionDescriptor accion)
            {
                return accion.GetCustomAttributes<IDirectRouteFactory>(inherit: true);
            }
        }
    }
}
