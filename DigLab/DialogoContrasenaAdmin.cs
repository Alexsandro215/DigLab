using System;
using System.Drawing;
using System.Windows.Forms;
using DigLab.conexion;
using DigLab.Infraestructura;
using DrawingFont = System.Drawing.Font;

namespace DigLab
{
    /// <summary>
    /// Vuelve a pedir la contrasena de quien inicio sesion antes de un cambio
    /// delicado: el administrador (los codigos de las clases y anonimizar una
    /// cuenta) o el profesor en un equipo del laboratorio (kiosco), antes de
    /// cambiar una asistencia en Mis grupos. Si dejo la sesion abierta y no esta,
    /// otra persona no puede hacerlo. Con tres equivocadas en la sesion (aunque
    /// cierre el dialogo y lo vuelva a abrir) la sesion se cierra sola. Queda en
    /// el log quien lo confirmo o fallo, nunca la contrasena ni los datos de la
    /// persona de la que se trata (accionParaElLog). El encargado de laboratorio
    /// (tipo 4) nunca confirma: solo consulta. El tipo de cuenta que vale lo dice
    /// quien pregunta (por omision, el administrador), no la sesion: asi un
    /// cambio de la administracion nunca se confirma con la cuenta de un profesor.
    /// </summary>
    internal class DialogoContrasenaAdmin : Form
    {
        private const int Ancho = 520;
        private const int Intentos = 3;

        private readonly string usuario;
        // El tipo de cuenta que se comprueba (administrador o profesor): lo dice quien pregunta.
        private readonly int tipoEsperado;
        // Lo que se anota en el log: la pregunta, o el texto sin datos personales que se dio.
        private readonly string accionParaElLog;
        private readonly TextBox txtContrasena;
        // Solo para el docente que entro con el SIIA (su NIP); null para los demas.
        private readonly TextBox txtNip;
        private readonly bool conNip;
        private readonly Label lblError;
        // Mientras lblError dice la regla de los intentos (en gris): su letra y su color de error.
        private DrawingFont fuenteError;
        private Color colorError;

