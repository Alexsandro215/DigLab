using System;
using System.Collections;
using System.Data;
using System.Data.SqlClient;
using System.Data.SqlTypes;
using System.Globalization;
using DigLab.Infraestructura;

namespace DigLab
{
    // =========================================================================
    // DigLab sobre SQL Server 2019 (antes MySQL/MariaDB con MySql.Data).
    //
    // Estas clases son una capa delgada sobre System.Data.SqlClient con la forma
    // de MySql.Data, con la que se escribio todo DigLab: ConexionBd, ComandoBd,
    // LectorBd, TransaccionBd y AdaptadorBd. Lo que hacen ademas de SqlClient:
    //  - Un comando se une solo a la transaccion abierta de su conexion.
    //    SqlClient exige pasarla en cada comando y falla si no; MySql.Data no.
    //  - Los lectores convierten como MySql.Data: GetInt32 de un TINYINT o de un
    //    BIGINT, GetBoolean de un 0/1, y por nombre de columna
    //    (GetString("nombre")). SqlClient a secas lanza InvalidCastException.
    //  - Un parametro null va como NULL (SqlClient lo da por "no suministrado")
    //    y una fecha va como DATETIME2 (DATETIME no admite antes de 1753).
    //  - Un error que delata una consulta mal escrita (sintaxis, columna o tabla
    //    que no existe, GROUP BY incompleto...) se anota en el log con la
    //    consulta, sin los valores de los parametros.
    // =========================================================================

    /// <summary>Piezas de T-SQL que DigLab usa en muchas consultas.</summary>
    internal static class Bd
    {
        // La hora del centro de Mexico (UTC-6 todo el ano desde octubre de 2022)
        // con el reloj del servidor, que puede estar en UTC (como el de la
        // escuela). Era el SET time_zone = '-06:00' de cada conexion en MySQL;
        // SQL Server no tiene zona por sesion. SYSDATETIMEOFFSET() se evalua una
        // vez por consulta, asi que en un WHERE no estorba a los indices.

        /// <summary>Fecha y hora (DATETIME2(0)): el NOW() de MySQL.</summary>
        public const string Ahora = "CAST(SWITCHOFFSET(SYSDATETIMEOFFSET(), '-06:00') AS DATETIME2(0))";

        /// <summary>La fecha de hoy (DATE): el CURDATE() de MySQL.</summary>
        public const string Hoy = "CAST(SWITCHOFFSET(SYSDATETIMEOFFSET(), '-06:00') AS DATE)";

        /// <summary>La hora de ahora (TIME(0)): el CURTIME() de MySQL.</summary>
        public const string HoraActual = "CAST(SWITCHOFFSET(SYSDATETIMEOFFSET(), '-06:00') AS TIME(0))";

        /// <summary>
        /// El dia de la semana de una fecha con lunes = 0 ... domingo = 6 (el WEEKDAY de MySQL), sin
        /// depender de SET DATEFIRST ni del idioma del servidor: el 1 de enero de 1900 fue lunes.
        /// </summary>
        public static string DiaSemana(string fecha)
        {
            return "(DATEDIFF(DAY, '19000101', " + fecha + ") % 7)";
        }

        /// <summary>
        /// Guarda @Valor en configuracion con la llave @Clave: la cambia si ya estaba y si no la agrega
        /// (el INSERT ... ON DUPLICATE KEY UPDATE de MySQL). HOLDLOCK: dos a la vez no chocan.
        /// </summary>
        public const string GuardarConfiguracion = "MERGE configuracion WITH (HOLDLOCK) AS c USING (SELECT @Clave AS clave, @Valor AS valor) AS n "
            + "ON c.clave = n.clave WHEN MATCHED THEN UPDATE SET valor = n.valor "
            + "WHEN NOT MATCHED THEN INSERT (clave, valor) VALUES (n.clave, n.valor);";

        /// <summary>El dia de hoy como horarios.dia_semana: 1 = lunes ... 7 = domingo (WEEKDAY(CURDATE()) + 1).</summary>
        public static readonly string DiaDeHoy = "(" + DiaSemana(Hoy) + " + 1)";

