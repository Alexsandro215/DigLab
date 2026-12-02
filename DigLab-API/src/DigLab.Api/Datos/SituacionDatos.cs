using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using DigLab.Api.Contrato;
using DigLab.Api.Infraestructura;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Datos
{
    /// <summary>
    /// La situación de un equipo (SituacionDelEquipo del contrato): lo que antes eran 4 o 5 consultas
    /// por minuto y por equipo (OrdenesEquiposDatos.RevisarParaElEquipo, Actualizador.BuscarNueva,
    /// HayOrdenParaEsteEquipo, EquiposDatos.KioscoQuitado, HorariosDatos.ClaseEnCurso e
    /// InicioConSiia.LeerSinFallar de DigLab).
    ///
    /// Casi todo es del laboratorio, no del equipo: se arma una vez por laboratorio y se comparte
    /// <see cref="Vida"/> entre sus equipos. Solo apagar y reiniciar dependen de cada equipo (de
    /// cuándo se encendió), y se calculan con lo guardado.
    /// </summary>
    internal static class SituacionDatos
    {
        /// <summary>Lo que dura la situación de un laboratorio: una orden nueva tarda como mucho esto en verse.</summary>
        public static readonly TimeSpan Vida = TimeSpan.FromSeconds(15);

        /// <summary>Lo que se espera antes del inicio de una clase para darla «en curso» (HorariosDatos.MargenAntesDelInicioMinutos).</summary>
        private static readonly TimeSpan MargenAntesDelInicio = TimeSpan.FromMinutes(15);

        /// <summary>Margen por si el reloj del equipo y el del servidor no van igual (OrdenesEquiposDatos).</summary>
        private const int MargenEncendidoSegundos = 60;

        private sealed class Orden
        {
            public int Id;
            public string Tipo;
            public DateTime CreadaEn;
            public DateTime CaducaEn;
        }

        /// <summary>Lo de un laboratorio, guardado unos segundos.</summary>
        private sealed class DelLaboratorio
        {
            public DateTime AhoraAlArmar;
            public Stopwatch Reloj;
            public LaboratorioLeido Laboratorio;
            public List<Orden> Ordenes = new List<Orden>();
            public VersionVigente Version;
            public ClaseDelKiosco Clase;
            public AjustesPublicos Ajustes;

            public DateTime Ahora
            {
                get { return AhoraAlArmar + Reloj.Elapsed; }
            }
        }

        /// <summary>
        /// La situación del equipo. Con segundosEncendido (el latido del vigilante) trae también las
        /// órdenes de apagar y reiniciar mandadas después de encenderse; sin él (el kiosco), no.
        /// </summary>
        public static SituacionDelEquipo ParaElEquipo(string laboratorio, long? segundosEncendido)
        {
            LaboratoriosDatos.ValidarNombre(laboratorio);
            string clave = "situacion|" + laboratorio.Trim().ToUpperInvariant();
            DelLaboratorio delLab = CacheCorta.Obtener(clave, Vida, () => Armar(laboratorio));
            DateTime ahora = delLab.Ahora;
            List<Orden> vigentes = delLab.Ordenes.Where(o => o.CaducaEn > ahora).ToList();

            OrdenesParaElEquipo ordenes = new OrdenesParaElEquipo
            {
                Actualizar = MasReciente(vigentes, "actualizar", DateTime.MinValue)
            };
            if (segundosEncendido.HasValue)
            {
                // Solo las mandadas después de que se encendió: un equipo que se reinició por la orden
                // no la vuelve a cumplir (OrdenesEquiposDatos.RevisarParaElEquipo).
                DateTime encendidoDesde = ahora.AddSeconds(-(Math.Max(0, segundosEncendido.Value) + MargenEncendidoSegundos));
                ordenes.Apagar = MasReciente(vigentes, "apagar", encendidoDesde);
                ordenes.Reiniciar = ordenes.Apagar.HasValue ? null : MasReciente(vigentes, "reiniciar", encendidoDesde);
                // 0.2.1 (DigLab 1.4.3): suspender, solo si no hay de apagar ni de reiniciar.
                ordenes.Suspender = ordenes.Apagar.HasValue || ordenes.Reiniciar.HasValue ? null : MasReciente(vigentes, "suspender", encendidoDesde);
            }

            LaboratorioLeido lab = delLab.Laboratorio;
            return new SituacionDelEquipo
            {
                HoraServidor = new DateTimeOffset(DateTime.SpecifyKind(ahora, DateTimeKind.Unspecified), BaseDeDatos.ZonaHoraria),
                Laboratorio = new LaboratorioDelEquipo
                {
                    Id = lab.Id,
                    Nombre = lab.Nombre,
                    Habilitado = lab.Habilitado,
                    Modo = lab.Modo,
                    UsoLibre = lab.UsoLibre,
                    KioscoPuesto = lab.KioscoPuesto,
                    AlTerminar = lab.AlTerminar
                },
                Ordenes = ordenes,
                Version = delLab.Version,
                Clase = delLab.Clase,
                Ajustes = delLab.Ajustes,
                Firmas = new FirmasDelEquipo
                {
                    CopiaLocal = CopiaLocalDatos.Firma(lab.Id),
                    Emergencia = EmergenciaDatos.Firma()
                }
            };
        }

        /// <summary>La firma (ETag) de una situación: sin la hora, que cambia siempre.</summary>
        public static string Firma(SituacionDelEquipo situacion)
        {
            DateTimeOffset hora = situacion.HoraServidor;
            try
            {
                situacion.HoraServidor = default(DateTimeOffset);
                return Etiquetas.De(situacion);
            }
            finally
            {
                situacion.HoraServidor = hora;
            }
        }

        private static int? MasReciente(List<Orden> ordenes, string tipo, DateTime creadaDesde)
        {
            Orden orden = ordenes.Where(o => o.Tipo == tipo && o.CreadaEn >= creadaDesde).OrderByDescending(o => o.Id).FirstOrDefault();
            return orden == null ? (int?)null : orden.Id;
        }

        private static DelLaboratorio Armar(string laboratorio)
        {
            using (MySqlConnection conexion = BaseDeDatos.Abrir())
            {
                DelLaboratorio delLab = new DelLaboratorio
                {
                    AhoraAlArmar = Formatos.Ahora(conexion),
                    Reloj = Stopwatch.StartNew()
                };
                delLab.Laboratorio = LaboratoriosDatos.PorNombre(conexion, laboratorio);
                LeerOrdenes(conexion, delLab);
                delLab.Version = VersionesDatos.Vigente(conexion);
                delLab.Clase = ClaseEnCurso(conexion, delLab.Laboratorio.Id, delLab.AhoraAlArmar);
                delLab.Ajustes = AjustesDatos.Publicos(conexion);
                return delLab;
            }
        }

        private static void LeerOrdenes(MySqlConnection conexion, DelLaboratorio delLab)
        {
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT idordenes_equipos, tipo, creada_en, caduca_en FROM ordenes_equipos
                WHERE caduca_en > NOW() AND tipo IN ('apagar', 'reiniciar', 'suspender', 'actualizar')
                  AND (laboratorios_idlaboratorios IS NULL OR laboratorios_idlaboratorios = @Lab)", conexion))
            {
                comando.Parameters.AddWithValue("@Lab", delLab.Laboratorio.Id);
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        delLab.Ordenes.Add(new Orden
                        {
                            Id = lector.GetInt32(0),
                            Tipo = lector.GetString(1),
                            CreadaEn = lector.GetDateTime(2),
                            CaducaEn = lector.GetDateTime(3)
                        });
                    }
                }
            }
        }

        /// <summary>
        /// La clase que se está dando ahora (con 15 minutos de margen antes del inicio), como
        /// HorariosDatos.ClaseEnCurso de DigLab: la agenda efectiva del día (franjas que se dan, sin
        /// las canceladas, más las sesiones extra), sin laboratorios deshabilitados.
        /// </summary>
        private static ClaseDelKiosco ClaseEnCurso(MySqlConnection conexion, int idLaboratorio, DateTime ahora)
        {
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT 0 AS es_extra, CONCAT_WS(' ', u.nombre, u.apellido_paterno, u.apellido_materno) AS profesor,
                       g.nombre_grupo, m.nombre_materia, h.hora_inicio AS inicio, h.hora_fin AS fin
                FROM horarios h
                INNER JOIN clases c   ON c.idclases = h.clases_idclases
                INNER JOIN usuarios u ON u.idusuarios = c.usuarios_idusuarios
                INNER JOIN grupos g   ON g.idgrupos = c.grupos_idgrupos
                INNER JOIN materias m ON m.id_materia = c.materias_id_materia
                LEFT JOIN horario_excepciones x ON x.tipo = 'cancelada' AND x.horarios_idhorarios = h.idhorarios AND x.fecha = @Fecha
                WHERE h.laboratorios_idlaboratorios = @Lab AND h.dia_semana = WEEKDAY(@Fecha) + 1
                  AND c.activa = 1 AND @Fecha BETWEEN c.vigente_desde AND c.vigente_hasta
                  AND (h.vigente_desde IS NULL OR @Fecha >= h.vigente_desde)
                  AND (h.vigente_hasta IS NULL OR @Fecha <= h.vigente_hasta)
                  AND x.idhorario_excepciones IS NULL
                  AND NOT EXISTS (SELECT 1 FROM laboratorios lh WHERE lh.idlaboratorios = h.laboratorios_idlaboratorios AND lh.activo = 0)
                UNION ALL
                SELECT 1, CONCAT_WS(' ', u.nombre, u.apellido_paterno, u.apellido_materno),
                       g.nombre_grupo, m.nombre_materia, x.hora_inicio, x.hora_fin
                FROM horario_excepciones x
                INNER JOIN clases c   ON c.idclases = x.clases_idclases
                INNER JOIN usuarios u ON u.idusuarios = c.usuarios_idusuarios
                INNER JOIN grupos g   ON g.idgrupos = c.grupos_idgrupos
                INNER JOIN materias m ON m.id_materia = c.materias_id_materia
                WHERE x.tipo = 'extra' AND x.laboratorios_idlaboratorios = @Lab AND x.fecha = @Fecha
                  AND NOT EXISTS (SELECT 1 FROM laboratorios lh WHERE lh.idlaboratorios = x.laboratorios_idlaboratorios AND lh.activo = 0)
                ORDER BY inicio", conexion))
            {
                comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                comando.Parameters.AddWithValue("@Fecha", ahora.Date);
                TimeSpan hora = ahora.TimeOfDay;
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        TimeSpan inicio = lector.GetTimeSpan(lector.GetOrdinal("inicio"));
                        TimeSpan fin = lector.GetTimeSpan(lector.GetOrdinal("fin"));
                        if (hora >= inicio - MargenAntesDelInicio && hora <= fin)
                        {
                            return new ClaseDelKiosco
                            {
                                EsExtra = Convert.ToInt32(lector.GetValue(0), CultureInfo.InvariantCulture) == 1,
                                Docente = lector.GetString(1),
                                Grupo = lector.GetString(2),
                                Materia = lector.GetString(3),
                                Inicio = Formatos.Hora(inicio),
                                Fin = Formatos.Hora(fin)
                            };
                        }
                    }
                }
            }

            return null;
        }
    }
}
