using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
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
            SituacionDelEquipo situacion;
            try
            {
                situacion = SituacionDatos.ParaElEquipo(body.Laboratorio, body.SegundosEncendido);
            }
            catch (ErrorDeApi ex) when (ex.Estado == HttpStatusCode.NotFound)
            {
                // 0.2.2: el laboratorio ya no existe (se renombró o se borró). Como DigLab, el estado
                // se guarda sin laboratorio, para que Mantenimiento siga viendo el equipo; el 404 le
                // dice al equipo que algo anda mal con su instalación.
                EquiposDatos.Guardar(nombre, body, null);
                throw;
            }

            int? yaCumplida = EquiposDatos.Guardar(nombre, body, situacion.Laboratorio.Id);
            if (yaCumplida.HasValue)
            {
                // 0.2.3: sin la orden que ya cumplió ni las de antes (con Deep Freeze el equipo lo olvida
                // al reiniciarse). Lo del laboratorio ya está en la caché: no vuelve a la base.
                situacion = SituacionDatos.ParaElEquipo(body.Laboratorio, body.SegundosEncendido, yaCumplida);
            }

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
            string origen = Registro.Origen(Request);
            string quien = "Acceso de emergencia en " + nombre.Trim() + " (desde " + origen + ") con el número «"
                + EmergenciaDatos.NumeroParaElRegistro(body) + "»: ";

            // 0.2.2: tras varios fallos con ese número o desde esa dirección, ni se comprueba (429).
            string porNumero = IntentosFallidos.DelNumero(body == null ? null : body.Numero);
            string porDireccion = IntentosFallidos.DeLaDireccion(origen);
            int espera = IntentosFallidos.SegundosBloqueado(porNumero, porDireccion);
            if (espera > 0)
            {
                Registro.AvisoCadaTanto("bloqueo|" + porNumero + "|" + porDireccion, TimeSpan.FromMinutes(5),
                    quien + "bloqueado por intentos fallidos (" + espera + " s más; no se vuelve a anotar en 5 minutos).");
                int minutos = (espera + 59) / 60;
                HttpResponseMessage respuesta = Request.CreateResponse((HttpStatusCode)429, new Error
                {
                    Motivo = "Demasiados intentos fallidos. Espera " + minutos + (minutos == 1 ? " minuto" : " minutos") + " y vuelve a intentarlo."
                });
                respuesta.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(espera));
                throw new HttpResponseException(respuesta);
            }

            bool valido = EmergenciaDatos.Verificar(body);
            if (valido)
            {
                IntentosFallidos.Olvidar(porNumero);
                Registro.Info(quien + "aceptado.");
                return;
            }

            IntentosFallidos.AnotarFallo(porNumero, porDireccion);
            Registro.Aviso(quien + "rechazado.");
            // Un segundo por intento fallido: probar contraseñas a ciegas se vuelve lento.
            await Task.Delay(1000).ConfigureAwait(false);
            throw new ErrorDeApi(HttpStatusCode.Unauthorized, "Número o contraseña incorrectos, o no es de un administrador activo.");
        }
    }
}
