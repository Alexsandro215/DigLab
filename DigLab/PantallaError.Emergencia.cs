using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using DigLab.Infraestructura;
using DrawingFont = System.Drawing.Font;

namespace DigLab
{
    /// <summary>
    /// La salida de la pantalla de arranque del kiosco (pedido del 2026-11-13, DigLab 1.3.2: "no
    /// encuentra equipo y no me deja hacer otra cosa y solo reintenta una y otra vez"). Sin
    /// servidor, o sin laboratorio, el equipo se quedaba en "Reintentar" para siempre. Ahora
    /// tambien se entra:
    ///   - conectando una memoria de emergencia autorizada (la base o, sin ella, la copia del
    ///     equipo; las mismas reglas que DialogoEmergencia), sin pulsar nada;
    ///   - con "Entrar con administrador...": numero y contrasena de un administrador
    ///     (AdminDeEmergencia: la base o, sin ella, el que publico la version).
    /// Las dos abren el escritorio sin bitacora hasta reiniciar, como el acceso de emergencia.
    /// </summary>
    public partial class PantallaError
    {
        private Timer vigilarMemorias;
        private bool comparandoMemorias;
        private string memoriasVistas = "";
        private Button btnAdmin;

        private void PrepararSalidaDeEmergencia()
        {
            ClientSize = new Size(640, 416);
            btnPrincipal.Top = 356;

            Label lblSalida = new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9.5F, FontStyle.Bold),
                ForeColor = Color.DarkGreen,
                Location = new Point(30, 298),
                Size = new Size(580, 44),
                Text = "Para entrar sin esperar: conecta una memoria de emergencia del laboratorio, "
                    + "o entra con el número y la contraseña de un administrador."
            };
            Controls.Add(lblSalida);

            btnAdmin = new Button
            {
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new DrawingFont("Century Gothic", 10F, FontStyle.Bold),
                ForeColor = Color.DarkGreen,
                Location = new Point(30, 356),
                Size = new Size(230, 42),
                Text = "Entrar con administrador...",
                UseVisualStyleBackColor = false
            };
            btnAdmin.FlatAppearance.BorderColor = Color.DarkGreen;
            btnAdmin.FlatAppearance.BorderSize = 2;
            btnAdmin.Click += (s, e) => EntrarConAdministrador();
            Controls.Add(btnAdmin);

