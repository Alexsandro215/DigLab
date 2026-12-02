using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using DigLab.Api.Contrato;
using DigLab.Api.Infraestructura;
using MySql.Data.MySqlClient;

namespace DigLab.Api.Datos
{
    /// <summary>
    /// El acceso de emergencia: lo que el equipo guarda para abrirse sin servidor
    /// (MemoriasEmergenciaDatos.HuellasVigentes y AdminDeEmergencia.CopiarAlEquipo de DigLab) y la
    /// comprobación de un administrador con servidor (AdminDeEmergencia.Verificar).
    /// </summary>
    internal static class EmergenciaDatos
    {
        /// <summary>Lo que duran las huellas armadas: es lo mismo para todos los equipos de la escuela.</summary>
        public static readonly TimeSpan Vida = TimeSpan.FromMinutes(1);

        private const int TipoAdministrador = 3;
        private const int LargoNumero = 45;
        private const int LargoContrasena = 128;

        private sealed class Armadas
        {
            public List<MemoriaDeEmergencia> Memorias;
            public AdministradorDeEmergencia Administrador;
            public string Firma;
            public DateTime AhoraAlArmar;
            public Stopwatch Reloj;
        }

        /// <summary>Las huellas vigentes, con la hora del servidor de ahora, y su firma (ETag).</summary>
        public static HuellasDeEmergencia Huellas(out string firma)
        {
            Armadas armadas = Obtener();
            firma = armadas.Firma;
            return new HuellasDeEmergencia
            {
                HoraServidor = BaseDeDatos.HoraDeDigLab(armadas.AhoraAlArmar + armadas.Reloj.Elapsed),
                Memorias = armadas.Memorias,
                Administrador = armadas.Administrador
            };
        }

        /// <summary>La firma (ETag) de las huellas vigentes, sin la hora.</summary>
        public static string Firma()
        {
            return Obtener().Firma;
        }

        private static Armadas Obtener()
        {
            return CacheCorta.Obtener("emergencia", Vida, Armar);
        }

        private static Armadas Armar()
        {
            Armadas armadas = new Armadas { Memorias = new List<MemoriaDeEmergencia>() };
            using (MySqlConnection conexion = BaseDeDatos.Abrir())
            {
                armadas.AhoraAlArmar = Formatos.Ahora(conexion);
                armadas.Reloj = Stopwatch.StartNew();
                using (MySqlCommand comando = new MySqlCommand(
                    "SELECT idmemorias_emergencia, huella FROM memorias_emergencia WHERE quitada_en IS NULL ORDER BY idmemorias_emergencia", conexion))
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        armadas.Memorias.Add(new MemoriaDeEmergencia { Id = lector.GetInt32(0), Huella = lector.GetString(1) });
                    }
                }

                // El que publicó la versión vigente, si sigue siendo administrador y está activo. Si ya
                // no lo es, ninguno (0.2.2: antes salía el de una versión más vieja, por el filtro en el WHERE).
                using (MySqlCommand comando = new MySqlCommand(@"
                    SELECT u.numero_identificador, u.password, u.fk_tipo_usuario, u.activo
                    FROM actualizaciones a JOIN usuarios u ON u.idusuarios = a.publicada_por
                    WHERE a.completa = 1 AND a.retirada_en IS NULL
                    ORDER BY a.idactualizaciones DESC LIMIT 1", conexion))
                {
                    using (MySqlDataReader lector = comando.ExecuteReader())
                    {
                        if (lector.Read() && !lector.IsDBNull(0) && !lector.IsDBNull(1)
                            && !lector.IsDBNull(2) && Convert.ToInt32(lector.GetValue(2), CultureInfo.InvariantCulture) == TipoAdministrador
                            && !lector.IsDBNull(3) && Convert.ToInt32(lector.GetValue(3), CultureInfo.InvariantCulture) == 1)
                        {
                            armadas.Administrador = new AdministradorDeEmergencia
                            {
                                Numero = lector.GetString(0).Trim(),
                                Huella = lector.GetString(1).Trim()
                            };
                        }
                    }
                }
            }

            armadas.Firma = Etiquetas.De(new HuellasDeEmergencia { Memorias = armadas.Memorias, Administrador = armadas.Administrador });
            return armadas;
        }

        /// <summary>
        /// Si son el número y la contraseña de un administrador activo. Lento a propósito (PBKDF2).
        /// La contraseña no sale de aquí: ni al registro ni en un error.
        /// </summary>
        public static bool Verificar(CredencialesDeAdministrador credenciales)
        {
            string numero = credenciales == null ? "" : (credenciales.Numero ?? "").Trim();
            string contrasena = credenciales == null ? null : credenciales.Contrasena;
            if (numero.Length == 0 || numero.Length > LargoNumero || string.IsNullOrEmpty(contrasena) || contrasena.Length > LargoContrasena)
            {
                return false;
            }

            List<string> huellas = new List<string>();
            using (MySqlConnection conexion = BaseDeDatos.Abrir())
            using (MySqlCommand comando = new MySqlCommand(@"
                SELECT password FROM usuarios
                WHERE numero_identificador = @Numero AND fk_tipo_usuario = @Admin AND activo = 1 AND password IS NOT NULL", conexion))
            {
                comando.Parameters.AddWithValue("@Numero", numero);
                comando.Parameters.AddWithValue("@Admin", TipoAdministrador);
                using (MySqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        huellas.Add(lector.GetString(0));
                    }
                }
            }

            if (huellas.Count == 0)
            {
                return false;
            }

            // La conexión ya se devolvió: PBKDF2 tarda y no hace falta tenerla ocupada. Como mucho
            // CalculosALaVez a la vez en todo el servidor (0.2.2): muchos intentos juntos no se comen
            // el procesador que comparte con el SIIA.
            if (!Calculos.Wait(EsperaPorUnCalculo))
            {
                throw new ErrorDeApi(HttpStatusCode.ServiceUnavailable, "El servidor está ocupado comprobando contraseñas. Inténtalo en un momento.");
            }

            try
            {
                foreach (string huella in huellas)
                {
                    if (Contrasenas.Verificar(contrasena, huella))
                    {
                        return true;
                    }
                }
            }
            finally
            {
                Calculos.Release();
            }

            return false;
        }

        /// <summary>
        /// Para el registro: el número tal cual se escribió, sin pasar de su largo. Si no parece un
        /// número (por ejemplo, alguien escribió ahí su contraseña), solo cuántas letras tenía (0.2.2).
        /// </summary>
        public static string NumeroParaElRegistro(CredencialesDeAdministrador credenciales)
        {
            string numero = credenciales == null ? "" : (credenciales.Numero ?? "").Trim();
            if (numero.Length > 0 && !PareceNumero.IsMatch(numero))
            {
                return "(no parece un número: " + numero.Length + " letras)";
            }

            return numero.Length > LargoNumero ? numero.Substring(0, LargoNumero) + "…" : numero;
        }

        /// <summary>Lo que puede ser un número de administrador: letras, cifras, guion, punto o guion bajo.</summary>
        private static readonly Regex PareceNumero = new Regex(@"^[A-Za-z0-9._-]+$");

        private const int CalculosALaVez = 2;
        private static readonly TimeSpan EsperaPorUnCalculo = TimeSpan.FromSeconds(10);
        private static readonly SemaphoreSlim Calculos = new SemaphoreSlim(CalculosALaVez, CalculosALaVez);
    }
}
