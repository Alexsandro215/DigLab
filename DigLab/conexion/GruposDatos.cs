using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DigLab.Infraestructura;
using MySql.Data.MySqlClient;

namespace DigLab.conexion
{
    /// <summary>Un grupo de laboratorios (db/31).</summary>
    internal sealed class GrupoInfo
    {
        public int Id;
        public string Nombre;
    }

    /// <summary>Un laboratorio y su grupo (null: ninguno, solo lo ve el master).</summary>
    internal sealed class LaboratorioDeGrupo
    {
        public int Id;
        public string Nombre;
        public bool Activo;
        public int? Grupo;
    }

    /// <summary>Un administrador (tipo 3) o una persona responsable (tipo 4) y su grupo.</summary>
    internal sealed class CuentaDeGrupo
    {
        public int Id;
        public string Numero;
        public string Nombre;
        public int Tipo;
        public bool Activo;
        /// <summary>Null: una responsable sin grupo ve todo; un administrador sin grupo es master solo si esta en la lista (EsMaster).</summary>
        public int? Grupo;

        /// <summary>
        /// Administracion general: un administrador activo sin grupo que esta en la lista de masters
        /// (GruposDatos.Masters; sin lista, cualquier administrador activo sin grupo, como hasta la 1.4.1).
        /// </summary>
        public bool EsMaster;

        public bool EsAdministrador
        {
            get { return Tipo == TiposUsuario.Administrador; }
        }
    }

    /// <summary>Lo de un laboratorio para la columna de su grupo en el panel del master.</summary>
    internal sealed class IndicadoresDeLaboratorio
    {
        /// <summary>"Este ciclo" en ese laboratorio: de la primera a la ultima fecha de sus clases vigentes hoy; null sin clases vigentes.</summary>
        public DateTime? CicloDesde;
        public DateTime? CicloHasta;
        /// <summary>Bitacoras registradas en ese laboratorio desde CicloDesde.</summary>
        public int Bitacoras;
        /// <summary>Docentes con clases vigentes ahi.</summary>
        public HashSet<int> Docentes = new HashSet<int>();
        /// <summary>De esos, los enlazados con el SIIA (db/24).</summary>
        public HashSet<int> Enlazados = new HashSet<int>();
    }

    /// <summary>Todo lo de los grupos de una vez, para la ventana del master.</summary>
    internal sealed class MapaDeGrupos
    {
        public List<GrupoInfo> Grupos = new List<GrupoInfo>();
        public List<LaboratorioDeGrupo> Laboratorios = new List<LaboratorioDeGrupo>();
        public List<CuentaDeGrupo> Cuentas = new List<CuentaDeGrupo>();
        /// <summary>
        /// True si manda la lista de masters (configuracion.cuentas_master, DigLab 1.4.2): un
        /// administrador sin grupo que no esta en ella no puede entrar. False sin lista.
        /// </summary>
        public bool ConListaDeMasters;
    }

    /// <summary>
    /// Los grupos de laboratorios con sus administradores y personas responsables (db/31,
    /// pedido del 2026-11-23). Solo los cambia el master (AlcanceDeSesion.EsMaster), siempre
    /// con su renglon del historial. Nunca se queda la escuela sin master: el ultimo master
    /// no se puede meter en un grupo ni quitar de la lista.
    ///
    /// Quien es master (pedido del 2026-11-30, DigLab 1.4.2: "es un master, no un admin"): las
    /// cuentas de la lista configuracion.cuentas_master (ids separados por comas, sin
    /// migracion: la tabla es de db/13), que el master cambia en Grupos › «Masters...». Un
    /// administrador sin grupo que no esta en la lista no puede entrar hasta que lo metan en un
    /// grupo. Sin lista (o si ninguna de sus cuentas sirve: dada de baja, borrada o metida en un
    /// grupo), como hasta la 1.4.1: cualquier administrador activo sin grupo es master. La lista
    /// se fija sola, con los masters de ese momento, la primera vez que un master abre Grupos.
    /// </summary>
    internal static class GruposDatos
    {
        private const int ErrorClaveDuplicada = 1062;

        /// <summary>La clave de la lista de masters en configuracion (db/13).</summary>
        public const string ClaveMasters = "cuentas_master";

