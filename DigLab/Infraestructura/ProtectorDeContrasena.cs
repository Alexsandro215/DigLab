using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DigLab.Infraestructura
{
    /// <summary>
    /// Que ningun otro programa lea una contrasena mientras se escribe (auditoria del 2026-11-23).
    /// Comprobado en el inicio de sesion: con UseSystemPasswordChar, la accesibilidad de Windows (UI
    /// Automation, la que usan los lectores de pantalla y cualquier programa del mismo escritorio)
    /// leia la caja como un panel cuyo nombre era la contrasena en claro, con WM_GETTEXT desde otro
    /// proceso. Este NativeWindow va delante de la caja y, si el texto lo pide otro hilo u otro
    /// programa (InSendMessageEx), contesta vacio. DigLab lo sigue leyendo (Text) desde su propio hilo.
    /// Con "Ver la contrasena" (sin los puntos) se lee como cualquier caja: lo eligio quien escribe.
    /// </summary>
    internal sealed class ProtectorDeContrasena : NativeWindow
    {
        private const int WM_GETTEXT = 0x000D;
        private const int WM_GETTEXTLENGTH = 0x000E;
        private const uint ISMEX_SEND = 0x00000001;

        [DllImport("user32.dll")]
        private static extern uint InSendMessageEx(IntPtr reservado);

        private readonly TextBox caja;

        /// <summary>Llamar una vez por caja, despues de crearla: sigue protegida aunque se vuelva a crear su ventana.</summary>
        public static void Proteger(TextBox caja)
        {
            if (caja != null)
            {
                new ProtectorDeContrasena(caja);
            }
        }

        private ProtectorDeContrasena(TextBox caja)
        {
            this.caja = caja;
            if (caja.IsHandleCreated)
            {
                AssignHandle(caja.Handle);
            }

            // Al cambiar los puntos (ver u ocultar), WinForms vuelve a crear la ventana de la caja.
            caja.HandleCreated += (s, e) => AssignHandle(caja.Handle);
            caja.HandleDestroyed += (s, e) => ReleaseHandle();
        }

        protected override void WndProc(ref Message m)
        {
            if ((m.Msg == WM_GETTEXT || m.Msg == WM_GETTEXTLENGTH) && caja.UseSystemPasswordChar
                && (InSendMessageEx(IntPtr.Zero) & ISMEX_SEND) != 0)
            {
                if (m.Msg == WM_GETTEXT && m.WParam != IntPtr.Zero && m.LParam != IntPtr.Zero)
                {
                    Marshal.WriteInt16(m.LParam, 0);
                }

                m.Result = IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);
        }
    }
}
