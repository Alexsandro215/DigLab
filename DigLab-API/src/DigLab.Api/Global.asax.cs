using System.Web;
using System.Web.Hosting;
using System.Web.Http;
using DigLab.Api.Infraestructura;

namespace DigLab.Api
{
    /// <summary>Arranque de la aplicacion en IIS: el registro en App_Data y las rutas de la API.</summary>
    public class Global : HttpApplication
    {
        protected void Application_Start()
        {
            Registro.Iniciar(HostingEnvironment.MapPath("~/App_Data/registro"));
            Registro.Info("DigLab.Api arranca (" + typeof(Global).Assembly.GetName().Version + ").");
            GlobalConfiguration.Configure(Rutas.Registrar);
        }
    }
}
