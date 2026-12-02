using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DigLab.Api.Datos
{
    /// <summary>
    /// Comprobar una contraseña contra lo guardado en usuarios.password, igual que DigLab
    /// (DigLab\conexion\Contrasenas.cs): PBKDF2-SHA256 "pbkdf2-sha256$iteraciones$sal$hash" o, de
    /// las cuentas que aún no entran desde la fase 7, el MD5 en hexadecimal. Solo comprueba: la API
    /// todavía no guarda contraseñas (etapa 2).
    /// </summary>
    internal static class Contrasenas
    {
        private const string Etiqueta = "pbkdf2-sha256";
        private const int BytesDeHash = 32;

        public static bool Verificar(string ingresada, string almacenada)
        {
            if (ingresada == null || string.IsNullOrWhiteSpace(almacenada))
            {
                return false;
            }

            almacenada = almacenada.Trim();
            if (almacenada.StartsWith(Etiqueta + "$", StringComparison.Ordinal))
            {
                string[] partes = almacenada.Split('$');
                int iteraciones;
                if (partes.Length != 4
                    || !int.TryParse(partes[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out iteraciones) || iteraciones <= 0)
                {
                    return false;
                }

                byte[] sal;
                byte[] esperado;
                try
                {
                    sal = Convert.FromBase64String(partes[2]);
                    esperado = Convert.FromBase64String(partes[3]);
                }
                catch (FormatException)
                {
                    return false;
                }

                using (Rfc2898DeriveBytes derivador = new Rfc2898DeriveBytes(ingresada, sal, iteraciones, HashAlgorithmName.SHA256))
                {
                    return IgualesEnTiempoFijo(derivador.GetBytes(BytesDeHash), esperado);
                }
            }

            if (almacenada.Length != 32)
            {
                return false;
            }

            using (MD5 md5 = MD5.Create())
            {
                byte[] bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(ingresada));
                StringBuilder hex = new StringBuilder(32);
                foreach (byte b in bytes)
                {
                    hex.Append(b.ToString("x2"));
                }

                return IgualesEnTiempoFijo(Encoding.ASCII.GetBytes(hex.ToString()), Encoding.ASCII.GetBytes(almacenada.ToLowerInvariant()));
            }
        }

        private static bool IgualesEnTiempoFijo(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            int diferencia = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diferencia |= a[i] ^ b[i];
            }

            return diferencia == 0;
        }
    }
}
