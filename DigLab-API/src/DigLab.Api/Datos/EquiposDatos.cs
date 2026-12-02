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

        /// <summary>Guarda el estado del equipo (ya validado, con el laboratorio ya buscado).</summary>
        public static void Guardar(string nombre, ReporteDelEquipo reporte, int idLaboratorio)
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
                        visto_en = VALUES(visto_en)", conexion))
                {
                    comando.Parameters.AddWithValue("@Nombre", nombre.Trim());
                    comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                    comando.Parameters.AddWithValue("@Equipo", string.IsNullOrWhiteSpace(reporte.NumeroMaquina) ? (object)DBNull.Value : reporte.NumeroMaquina.Trim());
                    comando.Parameters.AddWithValue("@Version", reporte.Version.Trim());
                    comando.Parameters.AddWithValue("@Estado", Estado(reporte.Estado));
                    comando.Parameters.AddWithValue("@EnUso", reporte.EnUsoSegundos.HasValue ? (object)Math.Max(0, reporte.EnUsoSegundos.Value) : DBNull.Value);
                    comando.Parameters.AddWithValue("@Actualizacion", string.IsNullOrWhiteSpace(reporte.Actualizacion) ? (object)DBNull.Value : reporte.Actualizacion.Trim());
                    comando.Parameters.AddWithValue("@Orden", reporte.OrdenCumplida.HasValue ? (object)reporte.OrdenCumplida.Value : DBNull.Value);
                    comando.Parameters.AddWithValue("@Encendido", Math.Max(0, reporte.SegundosEncendido));
                    comando.ExecuteNonQuery();
                }
            }
        }

        private static void Validar(ReporteDelEquipo reporte)
        {
            if (string.IsNullOrWhiteSpace(reporte.Version) || reporte.Version.Trim().Length > 20)
            {
                throw ErrorDeApi.DatoInvalido("version", "Falta la versión de DigLab del equipo (20 letras como mucho).");
            }

            if (reporte.NumeroMaquina != null && reporte.NumeroMaquina.Trim().Length > 40)
            {
                throw ErrorDeApi.DatoInvalido("numeroMaquina", "El número de máquina pasa de 40 letras.");
            }

            if (reporte.Actualizacion != null && reporte.Actualizacion.Trim().Length > 200)
            {
                throw ErrorDeApi.DatoInvalido("actualizacion", "El avance de la actualización pasa de 200 letras.");
            }

            if (reporte.SegundosEncendido < 0)
            {
                throw ErrorDeApi.DatoInvalido("segundosEncendido", "Los segundos encendido no pueden ser negativos.");
            }
        }

        /// <summary>Como se guarda en equipos_estado.estado (EquiposDatos de DigLab).</summary>
        private static string Estado(EstadoDelEquipo estado)
        {
            switch (estado)
            {
                case EstadoDelEquipo.En_uso:
                    return "en_uso";
                case EstadoDelEquipo.Emergencia:
                    return "emergencia";
                case EstadoDelEquipo.Sin_kiosco:
                    return "sin_kiosco";
                case EstadoDelEquipo.Escritorio:
                    return "escritorio";
                case EstadoDelEquipo.Apagando:
                    return "apagando";
                case EstadoDelEquipo.Reiniciando:
                    return "reiniciando";
                case EstadoDelEquipo.Suspendido:
                    return "suspendido";
                default:
                    return "libre";
            }
        }
    }
}
