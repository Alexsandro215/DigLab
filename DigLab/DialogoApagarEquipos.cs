using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DigLab.conexion;
using DigLab.Infraestructura;
using DrawingFont = System.Drawing.Font;

namespace DigLab
{
    /// <summary>
    /// Laboratorios > Mantenimiento > "Apagar todos..." (y "Reiniciar todos...", pedido del 2026-11-30,
    /// DigLab 1.4.2, y "Suspender todos...", pedido del 2026-12-01, DigLab 1.4.3): la orden de apagar,
    /// reiniciar o suspender los equipos encendidos de un laboratorio, o de todos (OrdenesEquiposDatos;
    /// pedido del 2026-11-13: "Manda senal y las apaga"). La cumple el vigilante de cada equipo en el
    /// minuto siguiente. Al apagar o reiniciar, a quien este usando uno, Windows le avisa 2 minutos
    /// antes; al suspender, los que estan en uso esperan a que termine su clase. Se confirma con la
    /// contrasena.
    /// </summary>
    internal sealed class DialogoApagarEquipos : Form
    {
        private const int Ancho = 600;
        private readonly ComboBox cboLaboratorio;
        private readonly List<KeyValuePair<int, string>> laboratorios;
        private readonly Label lblError;
        private readonly OrdenDeEquipos orden;

