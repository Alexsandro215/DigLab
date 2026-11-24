using System;
using System.Collections.Generic;
using DigLab.Infraestructura;
using System.Data.SqlClient;

namespace DigLab.conexion
{
    /// <summary>
    /// Proximo ciclo por grupo de laboratorios (db/31, fase 3, 2026-11-23): un administrador de
    /// un grupo (o el master dentro de uno, o de los laboratorios sin grupo) solo ve, prepara y
    /// aplica las plantillas de su grupo, y al aplicar solo se terminan las clases de sus
    /// laboratorios. Una clase "es del grupo" si tiene horas en alguno de sus laboratorios o, sin
    /// horas en ninguno, si la creo una plantilla aplicada de ese grupo. Una que tambien tiene
    /// horas en laboratorios de otro grupo no se puede partir (la misma persona docente, grupo y
    /// materia no puede estar dos veces a la vez, regla R6): mientras siga asi, el grupo no
    /// aplica y la revision dice cual es (decision del usuario, 2026-11-23: "No aplicar y
    /// avisar"). Sin grupos (o sin db/31) todo es como antes: toda la escuela.
    /// </summary>
    internal partial class CicloPreliminarDatos
    {
        /// <summary>
        /// SQL: " AND (la clase alias toca los laboratorios del grupo)" o "" si la sesion ve todos.
        /// Los ids son enteros de la base: no hay nada que escapar.
        /// </summary>
        internal static string ClaseDelGrupo(string alias)
        {
            string condicion = CondicionDeClase(alias);
            return condicion == null ? "" : " AND " + condicion;
        }

        /// <summary>
        /// SQL para agregar con OR: " OR NOT (la clase alias toca los laboratorios del grupo)", o
        /// "" si la sesion ve todos. Las clases de otros grupos siguen como estan al aplicar:
        /// cuentan como ya programadas (choques y la regla R6).
        /// </summary>
        internal static string OClaseDeOtroGrupo(string alias)
        {
            string condicion = CondicionDeClase(alias);
            return condicion == null ? "" : " OR NOT " + condicion;
        }

        private static string CondicionDeClase(string alias)
        {
            string labs = AlcanceDeSesion.LaboratoriosSql;
            if (labs == null)
            {
                return null;
            }

            string h = "hg_" + alias;
            string sinHoras = "NOT EXISTS (SELECT 1 FROM horarios " + h + "x WHERE " + h + "x.clases_idclases = " + alias + ".idclases)";
            string deSuPlantilla = AlcanceDeSesion.ConPlantillasPorGrupo
                ? " OR (" + sinHoras + " AND EXISTS (SELECT 1 FROM ciclo_cargas kg_" + alias + " INNER JOIN ciclos_preliminares pg_" + alias
                  + " ON pg_" + alias + ".idciclo = kg_" + alias + ".idciclo WHERE kg_" + alias + ".clase_publicada = " + alias + ".idclases"
                  + AlcanceDeSesion.PlantillasSql("pg_" + alias) + "))"
                : "";
            return "(EXISTS (SELECT 1 FROM horarios " + h + " WHERE " + h + ".clases_idclases = " + alias + ".idclases AND "
                + h + ".laboratorios_idlaboratorios IN (" + labs + "))" + deSuPlantilla + ")";
        }

        /// <summary>
        /// SQL: " AND la franja (columna de laboratorio) es de los laboratorios del grupo", o "" si
        /// la sesion ve todos.
        /// </summary>
        internal static string FranjaDelGrupo(string columnaLaboratorio)
        {
            string labs = AlcanceDeSesion.LaboratoriosSql;
            return labs == null ? "" : " AND " + columnaLaboratorio + " IN (" + labs + ")";
        }

