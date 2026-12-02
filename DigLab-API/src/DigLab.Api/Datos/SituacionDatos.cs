using System;
using System.Collections.Concurrent;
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
        /// <param name="yaCumplida">
        /// La última orden que cumplió el equipo (equipos_estado.orden_cumplida): ni esa ni las de
        /// antes salen otra vez (0.2.3). Con Deep Freeze el equipo olvida al reiniciarse que ya la
        /// cumplió, y si la vio en sus primeros ~30 s la ventana de «después de encenderse» todavía
        /// la alcanzaba: se reiniciaba dos veces. Los ids crecen con el tiempo.
        /// </param>
        public static SituacionDelEquipo ParaElEquipo(string laboratorio, long? segundosEncendido, int? yaCumplida = null)
        {
            LaboratoriosDatos.ValidarNombre(laboratorio);
            string clave = "situacion|" + laboratorio.Trim().ToUpperInvariant();
            DelLaboratorio delLab = CacheCorta.Obtener(clave, Vida, () => Armar(laboratorio));
            DateTime ahora = delLab.Ahora;
            List<Orden> vigentes = delLab.Ordenes.Where(o => o.CaducaEn > ahora).ToList();
            // Apagar, reiniciar y suspender: ni la que ya cumplió ni las de antes (actualizar no lleva orden cumplida).
            List<Orden> pendientes = yaCumplida.HasValue ? vigentes.Where(o => o.Id > yaCumplida.Value).ToList() : vigentes;

            OrdenesParaElEquipo ordenes = new OrdenesParaElEquipo
            {
                Actualizar = MasReciente(vigentes, "actualizar", DateTime.MinValue)
            };
            if (segundosEncendido.HasValue)
            {
                // Solo las mandadas después de que se encendió: un equipo que se reinició por la orden
                // no la vuelve a cumplir (OrdenesEquiposDatos.RevisarParaElEquipo). Con tope (0.2.2):
                // un valor absurdo hacía fallar AddSeconds con un 500.
                long segundos = Math.Min(EquiposDatos.MaximoSegundosEncendido, Math.Max(0, segundosEncendido.Value));
                DateTime encendidoDesde = ahora.AddSeconds(-(segundos + MargenEncendidoSegundos));
                ordenes.Apagar = MasReciente(pendientes, "apagar", encendidoDesde);
                ordenes.Reiniciar = ordenes.Apagar.HasValue ? null : MasReciente(pendientes, "reiniciar", encendidoDesde);
                // 0.2.1 (DigLab 1.4.3): suspender, solo si no hay de apagar ni de reiniciar.
                ordenes.Suspender = ordenes.Apagar.HasValue || ordenes.Reiniciar.HasValue ? null : MasReciente(pendientes, "suspender", encendidoDesde);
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
                // 0.2.2: si falla armar la copia local o las huellas, el latido responde igual (con la
                // última firma, o vacía): las órdenes no deben depender de eso.
                Firmas = new FirmasDelEquipo
                {
                    CopiaLocal = SinFallar("firma de la copia local del laboratorio " + lab.Id.ToString(CultureInfo.InvariantCulture),
                        () => CopiaLocalDatos.Firma(lab.Id), false) ?? "",
                    Emergencia = SinFallar("firma de las huellas de emergencia", EmergenciaDatos.Firma, false) ?? ""
                }
            };
        }

        /// <summary>Lo último que se pudo leer de cada cosa que no son las órdenes ni el laboratorio, y cuándo.</summary>
        private sealed class LoUltimo
        {
            public object Valor;
            public DateTime En;
        }

        private static readonly ConcurrentDictionary<string, LoUltimo> Ultimos = new ConcurrentDictionary<string, LoUltimo>(StringComparer.Ordinal);

        /// <summary>Lo más viejo que se manda en lugar de algo que no se pudo leer.</summary>
        private static readonly TimeSpan VidaDeLoUltimo = TimeSpan.FromMinutes(10);

        /// <summary>
        /// Lee algo de la situación que no son las órdenes ni el laboratorio (0.2.2, tras la auditoría):
        /// si falla, va lo último que se supo (de hace 10 minutos como mucho) y queda un aviso en el
        /// registro (cada 5 minutos como mucho). Sin nada que mandar en su lugar: null, o, con
        /// sinNadaFalla (los ajustes, que deciden si se entra con el SIIA), la falla como antes.
        /// </summary>
        private static T SinFallar<T>(string que, Func<T> leer, bool sinNadaFalla) where T : class
        {
            try
            {
                T valor = leer();
                Ultimos[que] = new LoUltimo { Valor = valor, En = DateTime.UtcNow };
                return valor;
            }
            catch (Exception ex)
            {
                LoUltimo ultimo;
                bool hay = Ultimos.TryGetValue(que, out ultimo) && DateTime.UtcNow - ultimo.En < VidaDeLoUltimo;
                Registro.AvisoCadaTanto("situacion|" + que, TimeSpan.FromMinutes(5), "Situación: no se pudo leer «" + que + "» (" + ex.GetType().Name + ": "
                    + ex.Message + "); " + (hay ? "va lo último que se supo." : sinNadaFalla ? "sin nada que mandar en su lugar, falla el latido." : "va vacío."));
                if (hay)
                {
                    return (T)ultimo.Valor;
                }

                if (sinNadaFalla)
                {
                    throw;
                }

                return null;
            }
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
                // El laboratorio y las órdenes son lo que importa: si fallan, falla el latido (503).
                delLab.Laboratorio = LaboratoriosDatos.PorNombre(conexion, laboratorio);
                LeerOrdenes(conexion, delLab);
                // Lo demás, sin tumbar el latido (0.2.2): lo último que se supo.
                int idLaboratorio = delLab.Laboratorio.Id;
                delLab.Version = SinFallar("versión vigente", () => VersionesDatos.Vigente(conexion), false);
                delLab.Clase = SinFallar("clase en curso del laboratorio " + idLaboratorio.ToString(CultureInfo.InvariantCulture),
                    () => ClaseEnCurso(conexion, idLaboratorio, delLab.AhoraAlArmar), false);
                delLab.Ajustes = SinFallar("ajustes públicos", () => AjustesDatos.Publicos(conexion), true);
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