        /// <summary>
        /// Lo mayor de dos valores, NULL si alguno lo es (el GREATEST de MySQL; SQL Server 2019 no lo
        /// tiene). Cada expresion se repite: que sean columnas o parametros, no subconsultas.
        /// </summary>
        public static string Mayor(string a, string b)
        {
            return "(CASE WHEN " + a + " IS NULL OR " + b + " IS NULL THEN NULL WHEN " + a + " >= " + b + " THEN " + a + " ELSE " + b + " END)";
        }

        /// <summary>Lo menor de dos valores, NULL si alguno lo es (el LEAST de MySQL).</summary>
        public static string Menor(string a, string b)
        {
            return "(CASE WHEN " + a + " IS NULL OR " + b + " IS NULL THEN NULL WHEN " + a + " <= " + b + " THEN " + a + " ELSE " + b + " END)";
        }

        /// <summary>
        /// El valor dentro de [minimo, maximo] (el LEAST(GREATEST(valor, minimo), maximo) de MySQL),
        /// NULL si el valor lo es. Para limites que nunca son NULL (como las vigencias de una clase).
        /// </summary>
        public static string Acotar(string valor, string minimo, string maximo)
        {
            return "(CASE WHEN " + valor + " < " + minimo + " THEN " + minimo + " WHEN " + valor + " > " + maximo + " THEN " + maximo
                + " ELSE " + valor + " END)";
        }

        /// <summary>
        /// La pista para bloquear lo que se lee hasta el final de la transaccion, tambien contra filas
        /// nuevas que cumplirian el WHERE (el FOR UPDATE de MySQL, con sus bloqueos de huecos). Va
        /// despues del nombre de la tabla (o de su alias): "FROM clases c" + Bd.Bloqueo(true) + " WHERE...".
        /// </summary>
        public static string Bloqueo(bool bloquear)
        {
            return bloquear ? " WITH (UPDLOCK, HOLDLOCK)" : "";
        }

        // ---------------------------------------------------------------------
        // Lo que MySQL hacia solo al borrar y SQL Server no (db/sqlserver/LEEME.md):
        // SQL Server no deja dos caminos de cascada hacia la misma tabla, asi que
        // algunas llaves foraneas quedaron sin accion y DigLab suelta los enlaces
        // antes de borrar. Van al principio del mismo comando, con NOCOUNT: lo que
        // devuelve ExecuteNonQuery sigue siendo lo que borro el DELETE.
        // ---------------------------------------------------------------------

        /// <summary>
        /// Antes de borrar excepciones (alias x, condicion SQL sobre x): sus sesiones se quedan sin
        /// enlace a ellas (en MySQL, ON DELETE SET NULL).
        /// </summary>
        public static string SoltarSesionesDeExcepciones(string condicionSobreX)
        {
            return "SET NOCOUNT ON; UPDATE codigos_accesos SET horario_excepciones_id = NULL WHERE horario_excepciones_id IN "
                + "(SELECT x.idhorario_excepciones FROM horario_excepciones x WHERE " + condicionSobreX + "); SET NOCOUNT OFF; ";
        }

        /// <summary>
        /// Antes de borrar clases (lista: ids o parametros separados por comas): la plantilla que las
        /// creo las suelta, las sesiones se quedan sin enlace a sus excepciones y se borran sus
        /// sesiones extra (en MySQL, SET NULL y CASCADE). Sus franjas, con sus cancelaciones, se
        /// siguen borrando solas.
        /// </summary>
        public static string SoltarClases(string lista)
        {
            return "SET NOCOUNT ON; "
                + "UPDATE ciclo_cargas SET clase_publicada = NULL WHERE clase_publicada IN (" + lista + "); "
                + "UPDATE codigos_accesos SET horario_excepciones_id = NULL WHERE horario_excepciones_id IN "
                + "(SELECT x.idhorario_excepciones FROM horario_excepciones x LEFT JOIN horarios h ON h.idhorarios = x.horarios_idhorarios "
                + "WHERE x.clases_idclases IN (" + lista + ") OR h.clases_idclases IN (" + lista + ")); "
                + "DELETE FROM horario_excepciones WHERE clases_idclases IN (" + lista + "); "
                + "SET NOCOUNT OFF; ";
        }

