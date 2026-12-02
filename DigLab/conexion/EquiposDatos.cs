using System;
using System.Collections.Generic;
using System.Globalization;
using DigLab.Infraestructura;
using MySql.Data.MySqlClient;

namespace DigLab.conexion
{
    /// <summary>El ultimo estado que dejo un equipo del laboratorio en la base (db/30, equipos_estado).</summary>
    internal sealed class EquipoEstado
    {
        public string NombreWindows;
        public int? LaboratorioId;
        /// <summary>El numero de maquina con que se instalo; vacio si no lo tiene.</summary>
        public string Equipo;
        public string Version;
        public Version Numero;
        /// <summary>EquiposDatos.Libre, EnUso, Emergencia, SinKiosco, Escritorio o Apagando.</summary>
        public string Estado;
        public DateTime? EnUsoHasta;
        public string Actualizacion;
        public int? OrdenCumplida;
        /// <summary>De que era esa orden: "apagar" o "actualizar" (vacio si no se sabe).</summary>
        public string OrdenTipo = "";
        public DateTime? OrdenCumplidaEn;
        public DateTime? EncendidoDesde;
        public DateTime VistoEn;
        /// <summary>Cuanto hace que dejo su estado, con el reloj del servidor.</summary>
        public int SegundosSinVerlo;

        /// <summary>Dejo su estado hace poco: esta encendido (el vigilante lo deja cada minuto).</summary>
        public bool Encendido
        {
            get { return SegundosSinVerlo <= EquiposDatos.SegundosEncendido; }
        }

        /// <summary>"PC-07" o, sin numero de maquina, su nombre de Windows.</summary>
        public string Nombre
        {
            get { return string.IsNullOrWhiteSpace(Equipo) ? NombreWindows : Equipo.Trim(); }
        }
    }

    /// <summary>Si un laboratorio tiene el kiosco quitado (db/30, laboratorios_kiosco), desde cuando y quien lo quito.</summary>
    internal sealed class KioscoDelLaboratorio
    {
        public bool SinKiosco;
        public DateTime? CambiadoEn;
        public string CambiadoPor = "";
        /// <summary>Al terminar cada clase, se suspenden (true) o se reinician (false); null si la base no tiene la columna al_terminar.</summary>
        public bool? SuspenderAlTerminar;
    }

    /// <summary>Lo de un laboratorio en la columna "Encendidos" de Laboratorios.</summary>
    internal sealed class ResumenDeEquipos
    {
        /// <summary>Los que han dejado su estado alguna vez (tienen DigLab 1.3.5 o mas nueva).</summary>
        public int Total;
        public int Encendidos;
        public bool SinKiosco;
    }

    /// <summary>Lo que el vigilante de un equipo deja en la base cada minuto (DigLab.exe --revisar-ordenes).</summary>
    internal sealed class ReporteDeEquipo
    {
        public string Estado = EquiposDatos.Libre;
        /// <summary>Con Estado en_uso: cuantos segundos le quedan a quien lo usa.</summary>
        public int? SegundosEnUso;
        public string Actualizacion;
        public int? OrdenCumplida;
        public long SegundosEncendido;
    }

    /// <summary>
    /// El estado de cada equipo del laboratorio y el kiosco por laboratorio (db/30, pedido del
    /// 2026-11-16). Cada equipo deja un renglon (equipos_estado) que se reescribe cada minuto,
    /// en la misma conexion con que su vigilante ya mira las ordenes: no agrega conexiones. La
    /// administracion lo ve en Laboratorios > Mantenimiento. Quitar el kiosco
    /// (laboratorios_kiosco) va en la base y no en Windows: con Deep Freeze, un cambio en el
    /// equipo se perderia al reiniciar.
    /// </summary>
    internal static class EquiposDatos
    {
        public const string Libre = "libre";
        public const string EnUso = "en_uso";
        public const string Emergencia = "emergencia";
        public const string SinKiosco = "sin_kiosco";
        public const string Escritorio = "escritorio";
        public const string Apagando = "apagando";
        /// <summary>Cumplio una orden de reiniciar de la administracion (DigLab 1.4.2).</summary>
        public const string Reiniciando = "reiniciando";
        /// <summary>Se suspendio (orden de suspender, o al terminar la clase con "suspender"; DigLab 1.4.3).</summary>
        public const string Suspendido = "suspendido";

        /// <summary>Sin noticias suyas en mas de esto, se da por apagado (deja su estado cada 60 a 80 s).</summary>
        public const int SegundosEncendido = 200;

