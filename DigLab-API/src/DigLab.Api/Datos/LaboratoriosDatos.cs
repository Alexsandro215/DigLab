using System;
using System.Globalization;
using System.Net;
using DigLab.Api.Contrato;
using DigLab.Api.Infraestructura;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Datos
{
    /// <summary>Un laboratorio, como lo necesita un equipo: si está habilitado, su modo de acceso, su kiosco.</summary>
    internal sealed class LaboratorioLeido
    {
        public int Id;
        public string Nombre;
        public bool Habilitado;
        public ModoDeAcceso Modo;
        public bool KioscoPuesto = true;
        public AlTerminarLaClase AlTerminar = AlTerminarLaClase.Reiniciar;

        /// <summary>Sin clase abierta se registra uso libre: habilitado y sin códigos (CacheHorario de DigLab).</summary>
        public bool UsoLibre
        {
            get { return Habilitado && Modo == ModoDeAcceso.Sin_codigo; }
        }
    }

    /// <summary>
    /// Los laboratorios para los equipos. Necesita la base hasta db/31 (la de la escuela): activo
    /// (db/08), modo_codigo (db/11), laboratorios_kiosco (db/30).
    /// </summary>
    internal static class LaboratoriosDatos
    {
        public const int LargoNombre = 80;

        /// <summary>400 si el nombre no puede ser el de un laboratorio (sin ir a la base).</summary>
        public static void ValidarNombre(string nombre)
        {
            nombre = (nombre ?? "").Trim();
            if (nombre.Length == 0 || nombre.Length > LargoNombre)
            {
                throw ErrorDeApi.DatoInvalido("laboratorio", "Falta el nombre del laboratorio con que se instaló el equipo (80 letras como mucho).");
            }
        }

        /// <summary>Por su nombre (como se instaló el equipo; sin distinguir mayúsculas). 404 si no está.</summary>
        public static LaboratorioLeido PorNombre(MySqlConnection conexion, string nombre)
        {
            ValidarNombre(nombre);
            nombre = nombre.Trim();
            return Leer(conexion, "l.nombre_laboratorio = @Valor", nombre)
                ?? throw new ErrorDeApi(HttpStatusCode.NotFound, "No hay un laboratorio que se llame «" + nombre + "».", "laboratorio");
        }

        public static LaboratorioLeido PorId(MySqlConnection conexion, int id)
        {
            return Leer(conexion, "l.idlaboratorios = @Valor", id)
                ?? throw new ErrorDeApi(HttpStatusCode.NotFound, "No hay un laboratorio con el número " + id.ToString(CultureInfo.InvariantCulture) + ".");
        }

        private static LaboratorioLeido Leer(MySqlConnection conexion, string condicion, object valor)
        {
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT l.idlaboratorios, l.nombre_laboratorio, l.activo, l.modo_codigo, k.sin_kiosco, k.al_terminar
                FROM laboratorios l
                LEFT JOIN laboratorios_kiosco k ON k.laboratorios_idlaboratorios = l.idlaboratorios
                WHERE " + condicion + " LIMIT 1", conexion))
            {
                comando.Parameters.AddWithValue("@Valor", valor);
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    if (!lector.Read())
                    {
                        return null;
                    }

                    return new LaboratorioLeido
                    {
                        Id = lector.GetInt32(0),
                        Nombre = lector.GetString(1),
                        Habilitado = lector.IsDBNull(2) || Convert.ToInt32(lector.GetValue(2), CultureInfo.InvariantCulture) != 0,
                        Modo = Modo(Formatos.Texto(lector, "modo_codigo")),
                        KioscoPuesto = lector.IsDBNull(4) || Convert.ToInt32(lector.GetValue(4), CultureInfo.InvariantCulture) != 1,
                        AlTerminar = string.Equals(Formatos.Texto(lector, "al_terminar"), "suspender", StringComparison.OrdinalIgnoreCase)
                            ? AlTerminarLaClase.Suspender : AlTerminarLaClase.Reiniciar
                    };
                }
            }
        }

        /// <summary>laboratorios.modo_codigo; '' o algo raro cuenta como fijo, como en DigLab (ModosDeAcceso.Desde).</summary>
        private static ModoDeAcceso Modo(string valor)
        {
            switch ((valor ?? "").Trim().ToLowerInvariant())
            {
                case "renovable":
                    return ModoDeAcceso.Renovable;
                case "sin_codigo":
                    return ModoDeAcceso.Sin_codigo;
                default:
                    return ModoDeAcceso.Fijo;
            }
        }
    }
}