        /// <summary>
        /// Los ids de los masters de hoy: los administradores activos sin grupo que estan en la
        /// lista o, sin lista (o si ninguno de la lista sirve), todos los administradores activos
        /// sin grupo. porLista dice cual de las dos manda. Necesita db/31.
        /// </summary>
        internal static HashSet<int> Masters(MySqlConnection conexion, MySqlTransaction transaccion, out bool porLista)
        {
            bool conBajas = Esquema.TieneBajas(conexion, transaccion);
            HashSet<int> sinGrupo = new HashSet<int>();
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT u.idusuarios FROM usuarios u
                LEFT JOIN usuarios_grupo ug ON ug.usuarios_idusuarios = u.idusuarios
                WHERE u.fk_tipo_usuario = @Admin AND ug.usuarios_idusuarios IS NULL" + (conBajas ? " AND u.activo = 1" : ""), conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@Admin", TiposUsuario.Administrador);
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        sinGrupo.Add(Convert.ToInt32(lector.GetValue(0), CultureInfo.InvariantCulture));
                    }
                }
            }

            HashSet<int> lista = ListaDeMasters(conexion, transaccion);
            if (lista != null)
            {
                HashSet<int> deLaLista = new HashSet<int>(sinGrupo.Where(lista.Contains));
                if (deLaLista.Count > 0)
                {
                    porLista = true;
                    return deLaLista;
                }

                Log.Aviso("Ninguna cuenta de la lista de masters es un administrador activo sin grupo: vale cualquier administrador sin grupo, como antes de la 1.4.2.");
            }

            porLista = false;
            return sinGrupo;
        }

        /// <summary>La lista guardada, o null si no hay (o la base no tiene configuracion, db/13).</summary>
        private static HashSet<int> ListaDeMasters(MySqlConnection conexion, MySqlTransaction transaccion)
        {
            Dictionary<string, string> valores = AjustesDatos.Leer(conexion, transaccion, ClaveMasters);
            string texto;
            if (valores == null || !valores.TryGetValue(ClaveMasters, out texto))
            {
                return null;
            }

            HashSet<int> ids = new HashSet<int>();
            foreach (string parte in (texto ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int id;
                if (int.TryParse(parte.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
                {
                    ids.Add(id);
                }
            }

            return ids.Count == 0 ? null : ids;
        }

        private static void GuardarLista(MySqlConnection conexion, MySqlTransaction transaccion, IEnumerable<int> ids)
        {
            AjustesDatos.GuardarEn(conexion, transaccion, ClaveMasters,
                string.Join(",", ids.Distinct().OrderBy(i => i).Select(i => i.ToString(CultureInfo.InvariantCulture))));
        }

        /// <summary>
        /// La primera vez que un master abre Grupos con la 1.4.2, la lista se fija con los masters de
        /// ese momento: desde ahi, quitar a un administrador de su grupo ya no lo hace master. No hace
        /// nada si ya hay lista, si la base no tiene db/13 o db/31, o si quien entra no es master.
        /// </summary>
        public static void FijarListaDeMasters()
        {
            if (!AlcanceDeSesion.EsMaster || Permisos.SoloConsulta)
            {
                return;
            }

            using (MySqlConnection conexion = new Conexion().GetConexion())
            using (MySqlTransaction transaccion = conexion.BeginTransaction())
            {
                if (!Esquema.Grupos(conexion, transaccion) || !Esquema.Ajustes(conexion, transaccion)
                    || ListaDeMasters(conexion, transaccion) != null)
                {
                    return;
                }

                bool porLista;
                HashSet<int> masters = Masters(conexion, transaccion, out porLista);
                if (masters.Count == 0)
                {
                    return;
                }

                GuardarLista(conexion, transaccion, masters);
                string nombres = NombresDe(conexion, transaccion, masters);
                Anotar(conexion, transaccion, AccionDeCambio.Alta, "configuracion", null, null,
                    "La administración general (master) queda fija en estas cuentas: " + nombres
                    + ". Un administrador sin grupo que no es master ya no puede entrar.",
                    null, HistorialCambios.Datos("Master", nombres));
                transaccion.Commit();
                Log.Info("Lista de masters fijada: " + string.Join(",", masters) + ".");
            }
        }

        /// <summary>
        /// Grupos › «Masters...»: quienes son la administracion general. Una cuenta que estaba en un
        /// grupo sale de el; una que deja de ser master se queda sin grupo y no puede entrar hasta que
        /// la metan en uno. Siempre queda al menos uno, y quien lo hace no se puede quitar a si mismo.
        /// </summary>
        public static void GuardarMasters(ICollection<int> elegidos)
        {
            ExigirMaster("Elegir quién es la administración general (master)");
            HashSet<int> pedidos = new HashSet<int>(elegidos ?? new int[0]);
            if (pedidos.Count == 0)
            {
                throw new ErrorDeDatos("Tiene que quedar al menos una cuenta master.");
            }

            using (MySqlConnection conexion = new Conexion().GetConexion())
            using (MySqlTransaction transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                if (!Esquema.Ajustes(conexion, transaccion))
                {
                    throw new ErrorDeDatos("La base no tiene dónde guardar la lista de masters: falta aplicar db/13_recuperacion_contrasena.sql.");
                }

                object yo = IdDeLaSesion(conexion, transaccion);
                if (yo is int && !pedidos.Contains((int)yo))
                {
                    throw new ErrorDeDatos("No puedes quitarte a ti mismo de la administración general: pídeselo a otro master.");
                }

                // Cada elegido: administrador activo, y en que grupo esta (para sacarlo de el).
                bool conBajas = Esquema.TieneBajas(conexion, transaccion);
                Dictionary<int, string> grupoDe = new Dictionary<int, string>();
                HashSet<int> validos = new HashSet<int>();
                using (MySqlCommand comando = new MySqlCommand(@"
                    SELECT u.idusuarios, IFNULL(g.nombre, '')
                    FROM usuarios u
                    LEFT JOIN usuarios_grupo ug ON ug.usuarios_idusuarios = u.idusuarios
                    LEFT JOIN grupos_laboratorios g ON g.idgrupos_laboratorios = ug.grupos_idgrupos
                    WHERE u.fk_tipo_usuario = @Admin" + (conBajas ? " AND u.activo = 1" : "") + @"
                      AND u.idusuarios IN (" + string.Join(",", pedidos.Select(i => i.ToString(CultureInfo.InvariantCulture))) + ")", conexion, transaccion))
                {
                    comando.Parameters.AddWithValue("@Admin", TiposUsuario.Administrador);
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        while (lector.Read())
                        {
                            int id = Convert.ToInt32(lector.GetValue(0), CultureInfo.InvariantCulture);
                            validos.Add(id);
                            if (!lector.IsDBNull(1) && lector.GetString(1).Length > 0)
                            {
                                grupoDe[id] = lector.GetString(1);
                            }
                        }
                    }
                }

                if (validos.Count != pedidos.Count)
                {
                    throw new ErrorDeDatos("Alguna de las cuentas elegidas ya no es un administrador activo. Cierra «Masters...» y vuelve a abrirlo.");
                }

                bool porLista;
                HashSet<int> antes = Masters(conexion, transaccion, out porLista);
                foreach (KeyValuePair<int, string> conGrupo in grupoDe)
                {
                    using (MySqlCommand comando = new MySqlCommand("DELETE FROM usuarios_grupo WHERE usuarios_idusuarios = @Usuario", conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Usuario", conGrupo.Key);
                        comando.ExecuteNonQuery();
                    }

                    Anotar(conexion, transaccion, AccionDeCambio.Mover, "usuarios_grupo", conGrupo.Key, null,
                        NombresDe(conexion, transaccion, new[] { conGrupo.Key }) + " sale del grupo «" + conGrupo.Value + "» y pasa a ser administración general (master).",
                        HistorialCambios.Datos("Grupo", conGrupo.Value), HistorialCambios.Datos("Grupo", "Ninguno (master)"));
                }

                GuardarLista(conexion, transaccion, validos);
                string nombresAntes = NombresDe(conexion, transaccion, antes);
                string nombresDespues = NombresDe(conexion, transaccion, validos);
                Anotar(conexion, transaccion, AccionDeCambio.Cambio, "configuracion", null, null,
                    "La administración general (master) ahora es: " + nombresDespues + ".",
                    HistorialCambios.Datos("Master", nombresAntes), HistorialCambios.Datos("Master", nombresDespues));
                transaccion.Commit();
                Log.Info("Lista de masters: " + string.Join(",", validos.OrderBy(i => i)) + ".");
            }
        }

        /// <summary>"Master DigLab, Ana López": los nombres de esas cuentas, por orden.</summary>
        private static string NombresDe(MySqlConnection conexion, MySqlTransaction transaccion, IEnumerable<int> ids)
        {
            List<int> lista = ids.Distinct().ToList();
            if (lista.Count == 0)
            {
                return "nadie";
            }

            List<string> nombres = new List<string>();
            using (MySqlCommand comando = new MySqlCommand(
                "SELECT TRIM(CONCAT(IFNULL(nombre, ''), ' ', IFNULL(apellido_paterno, ''))), numero_identificador FROM usuarios WHERE idusuarios IN ("
                + string.Join(",", lista.Select(i => i.ToString(CultureInfo.InvariantCulture))) + ") ORDER BY nombre, apellido_paterno", conexion, transaccion))
            using (MySqlDataReader lector = comando.ExecuteReader())
            {
                while (lector.Read())
                {
                    string nombre = lector.IsDBNull(0) ? "" : lector.GetString(0);
                    nombres.Add(nombre.Length > 0 ? nombre : (lector.IsDBNull(1) ? "" : lector.GetString(1)));
                }
            }

            return string.Join(", ", nombres);
        }

        /// <summary>Lanza ErrorDeDatos si falta db/31.</summary>
        public static MapaDeGrupos Leer()
        {
            MapaDeGrupos mapa = new MapaDeGrupos();
            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                ExigirTablas(conexion);
                bool conBajas = Esquema.TieneBajas(conexion);
                bool laboratoriosConBaja = Esquema.LaboratoriosDesactivables(conexion);
                using (MySqlCommand comando = new MySqlCommand(@"
                    SELECT idgrupos_laboratorios, nombre FROM grupos_laboratorios ORDER BY nombre;
                    SELECT l.idlaboratorios, l.nombre_laboratorio, " + (laboratoriosConBaja ? "l.activo" : "1") + @", lg.grupos_idgrupos
                    FROM laboratorios l
                    LEFT JOIN laboratorios_grupo lg ON lg.laboratorios_idlaboratorios = l.idlaboratorios
                    ORDER BY l.nombre_laboratorio;
                    SELECT u.idusuarios, u.numero_identificador,
                           TRIM(CONCAT(IFNULL(u.nombre, ''), ' ', IFNULL(u.apellido_paterno, ''), ' ', IFNULL(u.apellido_materno, ''))),
                           u.fk_tipo_usuario, " + (conBajas ? "u.activo" : "1") + @", ug.grupos_idgrupos
                    FROM usuarios u
                    LEFT JOIN usuarios_grupo ug ON ug.usuarios_idusuarios = u.idusuarios
                    WHERE u.fk_tipo_usuario IN (@Admin, @Responsable)
                    ORDER BY u.nombre, u.apellido_paterno;", conexion))
                {
                    comando.Parameters.AddWithValue("@Admin", TiposUsuario.Administrador);
                    comando.Parameters.AddWithValue("@Responsable", TiposUsuario.Encargado);
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        while (lector.Read())
                        {
                            mapa.Grupos.Add(new GrupoInfo { Id = lector.GetInt32(0), Nombre = lector.GetString(1) });
                        }

                        lector.NextResult();
                        while (lector.Read())
                        {
                            mapa.Laboratorios.Add(new LaboratorioDeGrupo
                            {
                                Id = lector.GetInt32(0),
                                Nombre = lector.GetString(1),
                                Activo = Convert.ToInt32(lector.GetValue(2), CultureInfo.InvariantCulture) == 1,
                                Grupo = lector.IsDBNull(3) ? (int?)null : lector.GetInt32(3)
                            });
                        }

                        lector.NextResult();
                        while (lector.Read())
                        {
                            mapa.Cuentas.Add(new CuentaDeGrupo
                            {
                                Id = lector.GetInt32(0),
                                Numero = lector.IsDBNull(1) ? "" : lector.GetString(1),
                                Nombre = lector.IsDBNull(2) ? "" : lector.GetString(2),
                                Tipo = Convert.ToInt32(lector.GetValue(3), CultureInfo.InvariantCulture),
                                Activo = Convert.ToInt32(lector.GetValue(4), CultureInfo.InvariantCulture) == 1,
                                Grupo = lector.IsDBNull(5) ? (int?)null : lector.GetInt32(5)
                            });
                        }
                    }
                }

                bool porLista;
                HashSet<int> masters = Masters(conexion, null, out porLista);
                mapa.ConListaDeMasters = porLista;
                foreach (CuentaDeGrupo cuenta in mapa.Cuentas)
                {
                    cuenta.EsMaster = cuenta.EsAdministrador && !cuenta.Grupo.HasValue && masters.Contains(cuenta.Id);
                }
            }

            return mapa;
        }

        /// <summary>
        /// Para las columnas de los grupos del master (pedido del 2026-11-23), por laboratorio: su
        /// ciclo (las clases vigentes hoy), las bitacoras registradas desde que empezo y sus
        /// docentes, con cuales estan enlazados con el SIIA. Tres consultas en una conexion; el
        /// panel lo lee cada pocos minutos, no cada 30 s.
        /// </summary>
        public static Dictionary<int, IndicadoresDeLaboratorio> LeerIndicadores()
        {
            Dictionary<int, IndicadoresDeLaboratorio> porLaboratorio = new Dictionary<int, IndicadoresDeLaboratorio>();
            Func<int, IndicadoresDeLaboratorio> de = id =>
            {
                IndicadoresDeLaboratorio indicadores;
                if (!porLaboratorio.TryGetValue(id, out indicadores))
                {
                    indicadores = new IndicadoresDeLaboratorio();
                    porLaboratorio[id] = indicadores;
                }

                return indicadores;
            };

            const string Vigentes = "c.activa = 1 AND c.vigente_desde <= CURDATE() AND c.vigente_hasta >= CURDATE()";
            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                bool conSiia = Esquema.EnlacesSiia(conexion);
                using (MySqlCommand comando = new MySqlCommand(@"
                    SELECT h.laboratorios_idlaboratorios, MIN(c.vigente_desde), MAX(c.vigente_hasta)
                    FROM horarios h JOIN clases c ON c.idclases = h.clases_idclases
                    WHERE " + Vigentes + @"
                    GROUP BY h.laboratorios_idlaboratorios;

                    SELECT ca.laboratorios_idlaboratorios, COUNT(*)
                    FROM registros_bitacoras rb
                    JOIN codigos_accesos ca ON ca.idcodigos_accesos = rb.fk_codigo_accesos
                    JOIN (SELECT h.laboratorios_idlaboratorios AS lab, MIN(c.vigente_desde) AS desde
                          FROM horarios h JOIN clases c ON c.idclases = h.clases_idclases
                          WHERE " + Vigentes + @"
                          GROUP BY h.laboratorios_idlaboratorios) ciclo ON ciclo.lab = ca.laboratorios_idlaboratorios
                    WHERE COALESCE(ca.fecha, DATE(ca.hora_registro)) >= ciclo.desde
                    GROUP BY ca.laboratorios_idlaboratorios;

                    SELECT DISTINCT h.laboratorios_idlaboratorios, c.usuarios_idusuarios, " + (conSiia ? "u.siia_enlazado_en IS NOT NULL" : "0") + @"
                    FROM horarios h
                    JOIN clases c ON c.idclases = h.clases_idclases
                    JOIN usuarios u ON u.idusuarios = c.usuarios_idusuarios
                    WHERE " + Vigentes + ";", conexion))
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        IndicadoresDeLaboratorio indicadores = de(lector.GetInt32(0));
                        indicadores.CicloDesde = lector.IsDBNull(1) ? (DateTime?)null : lector.GetDateTime(1);
                        indicadores.CicloHasta = lector.IsDBNull(2) ? (DateTime?)null : lector.GetDateTime(2);
                    }

                    lector.NextResult();
                    while (lector.Read())
                    {
                        de(lector.GetInt32(0)).Bitacoras = Convert.ToInt32(lector.GetValue(1), CultureInfo.InvariantCulture);
                    }

                    lector.NextResult();
                    while (lector.Read())
                    {
                        IndicadoresDeLaboratorio indicadores = de(lector.GetInt32(0));
                        int docente = lector.GetInt32(1);
                        indicadores.Docentes.Add(docente);
                        if (Convert.ToInt32(lector.GetValue(2), CultureInfo.InvariantCulture) == 1)
                        {
                            indicadores.Enlazados.Add(docente);
                        }
                    }
                }
            }

            return porLaboratorio;
        }

        /// <summary>Un grupo nuevo, sin laboratorios ni cuentas. Devuelve su id.</summary>
        public static int CrearGrupo(string nombre)
        {
            ExigirMaster("Crear un grupo de laboratorios");
            nombre = Limpio(nombre);
            using (MySqlConnection conexion = new Conexion().GetConexion())
            using (MySqlTransaction transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                int id;
                try
                {
                    using (MySqlCommand comando = new MySqlCommand(@"
                        INSERT INTO grupos_laboratorios (nombre, creado_en, creado_por) VALUES (@Nombre, NOW(), @Por);
                        SELECT LAST_INSERT_ID();", conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Nombre", nombre);
                        comando.Parameters.AddWithValue("@Por", IdDeLaSesion(conexion, transaccion));
                        id = Convert.ToInt32(comando.ExecuteScalar(), CultureInfo.InvariantCulture);
                    }
                }
                catch (MySqlException ex) when (ex.Number == ErrorClaveDuplicada)
                {
                    throw new ErrorDeDatos("Ya hay un grupo que se llama «" + nombre + "».");
                }

                Anotar(conexion, transaccion, AccionDeCambio.Alta, "grupos_laboratorios", id, null,
                    "Grupo de laboratorios nuevo: «" + nombre + "».", null, HistorialCambios.Datos("Grupo", nombre));
                transaccion.Commit();
                Log.Info("Grupo de laboratorios nuevo: '" + nombre + "' (" + id + ").");
                return id;
            }
        }

        public static void RenombrarGrupo(int id, string anterior, string nuevo)
        {
            ExigirMaster("Cambiar el nombre de un grupo de laboratorios");
            nuevo = Limpio(nuevo);
            using (MySqlConnection conexion = new Conexion().GetConexion())
            using (MySqlTransaction transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                try
                {
                    using (MySqlCommand comando = new MySqlCommand(
                        "UPDATE grupos_laboratorios SET nombre = @Nombre WHERE idgrupos_laboratorios = @Id", conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Nombre", nuevo);
                        comando.Parameters.AddWithValue("@Id", id);
                        comando.ExecuteNonQuery();
                    }
                }
                catch (MySqlException ex) when (ex.Number == ErrorClaveDuplicada)
                {
                    throw new ErrorDeDatos("Ya hay un grupo que se llama «" + nuevo + "».");
                }

                Anotar(conexion, transaccion, AccionDeCambio.Cambio, "grupos_laboratorios", id, null,
                    "Grupo de laboratorios renombrado: «" + anterior + "» pasa a llamarse «" + nuevo + "».",
                    HistorialCambios.Datos("Grupo", anterior), HistorialCambios.Datos("Grupo", nuevo));
                transaccion.Commit();
            }
        }

        /// <summary>
        /// Borra un grupo sin cuentas: sus laboratorios quedan sin grupo (solo los ve el master).
        /// Con cuentas, ErrorDeDatos: primero hay que pasarlas a otro grupo (o hacerlas master).
        /// </summary>
        public static void BorrarGrupo(int id, string nombre)
        {
            ExigirMaster("Borrar un grupo de laboratorios");
            using (MySqlConnection conexion = new Conexion().GetConexion())
            using (MySqlTransaction transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                using (MySqlCommand comando = new MySqlCommand(
                    "SELECT COUNT(*) FROM usuarios_grupo WHERE grupos_idgrupos = @Id", conexion, transaccion))
                {
                    comando.Parameters.AddWithValue("@Id", id);
                    if (Convert.ToInt32(comando.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                    {
                        throw new ErrorDeDatos("El grupo «" + nombre + "» todavía tiene administradores o personas responsables: "
                            + "pásalos a otro grupo antes de borrarlo.");
                    }
                }

                // Sus plantillas de horario (db/31) pasan a los laboratorios sin grupo, como sus
                // laboratorios; la que se prepara o la aplicada que no empieza, no: alguien las usa.
                bool conPlantillas = Esquema.PlantillasPorGrupo(conexion, transaccion);
                if (conPlantillas)
                {
                    using (MySqlCommand comando = new MySqlCommand(@"
                        SELECT COUNT(*) FROM ciclos_preliminares
                         WHERE grupo_labs = @Id AND (estado = 'borrador' OR (estado = 'publicado' AND desde > CURDATE()))", conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Id", id);
                        if (Convert.ToInt32(comando.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                        {
                            throw new ErrorDeDatos("El grupo «" + nombre + "» tiene un horario en preparación o uno aplicado que todavía no empieza "
                                + "(Próximo ciclo): descártalo o deshazlo antes de borrar el grupo.");
                        }
                    }
                }

                using (MySqlCommand comando = new MySqlCommand(@"
                    DELETE FROM laboratorios_grupo WHERE grupos_idgrupos = @Id;"
                    + (conPlantillas ? @"
                    UPDATE ciclos_preliminares SET grupo_labs = NULL WHERE grupo_labs = @Id;" : "") + @"
                    DELETE FROM grupos_laboratorios WHERE idgrupos_laboratorios = @Id;", conexion, transaccion))
                {
                    comando.Parameters.AddWithValue("@Id", id);
                    comando.ExecuteNonQuery();
                }

                Anotar(conexion, transaccion, AccionDeCambio.Quitar, "grupos_laboratorios", id, null,
                    "Se borró el grupo de laboratorios «" + nombre + "»: sus laboratorios" + (conPlantillas ? " y sus plantillas de horario" : "") + " quedan sin grupo.",
                    HistorialCambios.Datos("Grupo", nombre), null);
                transaccion.Commit();
            }
        }

        /// <summary>Pone un laboratorio en un grupo, o sin grupo (null): entonces solo lo ve el master.</summary>
        public static void PonerLaboratorio(int idLaboratorio, string nombreLaboratorio, int? idGrupo, string grupoAntes, string grupoDespues)
        {
            ExigirMaster("Cambiar el grupo de un laboratorio");
            using (MySqlConnection conexion = new Conexion().GetConexion())
            using (MySqlTransaction transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                using (MySqlCommand comando = new MySqlCommand(idGrupo.HasValue
                    ? @"INSERT INTO laboratorios_grupo (laboratorios_idlaboratorios, grupos_idgrupos) VALUES (@Lab, @Grupo)
                        ON DUPLICATE KEY UPDATE grupos_idgrupos = VALUES(grupos_idgrupos)"
                    : "DELETE FROM laboratorios_grupo WHERE laboratorios_idlaboratorios = @Lab", conexion, transaccion))
                {
                    comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                    comando.Parameters.AddWithValue("@Grupo", idGrupo.HasValue ? (object)idGrupo.Value : DBNull.Value);
                    comando.ExecuteNonQuery();
                }

                Anotar(conexion, transaccion, AccionDeCambio.Mover, "laboratorios_grupo", idLaboratorio, idLaboratorio,
                    "«" + nombreLaboratorio + "» " + (idGrupo.HasValue ? "pasa al grupo «" + grupoDespues + "»." : "queda sin grupo: solo lo ve la administración general."),
                    HistorialCambios.Datos("Grupo", grupoAntes ?? "Ninguno"), HistorialCambios.Datos("Grupo", grupoDespues ?? "Ninguno"));
                transaccion.Commit();
            }

            Log.Info("Laboratorio " + idLaboratorio + " al grupo " + (idGrupo.HasValue ? idGrupo.Value.ToString(CultureInfo.InvariantCulture) : "(ninguno)") + ".");
        }

        /// <summary>
        /// Pone una cuenta (administrador o persona responsable) en un grupo, o sin grupo (null).
        /// Con lista de masters, un administrador que entra a un grupo sale de la lista, y uno que
        /// queda sin grupo no es master (no puede entrar hasta que lo metan en otro grupo o lo
        /// marquen en «Masters...»); sin lista, un administrador sin grupo es master, como antes.
        /// Nunca deja la escuela sin un master activo.
        /// </summary>
        public static void PonerCuenta(int idUsuario, string nombre, int? idGrupo, string grupoAntes, string grupoDespues)
        {
            ExigirMaster("Cambiar el grupo de un administrador o de una persona responsable");
            using (MySqlConnection conexion = new Conexion().GetConexion())
            using (MySqlTransaction transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                if (idGrupo.HasValue)
                {
                    ComprobarQueQuedaMaster(conexion, transaccion, idUsuario);
                    HashSet<int> lista = ListaDeMasters(conexion, transaccion);
                    if (lista != null && lista.Remove(idUsuario) && lista.Count > 0)
                    {
                        GuardarLista(conexion, transaccion, lista);
                    }
                }

                using (MySqlCommand comando = new MySqlCommand(idGrupo.HasValue
                    ? @"INSERT INTO usuarios_grupo (usuarios_idusuarios, grupos_idgrupos) VALUES (@Usuario, @Grupo)
                        ON DUPLICATE KEY UPDATE grupos_idgrupos = VALUES(grupos_idgrupos)"
                    : "DELETE FROM usuarios_grupo WHERE usuarios_idusuarios = @Usuario", conexion, transaccion))
                {
                    comando.Parameters.AddWithValue("@Usuario", idUsuario);
                    comando.Parameters.AddWithValue("@Grupo", idGrupo.HasValue ? (object)idGrupo.Value : DBNull.Value);
                    comando.ExecuteNonQuery();
                }

                Anotar(conexion, transaccion, AccionDeCambio.Mover, "usuarios_grupo", idUsuario, null,
                    nombre + (idGrupo.HasValue ? " pasa al grupo «" + grupoDespues + "»." : " queda sin grupo."),
                    HistorialCambios.Datos("Grupo", grupoAntes ?? "Ninguno"), HistorialCambios.Datos("Grupo", grupoDespues ?? "Ninguno"));
                transaccion.Commit();
            }

            Log.Info("Cuenta " + idUsuario + " al grupo " + (idGrupo.HasValue ? idGrupo.Value.ToString(CultureInfo.InvariantCulture) : "(ninguno)") + ".");
        }

        /// <summary>La cuenta que se acaba de dar de alta (por su numero), a ese grupo.</summary>
        public static void PonerCuentaNueva(string numero, int idGrupo, string grupo)
        {
            int id;
            string nombre;
            using (MySqlConnection conexion = new Conexion().GetConexion())
            using (MySqlCommand comando = new MySqlCommand(
                "SELECT idusuarios, TRIM(CONCAT(IFNULL(nombre, ''), ' ', IFNULL(apellido_paterno, ''))) FROM usuarios WHERE numero_identificador = @Numero LIMIT 1", conexion))
            {
                comando.Parameters.AddWithValue("@Numero", numero ?? "");
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    if (!lector.Read())
                    {
                        throw new ErrorDeDatos("No se encontró la cuenta recién registrada (" + numero + ").");
                    }

                    id = lector.GetInt32(0);
                    nombre = lector.GetString(1);
                }
            }

            PonerCuenta(id, nombre, idGrupo, null, grupo);
        }

        /// <summary>
        /// Un administrador (tipo 3) por su id, para editarlo desde «Grupos y administradores» (pedido del
        /// 2026-11-24). Null si ya no existe o ya no es administrador.
        /// </summary>
        public static UsuarioInfo LeerAdministrador(int id)
        {
            ExigirMaster("Editar un administrador");
            using (MySqlConnection conexion = new Conexion().GetConexion())
            using (MySqlCommand comando = new MySqlCommand(
                "SELECT idusuarios, numero_identificador, nombre, apellido_paterno, apellido_materno, correo FROM usuarios WHERE idusuarios = @Id AND fk_tipo_usuario = @Tipo", conexion))
            {
                comando.Parameters.AddWithValue("@Id", id);
                comando.Parameters.AddWithValue("@Tipo", TiposUsuario.Administrador);
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    if (!lector.Read())
                    {
                        return null;
                    }

                    Func<int, string> texto = i => lector.IsDBNull(i) ? "" : Convert.ToString(lector.GetValue(i), CultureInfo.InvariantCulture);
                    return new UsuarioInfo
                    {
                        Id = Convert.ToInt32(lector.GetValue(0), CultureInfo.InvariantCulture),
                        Matricula = texto(1),
                        Nombre = texto(2),
                        ApellidoPaterno = texto(3),
                        ApellidoMaterno = texto(4),
                        Correo = texto(5),
                        Activo = true
                    };
                }
            }
        }

        /// <summary>Que al meter a alguien en un grupo quede al menos otro master.</summary>
        private static void ComprobarQueQuedaMaster(MySqlConnection conexion, MySqlTransaction transaccion, int idUsuario)
        {
            bool porLista;
            HashSet<int> masters = Masters(conexion, transaccion, out porLista);
            if (masters.Contains(idUsuario) && masters.Count == 1)
            {
                throw new ErrorDeDatos("Es la única cuenta de la administración general (master): si entra a un grupo, nadie podría "
                    + "volver a manejar los grupos. Primero marca otra cuenta como master en «Masters...».");
            }
        }

        private static void Anotar(MySqlConnection conexion, MySqlTransaction transaccion, string accion, string tabla, int? id, int? laboratorio,
            string descripcion, string antes, string despues)
        {
            HistorialCambios.Anotar(conexion, transaccion, new CambioPorAnotar
            {
                Tipo = TipoDeCambio.Grupo,
                Accion = accion,
                Tabla = tabla,
                RegistroId = id,
                LaboratorioId = laboratorio,
                Descripcion = descripcion,
                Antes = antes,
                Despues = despues
            });
        }

        private static string Limpio(string nombre)
        {
            nombre = (nombre ?? "").Trim();
            if (nombre.Length == 0)
            {
                throw new ErrorDeDatos("Escribe el nombre del grupo.");
            }

            if (nombre.Length > 80)
            {
                throw new ErrorDeDatos("El nombre del grupo es muy largo (80 letras como mucho).");
            }

            return nombre;
        }

        private static void ExigirMaster(string accion)
        {
            Permisos.Exigir(accion);
            if (!AlcanceDeSesion.EsMaster)
            {
                throw new ErrorDeDatos("Solo la administración general (master) puede " + char.ToLower(accion[0]) + accion.Substring(1) + ".");
            }
        }

        private static void ExigirTablas(MySqlConnection conexion, MySqlTransaction transaccion = null)
        {
            if (!Esquema.Grupos(conexion, transaccion))
            {
                throw new ErrorDeDatos("A la base de datos le falta una actualización (db/31_grupos.sql): hasta aplicarla, "
                    + "no hay grupos de laboratorios y todos los administradores ven todo.");
            }
        }

        private static object IdDeLaSesion(MySqlConnection conexion, MySqlTransaction transaccion)
        {
            using (MySqlCommand comando = new MySqlCommand(
                "SELECT idusuarios FROM usuarios WHERE numero_identificador = @Yo LIMIT 1", conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@Yo", Datos_User.getUser() ?? "");
                object valor = comando.ExecuteScalar();
                return valor == null || valor == DBNull.Value ? (object)DBNull.Value : Convert.ToInt32(valor, CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>Las cuentas de la administracion (tipo 3): el master las da de alta en «Grupos y administradores».</summary>
    internal class AdministradoresDatos : UsuariosDatos
    {
        protected override int TipoUsuario
        {
            get { return TiposUsuario.Administrador; }
        }

        public override string NombreIdentificador
        {
            get { return "el usuario"; }
        }

        protected override string NombreDelTipo
        {
            get { return "administrador"; }
        }

        // Solo la administracion general crea, edita o da de baja administradores. Antes solo lo
        // exigia la lectura (LeerAdministrador): ahora tambien lo que escribe (auditoria del 2026-11-24).
        protected override void ExigirPermiso(string accion)
        {
            Permisos.ExigirMaster(accion);
        }

        // Editar un administrador deja su renglon en el historial, como agregarlo o quitarlo de un grupo.
        protected override void AnotarCambio(MySqlConnection conexion, MySqlTransaction transaccion, int id, string identificadorAntes,
            DatosUsuario datos, bool conContrasena)
        {
            string nombre = string.Join(" ", new[] { datos.Nombre, datos.ApellidoPaterno, datos.ApellidoMaterno }
                .Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()));
            bool otroUsuario = !string.Equals(identificadorAntes ?? "", datos.Matricula ?? "", StringComparison.OrdinalIgnoreCase);
            HistorialCambios.Anotar(conexion, transaccion, new CambioPorAnotar
            {
                Tipo = TipoDeCambio.Cuenta,
                Accion = AccionDeCambio.Editar,
                Tabla = "usuarios",
                RegistroId = id,
                Descripcion = "Se editó la cuenta de administrador de " + nombre
                    + (otroUsuario ? ": ahora entra con el usuario " + datos.Matricula : "")
                    + (conContrasena ? (otroUsuario ? ", y" : ":") + " tiene contraseña nueva" : "") + ".",
                Antes = HistorialCambios.Datos("Usuario", identificadorAntes ?? ""),
                Despues = conContrasena ? HistorialCambios.Datos("Usuario", datos.Matricula ?? "", "Contraseña", "Nueva")
                    : HistorialCambios.Datos("Usuario", datos.Matricula ?? "")
            });
        }
    }
}
