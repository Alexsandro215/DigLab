using System;
using DigLab.Api.Contrato;
using DigLab.Api.Infraestructura;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Datos
{
    /// <summary>
    /// El estado de cada equipo (equipos_estado, db/30): un renglón por equipo que se reescribe en
    /// cada latido; lo ve la administración en Mantenimiento. Como EquiposDatos.Reportar de DigLab,
    /// pero con las horas del servidor (NOW()).
    /// </summary>
    internal static class EquiposDatos
    {
        public const int LargoNombre = 64;

        public static void ValidarNombre(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre) || nombre.Trim().Length > LargoNombre)
            {
                throw ErrorDeApi.DatoInvalido("nombre", "El nombre del equipo (su nombre de Windows) no puede ir vacío ni pasar de 64 letras.");
            }
        }

        /// <summary>
        /// Lo que se puede revisar sin la base. El cuerpo llega null si falta o no se pudo leer (un
        /// campo obligatorio que no vino, un estado que no existe...).
        /// </summary>
        public static void Validar(string nombre, ReporteDelEquipo reporte)
        {
            ValidarNombre(nombre);
            if (reporte == null)
            {
                throw ErrorDeApi.DatoInvalido(null, "Falta el reporte del equipo o no se pudo leer: revisa laboratorio, version, estado y segundosEncendido.");
            }

            Validar(reporte);
        }

        /// <summary>Lo más que se cree de segundosEncendido (10 años, como el máximo del contrato).</summary>
        public const long MaximoSegundosEncendido = 315360000L;

        /// <summary>
        /// Guarda el estado del equipo (ya validado, con el laboratorio ya buscado; null si ya no existe,
        /// como DigLab con un laboratorio que no encuentra). Los textos que solo informan se recortan a
        /// lo que cabe en equipos_estado, como en DigLab (0.2.2: antes se rechazaba el latido).
        /// </summary>
        /// <returns>La última orden que cumplió el equipo, ya guardada (0.2.3: para no mandársela otra vez).</returns>
        public static int? Guardar(string nombre, ReporteDelEquipo reporte, int? idLaboratorio)
        {
            using (MySqlConnection conexion = BaseDeDatos.Abrir())
            {
                using (MySqlCommand comando = new MySqlCommand(@"
                    INSERT INTO equipos_estado (nombre_windows, laboratorios_idlaboratorios, equipo, version, estado, en_uso_hasta,
                                                actualizacion, orden_cumplida, orden_cumplida_en, encendido_desde, visto_en)
                    VALUES (@Nombre, @Lab, @Equipo, @Version, @Estado, IF(@EnUso IS NULL, NULL, NOW() + INTERVAL @EnUso SECOND),
                            @Actualizacion, @Orden, IF(@Orden IS NULL, NULL, NOW()), NOW() - INTERVAL @Encendido SECOND, NOW())
                    ON DUPLICATE KEY UPDATE
                        laboratorios_idlaboratorios = VALUES(laboratorios_idlaboratorios),
                        equipo = VALUES(equipo),
                        version = VALUES(version),
                        estado = VALUES(estado),
                        en_uso_hasta = VALUES(en_uso_hasta),
                        actualizacion = VALUES(actualizacion),
                        orden_cumplida = IFNULL(VALUES(orden_cumplida), orden_cumplida),
                        orden_cumplida_en = IFNULL(VALUES(orden_cumplida_en), orden_cumplida_en),
                        encendido_desde = VALUES(encendido_desde),
                        visto_en = VALUES(visto_en);
                    SELECT orden_cumplida FROM equipos_estado WHERE nombre_windows = @Nombre", conexion))
                {
                    comando.Parameters.AddWithValue("@Nombre", nombre.Trim());
                    comando.Parameters.AddWithValue("@Lab", idLaboratorio.HasValue ? (object)idLaboratorio.Value : DBNull.Value);
                    comando.Parameters.AddWithValue("@Equipo", string.IsNullOrWhiteSpace(reporte.NumeroMaquina) ? (object)DBNull.Value : Recortar(reporte.NumeroMaquina, LargoEquipo));
                    comando.Parameters.AddWithValue("@Version", reporte.Version.Trim());
                    comando.Parameters.AddWithValue("@Estado", Estado(reporte.Estado));
                    comando.Parameters.AddWithValue("@EnUso", reporte.EnUsoSegundos.HasValue ? (object)Math.Max(0, reporte.EnUsoSegundos.Value) : DBNull.Value);
                    comando.Parameters.AddWithValue("@Actualizacion", string.IsNullOrWhiteSpace(reporte.Actualizacion) ? (object)DBNull.Value : Recortar(reporte.Actualizacion, LargoActualizacion));
                    comando.Parameters.AddWithValue("@Orden", reporte.OrdenCumplida.HasValue ? (object)reporte.OrdenCumplida.Value : DBNull.Value);
                    comando.Parameters.AddWithValue("@Encendido", Math.Min(MaximoSegundosEncendido, Math.Max(0, reporte.SegundosEncendido)));
                    object cumplida = comando.ExecuteScalar();
                    return cumplida == null || cumplida == DBNull.Value ? (int?)null : Convert.ToInt32(cumplida, System.Globalization.CultureInfo.InvariantCulture);
                }
            }
        }

        private const int LargoEquipo = 40;
        private const int LargoEstado = 20;
        private const int LargoActualizacion = 200;

        private static void Validar(ReporteDelEquipo reporte)
        {
            if (string.IsNullOrWhiteSpace(reporte.Version) || reporte.Version.Trim().Length > 20)
            {
                throw ErrorDeApi.DatoInvalido("version", "Falta la versión de DigLab del equipo (20 letras como mucho).");
            }

            if (reporte.SegundosEncendido < 0 || reporte.SegundosEncendido > MaximoSegundosEncendido)
            {
                throw ErrorDeApi.DatoInvalido("segundosEncendido", "Los segundos encendido no pueden ser negativos ni pasar de 10 años.");
            }
        }

        /// <summary>
        /// Como se guarda en equipos_estado.estado (EquiposDatos de DigLab). Desde 0.2.2 llega como
        /// texto: uno que la API no conoce (de un DigLab más nuevo) se guarda tal cual, recortado,
        /// como hace DigLab; vacío cuenta como «libre».
        /// </summary>
        private static string Estado(string estado)
        {
            string limpio = (estado ?? "").Trim().ToLowerInvariant();
            return limpio.Length == 0 ? "libre" : Recortar(limpio, LargoEstado);
        }

        private static string Recortar(string texto, int largo)
        {
            texto = (texto ?? "").Trim();
            return texto.Length > largo ? texto.Substring(0, largo) : texto;
        }
    }
}
