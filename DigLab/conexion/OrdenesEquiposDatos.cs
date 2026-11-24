using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using DigLab.Infraestructura;
using MySql.Data.MySqlClient;

namespace DigLab.conexion
{
    /// <summary>
    /// Apagar los equipos de un laboratorio desde la administracion (pedido del
    /// 2026-11-13: "Agregar el apagar desde admin. Manda senal y las apaga"). La
    /// administracion deja una orden en ordenes_equipos (db/29, la misma tabla de
    /// "Actualizar ya"), que caduca a los 10 minutos; el servicio DigLab.Vigilante de
    /// cada equipo del laboratorio la mira cada minuto (DigLab.exe --revisar-ordenes) y
    /// apaga con shutdown.exe, con el aviso de Windows: 2 minutos si alguien usa el
    /// equipo, unos segundos si esta libre. Un equipo que se encendio despues de
    /// mandarla no la cumple: si no, al encenderlo para la clase siguiente se apagaria.
    /// Solo la administracion la escribe; los equipos solo leen (digbit_equipo, SELECT).
    /// </summary>
    internal static class OrdenesEquiposDatos
    {
        public const string OrdenApagar = "apagar";

        /// <summary>Lo que dura la orden: un equipo que no la vio en este tiempo (sin red) ya no se apaga.</summary>
        public const int MinutosParaApagar = 10;

        /// <summary>DigLab.exe --revisar-ordenes (el vigilante, cada minuto).</summary>
        public const string ArgumentoRevisar = "--revisar-ordenes";

        /// <summary>Codigo de salida de --revisar-ordenes cuando hay que apagar (detalle "APAGAR id").</summary>
        public const int CodigoApagar = 20;