        /// <summary>Una fecha (DATE) y una hora (TIME) juntas como DATETIME2(0) (el TIMESTAMP(fecha, hora) de MySQL).</summary>
        public static string FechaYHora(string fecha, string hora)
        {
            return "DATEADD(SECOND, DATEDIFF(SECOND, CAST('00:00:00' AS TIME(0)), " + hora + "), CAST(" + fecha + " AS DATETIME2(0)))";
        }

        /// <summary>
        /// Los segundos desde la medianoche de un TIME (el TIME_TO_SEC de MySQL).
        /// </summary>
        public static string Segundos(string hora)
        {
            return "DATEDIFF(SECOND, CAST('00:00:00' AS TIME(0)), " + hora + ")";
        }
    }

    /// <summary>Los errores de SQL Server que DigLab distingue (antes, los numeros de MySQL).</summary>
    internal static class ErroresBd
    {
        /// <summary>Fila repetida en una llave unica (MySQL 1062).</summary>
        public static bool ClaveDuplicada(SqlException ex) { return Tiene(ex, 2627, 2601); }

        /// <summary>Llave foranea (MySQL 1451/1452). Tambien la da un CHECK que no se cumple.</summary>
        public static bool ClaveForanea(SqlException ex) { return Tiene(ex, 547); }

        /// <summary>La cuenta no tiene permiso sobre la tabla o la columna (MySQL 1142/1143).</summary>
        public static bool SinPermiso(SqlException ex) { return Tiene(ex, 229, 230, 262, 300, 15247); }

        /// <summary>La tabla o la columna no existe (MySQL 1146/1054).</summary>
        public static bool NoExiste(SqlException ex) { return Tiene(ex, 207, 208); }

        /// <summary>Sin permiso o sin la tabla o columna: lo que MySQL daba con 1054, 1142, 1143 y 1146.</summary>
        public static bool SinPermisoONoExiste(SqlException ex) { return SinPermiso(ex) || NoExiste(ex); }

        /// <summary>Interbloqueo: SQL Server deshizo la transaccion entera (MySQL 1213).</summary>
        public static bool Interbloqueo(SqlException ex) { return Tiene(ex, 1205); }

        /// <summary>Usuario o contrasena mal, o la cuenta no puede abrir la base (MySQL 1044/1045).</summary>
        public static bool AccesoDenegado(SqlException ex) { return Tiene(ex, 18456, 4060, 916, 18452, 18470, 18486, 18487, 18488); }

        /// <summary>
        /// No se llega al servidor o se cayo la conexion: red, tiempo agotado, servidor apagandose,
        /// demasiadas conexiones y tambien la cuenta rechazada (MySQL 0, 1040-1045, 1053, 1129,
        /// 1130, 2006, 2013). Los errores de gravedad 20 o mas cierran la conexion.
        /// </summary>
        public static bool SinConexion(SqlException ex)
        {
            return ex != null && (ex.Class >= 20 || Tiene(ex, -2, -1, 2, 40, 53, 64, 121, 232, 233, 258, 1231, 6005, 10053, 10054, 10060,
                10061, 11001, 17142, 17809, 18456, 18452, 4060, 916));
        }

        /// <summary>
        /// Un dato que la base rechaza: vacio donde no puede, fuera de rango, demasiado largo, fecha
        /// no valida, o una llave foranea que ya no existe (MySQL 1048, 1264, 1265, 1292, 1366, 1406, 1452).
        /// </summary>
        public static bool DatoInvalido(SqlException ex)
        {
            return Tiene(ex, 515, 220, 8115, 8152, 2628, 241, 242, 245, 8114, 547);
        }