        /// <summary>laboratorios_kiosco.al_terminar: lo de siempre, Deep Freeze deja el equipo limpio.</summary>
        public const string AlTerminarReiniciar = "reiniciar";
        /// <summary>laboratorios_kiosco.al_terminar: se cierra la sesion del estudiante y se suspende (2026-11-23).</summary>
        public const string AlTerminarSuspender = "suspender";

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Lo que dice la columna "Ahora" de Mantenimiento.</summary>
        public static string TextoEstado(EquipoEstado equipo)
        {
            switch (equipo.Estado)
            {
                case EnUso:
                    return equipo.EnUsoHasta.HasValue ? "En uso hasta las " + equipo.EnUsoHasta.Value.ToString("HH:mm", Inv) : "En uso";
                case Emergencia:
                    return "Abierto con acceso de emergencia";
                case SinKiosco:
                    return "Escritorio sin kiosco";
                case Escritorio:
                    return "Escritorio abierto";
                case Apagando:
                    return "Apagándose";
                case Reiniciando:
                    return "Reiniciándose";
                case Suspendido:
                    return "Suspendiéndose";
                default:
                    return "Libre (inicio de sesión)";
            }
        }

        /// <summary>Los equipos de ese laboratorio que han dejado su estado, por nombre. Lanza si no hay servidor.</summary>
        public static List<EquipoEstado> DelLaboratorio(int idLaboratorio)
        {
            List<EquipoEstado> lista = new List<EquipoEstado>();
            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                ExigirTablas(conexion);
                bool conOrdenes = Esquema.OrdenesEquipos(conexion);
                using (MySqlCommand comando = new MySqlCommand(@"
                    SELECT e.nombre_windows, e.laboratorios_idlaboratorios, e.equipo, e.version, e.estado, e.en_uso_hasta, e.actualizacion,
                           e.orden_cumplida, e.orden_cumplida_en, e.encendido_desde, e.visto_en,
                           TIMESTAMPDIFF(SECOND, e.visto_en, NOW()) AS sin_verlo, " + (conOrdenes ? "o.tipo" : "NULL") + @" AS orden_tipo
                    FROM equipos_estado e "
                    + (conOrdenes ? "LEFT JOIN ordenes_equipos o ON o.idordenes_equipos = e.orden_cumplida " : "") + @"
                    WHERE e.laboratorios_idlaboratorios = @Lab", conexion))
                {
                    comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        while (lector.Read())
                        {
                            lista.Add(new EquipoEstado
                            {
                                NombreWindows = lector.GetString(0),
                                LaboratorioId = lector.IsDBNull(1) ? (int?)null : lector.GetInt32(1),
                                Equipo = lector.IsDBNull(2) ? "" : lector.GetString(2),
                                Version = lector.GetString(3),
                                Numero = ActualizacionesDatos.Leer(lector.GetString(3)),
                                Estado = lector.GetString(4),
                                EnUsoHasta = Fecha(lector, 5),
                                Actualizacion = lector.IsDBNull(6) ? "" : lector.GetString(6),
                                OrdenCumplida = lector.IsDBNull(7) ? (int?)null : lector.GetInt32(7),
                                OrdenCumplidaEn = Fecha(lector, 8),
                                EncendidoDesde = Fecha(lector, 9),
                                VistoEn = lector.GetDateTime(10),
                                SegundosSinVerlo = lector.IsDBNull(11) ? int.MaxValue : Convert.ToInt32(lector.GetValue(11), Inv),
                                OrdenTipo = lector.IsDBNull(12) ? "" : lector.GetString(12)
                            });
                        }
                    }
                }
            }

            lista.Sort((a, b) => CompararNombres(a.Nombre, b.Nombre));
            return lista;
        }

        /// <summary>"PC-2" antes que "PC-10": por las cifras como numero.</summary>
        internal static int CompararNombres(string a, string b)
        {
            int na;
            int nb;
            string ca = SinCifras(a, out na);
            string cb = SinCifras(b, out nb);
            int porTexto = string.Compare(ca, cb, StringComparison.CurrentCultureIgnoreCase);
            return porTexto != 0 ? porTexto : na != nb ? na.CompareTo(nb) : string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
        }

        private static string SinCifras(string texto, out int numero)
        {
            System.Text.StringBuilder letras = new System.Text.StringBuilder();
            System.Text.StringBuilder cifras = new System.Text.StringBuilder();
            foreach (char c in texto ?? "")
            {
                if (char.IsDigit(c))
                {
                    cifras.Append(c);
                }
                else
                {
                    letras.Append(c);
                }
            }

            if (!int.TryParse(cifras.ToString(), NumberStyles.None, Inv, out numero))
            {
                numero = int.MaxValue;
            }

            return letras.ToString();
        }