        /// <summary>
        /// Manda apagar los equipos encendidos de ese laboratorio (o de todos, con null).
        /// Lo que no se puede (falta la tabla) sale como ErrorDeDatos.
        /// </summary>
        public static void MandarApagar(int? idLaboratorio, string nombreLaboratorio)
        {
            if (idLaboratorio.HasValue)
            {
                Permisos.ExigirLaboratorio(idLaboratorio.Value, "Mandar apagar los equipos de un laboratorio");
            }
            else
            {
                Permisos.ExigirMaster("Mandar apagar los equipos de todos los laboratorios");
            }
            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                if (!Esquema.OrdenesEquipos(conexion))
                {
                    throw new ErrorDeDatos("Todavía no se pueden apagar los equipos desde aquí: a la base de datos le falta db/29_actualizaciones.sql "
                        + "(la tabla de órdenes a los equipos).");
                }

                using (MySqlTransaction transaccion = conexion.BeginTransaction())
                {
                    int id;
                    using (MySqlCommand comando = new MySqlCommand(@"
                        INSERT INTO ordenes_equipos (tipo, laboratorios_idlaboratorios, creada_en, creada_por, caduca_en)
                        VALUES (@Tipo, @Lab, NOW(), @Por, NOW() + INTERVAL " + MinutosParaApagar + " MINUTE)", conexion, transaccion))
                    {
                        comando.Parameters.AddWithValue("@Tipo", OrdenApagar);
                        comando.Parameters.AddWithValue("@Lab", idLaboratorio.HasValue ? (object)idLaboratorio.Value : DBNull.Value);
                        comando.Parameters.AddWithValue("@Por", IdDeLaSesion(conexion, transaccion));
                        comando.ExecuteNonQuery();
                        id = (int)comando.LastInsertedId;
                    }

                    string donde = idLaboratorio.HasValue ? "los equipos de " + nombreLaboratorio : "los equipos de todos los laboratorios";
                    HistorialCambios.Anotar(conexion, transaccion, new CambioPorAnotar
                    {
                        Tipo = TipoDeCambio.Laboratorio,
                        Accion = AccionDeCambio.Apagar,
                        Tabla = "ordenes_equipos",
                        RegistroId = id,
                        LaboratorioId = idLaboratorio,
                        Descripcion = "Se mandó apagar " + donde + ".",
                        Despues = HistorialCambios.Datos("Laboratorio", idLaboratorio.HasValue ? nombreLaboratorio : "Todos")
                    });
                    transaccion.Commit();
                }
            }

            Log.Info("Orden de apagar mandada a " + (idLaboratorio.HasValue ? "el laboratorio " + idLaboratorio.Value : "todos los laboratorios") + ".");
        }

        /// <summary>
        /// DigLab.exe --revisar-ordenes (el vigilante, como SYSTEM, cada minuto), todo en UNA
        /// conexion (pedido del 2026-11-16: sin agregar conexiones): que tablas hay, las ordenes
        /// para este laboratorio (o para todos) y si tiene el kiosco quitado (db/30), y deja el
        /// estado de este equipo (equipos_estado, db/30). Dice una linea por cosa:
        ///   "APAGAR id"      una orden de apagar mandada despues de encenderse, sin caducar
        ///   "ACTUALIZAR id"  una orden de "actualizar ya" sin caducar
        ///   "KIOSCO SI|NO"   si el laboratorio tiene el kiosco puesto (con db/30)
        ///   "AL_TERMINAR REINICIAR|SUSPENDER"  que hacer al terminar cada clase (db/30, columna al_terminar)
        /// Codigo de salida: 0 (o 20 si hay que apagar); 1 sin servidor; 3 la base no tiene las
        /// ordenes (db/29). Sin acentos: va al log del vigilante, que es ASCII.
        /// </summary>
        public static int RevisarParaElEquipo(ReporteDeEquipo reporte, out string detalle)
        {
            try
            {
                using (MySqlConnection conexion = new Conexion().GetConexion())
                {
                    // Sin Esquema: aqui no se avisa de lo que falta (seria una linea por minuto en el log).
                    bool conOrdenes = false;
                    bool conEstado = false;
                    bool conKiosco = false;
                    bool conAlTerminar = false;
                    using (MySqlCommand comando = new MySqlCommand(@"
                        SELECT table_name FROM information_schema.tables
                        WHERE table_schema = DATABASE() AND table_name IN ('ordenes_equipos', 'equipos_estado', 'laboratorios_kiosco')
                        UNION ALL
                        SELECT 'al_terminar' FROM information_schema.columns
                        WHERE table_schema = DATABASE() AND table_name = 'laboratorios_kiosco' AND column_name = 'al_terminar'", conexion))
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        while (lector.Read())
                        {
                            string tabla = lector.GetString(0).ToLowerInvariant();
                            conOrdenes |= tabla == "ordenes_equipos";
                            conEstado |= tabla == "equipos_estado";
                            conKiosco |= tabla == "laboratorios_kiosco";
                            conAlTerminar |= tabla == "al_terminar";
                        }
                    }

                    if (!conOrdenes)
                    {
                        detalle = "La base no tiene ordenes para los equipos (falta db/29, o esta cuenta no puede leerlas).";
                        return 3;
                    }

                    // Solo las de apagar mandadas despues de encenderse: el tiempo encendido, con un
                    // minuto de margen por si el reloj del equipo y el del servidor no van igual.
                    long encendido = (long)(GetTickCount64() / 1000UL);
                    const string DeEsteLaboratorio = "(o.laboratorios_idlaboratorios IS NULL OR o.laboratorios_idlaboratorios = "
                        + "(SELECT l.idlaboratorios FROM laboratorios l WHERE l.nombre_laboratorio = @Laboratorio LIMIT 1))";
                    StringBuilder lineas = new StringBuilder();
                    bool apagar = false;
                    using (MySqlCommand comando = new MySqlCommand(
                        "SELECT (SELECT MAX(o.idordenes_equipos) FROM ordenes_equipos o WHERE o.tipo = @Apagar AND o.caduca_en > NOW() "
                        + "AND o.creada_en >= NOW() - INTERVAL @Encendido SECOND AND " + DeEsteLaboratorio + "), "
                        + "(SELECT MAX(o.idordenes_equipos) FROM ordenes_equipos o WHERE o.tipo = @Actualizar AND o.caduca_en > NOW() AND " + DeEsteLaboratorio + "), "
                        + (conKiosco
                            ? "(SELECT k.sin_kiosco FROM laboratorios_kiosco k WHERE k.laboratorios_idlaboratorios = "
                              + "(SELECT l.idlaboratorios FROM laboratorios l WHERE l.nombre_laboratorio = @Laboratorio LIMIT 1))"
                            : "NULL") + ", "
                        + (conAlTerminar
                            ? "(SELECT k.al_terminar FROM laboratorios_kiosco k WHERE k.laboratorios_idlaboratorios = "
                              + "(SELECT l.idlaboratorios FROM laboratorios l WHERE l.nombre_laboratorio = @Laboratorio LIMIT 1))"
                            : "NULL"),
                        conexion))
                    {
                        comando.Parameters.AddWithValue("@Apagar", OrdenApagar);
                        comando.Parameters.AddWithValue("@Actualizar", ActualizacionesDatos.OrdenActualizar);
                        comando.Parameters.AddWithValue("@Encendido", encendido + 60);
                        comando.Parameters.AddWithValue("@Laboratorio", LaboratorioEquipo.NombreConfigurado ?? "");
                        using (MySqlDataReader lector = comando.ExecuteReader())
                        {
                            if (lector.Read())
                            {
                                if (!lector.IsDBNull(0))
                                {
                                    apagar = true;
                                    lineas.Append("APAGAR ").Append(Convert.ToInt32(lector.GetValue(0), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)).Append('\n');
                                }

                                if (!lector.IsDBNull(1))
                                {
                                    lineas.Append("ACTUALIZAR ").Append(Convert.ToInt32(lector.GetValue(1), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)).Append('\n');
                                }

                                if (conKiosco)
                                {
                                    bool sinKiosco = !lector.IsDBNull(2) && Convert.ToInt32(lector.GetValue(2), CultureInfo.InvariantCulture) == 1;
                                    lineas.Append("KIOSCO ").Append(sinKiosco ? "NO" : "SI").Append('\n');
                                }

                                if (conAlTerminar)
                                {
                                    bool suspender = !lector.IsDBNull(3) && string.Equals(Convert.ToString(lector.GetValue(3), CultureInfo.InvariantCulture),
                                        EquiposDatos.AlTerminarSuspender, StringComparison.OrdinalIgnoreCase);
                                    lineas.Append("AL_TERMINAR ").Append(suspender ? "SUSPENDER" : "REINICIAR").Append('\n');
                                }
                            }
                        }
                    }

                    if (conEstado && reporte != null)
                    {
                        reporte.SegundosEncendido = encendido;
                        EquiposDatos.Reportar(conexion, reporte);
                    }

                    detalle = lineas.Length == 0 ? "Sin ordenes." : lineas.ToString().TrimEnd('\n');
                    return apagar ? CodigoApagar : 0;
                }
            }
            catch (Exception ex)
            {
                detalle = "No se pudo leer la base: " + ex.Message;
                return 1;
            }
        }

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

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
}
