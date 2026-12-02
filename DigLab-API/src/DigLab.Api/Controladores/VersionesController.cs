using System.Threading.Tasks;
using DigLab.Api.Contrato;
using DigLab.Api.Datos;
using DigLab.Api.Infraestructura;

namespace DigLab.Api.Controladores
{
    /// <summary>Etapa 1: el instalador de la versión vigente, servido como archivo (con Range).</summary>
    public sealed class VersionesController : VersionesControllerBase
    {
        /// <param name="range">Lo atiende FiltroDeArchivos con la cabecera de la petición; aquí solo se declara.</param>
        public override Task<FileResponse> DescargarInstalador(int id, [FromHeader] string range = null)
        {
            ArchivoDeInstalador instalador = VersionesDatos.Instalador(id);
            return Task.FromResult(Archivos.Desde(instalador.Ruta, instalador.Nombre, "\"" + instalador.Huella + "\""));
        }
    }
}
