using System;
using System.Collections.Generic;
using System.Linq;
using DigLab.conexion;
using MySql.Data.MySqlClient;

namespace DigLab.Infraestructura
{
    /// <summary>
    /// Que laboratorios ve y maneja quien tiene la sesion abierta (db/31, pedido del
    /// 2026-11-23: "se repartiran administradores para administrar distintos
    /// laboratorios"). Master -> grupos de laboratorios -> administradores y personas
    /// responsables de cada grupo:
    ///   - un administrador sin grupo es master: ve y hace todo, como antes;
    ///   - uno con grupo solo ve los laboratorios de su grupo, y lo mismo que los demas
    ///     administradores de ese grupo;
    ///   - una persona responsable con grupo solo ve los de su grupo; sin grupo, todos.
    /// Se lee una vez al entrar (Cargar) y las pantallas preguntan aqui (Ve, Filtrar). Sin
    /// db/31, todos son master. Estudiantes y docentes no tienen grupo: lo ven todo, como
    /// siempre (no administran laboratorios).
    /// Todo va en una foto que no cambia (Estado) y se cambia entera de una vez: las lecturas
    /// en segundo plano (Estadisticas, el panel) nunca ven la mitad de un grupo y la mitad de
    /// otro mientras el master entra a uno o vuelve (auditoria del 2026-11-23).
    /// </summary>
    internal static class AlcanceDeSesion
    {
        private sealed class Estado
        {
            // Null: todos los laboratorios.
            public readonly HashSet<int> Laboratorios;
            public readonly int? Grupo;
            public readonly string NombreGrupo;
            // La base tiene grupos (db/31): el master ve su panel de grupos, sin la cuadricula.
            public readonly bool ConGrupos;
            // ciclos_preliminares tiene grupo_labs (db/31): cada plantilla de horario es de un grupo.
            public readonly bool PlantillasPorGrupo;
            // El master "entro" a un grupo (o a los laboratorios sin grupo) desde su panel: ve y
            // cambia lo mismo que los administradores de ese grupo. Lo suyo sigue en Grupo.
            public readonly bool Visitando;
            public readonly int? GrupoVisitado;

            public Estado(HashSet<int> laboratorios, int? grupo, string nombreGrupo, bool conGrupos, bool plantillasPorGrupo,
                bool visitando, int? grupoVisitado)
            {
                Laboratorios = laboratorios;
                Grupo = grupo;
                NombreGrupo = nombreGrupo ?? "";
                ConGrupos = conGrupos;
                PlantillasPorGrupo = plantillasPorGrupo;
                Visitando = visitando;
                GrupoVisitado = grupoVisitado;
            }

            /// <summary>El grupo con que se trabaja: el suyo o el que visita el master.</summary>
            public int? GrupoDeTrabajo
            {
                get { return Visitando ? GrupoVisitado : Grupo; }
            }
        }

        private static readonly Estado Vacio = new Estado(null, null, "", false, false, false, null);
        private static volatile Estado estado = Vacio;

        /// <summary>
        /// La base guarda de que grupo es cada plantilla de horario (db/31). Con ella, una
        /// plantilla nueva se guarda en el grupo de la sesion (Grupo).
        /// </summary>
        public static bool ConPlantillasPorGrupo
        {
            get { return estado.PlantillasPorGrupo; }
        }

        /// <summary>
        /// Proximo ciclo trabaja solo con las plantillas de un grupo y sus laboratorios: hay
        /// grupo_labs y la sesion no ve todos (un administrador de un grupo, o el master dentro de
        /// uno o de los laboratorios sin grupo).
        /// </summary>
        public static bool PlantillasDelGrupo
        {
            get
            {
                Estado e = estado;
                return e.PlantillasPorGrupo && e.Laboratorios != null;
            }
        }

        /// <summary>
        /// SQL: " AND alias.grupo_labs = 3" (o "IS NULL", los laboratorios sin grupo) para leer
        /// solo las plantillas de horario del grupo de la sesion; "" si no aplica
        /// (PlantillasDelGrupo false). Sin alias, la columna sola.
        /// </summary>
        public static string PlantillasSql(string alias)
        {
            Estado e = estado;
            if (!e.PlantillasPorGrupo || e.Laboratorios == null)
            {
                return "";
            }

            int? suyo = e.GrupoDeTrabajo;
            string columna = string.IsNullOrEmpty(alias) ? "grupo_labs" : alias + ".grupo_labs";
            return " AND " + columna + (suyo.HasValue ? " = " + suyo.Value : " IS NULL");
        }

        /// <summary>Los laboratorios que ve la sesion, o null si ve todos.</summary>
        public static ICollection<int> Laboratorios
        {
            get
            {
                HashSet<int> propios = estado.Laboratorios;
                return propios == null ? null : new List<int>(propios.OrderBy(i => i));
            }
        }