        /// <summary>True si escribio bien su contrasena.</summary>
        /// <param name="accion">La pregunta: "Cambiar como se entra a las clases?"</param>
        /// <param name="detalle">Que va a cambiar.</param>
        /// <param name="textoBoton">El verbo de la accion, como en DialogoConfirmacion.</param>
        /// <param name="accionParaElLog">
        /// Lo que se anota en el log en lugar de la pregunta, en ASCII, cuando la
        /// pregunta nombra a una persona: el log no se borra nunca. Sin el, la pregunta.
        /// </param>
        /// <param name="tipoEsperado">
        /// La cuenta que vale: el administrador (por omision) o el profesor (Mis grupos
        /// en kiosco). Cualquier otro tipo nunca confirma.
        /// </param>
        public static bool Confirmar(IWin32Window dueno, string accion, string detalle, string textoBoton, string accionParaElLog = null,
            int tipoEsperado = TiposUsuario.Administrador)
        {
            // Tras el tercer fallo ya no se pregunta ni se comprueba nada: la sesion
            // se esta cerrando, y una tecla que ya estaba en cola podria volver a
            // abrir el dialogo antes de que termine de cerrarse.
            if (Datos_User.ConfirmacionesFallidas >= Intentos || (AppContexto.Actual != null && AppContexto.Actual.CerrandoPorSeguridad))
            {
                return false;
            }

            // El encargado de laboratorio nunca confirma cambios: solo consulta.
            if (Permisos.SoloConsulta)
            {
                Log.Aviso("Solo consulta: se pidio confirmar '" + (accionParaElLog ?? accion ?? "") + "' a " + (Datos_User.getUser() ?? "-") + ".");
                MessageBox.Show(dueno, "Solo la administración de DigLab puede hacer este cambio.", "Solo consulta",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }

            string usuario = Datos_User.getUser();
            if (string.IsNullOrEmpty(usuario))
            {
                MessageBox.Show(dueno, "No se sabe quién inició sesión: vuelve a entrar para hacer este cambio.", "Confirma que eres tú",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            // Solo el administrador o el profesor confirman (Consultas.ConfirmarContrasena tambien lo exige).
            if (tipoEsperado != TiposUsuario.Administrador && tipoEsperado != TiposUsuario.Profesor)
            {
                Log.Aviso("Confirmar la contrasena: tipo de cuenta no valido (" + tipoEsperado + ") para '" + (accionParaElLog ?? accion ?? "") + "'.");
                return false;
            }

            using (DialogoContrasenaAdmin dialogo = new DialogoContrasenaAdmin(usuario, accion, detalle, textoBoton, accionParaElLog ?? accion, tipoEsperado))
            {
                return dialogo.ShowDialog(dueno) == DialogResult.OK;
            }
        }

        private DialogoContrasenaAdmin(string usuario, string accion, string detalle, string textoBoton, string accionParaElLog, int tipoEsperado)
        {
            this.usuario = usuario;
            this.accionParaElLog = accionParaElLog;
            // La cuenta que vale la dice quien pregunta, no la sesion (ver Confirmar).
            this.tipoEsperado = tipoEsperado;
            // La pregunta, como el titulo de los demas dialogos (EstiloAdmin.TituloDialogo),
            // en dos renglones si no cabe en uno.
            Label titulo = EstiloAdmin.TituloDialogo(accion ?? "", Ancho - 48);
            titulo.UseMnemonic = false;
            titulo.Height = Math.Max(titulo.Height, Math.Min(2 * titulo.Font.Height + 4,
                PiezasConfiguracion.AltoDe(accion ?? "", titulo.Font, Ancho - 48) + 4));
            DrawingFont fuenteDetalle = new DrawingFont("Century Gothic", 10F);
            int yDetalle = titulo.Bottom + 8;
            int altoDetalle = Math.Min(280, TextRenderer.MeasureText(detalle ?? "", fuenteDetalle, new Size(Ancho - 48, int.MaxValue),
                TextFormatFlags.WordBreak).Height + 4);
            int y = yDetalle + altoDetalle + 14;
            // El error, en cuatro lineas: el de un fallo de conexion o de permisos dice
            // la causa y que hacer, y el mas largo (AvisoDeFalloAdmin) ocupa cuatro.
            EstiloHorarios.PrepararDialogo(this, "Confirma que eres tú", new Size(Ancho, y + 24 + 36 + 8 + 72 + 72));
            TopMost = Kiosco.Activo;

            Controls.Add(titulo);
            Controls.Add(new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Font = fuenteDetalle,
                ForeColor = Color.FromArgb(70, 70, 70),
                Location = new Point(24, yDetalle),
                Size = new Size(Ancho - 48, altoDetalle),
                Text = detalle ?? ""
            });

            // El docente que entro con el SIIA confirma con su contrasena y su NIP del
            // SIIA: lo que se guarda es la huella de los dos juntos (InicioConSiia.Combinar).
            conNip = tipoEsperado == TiposUsuario.Profesor && Datos_User.ContrasenaDelSiia;
            Label pedir = EstiloHorarios.CrearEtiqueta(conNip ? "Por seguridad, escribe tu contraseña y tu NIP del SIIA:"
                : "Por seguridad, escribe la contraseña de " + usuario + ":", new Point(24, y));
            Controls.Add(pedir);
            txtContrasena = EstiloHorarios.CrearTexto(new Point(24, y + 24), 300);
            txtContrasena.UseSystemPasswordChar = true;
            Infraestructura.ProtectorDeContrasena.Proteger(txtContrasena);
            txtContrasena.MaxLength = 200;
            Controls.Add(txtContrasena);
            if (conNip)
            {
                txtNip = CajaNip.Crear(new Point(336, y + 24));
                Controls.Add(txtNip);
            }
            lblError = EstiloAdmin.LineaError(new Point(24, y + 24 + 36 + 8), Ancho - 48, 72);
            int previos = Datos_User.ConfirmacionesFallidas;
            if (previos > 0)
            {
                // Volvio a abrirlo despues de fallar: los intentos no empiezan de nuevo.
                lblError.Text = (previos == 1 ? "Ya fallaste una vez. " : "Ya fallaste " + previos + " veces. ") + Quedan(previos);
            }
            else
            {
                // La regla desde el principio, en gris (antes solo salia tras el primer
                // fallo); pasa a rojo con el primero (Error).
                colorError = lblError.ForeColor;
                fuenteError = lblError.Font;
                lblError.ForeColor = EstiloAdmin.TextoSecundario;
                lblError.Font = new DrawingFont("Century Gothic", 9.5F);
                lblError.Text = "Tienes " + Intentos + " intentos; si fallas los " + Intentos + ", se cierra la sesión.";
            }

            Controls.Add(lblError);

            EstiloAdmin.BotonesDialogo(this, textoBoton, Comprobar);
            ActiveControl = txtContrasena;
        }

        /// <summary>Un error en la linea de abajo, en rojo (deja de ser la regla de los intentos, en gris).</summary>
        private void Error(string texto)
        {
            if (fuenteError != null)
            {
                DrawingFont gris = lblError.Font;
                lblError.Font = fuenteError;
                lblError.ForeColor = colorError;
                fuenteError = null;
                gris.Dispose();
            }

            lblError.Text = texto;
        }

        private void Comprobar()
        {
            if (txtContrasena.Text.Length == 0)
            {
                Error("Escribe tu contraseña.");
                txtContrasena.Focus();
                return;
            }

            if (conNip && !InicioConSiia.NipValido(txtNip.Text))
            {
                Error("Escribe tu NIP del SIIA: son 4 números.");
                txtNip.Focus();
                return;
            }

            bool correcta;
            Cursor = Cursors.WaitCursor;
            bool deProfesor = tipoEsperado == TiposUsuario.Profesor;
            try
            {
                correcta = new Consultas().ConfirmarContrasena(usuario,
                    conNip ? InicioConSiia.Combinar(txtContrasena.Text, txtNip.Text) : txtContrasena.Text, tipoEsperado);
            }
            catch (Exception ex)
            {
                // No cuenta como intento fallido: no se llego a comparar.
                Log.Error(deProfesor ? "Confirmar la contrasena del profesor" : "Confirmar la contrasena del administrador", ex);
                // La causa y que hacer, con lo que le toca a quien tiene la sesion.
                Error(deProfesor
                    ? MensajeDeFallo.Explicar("No se pudo comprobar la contraseña", ex, AvisoDeFalloDocente.SiSigue)
                    : AvisoDeFalloAdmin.Texto("No se pudo comprobar la contraseña", ex));
                return;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            if (correcta)
            {
                Datos_User.ConfirmacionesFallidas = 0;
                Log.Info((deProfesor ? "El usuario " : "El administrador ") + usuario + " confirmo su contrasena para: " + accionParaElLog);
                DialogResult = DialogResult.OK;
                return;
            }

            int fallidos = ++Datos_User.ConfirmacionesFallidas;
            txtContrasena.Clear();
            if (txtNip != null)
            {
                txtNip.Clear();
            }
            Log.Aviso("Contrasena equivocada al confirmar como " + usuario + " (" + fallidos + " de " + Intentos + "): " + accionParaElLog);
            if (fallidos >= Intentos)
            {
                // Quien no sabe la contrasena no sigue en la sesion: se cierra sola
                // (con este dialogo y los de debajo) y el aviso sale en el login.
                DialogResult = DialogResult.Abort;
                if (AppContexto.Actual != null)
                {
                    AppContexto.Actual.CerrarSesionPorSeguridad("La contraseña de " + usuario + " no era correcta (" + Intentos
                        + " intentos): por seguridad se cerró la sesión y no se hizo el cambio.");
                }

                return;
            }

            Error((conNip ? "La contraseña o el NIP no son correctos. " : "Contraseña incorrecta. ") + Quedan(fallidos));
            txtContrasena.Focus();
        }

        private static string Quedan(int fallidos)
        {
            int quedan = Intentos - fallidos;
            return quedan == 1 ? "Te queda 1 intento: si fallas, se cierra la sesión."
                : "Te quedan " + quedan + " intentos; si fallas todos, se cierra la sesión.";
        }
    }
}