        /// <param name="idElegido">El laboratorio elegido en la lista, para empezar con el; 0, ninguno.</param>
        /// <param name="orden">Apagar, reiniciar o suspender.</param>
        public static void Mostrar(IWin32Window dueno, int idElegido, OrdenDeEquipos orden = OrdenDeEquipos.Apagar)
        {
            string titulo = Titulo(orden);
            if (Permisos.Bloquear(dueno, Accion(orden))) return;
            List<KeyValuePair<int, string>> laboratorios;
            try
            {
                laboratorios = ActualizacionesDatos.LaboratoriosHabilitados();
            }
            catch (Exception ex)
            {
                AvisoDeFalloAdmin.Mostrar(dueno, "Leer los laboratorios para " + Verbo(orden) + " sus equipos", ex,
                    "No se pudo leer la lista de laboratorios", titulo);
                return;
            }

            string nombre = null;
            using (DialogoApagarEquipos dialogo = new DialogoApagarEquipos(laboratorios, idElegido, orden))
            {
                if (dialogo.ShowDialog(dueno) != DialogResult.OK)
                {
                    return;
                }

                nombre = dialogo.Mandado;
            }

            MessageBox.Show(dueno, Listo(orden, nombre), titulo, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>A quien se mando: "DESARROLLO DE SOFTWARE" o "todos los laboratorios".</summary>
        public string Mandado { get; private set; }

        // --- Los textos de cada orden (tambien los usa Mantenimiento) ---------------------

        /// <summary>"apagar", "reiniciar" o "suspender".</summary>
        public static string Verbo(OrdenDeEquipos orden)
        {
            return orden == OrdenDeEquipos.Suspender ? "suspender" : orden == OrdenDeEquipos.Reiniciar ? "reiniciar" : "apagar";
        }

        /// <summary>"Apagar", "Reiniciar" o "Suspender": el boton que la manda.</summary>
        public static string Boton(OrdenDeEquipos orden)
        {
            string verbo = Verbo(orden);
            return char.ToUpperInvariant(verbo[0]) + verbo.Substring(1);
        }

        public static string Titulo(OrdenDeEquipos orden)
        {
            return Boton(orden) + " equipos";
        }

        /// <summary>Lo que se le pide a Permisos y queda en el log.</summary>
        public static string Accion(OrdenDeEquipos orden)
        {
            return "Mandar " + Verbo(orden) + " los equipos de un laboratorio";
        }

        /// <summary>Lo que dice la confirmacion con la contrasena, debajo de la pregunta.</summary>
        public static string QueHace(OrdenDeEquipos orden)
        {
            switch (orden)
            {
                case OrdenDeEquipos.Suspender:
                    return "Las libres se suspenden en el próximo minuto; las que alguien esté usando, al terminar su clase "
                        + "(se cierra su sesión y vuelven al inicio de sesión). A nadie se le corta.";
                case OrdenDeEquipos.Reiniciar:
                    return "Se reinician las que estén encendidas; a quien esté usando una, Windows le avisa 2 minutos antes.";
                default:
                    return "Se apagan las que estén encendidas; a quien esté usando una, Windows le avisa 2 minutos antes.";
            }
        }

        private static string Listo(OrdenDeEquipos orden, string nombre)
        {
            switch (orden)
            {
                case OrdenDeEquipos.Suspender:
                    return "Listo: los equipos libres de " + nombre + " se suspenden en el próximo minuto, y los que estén en uso al terminar "
                        + "la clase de quien los usa. Se despiertan con el botón de encendido.";
                case OrdenDeEquipos.Reiniciar:
                    return "Listo: los equipos encendidos de " + nombre + " se reinician en el próximo minuto. "
                        + "A quien esté usando uno, Windows le avisa y se reinicia 2 minutos después.";
                default:
                    return "Listo: los equipos encendidos de " + nombre + " se apagan en el próximo minuto. "
                        + "A quien esté usando uno, Windows le avisa y se apaga 2 minutos después.";
            }
        }

        private static string Explicacion(OrdenDeEquipos orden)
        {
            switch (orden)
            {
                case OrdenDeEquipos.Suspender:
                    return "Los equipos libres de ese laboratorio se suspenden en el próximo minuto. Los que alguien esté usando se suspenden "
                        + "al terminar su clase: se cierra su sesión, vuelven al inicio de sesión y se suspenden. Los que estén apagados no hacen "
                        + "nada, y los que se enciendan después tampoco. La orden vale hasta el final del día, y se despiertan con el botón de "
                        + "encendido. Solo los equipos con DigLab 1.4.3 o más nueva.";
                case OrdenDeEquipos.Reiniciar:
                    return "Los equipos encendidos de ese laboratorio se reinician en el próximo minuto. A quien esté usando uno, Windows "
                        + "le avisa y se reinicia 2 minutos después, para que guarde su trabajo. Los que estén apagados no hacen nada, y los que "
                        + "se enciendan después tampoco: la orden vale " + OrdenesEquiposDatos.MinutosParaApagar + " minutos. "
                        + "Solo los equipos del laboratorio con DigLab 1.4.2 o más nueva.";
                default:
                    return "Los equipos encendidos de ese laboratorio se apagan en el próximo minuto. A quien esté usando uno, Windows "
                        + "le avisa y se apaga 2 minutos después, para que guarde su trabajo. Los que estén apagados no hacen nada, y los que "
                        + "se enciendan después tampoco: la orden vale " + OrdenesEquiposDatos.MinutosParaApagar + " minutos. "
                        + "Solo los equipos del laboratorio con DigLab 1.3 o más nueva.";
            }
        }

        private DialogoApagarEquipos(List<KeyValuePair<int, string>> laboratorios, int idElegido, OrdenDeEquipos orden)
        {
            this.laboratorios = laboratorios;
            this.orden = orden;
            EstiloHorarios.PrepararDialogo(this, Titulo(orden), new Size(Ancho, 380));
            Controls.Add(EstiloAdmin.TituloDialogo(Boton(orden) + " los equipos", Ancho - 48));
            Controls.Add(new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = Color.FromArgb(80, 80, 80),
                Location = new Point(24, 56),
                Size = new Size(Ancho - 48, 116),
                Text = Explicacion(orden)
            });

            Controls.Add(EstiloHorarios.CrearEtiqueta("Laboratorio", new Point(24, 180)));
            cboLaboratorio = EstiloHorarios.CrearCombo(new Point(24, 204), Ancho - 48);
            cboLaboratorio.DropDownStyle = ComboBoxStyle.DropDownList;
            cboLaboratorio.Items.Add("Todos los laboratorios");
            int elegir = laboratorios.Count == 1 ? 1 : 0;
            for (int i = 0; i < laboratorios.Count; i++)
            {
                cboLaboratorio.Items.Add(laboratorios[i].Value);
                if (laboratorios[i].Key == idElegido)
                {
                    elegir = i + 1;
                }
            }

            cboLaboratorio.SelectedIndex = elegir;
            Controls.Add(cboLaboratorio);

            lblError = EstiloAdmin.LineaError(new Point(24, 244), Ancho - 48, 44);
            Controls.Add(lblError);
            EstiloAdmin.Peligroso(EstiloAdmin.BotonesDialogo(this, Boton(orden), Mandar));
            ActiveControl = cboLaboratorio;
        }

        private void Mandar()
        {
            string accion = Accion(orden);
            if (Permisos.Bloquear(this, accion)) return;
            int indice = cboLaboratorio.SelectedIndex;
            int? id = indice > 0 ? laboratorios[indice - 1].Key : (int?)null;
            string nombre = indice > 0 ? laboratorios[indice - 1].Value : "todos los laboratorios";
            if (!DialogoContrasenaAdmin.Confirmar(this, "¿" + Boton(orden) + " los equipos de " + nombre + "?", QueHace(orden), Boton(orden), accion))
            {
                return;
            }

            Cursor = Cursors.WaitCursor;
            try
            {
                OrdenesEquiposDatos.Mandar(orden, id, nombre);
            }
            catch (ErrorDeDatos ex)
            {
                Log.Aviso(accion + ": " + ex.Message);
                lblError.Text = ex.Message;
                return;
            }
            catch (Exception ex)
            {
                Log.Error(accion, ex);
                lblError.Text = AvisoDeFalloAdmin.Texto("No se pudo mandar la orden", ex);
                return;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            Mandado = nombre;
            DialogResult = DialogResult.OK;
        }
    }
}