        /// <summary>"1,4,7" para un IN (...) de SQL ("-1" si no tiene ninguno); null si ve todos.</summary>
        public static string LaboratoriosSql
        {
            get
            {
                HashSet<int> propios = estado.Laboratorios;
                if (propios == null)
                {
                    return null;
                }

                return propios.Count == 0 ? "-1" : string.Join(",", propios.OrderBy(i => i));
            }
        }

        /// <summary>
        /// El grupo con que trabaja la sesion: el suyo o, si el master entro a uno, ese (null si
        /// entro a los laboratorios sin grupo). Un laboratorio nuevo se guarda en este grupo.
        /// </summary>
        public static int? Grupo
        {
            get { return estado.GrupoDeTrabajo; }
        }

        /// <summary>"Edificio A", o "" sin grupo.</summary>
        public static string NombreGrupo
        {
            get { return estado.NombreGrupo; }
        }

        /// <summary>True si la base tiene grupos de laboratorios (db/31).</summary>
        public static bool ConGrupos
        {
            get { return estado.ConGrupos; }
        }

        /// <summary>True si el master esta dentro de un grupo (o de los laboratorios sin grupo).</summary>
        public static bool Visitando
        {
            get { return estado.Visitando; }
        }

        /// <summary>
        /// La cuenta es de la administracion general (sin grupo), aunque ahora este dentro de
        /// un grupo: el panel del master, sin la cuadricula.
        /// </summary>
        public static bool CuentaMaster
        {
            get { return Datos_User.TipoUsuario == TiposUsuario.Administrador && estado.Grupo == null; }
        }

        /// <summary>
        /// El master entra a un grupo (idGrupo) o a los laboratorios sin grupo (null) desde su
        /// panel: hasta que vuelva (SalirDelGrupo), las ventanas solo ven esos laboratorios y
        /// funcionan como las de los administradores de ese grupo.
        /// </summary>
        public static void EntrarAlGrupo(int? idGrupo, string nombre, IEnumerable<int> suyos)
        {
            if (!CuentaMaster)
            {
                return;
            }

            Estado e = estado;
            Estado nuevo = new Estado(new HashSet<int>(suyos ?? Enumerable.Empty<int>()), e.Grupo, nombre, e.ConGrupos, e.PlantillasPorGrupo, true, idGrupo);
            estado = nuevo;
            Log.Info("La administracion general entro a \"" + nuevo.NombreGrupo + "\" (" + nuevo.Laboratorios.Count + " laboratorios).");
        }

        /// <summary>De vuelta al panel del master: otra vez todos los laboratorios.</summary>
        public static void SalirDelGrupo()
        {
            Estado e = estado;
            if (!e.Visitando)
            {
                return;
            }

            estado = new Estado(null, e.Grupo, "", e.ConGrupos, e.PlantillasPorGrupo, false, null);
        }

        /// <summary>
        /// La administracion general: un administrador sin grupo. Solo el puede crear grupos y
        /// administradores, y lo que vale para toda la escuela (Ajustes, versiones de DigLab,
        /// memorias de emergencia, "Apagar todos").
        /// </summary>
        public static bool EsMaster
        {
            // Dentro de un grupo, el master ve lo mismo que sus administradores.
            get { return CuentaMaster && !estado.Visitando; }
        }

        /// <summary>True si ve todos los laboratorios (master, o responsable sin grupo).</summary>
        public static bool VeTodos
        {
            get { return estado.Laboratorios == null; }
        }

        /// <summary>
        /// "" si ve todos; si no, "|labs:1,4,7": para que lo que se guarda leido (Estadisticas)
        /// no se reutilice al entrar o salir de un grupo.
        /// </summary>
        public static string Firma
        {
            get
            {
                HashSet<int> propios = estado.Laboratorios;
                return propios == null ? "" : "|labs:" + string.Join(",", propios.OrderBy(i => i));
            }
        }

        /// <summary>"todo el TESCHI" o, dentro de un grupo, "los laboratorios de «Edificio A»": para los textos de las cifras.</summary>
        public static string DondeSeCuenta
        {
            get
            {
                Estado e = estado;
                return e.Laboratorios == null ? "todo el TESCHI"
                    : "los laboratorios de «" + (e.NombreGrupo.Length > 0 ? e.NombreGrupo : "este grupo") + "»";
            }
        }

        public static bool Ve(int idLaboratorio)
        {
            HashSet<int> propios = estado.Laboratorios;
            return propios == null || propios.Contains(idLaboratorio);
        }

        /// <summary>Solo los de los laboratorios que ve la sesion; todos si ve todos.</summary>
        public static List<T> Filtrar<T>(IEnumerable<T> lista, Func<T, int> laboratorio)
        {
            HashSet<int> propios = estado.Laboratorios;
            return propios == null ? lista.ToList() : lista.Where(x => propios.Contains(laboratorio(x))).ToList();
        }