        /// <summary>La base estaba ocupada con otro cambio: interbloqueo o espera de bloqueo agotada (MySQL 1205/1213).</summary>
        public static bool Ocupada(SqlException ex)
        {
            return Tiene(ex, 1205, 1222);
        }

        /// <summary>La base no admite cambios ahora: en solo lectura, o sin espacio (MySQL 1036/1290).</summary>
        public static bool SoloLectura(SqlException ex)
        {
            return Tiene(ex, 3906, 3908, 1105, 9002);
        }

        /// <summary>El disparador que protege las cuentas de administracion (MySQL 1644, SIGNAL).</summary>
        public static bool DelDisparador(SqlException ex) { return Tiene(ex, NumeroDelDisparador); }

        /// <summary>El numero con el que THROW avisa en trg_usuarios_admin_protegido (db/sqlserver/02_seguridad.sql).</summary>
        public const int NumeroDelDisparador = 51000;

        /// <summary>
        /// Un error que no depende de los datos sino de como esta escrita la consulta: hay que
        /// arreglar el codigo. Gravedad 15 y 16 (sintaxis, nombres, tipos, GROUP BY) menos los
        /// que DigLab espera y atiende: llave foranea y el disparador.
        /// </summary>
        public static bool ConsultaMalEscrita(SqlException ex)
        {
            return (ex.Class == 15 || ex.Class == 16) && !ClaveForanea(ex) && !DelDisparador(ex) && !SinPermiso(ex);
        }

