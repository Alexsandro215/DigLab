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
    /// La copia del horario de un laboratorio para trabajar sin conexión (CopiaLocal del contrato),
    /// como CacheHorario.Actualizar de DigLab. Necesita la base hasta db/31 (la de la escuela), así
    /// que no pregunta por cada migración como DigLab.
    ///
    /// Es lo más pesado de la etapa 1 (todos los estudiantes activos), así que se arma una vez por
    /// laboratorio cada <see cref="Vida"/> y se comparte, con su firma ya calculada.
    /// </summary>
    internal static class CopiaLocalDatos
    {
        /// <summary>Lo que dura la copia armada: un cambio de horario tarda como mucho esto en llegar a la firma.</summary>
        public static readonly TimeSpan Vida = TimeSpan.FromMinutes(2);

        /// <summary>Días de excepciones hacia adelante (CacheHorario.DiasHaciaAdelante).</summary>
        private const int DiasHaciaAdelante = 14;

        /// <summary>Los equipos de los últimos días (Consultas.DiasEquiposRegistrados).</summary>
        private const int DiasEquiposRegistrados = 30;

        private const int TipoEstudiante = 1;

        /// <summary>Una copia armada y su firma (sin la hora, para que no cambie si el horario no cambió).</summary>
        internal sealed class Armada
        {
            public CopiaLocal Copia;
            public string Firma;
        }

        public static Armada DelLaboratorio(int idLaboratorio)
        {
            return CacheCorta.Obtener("copia|" + idLaboratorio.ToString(CultureInfo.InvariantCulture), Vida, () => Armar(idLaboratorio));
        }

        /// <summary>La firma (ETag) actual de la copia del laboratorio.</summary>
        public static string Firma(int idLaboratorio)
        {
            return DelLaboratorio(idLaboratorio).Firma;
        }

        private static Armada Armar(int idLaboratorio)
        {
            Stopwatch reloj = Stopwatch.StartNew();
            CopiaLocal copia = new CopiaLocal();
            DateTime generada;
            using (MySqlConnection conexion = BaseDeDatos.Abrir())
            {
                generada = Formatos.Ahora(conexion);
                LaboratorioLeido lab = LaboratoriosDatos.PorId(conexion, idLaboratorio);
                copia.Laboratorio = new LaboratorioDeLaCopia { Id = lab.Id, Nombre = lab.Nombre };
                copia.Modo = lab.Modo;
                copia.Deshabilitado = !lab.Habilitado;
                copia.UsoLibre = lab.UsoLibre;
                // registros_bitacoras.equipos_sin_internet existe desde db/10.
                copia.ConAvisosDeRed = true;
                copia.Equipos = Equipos(conexion, idLaboratorio);
                copia.Franjas = Franjas(conexion, idLaboratorio);
                copia.Excepciones = Excepciones(conexion, idLaboratorio);
                // 0.2.2 (auditoría): solo las clases que se dan aquí, las de sus franjas y sus sesiones
                // extra, no las de toda la escuela con sus códigos. Una extra nueva cambia las
                // excepciones, y con ellas la firma: el equipo vuelve a pedir la copia y le llega su clase.
                HashSet<int> deAqui = new HashSet<int>(copia.Franjas.Select(f => f.ClaseId)
                    .Concat(copia.Excepciones.Where(e => e.ClaseId.HasValue).Select(e => e.ClaseId.Value)));
                copia.Clases = Clases(conexion).Where(c => deAqui.Contains(c.Id)).ToList();
                copia.Estudiantes = Estudiantes(conexion, idLaboratorio);
            }

            // La firma, sin la hora: dos copias con el mismo horario tienen la misma.
            string firma = Etiquetas.De(copia);
            copia.Generada = BaseDeDatos.HoraDeDigLab(generada);
            Registro.Info("Copia local de " + copia.Laboratorio.Nombre + ": " + copia.Clases.Count + " clases, "
                + copia.Franjas.Count + " franjas, " + copia.Excepciones.Count + " excepciones, " + copia.Estudiantes.Count
                + " estudiantes, " + copia.Equipos.Count + " equipos, en " + reloj.ElapsedMilliseconds + " ms.");
            return new Armada { Copia = copia, Firma = firma };
        }

        /// <summary>Consultas.EquiposDelLaboratorio de DigLab. Sin la lista la copia sigue sirviendo: el estudiante escribe el número.</summary>
        private static List<string> Equipos(MySqlConnection conexion, int idLaboratorio)
        {
            List<KeyValuePair<string, long>> leidos = new List<KeyValuePair<string, long>>();
            try
            {
                using (MySqlCommand comando = new MySqlCommand(@"
                    SELECT MIN(rb.numero_computadora) AS equipo, UNIX_TIMESTAMP(MAX(rb.registrado_en)) AS ultima
                    FROM registros_bitacoras rb
                    INNER JOIN codigos_accesos ca ON ca.idcodigos_accesos = rb.fk_codigo_accesos
                    WHERE ca.laboratorios_idlaboratorios = @Lab
                      AND COALESCE(ca.fecha, DATE(ca.hora_registro)) >= CURDATE() - INTERVAL @Dias DAY
                      AND rb.registrado_en IS NOT NULL
                      AND rb.numero_computadora IS NOT NULL AND rb.numero_computadora <> ''
                    GROUP BY BINARY rb.numero_computadora", conexion))
                {
                    comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                    comando.Parameters.AddWithValue("@Dias", DiasEquiposRegistrados);
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        while (lector.Read())
                        {
                            long ultima = lector.IsDBNull(1) ? 0 : Convert.ToInt64(lector.GetValue(1), CultureInfo.InvariantCulture);
                            leidos.Add(new KeyValuePair<string, long>(lector.GetString(0), ultima));
                        }
                    }
                }
            }
            catch (MySqlException ex)
            {
                Registro.Aviso("Copia local del laboratorio " + idLaboratorio + ": sin la lista de equipos (" + ex.Number + "): " + ex.Message);
                return new List<string>();
            }

            return NombresDeEquipos.Limpiar(leidos);
        }

        /// <summary>
        /// Todas las clases activas de docentes activos (las sesiones extra pueden ser de cualquiera).
        /// Armar se queda solo con las de este laboratorio (0.2.2).
        /// </summary>
        private static List<ClaseDeLaCopia> Clases(MySqlConnection conexion)
        {
            List<ClaseDeLaCopia> clases = new List<ClaseDeLaCopia>();
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT c.idclases, c.codigo, c.vigente_desde, c.vigente_hasta, c.usuarios_idusuarios,
                       CONCAT_WS(' ', u.nombre, u.apellido_paterno, u.apellido_materno) AS profesor,
                       c.grupos_idgrupos, g.nombre_grupo, c.materias_id_materia, m.nombre_materia
                FROM clases c
                INNER JOIN usuarios u ON u.idusuarios = c.usuarios_idusuarios
                INNER JOIN grupos g   ON g.idgrupos = c.grupos_idgrupos
                INNER JOIN materias m ON m.id_materia = c.materias_id_materia
                WHERE c.activa = 1 AND u.activo = 1
                ORDER BY c.idclases", conexion))
            using (MySqlDataReader lector = comando.ExecuteReader())
            {
                while (lector.Read())
                {
                    clases.Add(new ClaseDeLaCopia
                    {
                        Id = lector.GetInt32(0),
                        Codigo = lector.GetString(1),
                        VigenteDesde = Formatos.Fecha(lector.GetDateTime(2)),
                        VigenteHasta = Formatos.Fecha(lector.GetDateTime(3)),
                        DocenteId = lector.GetInt32(4),
                        Docente = lector.GetString(5),
                        GrupoId = lector.GetInt32(6),
                        Grupo = lector.GetString(7),
                        MateriaId = lector.GetInt32(8),
                        Materia = lector.GetString(9)
                    });
                }
            }

            return clases;
        }

        /// <summary>Las franjas del laboratorio que aún sirven (VigenciaFranjas de DigLab, con db/20).</summary>
        private static List<FranjaDeLaCopia> Franjas(MySqlConnection conexion, int idLaboratorio)
        {
            List<FranjaDeLaCopia> franjas = new List<FranjaDeLaCopia>();
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT h.idhorarios, h.clases_idclases, h.dia_semana, h.hora_inicio, h.hora_fin,
                       h.vigente_desde AS franja_desde, h.vigente_hasta AS franja_hasta
                FROM horarios h INNER JOIN clases c ON c.idclases = h.clases_idclases
                WHERE h.laboratorios_idlaboratorios = @Lab AND c.activa = 1
                  AND LEAST(c.vigente_hasta, COALESCE(h.vigente_hasta, c.vigente_hasta)) >= CURDATE() - INTERVAL 1 DAY
                ORDER BY h.idhorarios", conexion))
            {
                comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        DateTime? desde = Formatos.FechaHora(lector, "franja_desde");
                        DateTime? hasta = Formatos.FechaHora(lector, "franja_hasta");
                        franjas.Add(new FranjaDeLaCopia
                        {
                            Id = lector.GetInt32(0),
                            ClaseId = lector.GetInt32(1),
                            DiaSemana = Convert.ToInt32(lector.GetValue(2), CultureInfo.InvariantCulture),
                            Inicio = Formatos.Hora(lector.GetTimeSpan(3)),
                            Fin = Formatos.Hora(lector.GetTimeSpan(4)),
                            VigenteDesde = desde.HasValue ? Formatos.Fecha(desde.Value) : (DateTimeOffset?)null,
                            VigenteHasta = hasta.HasValue ? Formatos.Fecha(hasta.Value) : (DateTimeOffset?)null
                        });
                    }
                }
            }

            return franjas;
        }

        /// <summary>Cancelaciones y sesiones extra del laboratorio, de 1 día atrás a 14 adelante.</summary>
        private static List<ExcepcionDeLaCopia> Excepciones(MySqlConnection conexion, int idLaboratorio)
        {
            List<ExcepcionDeLaCopia> excepciones = new List<ExcepcionDeLaCopia>();
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT x.idhorario_excepciones, x.tipo, x.fecha, x.horarios_idhorarios, x.clases_idclases, x.hora_inicio, x.hora_fin, x.motivo
                FROM horario_excepciones x
                LEFT JOIN horarios h ON h.idhorarios = x.horarios_idhorarios
                WHERE x.fecha BETWEEN CURDATE() - INTERVAL 1 DAY AND CURDATE() + INTERVAL @Dias DAY
                  AND COALESCE(x.laboratorios_idlaboratorios, h.laboratorios_idlaboratorios) = @Lab
                ORDER BY x.idhorario_excepciones", conexion))
            {
                comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                comando.Parameters.AddWithValue("@Dias", DiasHaciaAdelante);
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        ExcepcionDeLaCopiaTipo tipo;
                        switch ((Formatos.Texto(lector, "tipo") ?? "").Trim().ToLowerInvariant())
                        {
                            case "cancelada":
                                tipo = ExcepcionDeLaCopiaTipo.Cancelada;
                                break;
                            case "extra":
                                tipo = ExcepcionDeLaCopiaTipo.Extra;
                                break;
                            default:
                                continue;
                        }

                        TimeSpan? inicio = Formatos.Tiempo(lector, "hora_inicio");
                        TimeSpan? fin = Formatos.Tiempo(lector, "hora_fin");
                        string motivo = Formatos.Texto(lector, "motivo");
                        excepciones.Add(new ExcepcionDeLaCopia
                        {
                            Id = lector.GetInt32(0),
                            Tipo = tipo,
                            Fecha = Formatos.Fecha(lector.GetDateTime(2)),
                            FranjaId = Formatos.Entero(lector, "horarios_idhorarios"),
                            ClaseId = Formatos.Entero(lector, "clases_idclases"),
                            Inicio = inicio.HasValue ? Formatos.Hora(inicio.Value) : null,
                            Fin = fin.HasValue ? Formatos.Hora(fin.Value) : null,
                            Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo
                        });
                    }
                }
            }

            return excepciones;
        }

        /// <summary>
        /// Los estudiantes activos, solo id y matrícula (ni el nombre ni la contraseña: la copia la
        /// puede leer cualquiera en el equipo). Sin los suspendidos que valen en este laboratorio: los
        /// de toda la escuela y los del grupo del laboratorio (SuspensionesDatos de DigLab, db/27 y db/31).
        /// </summary>
        private static List<EstudianteDeLaCopia> Estudiantes(MySqlConnection conexion, int idLaboratorio)
        {
            List<EstudianteDeLaCopia> estudiantes = new List<EstudianteDeLaCopia>();
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT u.idusuarios, u.numero_identificador
                FROM usuarios u
                WHERE u.fk_tipo_usuario = @Estudiante AND u.activo = 1
                  AND u.numero_identificador IS NOT NULL AND u.numero_identificador <> ''
                  AND NOT EXISTS (SELECT 1 FROM suspensiones s_vigente
                      WHERE s_vigente.usuarios_idusuarios = u.idusuarios AND s_vigente.levantada_en IS NULL AND s_vigente.hasta > NOW()
                        AND (s_vigente.grupos_idgrupos IS NULL OR s_vigente.grupos_idgrupos =
                             (SELECT lg.grupos_idgrupos FROM laboratorios_grupo lg WHERE lg.laboratorios_idlaboratorios = @Lab LIMIT 1)))
                ORDER BY u.idusuarios", conexion))
            {
                comando.Parameters.AddWithValue("@Estudiante", TipoEstudiante);
                comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        estudiantes.Add(new EstudianteDeLaCopia { Id = lector.GetInt32(0), Matricula = lector.GetString(1).Trim() });
                    }
                }
            }

            return estudiantes;
        }
    }
}