        /// <summary>Si ese laboratorio tiene el kiosco quitado, desde cuando y quien. Lanza si no hay servidor.</summary>
        public static KioscoDelLaboratorio KioscoDe(int idLaboratorio)
        {
            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                ExigirTablas(conexion);
                bool conAlTerminar = Esquema.AlTerminarLaClase(conexion);
                using (MySqlCommand comando = new MySqlCommand(@"
                    SELECT k.sin_kiosco, k.cambiado_en, TRIM(CONCAT(IFNULL(u.nombre, ''), ' ', IFNULL(u.apellido_paterno, ''))), "
                    + (conAlTerminar ? "k.al_terminar" : "NULL") + @"
                    FROM laboratorios_kiosco k
                    LEFT JOIN usuarios u ON u.idusuarios = k.cambiado_por
                    WHERE k.laboratorios_idlaboratorios = @Lab", conexion))
                {
                    comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        if (!lector.Read())
                        {
                            return new KioscoDelLaboratorio { SuspenderAlTerminar = conAlTerminar ? false : (bool?)null };
                        }

                        return new KioscoDelLaboratorio
                        {
                            SinKiosco = Convert.ToInt32(lector.GetValue(0), Inv) == 1,
                            CambiadoEn = Fecha(lector, 1),
                            CambiadoPor = lector.IsDBNull(2) ? "" : lector.GetString(2),
                            SuspenderAlTerminar = conAlTerminar
                                ? string.Equals(Convert.ToString(lector.GetValue(3), Inv), AlTerminarSuspender, StringComparison.OrdinalIgnoreCase)
                                : (bool?)null
                        };
                    }
                }
            }
        }

        /// <summary>
        /// Para el kiosco: si la administracion le quito el kiosco a este laboratorio. False si
        /// la base no tiene db/30. Lanza si no hay servidor.
        /// </summary>
        public static bool KioscoQuitado(int idLaboratorio)
        {
            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                if (!Esquema.KioscoPorLaboratorio(conexion))
                {
                    return false;
                }

                using (MySqlCommand comando = new MySqlCommand(
                    "SELECT sin_kiosco FROM laboratorios_kiosco WHERE laboratorios_idlaboratorios = @Lab", conexion))
                {
                    comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                    object valor = comando.ExecuteScalar();
                    return valor != null && valor != DBNull.Value && Convert.ToInt32(valor, Inv) == 1;
                }
            }
        }

        /// <summary>
        /// Para la lista de Laboratorios: por laboratorio, cuantos equipos han dejado su estado,
        /// cuantos estan encendidos y si tiene el kiosco quitado. Null si la base no tiene db/30
        /// (la columna dice "—"). Lanza si no hay servidor.
        /// </summary>
        public static Dictionary<int, ResumenDeEquipos> ResumenPorLaboratorio()
        {
            Dictionary<int, ResumenDeEquipos> resumen = new Dictionary<int, ResumenDeEquipos>();
            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                if (!Esquema.EquiposEstado(conexion) || !Esquema.KioscoPorLaboratorio(conexion))
                {
                    return null;
                }

                using (MySqlCommand comando = new MySqlCommand(@"
                    SELECT laboratorios_idlaboratorios, COUNT(*),
                           SUM(TIMESTAMPDIFF(SECOND, visto_en, NOW()) <= @Encendido)
                    FROM equipos_estado
                    WHERE laboratorios_idlaboratorios IS NOT NULL
                    GROUP BY laboratorios_idlaboratorios;
                    SELECT laboratorios_idlaboratorios FROM laboratorios_kiosco WHERE sin_kiosco = 1;", conexion))
                {
                    comando.Parameters.AddWithValue("@Encendido", SegundosEncendido);
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        while (lector.Read())
                        {
                            resumen[lector.GetInt32(0)] = new ResumenDeEquipos
                            {
                                Total = Convert.ToInt32(lector.GetValue(1), Inv),
                                Encendidos = lector.IsDBNull(2) ? 0 : Convert.ToInt32(lector.GetValue(2), Inv)
                            };
                        }

                        lector.NextResult();
                        while (lector.Read())
                        {
                            int id = lector.GetInt32(0);
                            ResumenDeEquipos deEse;
                            if (!resumen.TryGetValue(id, out deEse))
                            {
                                deEse = new ResumenDeEquipos();
                                resumen[id] = deEse;
                            }

                            deEse.SinKiosco = true;
                        }
                    }
                }
            }

            return resumen;
        }

