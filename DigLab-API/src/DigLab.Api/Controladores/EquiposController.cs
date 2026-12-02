using System.Net;
using System.Threading.Tasks;
using System.Web.Http;
using DigLab.Api.Contrato;
using DigLab.Api.Datos;
using DigLab.Api.Infraestructura;

namespace DigLab.Api.Controladores
{
    /// <summary>
    /// Etapa 1: lo que hacen el kiosco y el vigilante de cada equipo sin que nadie haya iniciado
    /// sesión. Las rutas y los modelos salen del contrato (EquiposControllerBase).
    ///
    /// Los parámetros que no son obligatorios llevan «= null» y repiten su atributo: Web API los
    /// lee de este método, no del de la clase base, y sin eso una petición sin If-None-Match o sin
    /// laboratorio no llegaría aquí.
    /// </summary>
    public sealed class EquiposController : EquiposControllerBase
    {
        public override Task<SituacionDelEquipo> Latido(string nombre, [FromBody] ReporteDelEquipo body)
        {
            EquiposDatos.Validar(nombre, body);
            // Primero la situación (compartida por el laboratorio): también comprueba que el
            // laboratorio existe, sin otra consulta.
            SituacionDelEquipo situacion = SituacionDatos.ParaElEquipo(body.Laboratorio, body.SegundosEncendido);
            EquiposDatos.Guardar(nombre, body, situacion.Laboratorio.Id);
            return Task.FromResult(situacion);
        }

        public override Task<SituacionDelEquipo> ObtenerSituacion(
            string nombre,
            [FromUri] string laboratorio = null,
            [FromHeader(Name = "If-None-Match")] string if_None_Match = null)
        {
            EquiposDatos.ValidarNombre(nombre);
            SituacionDelEquipo situacion = SituacionDatos.ParaElEquipo(laboratorio, null);
            Etiquetas.Responder(Request, SituacionDatos.Firma(situacion));
            return Task.FromResult(situacion);
        }

        public override Task<CopiaLocal> ObtenerCopiaLocal(int id, [FromHeader(Name = "If-None-Match")] string if_None_Match = null)
        {
            CopiaLocalDatos.Armada armada = CopiaLocalDatos.DelLaboratorio(id);
            Etiquetas.Responder(Request, armada.Firma);
            return Task.FromResult(armada.Copia);
        }

        public override Task<HuellasDeEmergencia> ObtenerEmergencia(string nombre, [FromHeader(Name = "If-None-Match")] string if_None_Match = null)
        {
            EquiposDatos.ValidarNombre(nombre);
            string firma;
            HuellasDeEmergencia huellas = EmergenciaDatos.Huellas(out firma);
            Etiquetas.Responder(Request, firma);
            return Task.FromResult(huellas);
        }

        public override async Task ComprobarAccesoDeEmergencia(string nombre, [FromBody] CredencialesDeAdministrador body)
        {
            EquiposDatos.ValidarNombre(nombre);
            bool valido = EmergenciaDatos.Verificar(body);
            string quien = "Acceso de emergencia en " + nombre.Trim() + " (desde " + Registro.Origen(Request) + ") con el número «"
                + EmergenciaDatos.NumeroParaElRegistro(body) + "»: ";
            if (valido)
            {
                Registro.Info(quien + "aceptado.");
                return;
            }

            Registro.Aviso(quien + "rechazado.");
            // Un segundo por intento fallido: probar contraseñas a ciegas se vuelve lento.
            await Task.Delay(1000).ConfigureAwait(false);
            throw new ErrorDeApi(HttpStatusCode.Unauthorized, "Número o contraseña incorrectos, o no es de un administrador activo.");
        }
    }
}
