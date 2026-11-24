using System;
using System.Globalization;
using DigLab.Infraestructura;
using System.Data.SqlClient;

namespace DigLab.conexion
{
    /// <summary>
    /// La sesion de hoy de una clase mientras se da, con el reloj del servidor:
    /// el bloque que esta en curso (BloqueEnCurso), su sesion si ya existe (Leer)
    /// y, si ningun alumno ha registrado todavia, crearla (Crear). Lo usan
    /// "Reportar una falla" (db/15) y "Dar asistencia" (db/22): solo mientras
    /// dura la clase, la misma regla que quitar una asistencia (db/17). Todo en
    /// la conexion de Conexion.GetConexion, que fija -06:00: ningun metodo usa el
    /// reloj del equipo para decidir.
    /// </summary>
    internal static class SesionDeHoy
    {
        /// <summary>
        /// El bloque de esa clase que se esta dando ahora (inicio &lt;= ahora &lt; fin,
        /// reloj del servidor), o null: una franja suya que hoy se da (dia de la
        /// semana, vigencia de la clase y, con db/20, la de la franja; no
        /// cancelada hoy) o una sesion extra suya de hoy (tambien lo que le quedo
        /// a una clase recortada). La clase tiene que ser de ese profesor, activa y
        /// vigente. No cuentan los 15 minutos de antes ni la pausa entre dos
        /// bloques. Si hubiera dos a la vez, el que empezo antes.
        /// </summary>
        public static SesionAgenda BloqueEnCurso(ConexionBd conexion, int idClase, int idProfesor)
        {
            bool conVigencia = Esquema.VigenciaDeFranjas(conexion);
            using (ComandoBd comando = new ComandoBd(@"
                SELECT TOP 1 b.extra, b.id, b.lab, b.inicio, b.fin FROM (
                    SELECT 0 AS extra, h.idhorarios AS id, h.laboratorios_idlaboratorios AS lab, h.hora_inicio AS inicio, h.hora_fin AS fin
                    FROM horarios h
                    INNER JOIN clases c ON c.idclases = h.clases_idclases
                    WHERE h.clases_idclases = @Clase AND c.usuarios_idusuarios = @Profesor
                      AND h.dia_semana = " + Bd.DiaDeHoy + @"
                      AND " + VigenciaFranjas.SeDa(conVigencia, "" + Bd.Hoy + "") + @"
                      AND h.hora_inicio <= " + Bd.HoraActual + @" AND " + Bd.HoraActual + @" < h.hora_fin
                      AND NOT EXISTS (SELECT 1 FROM horario_excepciones xc
                                      WHERE xc.tipo = 'cancelada' AND xc.horarios_idhorarios = h.idhorarios AND xc.fecha = " + Bd.Hoy + @")
                    UNION ALL
                    SELECT 1, x.idhorario_excepciones, x.laboratorios_idlaboratorios, x.hora_inicio, x.hora_fin
                    FROM horario_excepciones x
                    INNER JOIN clases c ON c.idclases = x.clases_idclases
                    WHERE x.clases_idclases = @Clase AND c.usuarios_idusuarios = @Profesor AND x.tipo = 'extra' AND x.fecha = " + Bd.Hoy + @"
                      AND c.activa = 1 AND " + Bd.Hoy + @" BETWEEN c.vigente_desde AND c.vigente_hasta
                      AND x.hora_inicio <= " + Bd.HoraActual + @" AND " + Bd.HoraActual + @" < x.hora_fin
                ) b ORDER BY b.inicio", conexion))
            {
                comando.Parameters.AddWithValue("@Clase", idClase);
                comando.Parameters.AddWithValue("@Profesor", idProfesor);
                using (LectorBd reader = comando.ExecuteReader())
                {
                    if (!reader.Read() || reader.IsDBNull(2) || reader.IsDBNull(3) || reader.IsDBNull(4))
                    {
                        return null;
                    }

                    bool esExtra = Convert.ToInt32(reader[0]) == 1;
                    int id = Convert.ToInt32(reader[1]);
                    return new SesionAgenda
                    {
                        EsExtra = esExtra,
                        FranjaId = esExtra ? (int?)null : id,
                        ExcepcionId = esExtra ? id : (int?)null,
                        ClaseId = idClase,
                        ProfesorId = idProfesor,
                        LaboratorioId = Convert.ToInt32(reader[2]),
                        Inicio = reader.GetTimeSpan(3),
                        Fin = reader.GetTimeSpan(4)
                    };
                }
            }
        }

        /// <summary>La sesion de hoy de esa clase (franja y fecha, o su sesion extra), o null.</summary>
        public static int? Leer(ConexionBd conexion, SesionAgenda clase)
        {
            using (ComandoBd comando = new ComandoBd(clase.EsExtra
                ? "SELECT TOP 1 idcodigos_accesos FROM codigos_accesos WHERE horario_excepciones_id = @Id ORDER BY idcodigos_accesos"
                : "SELECT TOP 1 idcodigos_accesos FROM codigos_accesos WHERE horarios_idhorarios = @Id AND fecha = " + Bd.Hoy + " ORDER BY idcodigos_accesos", conexion))
            {
                comando.Parameters.AddWithValue("@Id", clase.EsExtra ? clase.ExcepcionId.GetValueOrDefault() : clase.FranjaId.GetValueOrDefault());
                object resultado = comando.ExecuteScalar();
                return resultado == null || resultado == DBNull.Value ? (int?)null : Convert.ToInt32(resultado);
            }
        }

        /// <summary>
        /// Si ningun alumno ha registrado, la sesion aun no existe: se crea ahora,
        /// solo si la clase es suya, de hoy, activa y vigente, no cancelada y en
        /// curso (reloj del servidor), y el profesor no esta dado de baja. Su codigo
        /// es el que teclearan sus alumnos segun la forma de acceso del laboratorio
        /// que dice el servidor (no la que tenia el panel, que pudo cambiar): el
        /// fijo de la clase, el generado de la semana o, sin codigos, uno al azar,
        /// como la crearia el primer alumno. Null si no se pudo.
        /// </summary>
        /// <param name="paraQue">Para el log: "al reportar una falla", "al dar una asistencia".</param>
        public static int? Crear(ConexionBd conexion, SesionAgenda clase, int idProfesor, string paraQue)
        {
            DateTime hoy;
            using (ComandoBd comando = new ComandoBd("SELECT " + Bd.Hoy + "", conexion))
            {
                hoy = Convert.ToDateTime(comando.ExecuteScalar(), CultureInfo.InvariantCulture).Date;
            }

            int id = clase.EsExtra ? clase.ExcepcionId.GetValueOrDefault() : clase.FranjaId.GetValueOrDefault();
            ModoCodigo modo = ModosDeAcceso.Leer(conexion, clase.LaboratorioId);
            string codigo = modo == ModoCodigo.Fijo ? null
                : (modo == ModoCodigo.Renovable ? CodigosGenerados.ParaSesion(conexion, clase.EsExtra, id, hoy) : null)
                    ?? CodigosDeSesion.NuevoLibre(conexion, hoy);
            string profesorActivo = Esquema.TieneBajas(conexion) ? " AND u.activo = 1" : "";
            // La franja tiene que darse hoy tambien con su propia vigencia (db/20):
            // una terminada ya no abre sesion aunque su clase siga.
            bool conVigencia = Esquema.VigenciaDeFranjas(conexion);
            string insertar = clase.EsExtra
                ? @"
                INSERT INTO codigos_accesos
                    (codigo, hora_registro, fecha, hora_entrada, hora_salida, materias_id_materia, grupos_idgrupos,
                     laboratorios_idlaboratorios, usuarios_idusuarios, horarios_idhorarios, horario_excepciones_id)
                SELECT COALESCE(@Codigo, c.codigo), " + Bd.Ahora + @", " + Bd.Hoy + @", x.hora_inicio, x.hora_fin, c.materias_id_materia, c.grupos_idgrupos,
                       x.laboratorios_idlaboratorios, c.usuarios_idusuarios, NULL, x.idhorario_excepciones
                FROM horario_excepciones x
                INNER JOIN clases c   ON c.idclases = x.clases_idclases
                INNER JOIN usuarios u ON u.idusuarios = c.usuarios_idusuarios
                WHERE x.idhorario_excepciones = @Id AND x.tipo = 'extra' AND x.fecha = " + Bd.Hoy + @"
                  AND c.activa = 1 AND " + Bd.Hoy + @" BETWEEN c.vigente_desde AND c.vigente_hasta" + profesorActivo + @"
                  AND c.usuarios_idusuarios = @Profesor
                  AND " + Bd.HoraActual + @" BETWEEN x.hora_inicio AND x.hora_fin"
                : @"
                INSERT INTO codigos_accesos
                    (codigo, hora_registro, fecha, hora_entrada, hora_salida, materias_id_materia, grupos_idgrupos,
                     laboratorios_idlaboratorios, usuarios_idusuarios, horarios_idhorarios, horario_excepciones_id)
                SELECT COALESCE(@Codigo, c.codigo), " + Bd.Ahora + @", " + Bd.Hoy + @", h.hora_inicio, h.hora_fin, c.materias_id_materia, c.grupos_idgrupos,
                       h.laboratorios_idlaboratorios, c.usuarios_idusuarios, h.idhorarios, NULL
                FROM horarios h
                INNER JOIN clases c   ON c.idclases = h.clases_idclases
                INNER JOIN usuarios u ON u.idusuarios = c.usuarios_idusuarios
                WHERE h.idhorarios = @Id AND h.dia_semana = " + Bd.DiaDeHoy + @"
                  AND " + VigenciaFranjas.SeDa(conVigencia, "" + Bd.Hoy + "") + profesorActivo + @"
                  AND c.usuarios_idusuarios = @Profesor
                  AND " + Bd.HoraActual + @" BETWEEN h.hora_inicio AND h.hora_fin
                  AND NOT EXISTS (SELECT 1 FROM horario_excepciones xc
                                  WHERE xc.tipo = 'cancelada' AND xc.horarios_idhorarios = h.idhorarios AND xc.fecha = " + Bd.Hoy + @")";
            try
            {
                using (ComandoBd comando = new ComandoBd(insertar, conexion))
                {
                    comando.Parameters.AddWithValue("@Codigo", codigo == null ? (object)DBNull.Value : codigo);
                    comando.Parameters.AddWithValue("@Id", id);
                    comando.Parameters.AddWithValue("@Profesor", idProfesor);
                    if (comando.ExecuteNonQuery() == 1)
                    {
                        int nueva = (int)comando.LastInsertedId;
                        Log.Info("Sesion " + nueva + " creada " + paraQue + " el profesor " + idProfesor
                            + " (" + (clase.EsExtra ? "extra " : "franja ") + id + ").");
                        return nueva;
                    }
                }
            }
            catch (SqlException ex) when (ErroresBd.ClaveDuplicada(ex))
            {
                // La creo a la vez el primer alumno: vale esa.
                return Leer(conexion, clase);
            }

            return null;
        }
    }
}