            vigilarMemorias = new Timer { Interval = 2000 };
            vigilarMemorias.Tick += (s, e) => RevisarMemorias();
            vigilarMemorias.Start();
            FormClosed += (s, e) => vigilarMemorias.Dispose();
        }

        /// <summary>Cada 2 s: si cambio lo conectado, se compara en segundo plano; una cualquiera se ignora.</summary>
        private void RevisarMemorias()
        {
            if (comparandoMemorias || IsDisposed || OwnedForms.Length > 0)
            {
                return;
            }

            comparandoMemorias = true;
            string vistasAntes = memoriasVistas;
            string vistasAhora = vistasAntes;
            Task.Run(() =>
            {
                try
                {
                    List<MemoriaUsb> conectadas = Emergencia.Conectadas();
                    vistasAhora = string.Join("\n", conectadas.Select(m => m.Serie).OrderBy(x => x, StringComparer.Ordinal));
                    if (conectadas.Count == 0 || vistasAhora == vistasAntes)
                    {
                        return (int?)null;
                    }

                    MemoriasAutorizadas lista = Emergencia.Autorizadas(true);
                    return lista == null || lista.Huellas.Count == 0 ? null : Emergencia.Reconocer(conectadas, lista);
                }
                catch (Exception ex)
                {
                    Log.Aviso("Pantalla de arranque: no se pudo revisar las memorias conectadas: " + ex.Message);
                    return null;
                }
            }).ContinueWith(tarea =>
            {
                comparandoMemorias = false;
                memoriasVistas = vistasAhora;
                if (IsDisposed || !tarea.Result.HasValue)
                {
                    return;
                }

                Log.Aviso("Memoria de emergencia reconocida en la pantalla de arranque: " + (tarea.Result.Value == 0
                    ? "la que se autorizo al instalar este equipo" : "la n.o " + tarea.Result.Value) + ".");
                AbrirSalida();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void EntrarConAdministrador()
        {
            // Mientras se escribe, que no se cierre sola para reintentar.
            if (temporizador != null)
            {
                temporizador.Stop();
            }

            bool concedido;
            using (DialogoAdminDeEmergencia dialogo = new DialogoAdminDeEmergencia())
            {
                concedido = dialogo.ShowDialog(this) == DialogResult.OK;
            }

            if (concedido)
            {
                AbrirSalida();
                return;
            }

            if (temporizador != null && !IsDisposed)
            {
                segundosRestantes = segundosAutoReintento;
                ActualizarTextoReintento();
                temporizador.Start();
            }
        }

        private void AbrirSalida()
        {
            if (temporizador != null)
            {
                temporizador.Stop();
            }

            // Asignar DialogResult cierra el modal sin pasar por la guarda de UserClosing.
            DialogResult = DialogResult.Abort;
        }
    }

    /// <summary>Numero y contrasena de un administrador, comprobados fuera del hilo de la pantalla.</summary>
    internal sealed class DialogoAdminDeEmergencia : Form
    {
        private readonly TextBox txtNumero = new TextBox();
        private readonly TextBox txtContrasena = new TextBox();
        private readonly Label lblError = new Label();
        private readonly Button btnEntrar = new Button();
        private readonly Button btnCancelar = new Button();
        private int fallos;

        public DialogoAdminDeEmergencia()
        {
            Text = "Entrar con administrador";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.White;
            ClientSize = new Size(440, 300);

            Controls.Add(new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 13F, FontStyle.Bold),
                ForeColor = Color.DarkGreen,
                Location = new Point(24, 20),
                Size = new Size(392, 30),
                Text = "Entrar con administrador"
            });
            Controls.Add(new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9F),
                ForeColor = Color.FromArgb(80, 80, 80),
                Location = new Point(24, 52),
                Size = new Size(392, 40),
                Text = "Abre el escritorio de este equipo sin bitácora, hasta reiniciar. Sin conexión vale el "
                    + "administrador que publicó la versión de DigLab."
            });

            Controls.Add(Etiqueta("Número de usuario", 98));
            txtNumero.SetBounds(24, 118, 392, 28);
            txtNumero.Font = new DrawingFont("Century Gothic", 11F);
            Controls.Add(txtNumero);

            Controls.Add(Etiqueta("Contraseña", 152));
            txtContrasena.SetBounds(24, 172, 392, 28);
            txtContrasena.Font = new DrawingFont("Century Gothic", 11F);
            txtContrasena.UseSystemPasswordChar = true;
            Infraestructura.ProtectorDeContrasena.Proteger(txtContrasena);
            Controls.Add(txtContrasena);

            lblError.SetBounds(24, 206, 392, 36);
            lblError.Font = new DrawingFont("Century Gothic", 9F, FontStyle.Bold);
            lblError.ForeColor = Color.FromArgb(190, 30, 30);
            Controls.Add(lblError);

            Boton(btnCancelar, "Cancelar", new Point(440 - 24 - 120, 246));
            btnCancelar.DialogResult = DialogResult.Cancel;
            Boton(btnEntrar, "Entrar", new Point(btnCancelar.Left - 10 - 120, 246));
            btnEntrar.Click += (s, e) => Comprobar();
            AcceptButton = btnEntrar;
            CancelButton = btnCancelar;
        }

        private static Label Etiqueta(string texto, int y)
        {
            return new Label
            {
                AutoSize = true,
                Font = new DrawingFont("Century Gothic", 9F, FontStyle.Bold),
                Location = new Point(24, y),
                Text = texto
            };
        }

        private void Boton(Button boton, string texto, Point donde)
        {
            boton.Text = texto;
            boton.Location = donde;
            boton.Size = new Size(120, 38);
            boton.FlatStyle = FlatStyle.Flat;
            boton.BackColor = Color.White;
            boton.ForeColor = Color.DarkGreen;
            boton.Font = new DrawingFont("Century Gothic", 10F, FontStyle.Bold);
            boton.FlatAppearance.BorderColor = Color.DarkGreen;
            boton.FlatAppearance.BorderSize = 2;
            Controls.Add(boton);
        }

        private void Comprobar()
        {
            string numero = txtNumero.Text.Trim();
            string contrasena = txtContrasena.Text;
            if (numero.Length == 0 || contrasena.Length == 0)
            {
                lblError.Text = "Escribe el número y la contraseña.";
                return;
            }

            btnEntrar.Enabled = false;
            btnCancelar.Enabled = false;
            lblError.ForeColor = Color.DarkGreen;
            lblError.Text = "Comprobando...";
            Cursor = Cursors.WaitCursor;
            string origen = "";
            Task.Run(() => AdminDeEmergencia.Verificar(numero, contrasena, out origen)).ContinueWith(tarea =>
            {
                Cursor = Cursors.Default;
                if (IsDisposed)
                {
                    return;
                }

                if (tarea.Status == TaskStatus.RanToCompletion && tarea.Result)
                {
                    Log.Aviso("ACCESO DE EMERGENCIA con la contrasena del administrador " + numero + " (segun " + origen + ").");
                    DialogResult = DialogResult.OK;
                    return;
                }

                fallos++;
                Log.Aviso("Entrar con administrador en la pantalla de arranque: rechazado para " + numero + " (intento " + fallos + ").");
                txtContrasena.Clear();
                lblError.ForeColor = Color.FromArgb(190, 30, 30);
                lblError.Text = AdminDeEmergencia.HayCopia || origen == "la base"
                    ? "No es el número y la contraseña de un administrador."
                    : "No es un administrador, y sin conexión este equipo aún no tiene guardado al que publicó la versión: usa la memoria de emergencia.";
                btnCancelar.Enabled = true;
                // Tras tres intentos, una pausa: que no se pueda probar sin fin.
                if (fallos >= 3)
                {
                    lblError.Text += " Espera 30 segundos.";
                    Timer espera = new Timer { Interval = 30000 };
                    espera.Tick += (s, e) => { espera.Dispose(); if (!IsDisposed) { btnEntrar.Enabled = true; } };
                    espera.Start();
                }
                else
                {
                    btnEntrar.Enabled = true;
                }

                txtContrasena.Focus();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }
    }
}
