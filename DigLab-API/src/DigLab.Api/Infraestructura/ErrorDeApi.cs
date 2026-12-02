using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Web.Http;
using System.Web.Http.Controllers;
using System.Web.Http.Filters;
using System.Web.Http.ModelBinding;
using DigLab.Api.Contrato;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Infraestructura
{
    /// <summary>
    /// Un error que se le explica a quien llama: el estado HTTP y el texto en español (Error del
    /// contrato). Lo convierte en respuesta <see cref="FiltroDeErrores"/>.
    /// </summary>
    internal sealed class ErrorDeApi : Exception
    {
        public ErrorDeApi(HttpStatusCode estado, string motivo, string campo = null) : base(motivo)
        {
            Estado = estado;
            Campo = campo;
        }

        public HttpStatusCode Estado { get; private set; }

        public string Campo { get; private set; }

        public static ErrorDeApi DatoInvalido(string campo, string motivo)
        {
            return new ErrorDeApi(HttpStatusCode.BadRequest, motivo, campo);
        }
    }

    /// <summary>
    /// Un cuerpo que no cumple el contrato (un campo obligatorio que falta, un estado que no existe,
    /// un texto más largo de lo permitido) es 400 antes de llegar a la acción. Web API no deja el
    /// cuerpo en null en esos casos: lo lee a medias y anota el error en ModelState, así que sin esto
    /// un estado mal escrito llegaría como «libre».
    /// </summary>
    internal sealed class FiltroDeModelo : ActionFilterAttribute
    {
        public override void OnActionExecuting(HttpActionContext contexto)
        {
            if (contexto.ModelState.IsValid)
            {
                return;
            }

            KeyValuePair<string, ModelState> error = contexto.ModelState.FirstOrDefault(e => e.Value.Errors.Count > 0);
            string clave = error.Key ?? "";
            string campo = null;
            string motivo;
            int punto = clave.IndexOf('.');
            // Dentro de un atributo, «Match» a secas es Attribute.Match.
            System.Text.RegularExpressions.Match falta = error.Value == null ? System.Text.RegularExpressions.Match.Empty
                : error.Value.Errors.Select(e => PropiedadQueFalta.Match(e.Exception == null ? e.ErrorMessage ?? "" : e.Exception.Message))
                    .FirstOrDefault(m => m.Success) ?? System.Text.RegularExpressions.Match.Empty;
            if (falta.Success)
            {
                // Newtonsoft: «Required property 'version' not found in JSON».
                campo = falta.Groups[1].Value;
                motivo = "Falta «" + campo + "».";
            }
            else if (punto >= 0)
            {
                // «body.estado» (del JSON) o «body.Laboratorio» (de la validación): como en el contrato.
                campo = clave.Substring(punto + 1);
                campo = char.ToLowerInvariant(campo[0]) + campo.Substring(1);
                motivo = "«" + campo + "» no es válido (revisa el contrato: tipo, valores permitidos y largo).";
            }
            else
            {
                motivo = "Falta el cuerpo de la petición o no se pudo leer como JSON.";
            }

            contexto.Response = contexto.Request.CreateResponse(HttpStatusCode.BadRequest, new Error { Motivo = motivo, Campo = campo });
        }

        private static readonly Regex PropiedadQueFalta = new Regex("Required property '([^']+)'");
    }

    /// <summary>
    /// Toda excepción sale como Error del contrato, nunca con el detalle interno (ese va al registro):
    /// - ErrorDeApi: su estado y su texto.
    /// - Sin base (un error pasajero de MariaDB): 503 con Retry-After, para que el equipo siga sin
    ///   conexión y vuelva a intentar.
    /// - La API mal configurada (contraseña de la base, sin connections.config): 503 y ERROR en el registro.
    /// - Un error permanente de la base (tabla que falta, permisos...) o cualquier otro: 500 y ERROR.
    /// </summary>
    internal sealed class FiltroDeErrores : ExceptionFilterAttribute
    {
        public override void OnException(HttpActionExecutedContext contexto)
        {
            Exception ex = contexto.Exception;
            HttpRequestMessage peticion = contexto.Request;

            // Una respuesta que Web API ya armó al leer el cuerpo (por ejemplo, 415 con un formulario
            // en lugar de JSON): sale con su estado, no como 500 (0.2.2; antes caía en «algo falló»).
            HttpResponseException hecha = ex as HttpResponseException;
            if (hecha != null && hecha.Response != null)
            {
                contexto.Response = hecha.Response.StatusCode == HttpStatusCode.UnsupportedMediaType
                    ? peticion.CreateResponse(HttpStatusCode.UnsupportedMediaType, new Error { Motivo = "Solo se acepta JSON (Content-Type: application/json)." })
                    : hecha.Response;
                return;
            }

            ErrorDeApi deApi = ex as ErrorDeApi;
            if (deApi != null)
            {
                contexto.Response = peticion.CreateResponse(deApi.Estado, new Error { Motivo = deApi.Message, Campo = deApi.Campo });
                return;
            }

            string ruta = peticion.Method + " " + peticion.RequestUri.AbsolutePath;
            MySqlException deMySql = ex as MySqlException;
            if (deMySql != null && EsPasajero(deMySql))
            {
                // Pasajero (0.2.2): el equipo sigue sin conexión y vuelve a intentar.
                Registro.Aviso(ruta + ": sin base (" + deMySql.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) + "): " + ex.Message);
                HttpResponseMessage respuesta = peticion.CreateResponse(HttpStatusCode.ServiceUnavailable,
                    new Error { Motivo = "La base de datos no responde o está llena. Inténtalo en un momento." });
                respuesta.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(ReintentarEn);
                contexto.Response = respuesta;
                return;
            }

            if ((deMySql != null && deMySql.Number == AccesoNegado) || ex is ConfigurationErrorsException)
            {
                // De configuración (la contraseña de la base, o falta connections.config): no se arregla
                // reintentando, pero para el equipo es lo mismo que no tener servidor.
                Registro.Error(ruta + ": la API está mal configurada ("
                    + (deMySql != null ? "MariaDB " + deMySql.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) : "configuración") + "): " + ex.Message);
                contexto.Response = peticion.CreateResponse(HttpStatusCode.ServiceUnavailable,
                    new Error { Motivo = "La API no puede entrar a la base de datos. Avisa a quien la administra." });
                return;
            }

            if (deMySql != null)
            {
                // Permanente (una tabla o columna que falta, permisos, un dato que no cabe): 500, y
                // como ERROR en el registro, no como «sin base» (0.2.2: antes parecía pasajero).
                Registro.Error(ruta + ": error de la base (MariaDB " + deMySql.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) + "): " + ex.Message);
                contexto.Response = peticion.CreateResponse(HttpStatusCode.InternalServerError,
                    new Error { Motivo = "Algo falló en la base de datos. Ya quedó en el registro de la API." });
                return;
            }

            Registro.Error(ruta + ": " + ex);
            contexto.Response = peticion.CreateResponse(HttpStatusCode.InternalServerError,
                new Error { Motivo = "Algo falló en la API. Ya quedó en su registro." });
        }

        private const int AccesoNegado = 1045;

        /// <summary>Lo que tarda un equipo en volver a intentar cuando la base no responde.</summary>
        private static readonly TimeSpan ReintentarEn = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Errores que se arreglan solos: no se llega al servidor o se perdió la conexión (1042, 2002,
        /// 2003, 2006, 2013), la base llena (1040, 1226), se está apagando (1053), un bloqueo (1205,
        /// 1213), o 0, como MySql.Data marca el tiempo agotado esperando una conexión del pool.
        /// </summary>
        private static bool EsPasajero(MySqlException ex)
        {
            switch (ex.Number)
            {
                case 0:
                case 1040:
                case 1042:
                case 1043:
                case 1053:
                case 1205:
                case 1213:
                case 1226:
                case 2002:
                case 2003:
                case 2006:
                case 2013:
                    return true;
                default:
                    return ex.InnerException is TimeoutException;
            }
        }
    }
}
