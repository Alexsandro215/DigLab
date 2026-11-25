using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DigLab.Infraestructura;
using System.Data.SqlClient;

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
        /// <summary>Null: un administrador sin grupo es master; una responsable sin grupo ve todo.</summary>
        public int? Grupo;

        public bool EsAdministrador
        {
            get { return Tipo == TiposUsuario.Administrador; }
        }

        public bool EsMaster
        {
            get { return EsAdministrador && !Grupo.HasValue; }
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
    }

    /// <summary>
    /// Los grupos de laboratorios con sus administradores y personas responsables (db/31,
    /// pedido del 2026-11-23). Solo los cambia el master (AlcanceDeSesion.EsMaster), siempre
    /// con su renglon del historial. Nunca se queda la escuela sin master: el ultimo
    /// administrador activo sin grupo no se puede meter en un grupo.
    /// </summary>
    internal static class GruposDatos
    {
        /// <summary>Lanza ErrorDeDatos si falta db/31.</summary>
        public static MapaDeGrupos Leer()
        {
            MapaDeGrupos mapa = new MapaDeGrupos();
            using (ConexionBd conexion = new Conexion().GetConexion())
            {
                ExigirTablas(conexion);
                bool conBajas = Esquema.TieneBajas(conexion);
                bool laboratoriosConBaja = Esquema.LaboratoriosDesactivables(conexion);
                using (ComandoBd comando = new ComandoBd(@"
                    SELECT idgrupos_laboratorios, nombre FROM grupos_laboratorios ORDER BY nombre;
                    SELECT l.idlaboratorios, l.nombre_laboratorio, " + (laboratoriosConBaja ? "l.activo" : "1") + @", lg.grupos_idgrupos
                    FROM laboratorios l
                    LEFT JOIN laboratorios_grupo lg ON lg.laboratorios_idlaboratorios = l.idlaboratorios
                    ORDER BY l.nombre_laboratorio;
                    SELECT u.idusuarios, u.numero_identificador,
                           TRIM(CONCAT(COALESCE(u.nombre, ''), ' ', COALESCE(u.apellido_paterno, ''), ' ', COALESCE(u.apellido_materno, ''))),
                           u.fk_tipo_usuario, " + (conBajas ? "u.activo" : "1") + @", ug.grupos_idgrupos
                    FROM usuarios u
                    LEFT JOIN usuarios_grupo ug ON ug.usuarios_idusuarios = u.idusuarios
                    WHERE u.fk_tipo_usuario IN (@Admin, @Responsable)
                    ORDER BY u.nombre, u.apellido_paterno;", conexion))
                {
                    comando.Parameters.AddWithValue("@Admin", TiposUsuario.Administrador);
                    comando.Parameters.AddWithValue("@Responsable", TiposUsuario.Encargado);
                    using (LectorBd lector = comando.ExecuteReader())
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

            const string Vigentes = "c.activa = 1 AND c.vigente_desde <= " + Bd.Hoy + " AND c.vigente_hasta >= " + Bd.Hoy + "";
            using (ConexionBd conexion = new Conexion().GetConexion())
            {
                bool conSiia = Esquema.EnlacesSiia(conexion);
                using (ComandoBd comando = new ComandoBd(@"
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
                    WHERE COALESCE(ca.fecha, CAST(ca.hora_registro AS DATE)) >= ciclo.desde
                    GROUP BY ca.laboratorios_idlaboratorios;

                    SELECT DISTINCT h.laboratorios_idlaboratorios, c.usuarios_idusuarios, " + (conSiia ? "CASE WHEN u.siia_enlazado_en IS NOT NULL THEN 1 ELSE 0 END" : "0") + @"
                    FROM horarios h
                    JOIN clases c ON c.idclases = h.clases_idclases
                    JOIN usuarios u ON u.idusuarios = c.usuarios_idusuarios
                    WHERE " + Vigentes + ";", conexion))
                using (LectorBd lector = comando.ExecuteReader())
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
            using (ConexionBd conexion = new Conexion().GetConexion())
            using (TransaccionBd transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                int id;
                try
                {
                    using (ComandoBd comando = new ComandoBd(@"
                        INSERT INTO grupos_laboratorios (nombre, creado_en, creado_por) VALUES (@Nombre, " + Bd.Ahora + @", @Por);
                        SELECT CAST(SCOPE_IDENTITY() AS INT);", conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Nombre", nombre);
                        comando.Parameters.AddWithValue("@Por", IdDeLaSesion(conexion, transaccion));
                        id = Convert.ToInt32(comando.ExecuteScalar(), CultureInfo.InvariantCulture);
                    }
                }
                catch (SqlException ex) when (ErroresBd.ClaveDuplicada(ex))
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
            using (ConexionBd conexion = new Conexion().GetConexion())
            using (TransaccionBd transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                try
                {
                    using (ComandoBd comando = new ComandoBd(
                        "UPDATE grupos_laboratorios SET nombre = @Nombre WHERE idgrupos_laboratorios = @Id", conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Nombre", nuevo);
                        comando.Parameters.AddWithValue("@Id", id);
                        comando.ExecuteNonQuery();
                    }
                }
                catch (SqlException ex) when (ErroresBd.ClaveDuplicada(ex))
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
            using (ConexionBd conexion = new Conexion().GetConexion())
            using (TransaccionBd transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                using (ComandoBd comando = new ComandoBd(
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
                    using (ComandoBd comando = new ComandoBd(@"
                        SELECT COUNT(*) FROM ciclos_preliminares
                         WHERE grupo_labs = @Id AND (estado = 'borrador' OR (estado = 'publicado' AND desde > " + Bd.Hoy + @"))", conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Id", id);
                        if (Convert.ToInt32(comando.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                        {
                            throw new ErrorDeDatos("El grupo «" + nombre + "» tiene un horario en preparación o uno aplicado que todavía no empieza "
                                + "(Próximo ciclo): descártalo o deshazlo antes de borrar el grupo.");
                        }
                    }
                }

                using (ComandoBd comando = new ComandoBd(@"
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
            using (ConexionBd conexion = new Conexion().GetConexion())
            using (TransaccionBd transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                using (ComandoBd comando = new ComandoBd(idGrupo.HasValue
                    ? @"MERGE laboratorios_grupo WITH (HOLDLOCK) AS g USING (SELECT @Lab AS lab, @Grupo AS grupo) AS n
                           ON g.laboratorios_idlaboratorios = n.lab
                        WHEN MATCHED THEN UPDATE SET grupos_idgrupos = n.grupo
                        WHEN NOT MATCHED THEN INSERT (laboratorios_idlaboratorios, grupos_idgrupos) VALUES (n.lab, n.grupo);"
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
        /// Pone una cuenta (administrador o persona responsable) en un grupo, o sin grupo (null):
        /// un administrador sin grupo es master. Nunca deja la escuela sin un master activo.
        /// </summary>
        public static void PonerCuenta(int idUsuario, string nombre, int? idGrupo, string grupoAntes, string grupoDespues)
        {
            ExigirMaster("Cambiar el grupo de un administrador o de una persona responsable");
            using (ConexionBd conexion = new Conexion().GetConexion())
            using (TransaccionBd transaccion = conexion.BeginTransaction())
            {
                ExigirTablas(conexion, transaccion);
                if (idGrupo.HasValue)
                {
                    ComprobarQueQuedaMaster(conexion, transaccion, idUsuario);
                }

                using (ComandoBd comando = new ComandoBd(idGrupo.HasValue
                    ? @"MERGE usuarios_grupo WITH (HOLDLOCK) AS g USING (SELECT @Usuario AS usuario, @Grupo AS grupo) AS n
                           ON g.usuarios_idusuarios = n.usuario
                        WHEN MATCHED THEN UPDATE SET grupos_idgrupos = n.grupo
                        WHEN NOT MATCHED THEN INSERT (usuarios_idusuarios, grupos_idgrupos) VALUES (n.usuario, n.grupo);"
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
            using (ConexionBd conexion = new Conexion().GetConexion())
            using (ComandoBd comando = new ComandoBd(
                "SELECT TOP 1 idusuarios, TRIM(CONCAT(COALESCE(nombre, ''), ' ', COALESCE(apellido_paterno, ''))) FROM usuarios WHERE numero_identificador = @Numero", conexion))
            {
                comando.Parameters.AddWithValue("@Numero", numero ?? "");
                using (LectorBd lector = comando.ExecuteReader())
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
            using (ConexionBd conexion = new Conexion().GetConexion())
            using (ComandoBd comando = new ComandoBd(
                "SELECT idusuarios, numero_identificador, nombre, apellido_paterno, apellido_materno, correo FROM usuarios WHERE idusuarios = @Id AND fk_tipo_usuario = @Tipo", conexion))
            {
                comando.Parameters.AddWithValue("@Id", id);
                comando.Parameters.AddWithValue("@Tipo", TiposUsuario.Administrador);
                using (LectorBd lector = comando.ExecuteReader())
                {
                    if (!lector.Read())
                    {
                        return null;
                    }

                    Func<int, string> texto = i => lector.IsDBNull(i) ? "" : lector.GetString(i);
                    return new UsuarioInfo
                    {
                        Id = lector.GetInt32(0),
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

        /// <summary>Que al meter a alguien en un grupo quede al menos otro administrador activo sin grupo.</summary>
        private static void ComprobarQueQuedaMaster(ConexionBd conexion, TransaccionBd transaccion, int idUsuario)
        {
            bool conBajas = Esquema.TieneBajas(conexion, transaccion);
            using (ComandoBd comando = new ComandoBd(@"
                SELECT u.fk_tipo_usuario,
                       (SELECT COUNT(*) FROM usuarios m
                        LEFT JOIN usuarios_grupo mg ON mg.usuarios_idusuarios = m.idusuarios
                        WHERE m.fk_tipo_usuario = @Admin AND mg.usuarios_idusuarios IS NULL AND m.idusuarios <> @Usuario"
                        + (conBajas ? " AND m.activo = 1" : "") + @")
                FROM usuarios u WHERE u.idusuarios = @Usuario", conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@Usuario", idUsuario);
                comando.Parameters.AddWithValue("@Admin", TiposUsuario.Administrador);
                using (LectorBd lector = comando.ExecuteReader())
                {
                    if (lector.Read() && Convert.ToInt32(lector.GetValue(0), CultureInfo.InvariantCulture) == TiposUsuario.Administrador
                        && Convert.ToInt32(lector.GetValue(1), CultureInfo.InvariantCulture) == 0)
                    {
                        throw new ErrorDeDatos("Es la única cuenta de la administración general (master): si entra a un grupo, nadie podría "
                            + "volver a manejar los grupos. Primero registra otro administrador y déjalo sin grupo.");
                    }
                }
            }
        }

        private static void Anotar(ConexionBd conexion, TransaccionBd transaccion, string accion, string tabla, int id, int? laboratorio,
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

        private static void ExigirTablas(ConexionBd conexion, TransaccionBd transaccion = null)
        {
            if (!Esquema.Grupos(conexion, transaccion))
            {
                throw new ErrorDeDatos("A la base de datos le falta una actualización (db/31_grupos.sql): hasta aplicarla, "
                    + "no hay grupos de laboratorios y todos los administradores ven todo.");
            }
        }

        private static object IdDeLaSesion(ConexionBd conexion, TransaccionBd transaccion)
        {
            using (ComandoBd comando = new ComandoBd(
                "SELECT TOP 1 idusuarios FROM usuarios WHERE numero_identificador = @Yo", conexion, transaccion))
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
        protected override void AnotarCambio(ConexionBd conexion, TransaccionBd transaccion, int id, string identificadorAntes,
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