        /// <summary>
        /// " AND columna IN (1,4,7)" para una consulta, o "" si ve todos. Los ids son
        /// enteros de la base: no hay nada que escapar.
        /// </summary>
        public static string CondicionSql(string columna)
        {
            HashSet<int> propios = estado.Laboratorios;
            if (propios == null)
            {
                return "";
            }

            return propios.Count == 0
                ? " AND 1 = 0"
                : " AND " + columna + " IN (" + string.Join(",", propios.OrderBy(i => i)) + ")";
        }

        /// <summary>
        /// Al entrar un administrador o una persona responsable: su grupo y los laboratorios
        /// de ese grupo. Null si salio bien; si no, el problema, y no se entra (nunca se deja
        /// pasar a alguien de un grupo como si fuera master).
        /// </summary>
        public static string Cargar(string numeroIdentificador)
        {
            Limpiar();
            try
            {
                using (MySqlConnection conexion = new Conexion().GetConexion())
                {
                    if (!Esquema.Grupos(conexion))
                    {
                        return null;
                    }

                    bool plantillas = Esquema.PlantillasPorGrupo(conexion);
                    int? suId = null;
                    int? suGrupo = null;
                    string suNombre = "";
                    using (MySqlCommand comando = new MySqlCommand(@"
                        SELECT u.idusuarios, ug.grupos_idgrupos, IFNULL(g.nombre, '')
                        FROM usuarios u
                        LEFT JOIN usuarios_grupo ug ON ug.usuarios_idusuarios = u.idusuarios
                        LEFT JOIN grupos_laboratorios g ON g.idgrupos_laboratorios = ug.grupos_idgrupos
                        WHERE u.numero_identificador = @Yo
                        LIMIT 1", conexion))
                    {
                        comando.Parameters.AddWithValue("@Yo", numeroIdentificador ?? "");
                        using (MySqlDataReader lector = comando.ExecuteReader())
                        {
                            if (lector.Read())
                            {
                                suId = Convert.ToInt32(lector.GetValue(0));
                                suGrupo = lector.IsDBNull(1) ? (int?)null : lector.GetInt32(1);
                                suNombre = lector.GetString(2);
                            }
                        }
                    }

                    if (!suGrupo.HasValue)
                    {
                        // Un administrador sin grupo solo entra si es master (DigLab 1.4.2: la lista de
                        // Grupos › «Masters...»; sin lista, como antes, cualquiera sin grupo).
                        bool porLista;
                        if (Datos_User.TipoUsuario == TiposUsuario.Administrador
                            && !(suId.HasValue && GruposDatos.Masters(conexion, null, out porLista).Contains(suId.Value)))
                        {
                            Log.Aviso("El administrador " + numeroIdentificador + " no tiene grupo y no es master: no entra.");
                            return "Tu cuenta de administrador todavía no tiene un grupo de laboratorios y no es de la administración general (master)."
                                + Environment.NewLine + Environment.NewLine
                                + "Pide a la administración general que te agregue a un grupo en «Grupos y administradores».";
                        }

                        estado = new Estado(null, null, "", true, plantillas, false, null);
                        return null;
                    }

                    HashSet<int> suyos = new HashSet<int>();
                    using (MySqlCommand comando = new MySqlCommand(
                        "SELECT laboratorios_idlaboratorios FROM laboratorios_grupo WHERE grupos_idgrupos = @Grupo", conexion))
                    {
                        comando.Parameters.AddWithValue("@Grupo", suGrupo.Value);
                        using (MySqlDataReader lector = comando.ExecuteReader())
                        {
                            while (lector.Read())
                            {
                                suyos.Add(lector.GetInt32(0));
                            }
                        }
                    }

                    estado = new Estado(suyos, suGrupo, suNombre, true, plantillas, false, null);
                    Log.Info("Sesion del grupo \"" + suNombre + "\" (" + suyos.Count + " laboratorios).");
                    return null;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Leer el grupo de laboratorios de " + numeroIdentificador, ex);
                Limpiar();
                return "No se pudo leer a qué laboratorios tiene acceso tu cuenta. Inténtalo de nuevo; si sigue fallando, avisa a la administración de DigLab.";
            }
        }

        /// <summary>Un administrador de grupo creo un laboratorio (va a su grupo): que su sesion ya lo vea.</summary>
        public static void Agregar(int idLaboratorio)
        {
            Estado e = estado;
            if (e.Laboratorios != null)
            {
                estado = new Estado(new HashSet<int>(e.Laboratorios) { idLaboratorio }, e.Grupo, e.NombreGrupo, e.ConGrupos, e.PlantillasPorGrupo,
                    e.Visitando, e.GrupoVisitado);
            }
        }

        public static void Limpiar()
        {
            estado = Vacio;
        }
    }
}