        private static bool Tiene(SqlException ex, params int[] numeros)
        {
            if (ex == null)
            {
                return false;
            }

            foreach (SqlError error in ex.Errors)
            {
                if (Array.IndexOf(numeros, error.Number) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Una conexion a SQL Server que recuerda su transaccion abierta (para ComandoBd).</summary>
    internal sealed class ConexionBd : IDisposable
    {
        private readonly SqlConnection interna;

        public ConexionBd(string cadena)
        {
            interna = new SqlConnection(cadena);
        }

        internal SqlConnection Interna
        {
            get { return interna; }
        }

        /// <summary>La que abrio BeginTransaction y aun no termina; los comandos sin transaccion la usan.</summary>
        internal TransaccionBd TransaccionAbierta { get; set; }

        /// <summary>Lo que espera cada orden de esta conexion si el comando no dice otra cosa.</summary>
        internal int TiempoDeComando { get; set; } = 30;

        public string ConnectionString
        {
            get { return interna.ConnectionString; }
        }

        public string Database
        {
            get { return interna.Database; }
        }

        public string DataSource
        {
            get { return interna.DataSource; }
        }

        public string ServerVersion
        {
            get { return interna.ServerVersion; }
        }

        public ConnectionState State
        {
            get { return interna.State; }
        }

        public event StateChangeEventHandler StateChange
        {
            add { interna.StateChange += value; }
            remove { interna.StateChange -= value; }
        }

        public void Open()
        {
            interna.Open();
        }

        public void Close()
        {
            TransaccionAbierta = null;
            interna.Close();
        }

        public void Dispose()
        {
            TransaccionAbierta = null;
            interna.Dispose();
        }

        public TransaccionBd BeginTransaction()
        {
            return Empezar(interna.BeginTransaction());
        }

        public TransaccionBd BeginTransaction(IsolationLevel nivel)
        {
            return Empezar(interna.BeginTransaction(nivel));
        }

        public ComandoBd CreateCommand()
        {
            return new ComandoBd(null, this);
        }

        /// <summary>Cierra las conexiones que el pool guarda calladas (las que estan en uso, al soltarlas).</summary>
        public static void ClearAllPools()
        {
            SqlConnection.ClearAllPools();
        }

        private TransaccionBd Empezar(SqlTransaction transaccion)
        {
            TransaccionBd nueva = new TransaccionBd(this, transaccion);
            TransaccionAbierta = nueva;
            return nueva;
        }
    }

    /// <summary>Una transaccion de SqlClient que avisa a su conexion al terminar.</summary>
    internal sealed class TransaccionBd : IDisposable
    {
        private readonly ConexionBd conexion;

        internal TransaccionBd(ConexionBd conexion, SqlTransaction interna)
        {
            this.conexion = conexion;
            Interna = interna;
        }

        internal SqlTransaction Interna { get; }

        /// <summary>Sigue abierta: SqlClient suelta la conexion de una transaccion que ya termino.</summary>
        internal bool Abierta
        {
            get { return Interna.Connection != null; }
        }

        public ConexionBd Connection
        {
            get { return conexion; }
        }

        public void Commit()
        {
            try
            {
                Interna.Commit();
            }
            finally
            {
                Soltar();
            }
        }

        /// <summary>
        /// Ante un interbloqueo o el error de un disparador, SQL Server ya deshizo la transaccion y el
        /// Rollback de SqlClient fallaria ("ya termino"). Como en MySql.Data, deshacer lo ya deshecho
        /// no es un error.
        /// </summary>
        public void Rollback()
        {
            try
            {
                if (Abierta)
                {
                    Interna.Rollback();
                }
            }
            finally
            {
                Soltar();
            }
        }

        public void Dispose()
        {
            try
            {
                Interna.Dispose();
            }
            finally
            {
                Soltar();
            }
        }

        private void Soltar()
        {
            if (conexion.TransaccionAbierta == this)
            {
                conexion.TransaccionAbierta = null;
            }
        }
    }

    /// <summary>Un comando de SqlClient con la forma de MySqlCommand.</summary>
    internal sealed class ComandoBd : IDisposable
    {
        private readonly SqlCommand interno = new SqlCommand();
        private bool tiempoFijado;

        public ComandoBd()
        {
            Parameters = new ParametrosBd(interno.Parameters);
        }

        public ComandoBd(string sql) : this()
        {
            CommandText = sql;
        }

        public ComandoBd(string sql, ConexionBd conexion) : this(sql)
        {
            Connection = conexion;
        }

        public ComandoBd(string sql, ConexionBd conexion, TransaccionBd transaccion) : this(sql, conexion)
        {
            Transaction = transaccion;
        }

        public string CommandText
        {
            get { return interno.CommandText; }
            set { interno.CommandText = value; }
        }

        public CommandType CommandType
        {
            get { return interno.CommandType; }
            set { interno.CommandType = value; }
        }

        public int CommandTimeout
        {
            get { return interno.CommandTimeout; }
            set
            {
                interno.CommandTimeout = value;
                tiempoFijado = true;
            }
        }

        public ConexionBd Connection { get; set; }

        public TransaccionBd Transaction { get; set; }

        public ParametrosBd Parameters { get; }

        /// <summary>El SqlCommand listo para ejecutarse (para SqlDataAdapter).</summary>
        internal SqlCommand Preparado
        {
            get
            {
                Preparar();
                return interno;
            }
        }

        public int ExecuteNonQuery()
        {
            Preparar();
            try
            {
                return interno.ExecuteNonQuery();
            }
            catch (SqlException ex)
            {
                Anotar(ex, CommandText);
                throw;
            }
        }

        public object ExecuteScalar()
        {
            Preparar();
            try
            {
                return interno.ExecuteScalar();
            }
            catch (SqlException ex)
            {
                Anotar(ex, CommandText);
                throw;
            }
        }

        public LectorBd ExecuteReader()
        {
            return ExecuteReader(CommandBehavior.Default);
        }

        public LectorBd ExecuteReader(CommandBehavior comportamiento)
        {
            Preparar();
            try
            {
                return new LectorBd(interno.ExecuteReader(comportamiento), CommandText);
            }
            catch (SqlException ex)
            {
                Anotar(ex, CommandText);
                throw;
            }
        }

        /// <summary>
        /// El id que acaba de dar el ultimo INSERT de esta conexion (el LastInsertedId de MySql.Data):
        /// @@IDENTITY de la sesion, con una consulta mas. Sirve porque ninguna tabla de DigLab tiene
        /// disparadores que inserten (el de usuarios solo revisa los UPDATE). Para un INSERT nuevo es
        /// mejor terminarlo con "SELECT CAST(SCOPE_IDENTITY() AS INT);" y ExecuteScalar.
        /// </summary>
        public long LastInsertedId
        {
            get
            {
                using (ComandoBd id = new ComandoBd("SELECT CAST(@@IDENTITY AS BIGINT)", Connection, Transaction))
                {
                    object valor = id.ExecuteScalar();
                    return valor == null || valor is DBNull ? 0 : Convert.ToInt64(valor, CultureInfo.InvariantCulture);
                }
            }
        }

        public void Cancel()
        {
            interno.Cancel();
        }

        public void Dispose()
        {
            interno.Dispose();
        }

        private void Preparar()
        {
            interno.Connection = Connection == null ? null : Connection.Interna;
            TransaccionBd transaccion = Transaction ?? (Connection == null ? null : Connection.TransaccionAbierta);

            // Una transaccion que ya termino no se pasa: SqlClient la rechazaria, y MySql.Data seguia
            // sin ella.
            interno.Transaction = transaccion != null && transaccion.Abierta ? transaccion.Interna : null;
            if (!tiempoFijado && Connection != null)
            {
                interno.CommandTimeout = Connection.TiempoDeComando;
            }
        }

        /// <summary>Al log, la consulta mal escrita (sin valores) para encontrarla y arreglarla.</summary>
        internal static void Anotar(SqlException ex, string sql)
        {
            if (!ErroresBd.ConsultaMalEscrita(ex))
            {
                return;
            }

            string texto = (sql ?? "").Replace("\r", " ").Replace("\n", " ");
            while (texto.Contains("  "))
            {
                texto = texto.Replace("  ", " ");
            }

            if (texto.Length > 1500)
            {
                texto = texto.Substring(0, 1500) + "...";
            }

            Log.Aviso("SQL Server rechazo una consulta (" + ex.Number.ToString(CultureInfo.InvariantCulture) + ", linea "
                + ex.LineNumber.ToString(CultureInfo.InvariantCulture) + ": " + ex.Message + "): " + texto.Trim());
        }
    }

    /// <summary>Los parametros de un ComandoBd: null va como NULL y las fechas como DATETIME2.</summary>
    internal sealed class ParametrosBd : IEnumerable
    {
        private readonly SqlParameterCollection interna;

        internal ParametrosBd(SqlParameterCollection interna)
        {
            this.interna = interna;
        }

        public int Count
        {
            get { return interna.Count; }
        }

        public SqlParameter this[string nombre]
        {
            get { return interna[nombre]; }
        }

        public SqlParameter this[int indice]
        {
            get { return interna[indice]; }
        }

        public SqlParameter AddWithValue(string nombre, object valor)
        {
            object normal = Normalizar(valor);
            SqlParameter parametro = interna.AddWithValue(nombre, normal);
            if (normal is DateTime)
            {
                parametro.SqlDbType = SqlDbType.DateTime2;
            }

            return parametro;
        }

        /// <summary>Un parametro con tipo; los de largo variable sin tope (NVARCHAR(MAX), VARBINARY(MAX)).</summary>
        public SqlParameter Add(string nombre, SqlDbType tipo)
        {
            SqlParameter parametro = interna.Add(nombre, tipo);
            if (tipo == SqlDbType.VarBinary || tipo == SqlDbType.NVarChar || tipo == SqlDbType.VarChar)
            {
                parametro.Size = -1;
            }

            return parametro;
        }

        public SqlParameter Add(SqlParameter parametro)
        {
            return interna.Add(parametro);
        }

        public bool Contains(string nombre)
        {
            return interna.Contains(nombre);
        }

        public void Clear()
        {
            interna.Clear();
        }

        public IEnumerator GetEnumerator()
        {
            return interna.GetEnumerator();
        }

        /// <summary>Lo que SqlClient no acepta tal cual y MySql.Data si.</summary>
        private static object Normalizar(object valor)
        {
            if (valor == null)
            {
                return DBNull.Value;
            }

            if (valor is Enum)
            {
                return Convert.ToInt64(valor, CultureInfo.InvariantCulture);
            }

            if (valor is uint)
            {
                return (long)(uint)valor;
            }

            if (valor is ushort)
            {
                return (int)(ushort)valor;
            }

            if (valor is sbyte)
            {
                return (short)(sbyte)valor;
            }

            if (valor is ulong)
            {
                return (decimal)(ulong)valor;
            }

            if (valor is char)
            {
                return valor.ToString();
            }

            return valor;
        }
    }

    /// <summary>
    /// Un lector de SqlClient que convierte como MySqlDataReader: los Get* aceptan cualquier tipo
    /// numerico compatible y tambien el nombre de la columna. Un NULL sigue siendo un error en los
    /// Get* (como en los dos drivers): se pregunta antes con IsDBNull.
    /// </summary>
    internal sealed class LectorBd : IDataReader
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private readonly SqlDataReader interno;
        private readonly string sql;

        internal LectorBd(SqlDataReader interno, string sql)
        {
            this.interno = interno;
            this.sql = sql;
        }

        public int FieldCount
        {
            get { return interno.FieldCount; }
        }

        public bool HasRows
        {
            get { return interno.HasRows; }
        }

        public bool IsClosed
        {
            get { return interno.IsClosed; }
        }

        public int RecordsAffected
        {
            get { return interno.RecordsAffected; }
        }

        public int Depth
        {
            get { return interno.Depth; }
        }

        public object this[int indice]
        {
            get { return interno.GetValue(indice); }
        }

        public object this[string columna]
        {
            get { return interno.GetValue(interno.GetOrdinal(columna)); }
        }

        public bool Read()
        {
            try
            {
                return interno.Read();
            }
            catch (SqlException ex)
            {
                // Un error a media lectura (conversion, division entre cero) llega aqui y no al ExecuteReader.
                ComandoBd.Anotar(ex, sql);
                throw;
            }
        }

        public bool NextResult()
        {
            try
            {
                return interno.NextResult();
            }
            catch (SqlException ex)
            {
                ComandoBd.Anotar(ex, sql);
                throw;
            }
        }

        public void Close()
        {
            interno.Close();
        }

        public void Dispose()
        {
            interno.Dispose();
        }

        public DataTable GetSchemaTable()
        {
            return interno.GetSchemaTable();
        }

        public string GetName(int indice)
        {
            return interno.GetName(indice);
        }

        public int GetOrdinal(string columna)
        {
            return interno.GetOrdinal(columna);
        }

        public Type GetFieldType(int indice)
        {
            return interno.GetFieldType(indice);
        }

        public string GetDataTypeName(int indice)
        {
            return interno.GetDataTypeName(indice);
        }

        public object GetValue(int indice)
        {
            return interno.GetValue(indice);
        }

        public int GetValues(object[] valores)
        {
            return interno.GetValues(valores);
        }

        public bool IsDBNull(int indice)
        {
            return interno.IsDBNull(indice);
        }

        public bool IsDBNull(string columna)
        {
            return interno.IsDBNull(interno.GetOrdinal(columna));
        }

        public string GetString(int indice)
        {
            object valor = Valor(indice);
            return valor as string ?? Convert.ToString(valor, Inv);
        }

        public int GetInt32(int indice)
        {
            return Convert.ToInt32(Valor(indice), Inv);
        }

        public long GetInt64(int indice)
        {
            return Convert.ToInt64(Valor(indice), Inv);
        }

        public short GetInt16(int indice)
        {
            return Convert.ToInt16(Valor(indice), Inv);
        }

        public byte GetByte(int indice)
        {
            return Convert.ToByte(Valor(indice), Inv);
        }

        public bool GetBoolean(int indice)
        {
            return Convert.ToBoolean(Valor(indice), Inv);
        }

        public decimal GetDecimal(int indice)
        {
            return Convert.ToDecimal(Valor(indice), Inv);
        }

        public double GetDouble(int indice)
        {
            return Convert.ToDouble(Valor(indice), Inv);
        }

        public float GetFloat(int indice)
        {
            return Convert.ToSingle(Valor(indice), Inv);
        }

        public DateTime GetDateTime(int indice)
        {
            object valor = Valor(indice);
            if (valor is DateTimeOffset)
            {
                return ((DateTimeOffset)valor).DateTime;
            }

            return Convert.ToDateTime(valor, Inv);
        }

        public TimeSpan GetTimeSpan(int indice)
        {
            object valor = Valor(indice);
            if (valor is TimeSpan)
            {
                return (TimeSpan)valor;
            }

            if (valor is DateTime)
            {
                return ((DateTime)valor).TimeOfDay;
            }

            return TimeSpan.Parse(Convert.ToString(valor, Inv), Inv);
        }

        public Guid GetGuid(int indice)
        {
            return interno.GetGuid(indice);
        }

        public char GetChar(int indice)
        {
            return GetString(indice)[0];
        }

        public long GetBytes(int indice, long desde, byte[] destino, int enDestino, int cuantos)
        {
            return interno.GetBytes(indice, desde, destino, enDestino, cuantos);
        }

        public long GetChars(int indice, long desde, char[] destino, int enDestino, int cuantos)
        {
            return interno.GetChars(indice, desde, destino, enDestino, cuantos);
        }

        public IDataReader GetData(int indice)
        {
            return interno.GetData(indice);
        }

        public string GetString(string columna)
        {
            return GetString(interno.GetOrdinal(columna));
        }

        public int GetInt32(string columna)
        {
            return GetInt32(interno.GetOrdinal(columna));
        }

        public long GetInt64(string columna)
        {
            return GetInt64(interno.GetOrdinal(columna));
        }

        public short GetInt16(string columna)
        {
            return GetInt16(interno.GetOrdinal(columna));
        }

        public byte GetByte(string columna)
        {
            return GetByte(interno.GetOrdinal(columna));
        }

        public bool GetBoolean(string columna)
        {
            return GetBoolean(interno.GetOrdinal(columna));
        }

        public decimal GetDecimal(string columna)
        {
            return GetDecimal(interno.GetOrdinal(columna));
        }

        public double GetDouble(string columna)
        {
            return GetDouble(interno.GetOrdinal(columna));
        }

        public DateTime GetDateTime(string columna)
        {
            return GetDateTime(interno.GetOrdinal(columna));
        }

        public TimeSpan GetTimeSpan(string columna)
        {
            return GetTimeSpan(interno.GetOrdinal(columna));
        }

        private object Valor(int indice)
        {
            object valor = interno.GetValue(indice);
            if (valor is DBNull)
            {
                throw new SqlNullValueException("La columna " + interno.GetName(indice) + " es NULL.");
            }

            return valor;
        }
    }

    /// <summary>Un SqlDataAdapter para un ComandoBd (llena tablas con la conexion y transaccion del comando).</summary>
    internal sealed class AdaptadorBd : IDisposable
    {
        private readonly ComandoBd comando;
        private readonly SqlDataAdapter interno = new SqlDataAdapter();

        public AdaptadorBd(ComandoBd comando)
        {
            this.comando = comando;
        }

        public int Fill(DataTable tabla)
        {
            interno.SelectCommand = comando.Preparado;
            try
            {
                return interno.Fill(tabla);
            }
            catch (SqlException ex)
            {
                ComandoBd.Anotar(ex, comando.CommandText);
                throw;
            }
        }

        public int Fill(DataSet datos)
        {
            interno.SelectCommand = comando.Preparado;
            try
            {
                return interno.Fill(datos);
            }
            catch (SqlException ex)
            {
                ComandoBd.Anotar(ex, comando.CommandText);
                throw;
            }
        }

        public void Dispose()
        {
            interno.Dispose();
        }
    }
}
