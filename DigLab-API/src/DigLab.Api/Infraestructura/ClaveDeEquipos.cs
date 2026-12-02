using System;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http.Controllers;
using System.Web.Http.Filters;
using DigLab.Api.Contrato;

namespace DigLab.Api.Infraestructura
{
    /// <summary>
    /// La clave de los equipos (0.2.2, tras la auditoría del 01/12/2026): una sola para toda la escuela.
    /// La tiene el servidor en claves.config (o, en una computadora de desarrollo, en la variable
    /// DIGLAB_API_CLAVE_EQUIPOS) y cada equipo la manda en la cabecera X-DigLab-Clave. Sin ella, nadie
    /// en la red de la escuela puede hacerse pasar por un equipo, ni pedir la copia local o las huellas
    /// de emergencia. Es el mismo nivel de confianza de hoy: cada equipo ya guarda, cifrada, la
    /// contraseña de la base.
    /// </summary>
    internal static class ClaveDeEquipos
    {
        public const string Cabecera = "X-DigLab-Clave";
        public const string Variable = "DIGLAB_API_CLAVE_EQUIPOS";
        public const string Ajuste = "ClaveEquipos";
        public const int LargoMinimo = 32;

        /// <summary>El texto de claves.config.example: si sigue ahí, la clave no está puesta.</summary>
        private const string DelEjemplo = "ESCRIBE_AQUI";

        /// <summary>La clave del servidor, o null si no está puesta o es demasiado corta (entonces no se acepta ninguna).</summary>
        public static string Configurada()
        {
            string valor = Environment.GetEnvironmentVariable(Variable);
            if (string.IsNullOrWhiteSpace(valor))
            {
                valor = ConfigurationManager.AppSettings[Ajuste];
            }

            valor = (valor ?? "").Trim();
            return valor.Length < LargoMinimo || valor.IndexOf(DelEjemplo, StringComparison.OrdinalIgnoreCase) >= 0 ? null : valor;
        }

        /// <summary>Si la recibida es la del servidor, comparando en tiempo fijo (los SHA-256 de las dos).</summary>
        public static bool Coincide(string configurada, string recibida)
        {
            if (configurada == null || string.IsNullOrEmpty(recibida))
            {
                return false;
            }

            using (SHA256 sha = SHA256.Create())
            {
                byte[] a = sha.ComputeHash(Encoding.UTF8.GetBytes(configurada));
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(recibida.Trim()));
                int diferencia = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    diferencia |= a[i] ^ b[i];
                }

                return diferencia == 0;
            }
        }
    }

    /// <summary>Un controlador que no pide la clave de los equipos (Salud y el contrato).</summary>
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class SinClaveDeEquiposAttribute : Attribute
    {
    }

    /// <summary>
    /// Antes de cada acción: sin la clave de los equipos, 403; si el servidor no tiene la suya puesta,
    /// 503 (no se abre nada por un olvido al instalar). El registro lo dice una vez cada 10 minutos por
    /// dirección, para que alguien probando sin clave no lo llene.
    /// </summary>
    internal sealed class FiltroDeClave : AuthorizationFilterAttribute
    {
        private static readonly TimeSpan CadaCuantoSeAvisa = TimeSpan.FromMinutes(10);

        public override void OnAuthorization(HttpActionContext contexto)
        {
            if (contexto.ActionDescriptor.ControllerDescriptor.GetCustomAttributes<SinClaveDeEquiposAttribute>().Any())
            {
                return;
            }

            HttpRequestMessage peticion = contexto.Request;
            string configurada = ClaveDeEquipos.Configurada();
            if (configurada == null)
            {
                Registro.AvisoCadaTanto("sin-clave", CadaCuantoSeAvisa, "La API no tiene puesta la clave de los equipos (" + ClaveDeEquipos.Ajuste
                    + " en claves.config, de " + ClaveDeEquipos.LargoMinimo + " letras o más): todo lo de los equipos responde 503.");
                contexto.Response = peticion.CreateResponse(HttpStatusCode.ServiceUnavailable, new Error
                {
                    Motivo = "Al servidor le falta la clave de los equipos (claves.config). Avisa a quien administra la API."
                });
                return;
            }

            string recibida = peticion.Headers.Contains(ClaveDeEquipos.Cabecera) ? peticion.Headers.GetValues(ClaveDeEquipos.Cabecera).FirstOrDefault() : null;
            if (ClaveDeEquipos.Coincide(configurada, recibida))
            {
                return;
            }

            string origen = Registro.Origen(peticion);
            Registro.AvisoCadaTanto("clave|" + origen, CadaCuantoSeAvisa, peticion.Method + " " + peticion.RequestUri.AbsolutePath + " desde " + origen + ": "
                + (string.IsNullOrEmpty(recibida) ? "sin" : "con otra") + " clave de los equipos (403; no se vuelve a anotar en 10 minutos).");
            contexto.Response = peticion.CreateResponse(HttpStatusCode.Forbidden, new Error
            {
                Motivo = "Falta la clave de los equipos o no es la correcta."
            });
        }
    }
}
