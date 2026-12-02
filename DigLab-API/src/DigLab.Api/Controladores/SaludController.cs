using System;
using System.Configuration;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Http;
using DigLab.Api.Contrato;
using DigLab.Api.Datos;
using DigLab.Api.Infraestructura;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Controladores
{
    /// <summary>
    /// GET v1/salud (contrato: ObtenerSalud). La ruta y el modelo vienen de Generado\Contrato.g.cs.
    /// 200 si llega a la base; 503 con el mismo cuerpo si no.
    /// </summary>
    [SinClaveDeEquipos]
    public class SaludController : SaludControllerBase
    {
        public override Task<Salud> ObtenerSalud()
        {
            Stopwatch reloj = Stopwatch.StartNew();
            EstadoBaseDeDatos baseDeDatos = new EstadoBaseDeDatos();
            try
            {
                using (MySqlConnection conexion = BaseDeDatos.Abrir())
                using (MySqlCommand comando = new MySqlCommand("SELECT VERSION(), NOW()", conexion))
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    lector.Read();
                    baseDeDatos.Conectada = true;
                    baseDeDatos.Servidor = lector.GetString(0);
                    baseDeDatos.Hora = BaseDeDatos.HoraDeDigLab(lector.GetDateTime(1));
                }
            }
            catch (MySqlException ex)
            {
                Registro.Aviso("v1/salud: no se llego a la base (" + ex.Number + "): " + ex.Message);
                baseDeDatos.Error = ex.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (ConfigurationErrorsException ex)
            {
                Registro.Aviso("v1/salud: " + ex.Message);
                baseDeDatos.Error = "configuracion";
            }

            baseDeDatos.Milisegundos = reloj.ElapsedMilliseconds;
            Salud salud = new Salud
            {
                Api = "DigLab.Api",
                Version = typeof(SaludController).Assembly.GetName().Version.ToString(3),
                Hora = DateTimeOffset.Now,
                BaseDeDatos = baseDeDatos
            };

            if (!baseDeDatos.Conectada)
            {
                // El contrato dice 503 con el mismo cuerpo.
                throw new HttpResponseException(Request.CreateResponse(HttpStatusCode.ServiceUnavailable, salud));
            }

            return Task.FromResult(salud);
        }
    }
}
