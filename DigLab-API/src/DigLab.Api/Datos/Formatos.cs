using System;
using System.Globalization;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Datos
{
    /// <summary>Conversiones entre lo que da MariaDB y lo que pide el contrato.</summary>
    internal static class Formatos
    {
        /// <summary>Una hora del día como `HH:mm` (HoraDelDia del contrato).</summary>
        public static string Hora(TimeSpan hora)
        {
            return ((int)hora.TotalHours % 24).ToString("00", CultureInfo.InvariantCulture) + ":" + hora.Minutes.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>Una fecha de la base (DATE) en la zona de DigLab; el contrato la escribe yyyy-MM-dd.</summary>
        public static DateTimeOffset Fecha(DateTime fecha)
        {
            return new DateTimeOffset(DateTime.SpecifyKind(fecha.Date, DateTimeKind.Unspecified), BaseDeDatos.ZonaHoraria);
        }

        public static string Texto(MySqlDataReader lector, string columna)
        {
            int i = lector.GetOrdinal(columna);
            return lector.IsDBNull(i) ? null : Convert.ToString(lector.GetValue(i), CultureInfo.InvariantCulture);
        }

        public static int? Entero(MySqlDataReader lector, string columna)
        {
            int i = lector.GetOrdinal(columna);
            return lector.IsDBNull(i) ? (int?)null : Convert.ToInt32(lector.GetValue(i), CultureInfo.InvariantCulture);
        }

        public static TimeSpan? Tiempo(MySqlDataReader lector, string columna)
        {
            int i = lector.GetOrdinal(columna);
            return lector.IsDBNull(i) ? (TimeSpan?)null : lector.GetTimeSpan(i);
        }

        public static DateTime? FechaHora(MySqlDataReader lector, string columna)
        {
            int i = lector.GetOrdinal(columna);
            return lector.IsDBNull(i) ? (DateTime?)null : Convert.ToDateTime(lector.GetValue(i), CultureInfo.InvariantCulture);
        }

        /// <summary>La hora actual del servidor de la base.</summary>
        public static DateTime Ahora(MySqlConnection conexion)
        {
            using (MySqlCommand comando = new MySqlCommand("SELECT NOW()", conexion))
            {
                return Convert.ToDateTime(comando.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }
    }
}
