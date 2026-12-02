using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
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
    /// - Sin base (MySqlException) o sin configuración: 503, para que el equipo siga sin conexión.
    /// - Lo demás: 500.
    /// </summary>
    internal sealed class FiltroDeErrores : ExceptionFilterAttribute
    {
        public override void OnException(HttpActionExecutedContext contexto)
        {
            Exception ex = contexto.Exception;
            HttpRequestMessage peticion = contexto.Request;
            ErrorDeApi deApi = ex as ErrorDeApi;
            if (deApi != null)
            {
                contexto.Response = peticion.CreateResponse(deApi.Estado, new Error { Motivo = deApi.Message, Campo = deApi.Campo });
                return;
            }

            if (ex is MySqlException || ex is ConfigurationErrorsException)
            {
                MySqlException deMySql = ex as MySqlException;
                Registro.Aviso(peticion.Method + " " + peticion.RequestUri.AbsolutePath + ": sin base ("
                    + (deMySql != null ? deMySql.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) : "configuracion") + "): " + ex.Message);
                contexto.Response = peticion.CreateResponse(HttpStatusCode.ServiceUnavailable,
                    new Error { Motivo = "La base de datos no responde o está llena. Inténtalo en un momento." });
                return;
            }

            Registro.Error(peticion.Method + " " + peticion.RequestUri.AbsolutePath + ": " + ex);
            contexto.Response = peticion.CreateResponse(HttpStatusCode.InternalServerError,
                new Error { Motivo = "Algo falló en la API. Ya quedó en su registro." });
        }
    }
}