        /// <summary>
        /// Quita (o vuelve a poner) el kiosco en los equipos de ese laboratorio, con su renglon
        /// del historial. ErrorDeDatos si falta db/30.
        /// </summary>
        public static void CambiarKiosco(int idLaboratorio, string nombreLaboratorio, bool quitar)
        {
            Permisos.ExigirLaboratorio(idLaboratorio, quitar ? "Quitar el kiosco de un laboratorio" : "Volver a poner el kiosco en un laboratorio");
            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                ExigirTablas(conexion);
                using (MySqlTransaction transaccion = conexion.BeginTransaction())
                {
                    using (MySqlCommand comando = new MySqlCommand(@"
                        INSERT INTO laboratorios_kiosco (laboratorios_idlaboratorios, sin_kiosco, cambiado_en, cambiado_por)
                        VALUES (@Lab, @Sin, NOW(), @Por)
                        ON DUPLICATE KEY UPDATE sin_kiosco = VALUES(sin_kiosco), cambiado_en = VALUES(cambiado_en), cambiado_por = VALUES(cambiado_por)",
                        conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                        comando.Parameters.AddWithValue("@Sin", quitar ? 1 : 0);
                        comando.Parameters.AddWithValue("@Por", IdDeLaSesion(conexion, transaccion));
                        comando.ExecuteNonQuery();
                    }

                    HistorialCambios.Anotar(conexion, transaccion, new CambioPorAnotar
                    {
                        Tipo = TipoDeCambio.Laboratorio,
                        Accion = quitar ? AccionDeCambio.QuitarKiosco : AccionDeCambio.PonerKiosco,
                        Tabla = "laboratorios_kiosco",
                        RegistroId = idLaboratorio,
                        LaboratorioId = idLaboratorio,
                        Descripcion = quitar
                            ? "Se quitó el kiosco en «" + nombreLaboratorio + "»: sus equipos abren el escritorio sin bitácora."
                            : "Se volvió a poner el kiosco en «" + nombreLaboratorio + "»: sus equipos libres se reinician y vuelven al inicio de sesión.",
                        Antes = HistorialCambios.Datos("Kiosco", quitar ? "Activo" : "Quitado"),
                        Despues = HistorialCambios.Datos("Kiosco", quitar ? "Quitado" : "Activo")
                    });
                    transaccion.Commit();
                }
            }

            Log.Info((quitar ? "Kiosco quitado" : "Kiosco puesto otra vez") + " en el laboratorio " + idLaboratorio + ".");
        }

        /// <summary>
        /// Al terminar cada clase, los equipos de ese laboratorio se suspenden (cerrando antes
        /// la sesion del estudiante) o se reinician, con su renglon del historial (pedido del
        /// 2026-11-23). No toca el kiosco ni quien lo cambio. Los equipos lo saben en su
        /// siguiente revision (un minuto). ErrorDeDatos si falta db/30 o su columna al_terminar.
        /// </summary>
        public static void CambiarAlTerminar(int idLaboratorio, string nombreLaboratorio, bool suspender)
        {
            Permisos.ExigirLaboratorio(idLaboratorio, "Cambiar lo que hacen los equipos al terminar la clase");
            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                ExigirTablas(conexion);
                if (!Esquema.AlTerminarLaClase(conexion))
                {
                    throw new ErrorDeDatos("A la base de datos le falta aplicar otra vez db/30_equipos.sql (la columna al_terminar): "
                        + "hasta entonces, las computadoras se reinician al terminar cada clase.");
                }

                using (MySqlTransaction transaccion = conexion.BeginTransaction())
                {
                    using (MySqlCommand comando = new MySqlCommand(@"
                        INSERT INTO laboratorios_kiosco (laboratorios_idlaboratorios, sin_kiosco, cambiado_en, cambiado_por, al_terminar)
                        VALUES (@Lab, 0, NOW(), @Por, @AlTerminar)
                        ON DUPLICATE KEY UPDATE al_terminar = VALUES(al_terminar)",
                        conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Lab", idLaboratorio);
                        comando.Parameters.AddWithValue("@Por", IdDeLaSesion(conexion, transaccion));
                        comando.Parameters.AddWithValue("@AlTerminar", suspender ? AlTerminarSuspender : AlTerminarReiniciar);
                        comando.ExecuteNonQuery();
                    }

                    HistorialCambios.Anotar(conexion, transaccion, new CambioPorAnotar
                    {
                        Tipo = TipoDeCambio.Laboratorio,
                        Accion = suspender ? AccionDeCambio.SuspenderAlTerminar : AccionDeCambio.ReiniciarAlTerminar,
                        Tabla = "laboratorios_kiosco",
                        RegistroId = idLaboratorio,
                        LaboratorioId = idLaboratorio,
                        Descripcion = suspender
                            ? "Al terminar cada clase, los equipos de «" + nombreLaboratorio + "» cierran la sesión del estudiante y se suspenden."
                            : "Al terminar cada clase, los equipos de «" + nombreLaboratorio + "» vuelven a reiniciarse.",
                        Antes = HistorialCambios.Datos("Al terminar la clase", suspender ? "Reiniciar" : "Suspender"),
                        Despues = HistorialCambios.Datos("Al terminar la clase", suspender ? "Suspender" : "Reiniciar")
                    });
                    transaccion.Commit();
                }
            }

            Log.Info("Al terminar la clase, el laboratorio " + idLaboratorio + (suspender ? " suspende" : " reinicia") + " sus equipos.");
        }

