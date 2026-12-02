using System.Collections.Generic;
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
    /// </summary>
    public static class Rutas
    {
        public static void Registrar(HttpConfiguration config)
        {
            config.MapHttpAttributeRoutes(new RutasHeredadas());
            config.Formatters.Remove(config.Formatters.XmlFormatter);
            config.IncludeErrorDetailPolicy = IncludeErrorDetailPolicy.Never;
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