        /// <summary>
        /// Los laboratorios que se copian de un dia: los pedidos, solo los del grupo (null pedidos =
        /// todos los del grupo). Sin grupo, los pedidos tal cual.
        /// </summary>
        private static ICollection<int> LaboratoriosParaCopiar(ICollection<int> pedidos)
        {
            ICollection<int> suyos = AlcanceDeSesion.Laboratorios;
            if (suyos == null)
            {
                return pedidos;
            }

            if (pedidos == null)
            {
                return suyos;
            }

            HashSet<int> deEllos = new HashSet<int>(suyos);
            List<int> quedan = new List<int>();
            foreach (int laboratorio in pedidos)
            {
                if (deEllos.Contains(laboratorio))
                {
                    quedan.Add(laboratorio);
                }
            }

            return quedan;
        }

        /// <summary>
        /// Antes de aplicar en un grupo: las clases que se terminarian (lasQueTerminan, alias c) y
        /// tambien tienen horas en laboratorios de otro grupo, y los laboratorios de la plantilla
        /// que no son del grupo. Las dos cosas no dejan aplicar (RevisionAplicacion). Solo lee.
        /// </summary>
        private static void LeerLoDeOtrosGrupos(ConexionBd conexion, TransaccionBd transaccion, int idCiclo, string lasQueTerminan,
            Action<ComandoBd> conFechas, DatosDeAplicacion datos)
        {
            string labs = AlcanceDeSesion.LaboratoriosSql;
            if (labs == null)
            {
                return;
            }

            datos.DelGrupo = AlcanceDeSesion.NombreGrupo.Length > 0 ? AlcanceDeSesion.NombreGrupo : "los laboratorios sin grupo";
            using (ComandoBd comando = new ComandoBd(@"
                SELECT m.nombre_materia, g.nombre_grupo, u.nombre AS p_nombre, u.apellido_paterno AS p_paterno,
                       (SELECT STRING_AGG(d.nombre, ', ') WITHIN GROUP (ORDER BY d.nombre)
                          FROM (SELECT DISTINCT CAST(l.nombre_laboratorio AS NVARCHAR(MAX)) AS nombre
                                  FROM horarios ho INNER JOIN laboratorios l ON l.idlaboratorios = ho.laboratorios_idlaboratorios
                                 WHERE ho.clases_idclases = c.idclases AND ho.laboratorios_idlaboratorios NOT IN (" + labs + @")) d) AS fuera
                FROM clases c
                INNER JOIN materias m ON m.id_materia = c.materias_id_materia
                INNER JOIN grupos g   ON g.idgrupos = c.grupos_idgrupos
                INNER JOIN usuarios u ON u.idusuarios = c.usuarios_idusuarios
                WHERE " + lasQueTerminan + @"
                  AND EXISTS (SELECT 1 FROM horarios ho WHERE ho.clases_idclases = c.idclases AND ho.laboratorios_idlaboratorios NOT IN (" + labs + @"))
                ORDER BY m.nombre_materia, g.nombre_grupo", conexion, transaccion))
            {
                conFechas(comando);
                using (LectorBd reader = comando.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        datos.ClasesCompartidas.Add(Texto(reader, "nombre_materia") + " con " + Texto(reader, "nombre_grupo") + " ("
                            + HorariosDatos.NombreCorto(Texto(reader, "p_nombre"), Texto(reader, "p_paterno")) + "), también en "
                            + Texto(reader, "fuera"));
                    }
                }
            }

            using (ComandoBd comando = new ComandoBd(@"
                SELECT DISTINCT l.nombre_laboratorio
                FROM ciclo_franjas f
                INNER JOIN ciclo_cargas cc ON cc.idcarga = f.idcarga
                INNER JOIN laboratorios l  ON l.idlaboratorios = f.laboratorio
                WHERE cc.idciclo = @C AND cc.quitada = 0 AND f.laboratorio NOT IN (" + labs + @")
                ORDER BY l.nombre_laboratorio", conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@C", idCiclo);
                using (LectorBd reader = comando.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        datos.LaboratoriosDeOtroGrupo.Add(reader.GetString(0));
                    }
                }
            }
        }
    }
}