        /// <summary>
        /// El renglon de este equipo (lo deja DigLab.exe --revisar-ordenes, en la conexion que
        /// ya tiene abierta). Sin db/30 no hace nada.
        /// </summary>
        public static void Reportar(MySqlConnection conexion, ReporteDeEquipo reporte)
        {
            using (MySqlCommand comando = new MySqlCommand(@"
                INSERT INTO equipos_estado (nombre_windows, laboratorios_idlaboratorios, equipo, version, estado, en_uso_hasta,
                                            actualizacion, orden_cumplida, orden_cumplida_en, encendido_desde, visto_en)
                VALUES (@Nombre, (SELECT l.idlaboratorios FROM laboratorios l WHERE l.nombre_laboratorio = @Laboratorio LIMIT 1),
                        @Equipo, @Version, @Estado, IF(@EnUso IS NULL, NULL, NOW() + INTERVAL @EnUso SECOND),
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
                string numero = LaboratorioEquipo.NumeroMaquinaConfigurado ? LaboratorioEquipo.NumeroMaquina : null;
                comando.Parameters.AddWithValue("@Nombre", Recortar(Environment.MachineName, 64));
                comando.Parameters.AddWithValue("@Laboratorio", LaboratorioEquipo.NombreConfigurado ?? "");
                comando.Parameters.AddWithValue("@Equipo", numero == null ? (object)DBNull.Value : Recortar(numero, 40));
                comando.Parameters.AddWithValue("@Version", ActualizacionesDatos.VersionInstalada.ToString(4));
                comando.Parameters.AddWithValue("@Estado", Recortar(reporte.Estado ?? Libre, 20));
                comando.Parameters.AddWithValue("@EnUso", reporte.SegundosEnUso.HasValue ? (object)Math.Max(0, reporte.SegundosEnUso.Value) : DBNull.Value);
                comando.Parameters.AddWithValue("@Actualizacion", string.IsNullOrWhiteSpace(reporte.Actualizacion) ? (object)DBNull.Value : Recortar(reporte.Actualizacion.Trim(), 200));
                comando.Parameters.AddWithValue("@Orden", reporte.OrdenCumplida.HasValue ? (object)reporte.OrdenCumplida.Value : DBNull.Value);
                comando.Parameters.AddWithValue("@Encendido", Math.Max(0, reporte.SegundosEncendido));
                comando.ExecuteNonQuery();
            }
        }

        private static string Recortar(string texto, int maximo)
        {
            return texto.Length <= maximo ? texto : texto.Substring(0, maximo);
        }

        private static DateTime? Fecha(MySqlDataReader lector, int columna)
        {
            return lector.IsDBNull(columna) ? (DateTime?)null : lector.GetDateTime(columna);
        }

        private static void ExigirTablas(MySqlConnection conexion)
        {
            if (!Esquema.EquiposEstado(conexion) || !Esquema.KioscoPorLaboratorio(conexion))
            {
                throw new ErrorDeDatos("A la base de datos le falta una actualización (db/30_equipos.sql): hasta aplicarla, "
                    + "los equipos no dejan su estado y el kiosco no se puede quitar desde aquí.");
            }
        }

        private static object IdDeLaSesion(MySqlConnection conexion, MySqlTransaction transaccion)
        {
            using (MySqlCommand comando = new MySqlCommand(
                "SELECT idusuarios FROM usuarios WHERE numero_identificador = @Yo LIMIT 1", conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@Yo", Datos_User.getUser() ?? "");
                object valor = comando.ExecuteScalar();
                return valor == null || valor == DBNull.Value ? (object)DBNull.Value : Convert.ToInt32(valor, Inv);
            }
        }
    }
}
