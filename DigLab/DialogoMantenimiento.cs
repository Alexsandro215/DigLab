using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using DigLab.conexion;
using DigLab.Infraestructura;
using MySql.Data.MySqlClient;
using DrawingFont = System.Drawing.Font;

namespace DigLab
{
    /// <summary>
    /// Laboratorios > Mantenimiento (doble clic en un laboratorio o el boton de arriba; pedido
    /// del 2026-11-16: "todo lo que tenga que ver con manipulacion de computadoras"). Las
    /// computadoras de un laboratorio con lo que dejo su vigilante en la base (db/30): si esta
    /// encendida, su version de DigLab, que esta haciendo, como va su actualizacion y la ultima
    /// orden que cumplio; se vuelve a leer sola cada 20 segundos. Con ◀ ▶ (o ← →) se pasa al
    /// laboratorio anterior o siguiente sin cerrarla. Para ese laboratorio: quitar o volver a
    /// poner el kiosco, "Actualizar ya" y apagar (con la contrasena). Para todos: publicar una
    /// version ("Version de DigLab..."), las memorias de emergencia y apagar todos. La persona
    /// responsable del laboratorio solo mira.
    /// </summary>
    internal sealed class DialogoMantenimiento : Form
    {
        // 1160 (antes 1100): caben "Suspender sus equipos..." y "Suspender todos..." (1.4.3).
        private const int Ancho = 1160;
        private const int AnchoRotulo = 190;
        private static readonly Color Gris = Color.FromArgb(90, 90, 90);
        private static readonly Color Verde = Color.FromArgb(0, 110, 60);
        private static readonly Color Naranja = Color.FromArgb(190, 85, 0);
        private static readonly Color FondoSinKiosco = Color.FromArgb(255, 240, 214);
        private static readonly Color FondoConKiosco = Color.FromArgb(232, 245, 236);
        private static readonly Color FondoAlTerminar = Color.FromArgb(243, 244, 246);

        private readonly List<LaboratorioInfo> laboratorios;
        private readonly bool soloConsulta = Permisos.SoloConsulta;
        private readonly ComboBox cboLaboratorio;
        private readonly DataGridView grid;
        private readonly Panel franjaKiosco;
        private readonly Label lblKiosco;
        private readonly Button btnKiosco;
        private readonly Label lblAlTerminar;
        private readonly Button btnAlTerminar;
        private readonly Label lblResumen;
        private readonly Label lblError;
        private readonly Button btnActualizarYa;
        private readonly Button btnApagar;
        private readonly Button btnReiniciar;
        private readonly Button btnSuspender;
        private readonly Timer releer;
        // El latido del punto de las conectadas: unas 20 veces por segundo, solo esa columna.
        private readonly Timer latido;
        private const int PeriodoLatido = 1400;
        private static readonly Color VerdePunto = Color.FromArgb(22, 163, 74);
        private static readonly Color GrisPunto = Color.FromArgb(175, 175, 175);
        private bool hayEncendidos;
        private readonly ToolTip ayuda = new ToolTip();
        private int idLaboratorio;
        private string nombreLaboratorio;
        private bool leyendo;
        private DrawingFont negrita;
        private KioscoDelLaboratorio kiosco;
        private Version vigente;

        /// <param name="laboratorios">Por los que pasan las flechas, en el orden de la lista de Laboratorios.</param>
        /// <param name="idElegido">Con el que se abre.</param>
        public static void Mostrar(IWin32Window dueno, List<LaboratorioInfo> laboratorios, int idElegido)
        {
            if (laboratorios == null || laboratorios.Count == 0)
            {
                return;
            }

            using (DialogoMantenimiento dialogo = new DialogoMantenimiento(laboratorios, idElegido))
            {
                dialogo.ShowDialog(dueno);
            }
        }

        private DialogoMantenimiento(List<LaboratorioInfo> laboratorios, int idElegido)
        {
            this.laboratorios = laboratorios;
            EstiloHorarios.PrepararDialogo(this, "Mantenimiento", new Size(Ancho, 708));
            Controls.Add(EstiloAdmin.TituloDialogo("Mantenimiento", 300));

            // El laboratorio, entre flechas, como en Horarios: ◀ el anterior, ▶ el siguiente,
            // y pulsando el nombre, la lista de todos.
            Label lblLaboratorio = EstiloHorarios.CrearEtiqueta("Laboratorio", new Point(Ancho - 24 - 420 - 100, 20));
            Controls.Add(lblLaboratorio);
            cboLaboratorio = EstiloHorarios.CrearCombo(new Point(Ancho - 24 - 420, 16), 420);
            cboLaboratorio.DropDownStyle = ComboBoxStyle.DropDownList;
            int elegir = 0;
            for (int i = 0; i < laboratorios.Count; i++)
            {
                cboLaboratorio.Items.Add(new OpcionCombo
                {
                    Id = laboratorios[i].Id,
                    Texto = laboratorios[i].Nombre + (laboratorios[i].Activo ? "" : " (deshabilitado)")
                });
                if (laboratorios[i].Id == idElegido)
                {
                    elegir = i;
                }
            }

            Controls.Add(cboLaboratorio);
            idLaboratorio = laboratorios[elegir].Id;
            nombreLaboratorio = laboratorios[elegir].Nombre;
            cboLaboratorio.SelectedIndex = elegir;
            cboLaboratorio.SelectedIndexChanged += (s, e) => CambiarDeLaboratorio();
            new FlechasDeLista(cboLaboratorio, "Laboratorio");

            Controls.Add(new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = Gris,
                Location = new Point(24, 56),
                Size = new Size(Ancho - 48, 40),
                Text = "Cada computadora del laboratorio deja aquí su estado cada minuto. «Encendido»: lo dejó hace menos de "
                    + (EquiposDatos.SegundosEncendido / 60) + " minutos. Solo aparecen las que ya tienen DigLab 1.3.5 o más nueva. "
                    + "Se actualiza sola cada 20 segundos (F5, ahora)."
            });

            franjaKiosco = new Panel { Location = new Point(24, 100), Size = new Size(Ancho - 48, 48), BackColor = FondoConKiosco };
            lblKiosco = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Font = new DrawingFont("Century Gothic", 10F, FontStyle.Bold),
                ForeColor = Verde,
                Location = new Point(14, 0),
                Size = new Size(franjaKiosco.Width - 14 - 250, 48),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Leyendo..."
            };
            franjaKiosco.Controls.Add(lblKiosco);
            btnKiosco = EstiloHorarios.CrearBoton("Quitar el kiosco...", new Point(franjaKiosco.Width - 240, 6), new Size(230, 36));
            btnKiosco.Visible = !soloConsulta;
            btnKiosco.Enabled = false;
            btnKiosco.Click += (s, e) => CambiarKiosco();
            franjaKiosco.Controls.Add(btnKiosco);
            Controls.Add(franjaKiosco);

            // Debajo, lo que hacen sus computadoras al terminar cada clase (pedido del
            // 2026-11-23: "que se suspendan solamente"): reiniciarse, lo de siempre, o suspenderse.
            Panel franjaAlTerminar = new Panel { Location = new Point(24, 154), Size = new Size(Ancho - 48, 40), BackColor = FondoAlTerminar };
            lblAlTerminar = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = EstiloAdmin.TextoOscuro,
                Location = new Point(14, 0),
                Size = new Size(franjaAlTerminar.Width - 14 - 300, 40),
                TextAlign = ContentAlignment.MiddleLeft
            };
            franjaAlTerminar.Controls.Add(lblAlTerminar);
            btnAlTerminar = EstiloHorarios.CrearBoton("Suspender en lugar de reiniciar...", new Point(franjaAlTerminar.Width - 290, 4), new Size(280, 32));
            btnAlTerminar.Visible = !soloConsulta;
            btnAlTerminar.Enabled = false;
            btnAlTerminar.Click += (s, e) => CambiarAlTerminar();
            franjaAlTerminar.Controls.Add(btnAlTerminar);
            Controls.Add(franjaAlTerminar);

            grid = EstiloHorarios.CrearGrid(new Point(24, 202), new Size(Ancho - 48, 256));
            grid.Columns.Add("equipo", "Equipo");
            grid.Columns.Add("visto", "Visto");
            grid.Columns.Add("version", "Versión");
            grid.Columns.Add("ahora", "Ahora");
            grid.Columns.Add("actualizacion", "Actualización");
            grid.Columns.Add("orden", "Última orden cumplida");
            // Al final (pedido del 2026-11-16): un punto verde que late si esta conectada, gris si no.
            grid.Columns.Add("estado", "Estado");
            EstiloHorarios.Pesos(grid, 100, 110, 80, 190, 290, 160, 130);
            grid.CellFormatting += Pintar;
            grid.CellPainting += PintarPunto;
            // Sin doble bufer, repintar la columna para el latido parpadea la lista entera.
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(grid, true, null);
            Controls.Add(grid);

            latido = new Timer { Interval = 50 };
            latido.Tick += (s, e) =>
            {
                if (hayEncendidos && grid.Visible && WindowState != FormWindowState.Minimized)
                {
                    grid.InvalidateColumn(grid.Columns["estado"].Index);
                }
            };

            lblResumen = new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 10F, FontStyle.Bold),
                ForeColor = EstiloAdmin.TextoOscuro,
                Location = new Point(24, 470),
                Size = new Size(Ancho - 48, 24)
            };
            Controls.Add(lblResumen);
            lblError = EstiloAdmin.LineaError(new Point(24, 496), Ancho - 48, 36);
            Controls.Add(lblError);

            // Abajo, en dos renglones: lo de este laboratorio y lo de todos; y, en el ultimo,
            // "Actualizar lista" y "Cerrar" (1.4.3: para que quepan los de suspender).
            int yEste = 540;
            int yTodos = 596;
            int yBotones = 652;
            Button btnCerrar = EstiloHorarios.CrearBoton("Cerrar", new Point(Ancho - 24 - 100, yBotones), new Size(100, 40));
            btnCerrar.DialogResult = DialogResult.Cancel;
            CancelButton = btnCerrar;
            Button btnLeer = EstiloHorarios.CrearBoton("Actualizar lista", new Point(btnCerrar.Left - 10 - 160, yBotones), new Size(160, 40));
            btnLeer.Click += (s, e) => Leer();
            ayuda.SetToolTip(btnLeer, "Volver a leer ahora lo que dejaron las computadoras (F5).");
            Controls.AddRange(new Control[] { btnLeer, btnCerrar });
            if (!soloConsulta)
            {
                Controls.Add(Rotulo("Este laboratorio", yEste));
                btnActualizarYa = EstiloHorarios.CrearBoton("Actualizar ya", new Point(24 + AnchoRotulo, yEste), new Size(160, 40));
                btnActualizarYa.Click += (s, e) => ActualizarYa();
                ayuda.SetToolTip(btnActualizarYa, "Que las computadoras libres de este laboratorio instalen ya la versión publicada, sin esperar sus 10 minutos.");
                btnApagar = EstiloAdmin.Peligroso(EstiloHorarios.CrearBoton("Apagar sus equipos...", new Point(btnActualizarYa.Right + 10, yEste), new Size(210, 40)));
                btnApagar.Click += (s, e) => MandarOrden(OrdenDeEquipos.Apagar);
                ayuda.SetToolTip(btnApagar, "Apagar las computadoras encendidas de este laboratorio; a quien esté usando una, Windows le avisa 2 minutos antes.");
                // Pedido del 2026-11-30 (DigLab 1.4.2): reiniciar, como apagar.
                btnReiniciar = EstiloAdmin.Peligroso(EstiloHorarios.CrearBoton("Reiniciar sus equipos...", new Point(btnApagar.Right + 10, yEste), new Size(220, 40)));
                btnReiniciar.Click += (s, e) => MandarOrden(OrdenDeEquipos.Reiniciar);
                ayuda.SetToolTip(btnReiniciar, "Reiniciar las computadoras encendidas de este laboratorio; a quien esté usando una, Windows le avisa 2 minutos antes.");
                // Pedido del 2026-12-01 (DigLab 1.4.3): suspender; a quien la usa no se le corta.
                btnSuspender = EstiloAdmin.Peligroso(EstiloHorarios.CrearBoton("Suspender sus equipos...", new Point(btnReiniciar.Right + 10, yEste), new Size(230, 40)));
                btnSuspender.Click += (s, e) => MandarOrden(OrdenDeEquipos.Suspender);
                ayuda.SetToolTip(btnSuspender, "Suspender las computadoras de este laboratorio: las libres en el próximo minuto, las que estén en uso al terminar su clase.");
                Controls.AddRange(new Control[] { btnActualizarYa, btnApagar, btnReiniciar, btnSuspender });
            }

            // Lo de toda la escuela, solo para la administracion general (db/31): un
            // administrador de un grupo no publica versiones ni apaga otros laboratorios.
            if (!soloConsulta && AlcanceDeSesion.EsMaster)
            {
                Controls.Add(Rotulo("Todos los laboratorios", yTodos));
                Button btnVersion = EstiloHorarios.CrearBoton("Versión de DigLab...", new Point(24 + AnchoRotulo, yTodos), new Size(180, 40));
                btnVersion.Click += (s, e) => { DialogoVersionesDigLab.Mostrar(this); Leer(); };
                ayuda.SetToolTip(btnVersion, "Publicar una versión nueva para que todas las computadoras se actualicen solas.");
                Button btnMemorias = EstiloHorarios.CrearBoton("Memorias de emergencia...", new Point(btnVersion.Right + 10, yTodos), new Size(220, 40));
                btnMemorias.Click += (s, e) => DialogoMemoriasEmergencia.Mostrar(this);
                ayuda.SetToolTip(btnMemorias, "Las memorias USB que abren cualquier computadora sin bitácora, con «Acceso de emergencia».");
                Button btnApagarTodos = EstiloAdmin.Peligroso(EstiloHorarios.CrearBoton("Apagar todos...", new Point(btnMemorias.Right + 10, yTodos), new Size(150, 40)));
                btnApagarTodos.Click += (s, e) => { DialogoApagarEquipos.Mostrar(this, 0); Leer(); };
                ayuda.SetToolTip(btnApagarTodos, "Apagar las computadoras encendidas de todos los laboratorios (o de uno que elijas).");
                Button btnReiniciarTodos = EstiloAdmin.Peligroso(EstiloHorarios.CrearBoton("Reiniciar todos...", new Point(btnApagarTodos.Right + 10, yTodos), new Size(160, 40)));
                btnReiniciarTodos.Click += (s, e) => { DialogoApagarEquipos.Mostrar(this, 0, OrdenDeEquipos.Reiniciar); Leer(); };
                ayuda.SetToolTip(btnReiniciarTodos, "Reiniciar las computadoras encendidas de todos los laboratorios (o de uno que elijas).");
                Button btnSuspenderTodos = EstiloAdmin.Peligroso(EstiloHorarios.CrearBoton("Suspender todos...", new Point(btnReiniciarTodos.Right + 10, yTodos), new Size(170, 40)));
                btnSuspenderTodos.Click += (s, e) => { DialogoApagarEquipos.Mostrar(this, 0, OrdenDeEquipos.Suspender); Leer(); };
                ayuda.SetToolTip(btnSuspenderTodos, "Suspender las computadoras de todos los laboratorios (o de uno que elijas): las libres ya, las que estén en uso al terminar su clase.");
                Controls.AddRange(new Control[] { btnVersion, btnMemorias, btnApagarTodos, btnReiniciarTodos, btnSuspenderTodos });
            }

            ClientSize = new Size(Ancho, ClientSize.Height + EstiloAdmin.AireBajoBotones);

            releer = new Timer { Interval = 20000 };
            releer.Tick += (s, e) => Leer();
            Shown += (s, e) => { Leer(); releer.Start(); latido.Start(); };
            FormClosed += (s, e) => { releer.Dispose(); latido.Dispose(); };
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F5)
                {
                    Leer();
                    e.Handled = true;
                }
            };
            ActiveControl = grid;
        }

        private static Label Rotulo(string texto, int y)
        {
            return new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9.5F, FontStyle.Bold),
                ForeColor = Gris,
                Location = new Point(24, y),
                Size = new Size(AnchoRotulo - 10, 40),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = texto
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ayuda.Dispose();
                if (negrita != null)
                {
                    negrita.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        /// <summary>Con las flechas o el menu: la lista se vacia y se lee la del otro laboratorio.</summary>
        private void CambiarDeLaboratorio()
        {
            int indice = cboLaboratorio.SelectedIndex;
            if (indice < 0 || indice >= laboratorios.Count || laboratorios[indice].Id == idLaboratorio)
            {
                return;
            }

            idLaboratorio = laboratorios[indice].Id;
            nombreLaboratorio = laboratorios[indice].Nombre;
            kiosco = null;
            grid.Rows.Clear();
            ListaDigLab.PonerTextoVacio(grid, "Leyendo...");
            franjaKiosco.BackColor = FondoConKiosco;
            lblKiosco.ForeColor = Gris;
            lblKiosco.Text = "Leyendo...";
            btnKiosco.Enabled = false;
            lblAlTerminar.Text = "";
            btnAlTerminar.Enabled = false;
            lblResumen.Text = "";
            lblError.Text = "";
            Leer();
        }

        /// <summary>
        /// En segundo plano: los equipos, el kiosco y la version vigente, sin congelar la ventana.
        /// Si mientras tanto se paso a otro laboratorio, lo leido se tira y se lee el nuevo.
        /// </summary>
        private void Leer()
        {
            if (leyendo || IsDisposed)
            {
                return;
            }

            leyendo = true;
            int lab = idLaboratorio;
            Task.Run(() =>
            {
                List<EquipoEstado> equipos = EquiposDatos.DelLaboratorio(lab);
                KioscoDelLaboratorio estado = EquiposDatos.KioscoDe(lab);
                VersionPublicada ultima;
                using (MySqlConnection conexion = new Conexion().GetConexion())
                {
                    ultima = ActualizacionesDatos.UltimaVigente(conexion);
                }

                return Tuple.Create(equipos, estado, ultima == null ? null : ultima.Numero);
            }).ContinueWith(tarea =>
            {
                leyendo = false;
                if (IsDisposed)
                {
                    return;
                }

                if (lab != idLaboratorio)
                {
                    Leer();
                    return;
                }

                if (tarea.IsFaulted)
                {
                    Exception ex = tarea.Exception.GetBaseException();
                    if (ex is ErrorDeDatos)
                    {
                        lblError.Text = ex.Message;
                    }
                    else
                    {
                        Log.Error("Leer los equipos del laboratorio " + lab, ex);
                        lblError.Text = AvisoDeFalloAdmin.Texto("No se pudieron leer los equipos", ex);
                    }

                    return;
                }

                lblError.Text = "";
                kiosco = tarea.Result.Item2;
                vigente = tarea.Result.Item3;
                Poner(tarea.Result.Item1);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void Poner(List<EquipoEstado> equipos)
        {
            // La franja del kiosco.
            if (kiosco.SinKiosco)
            {
                franjaKiosco.BackColor = FondoSinKiosco;
                lblKiosco.ForeColor = Naranja;
                lblKiosco.Text = "Kiosco QUITADO" + (kiosco.CambiadoEn.HasValue ? " desde el " + kiosco.CambiadoEn.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : "")
                    + (kiosco.CambiadoPor.Length > 0 ? " (" + kiosco.CambiadoPor + ")" : "") + ": sus computadoras abren el escritorio sin bitácora.";
                btnKiosco.Text = "Volver a poner el kiosco...";
            }
            else
            {
                franjaKiosco.BackColor = FondoConKiosco;
                lblKiosco.ForeColor = Verde;
                lblKiosco.Text = "Kiosco activo: para usar una computadora se registra la bitácora.";
                btnKiosco.Text = "Quitar el kiosco...";
            }

            btnKiosco.Enabled = true;

            // Lo que hacen al terminar cada clase.
            if (kiosco.SuspenderAlTerminar == null)
            {
                lblAlTerminar.Text = "Al terminar cada clase, sus computadoras se reinician. Para poder suspenderlas, falta aplicar otra vez db/30 en la base.";
                btnAlTerminar.Enabled = false;
            }
            else if (kiosco.SuspenderAlTerminar.Value)
            {
                lblAlTerminar.Text = "Al terminar cada clase se cierra la sesión del estudiante y la computadora se SUSPENDE.";
                btnAlTerminar.Text = "Reiniciar en lugar de suspender...";
                btnAlTerminar.Enabled = true;
            }
            else
            {
                lblAlTerminar.Text = "Al terminar cada clase, sus computadoras se REINICIAN y Deep Freeze las deja limpias.";
                btnAlTerminar.Text = "Suspender en lugar de reiniciar...";
                btnAlTerminar.Enabled = true;
            }

            ayuda.SetToolTip(lblAlTerminar, lblAlTerminar.Text);

            // La lista, conservando el elegido.
            string elegido = grid.CurrentRow == null ? null : (grid.CurrentRow.Tag as EquipoEstado)?.NombreWindows;
            int arriba = grid.FirstDisplayedScrollingRowIndex;
            grid.Rows.Clear();
            foreach (EquipoEstado equipo in equipos)
            {
                int fila = grid.Rows.Add(equipo.Nombre, Visto(equipo),
                    ActualizacionesDatos.Mostrar(equipo.Numero), equipo.Encendido ? EquiposDatos.TextoEstado(equipo) : "—",
                    string.IsNullOrWhiteSpace(equipo.Actualizacion) ? "—" : equipo.Actualizacion, Orden(equipo),
                    TextoEncendido(equipo));
                grid.Rows[fila].Tag = equipo;
                grid.Rows[fila].Cells["estado"].ToolTipText = equipo.Encendido
                    ? "Conectada: dejó su estado " + Visto(equipo) + "."
                    : equipo.Estado == EquiposDatos.Suspendido ? "Suspendida (se despierta con el botón de encendido): se suspendió " + Visto(equipo) + "."
                    : "Apagada o sin red: su último estado fue " + Visto(equipo) + ".";
                grid.Rows[fila].Cells["equipo"].ToolTipText = "Nombre de Windows: " + equipo.NombreWindows
                    + (equipo.EncendidoDesde.HasValue ? Environment.NewLine + "Encendido desde el " + equipo.EncendidoDesde.Value.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture) : "");
                grid.Rows[fila].Cells["actualizacion"].ToolTipText = equipo.Actualizacion;
                if (equipo.NombreWindows == elegido)
                {
                    grid.CurrentCell = grid.Rows[fila].Cells[0];
                }
            }

            if (arriba >= 0 && arriba < grid.Rows.Count)
            {
                grid.FirstDisplayedScrollingRowIndex = arriba;
            }

            ListaDigLab.PonerTextoVacio(grid, equipos.Count == 0
                ? "Todavía ninguna computadora de este laboratorio ha dejado su estado: aparecen cuando tienen DigLab 1.3.5 o más nueva y están encendidas."
                : null);

            int encendidos = equipos.Count(e => e.Encendido);
            hayEncendidos = encendidos > 0;
            List<string> porVersion = equipos.GroupBy(e => e.Numero).OrderByDescending(g => g.Key)
                .Select(g => g.Count() + " con la " + ActualizacionesDatos.Mostrar(g.Key) + (vigente != null && g.Key == vigente ? " (la vigente)" : "")).ToList();
            lblResumen.Text = equipos.Count == 0 ? "" :
                equipos.Count + (equipos.Count == 1 ? " equipo: " : " equipos: ") + encendidos + (encendidos == 1 ? " encendido" : " encendidos")
                + (equipos.Count - encendidos > 0 ? ", " + (equipos.Count - encendidos) + (equipos.Count - encendidos == 1 ? " apagado" : " apagados") : "")
                + "; " + string.Join(", ", porVersion) + ". Leído a las " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + ".";
        }

        /// <summary>"hace 40 s", "hace 5 min", "hace 2 h" o "13/11 15:42".</summary>
        private static string Visto(EquipoEstado equipo)
        {
            int s = equipo.SegundosSinVerlo;
            if (s < 0)
            {
                s = 0;
            }

            return s < 90 ? "hace " + s + " s"
                : s < 3600 ? "hace " + (s / 60) + " min"
                : s < 6 * 3600 ? "hace " + (s / 3600) + " h"
                : equipo.VistoEn.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>La columna Estado: "Encendido", o sin noticias suyas, "Suspendido" (lo ultimo que dijo, 1.4.3) o "Apagado".</summary>
        private static string TextoEncendido(EquipoEstado equipo)
        {
            return equipo.Encendido ? "Encendido" : equipo.Estado == EquiposDatos.Suspendido ? "Suspendido" : "Apagado";
        }

        private static string Orden(EquipoEstado equipo)
        {
            if (!equipo.OrdenCumplida.HasValue)
            {
                return "—";
            }

            string que = equipo.OrdenTipo == OrdenesEquiposDatos.OrdenApagar ? "Apagar"
                : equipo.OrdenTipo == OrdenesEquiposDatos.OrdenReiniciar ? "Reiniciar"
                : equipo.OrdenTipo == OrdenesEquiposDatos.OrdenSuspender ? "Suspender"
                : equipo.OrdenTipo == ActualizacionesDatos.OrdenActualizar ? "Actualizar ya" : "Orden " + equipo.OrdenCumplida.Value;
            return que + (equipo.OrdenCumplidaEn.HasValue ? ", a las " + equipo.OrdenCumplidaEn.Value.ToString("HH:mm", CultureInfo.InvariantCulture)
                + (equipo.OrdenCumplidaEn.Value.Date != DateTime.Today ? " del " + equipo.OrdenCumplidaEn.Value.ToString("dd/MM", CultureInfo.InvariantCulture) : "") : "");
        }

        private void Pintar(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }

            EquipoEstado equipo = grid.Rows[e.RowIndex].Tag as EquipoEstado;
            if (equipo == null)
            {
                return;
            }

            string columna = grid.Columns[e.ColumnIndex].Name;
            if (!equipo.Encendido)
            {
                e.CellStyle.ForeColor = Color.FromArgb(140, 140, 140);
                return;
            }

            if (columna == "version" && vigente != null)
            {
                e.CellStyle.ForeColor = equipo.Numero < vigente ? Naranja : Verde;
            }
            else if (columna == "ahora" && (equipo.Estado == EquiposDatos.SinKiosco || equipo.Estado == EquiposDatos.Emergencia))
            {
                e.CellStyle.ForeColor = Naranja;
            }
            else if (columna == "actualizacion" && equipo.Actualizacion != null
                && (equipo.Actualizacion.StartsWith("No se pudo", StringComparison.Ordinal) || equipo.Actualizacion.StartsWith("La instalación", StringComparison.Ordinal)))
            {
                e.CellStyle.ForeColor = Naranja;
            }
        }

        /// <summary>
        /// La columna Estado: un punto y "Encendido" o "Apagado". Conectada, el punto es verde y
        /// late (un halo que crece y se desvanece cada 1.4 s); apagada, gris y quieto.
        /// </summary>
        private void PintarPunto(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != "estado")
            {
                return;
            }

            EquipoEstado equipo = grid.Rows[e.RowIndex].Tag as EquipoEstado;
            if (equipo == null)
            {
                return;
            }

            bool elegida = (e.State & DataGridViewElementStates.Selected) != 0;
            e.PaintBackground(e.CellBounds, elegida);
            Graphics g = e.Graphics;
            SmoothingMode antes = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            const float Radio = 5f;
            float cx = e.CellBounds.Left + 8 + 12;
            float cy = e.CellBounds.Top + e.CellBounds.Height / 2f;
            if (equipo.Encendido)
            {
                float fase = (Environment.TickCount & int.MaxValue) % PeriodoLatido / (float)PeriodoLatido;
                float halo = Radio + 7f * fase;
                using (SolidBrush pincel = new SolidBrush(Color.FromArgb((int)(120 * (1 - fase)), VerdePunto)))
                {
                    g.FillEllipse(pincel, cx - halo, cy - halo, 2 * halo, 2 * halo);
                }
            }

            using (SolidBrush pincel = new SolidBrush(equipo.Encendido ? VerdePunto : GrisPunto))
            {
                g.FillEllipse(pincel, cx - Radio, cy - Radio, 2 * Radio, 2 * Radio);
            }

            g.SmoothingMode = antes;
            if (negrita == null)
            {
                negrita = new DrawingFont(grid.Font, FontStyle.Bold);
            }

            int x = (int)(cx + Radio + 10);
            Rectangle texto = new Rectangle(x, e.CellBounds.Top, Math.Max(0, e.CellBounds.Right - x - 4), e.CellBounds.Height);
            TextRenderer.DrawText(g, TextoEncendido(equipo), equipo.Encendido ? negrita : grid.Font, texto,
                equipo.Encendido ? Verde : Color.FromArgb(140, 140, 140),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.Handled = true;
        }

        private void CambiarKiosco()
        {
            if (kiosco == null)
            {
                return;
            }

            bool quitar = !kiosco.SinKiosco;
            string accion = quitar ? "Quitar el kiosco de un laboratorio" : "Volver a poner el kiosco en un laboratorio";
            if (Permisos.Bloquear(this, accion)) return;
            if (!DialogoContrasenaAdmin.Confirmar(this,
                quitar ? "¿Quitar el kiosco en «" + nombreLaboratorio + "»?" : "¿Volver a poner el kiosco en «" + nombreLaboratorio + "»?",
                quitar
                    ? "Sus computadoras libres abren el escritorio de Windows en el próximo minuto, sin bitácora; quien ya registró la suya sigue igual. "
                      + "Al encender, abren el escritorio directamente. Hasta que lo vuelvas a poner, no se registran bitácoras ni asistencias en este laboratorio."
                    : "Las computadoras que tienen el escritorio abierto sin bitácora se reinician (con 2 minutos de aviso) y vuelven al inicio de sesión; "
                      + "quien registró su bitácora sigue hasta el fin de su clase.",
                quitar ? "Quitar el kiosco" : "Poner el kiosco", accion))
            {
                return;
            }

            Cursor = Cursors.WaitCursor;
            try
            {
                EquiposDatos.CambiarKiosco(idLaboratorio, nombreLaboratorio, quitar);
            }
            catch (Exception ex)
            {
                Fallo(accion, ex);
                return;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            Leer();
        }

        /// <summary>Al terminar cada clase: suspender (cerrando la sesion del estudiante) o reiniciar, para este laboratorio.</summary>
        private void CambiarAlTerminar()
        {
            if (kiosco == null || kiosco.SuspenderAlTerminar == null)
            {
                return;
            }

            bool suspender = !kiosco.SuspenderAlTerminar.Value;
            const string Accion = "Cambiar lo que hacen los equipos al terminar la clase";
            if (Permisos.Bloquear(this, Accion)) return;
            if (!DialogoContrasenaAdmin.Confirmar(this,
                suspender
                    ? "¿Suspender las computadoras de «" + nombreLaboratorio + "» al terminar cada clase?"
                    : "¿Volver a reiniciar las computadoras de «" + nombreLaboratorio + "» al terminar cada clase?",
                suspender
                    ? "Al terminar cada clase se cierra la sesión del estudiante (sus programas se cierran sin preguntar) y la computadora se suspende; "
                      + "se despierta con el botón de encendido. Ojo: con Deep Freeze, lo que el estudiante guardó en la computadora se queda ahí "
                      + "hasta que se reinicie. Las computadoras lo toman en el próximo minuto."
                    : "Al terminar cada clase, sus computadoras se reinician y Deep Freeze las deja limpias, como siempre. "
                      + "Las computadoras lo toman en el próximo minuto.",
                suspender ? "Suspender" : "Reiniciar", Accion))
            {
                return;
            }

            Cursor = Cursors.WaitCursor;
            try
            {
                EquiposDatos.CambiarAlTerminar(idLaboratorio, nombreLaboratorio, suspender);
            }
            catch (Exception ex)
            {
                Fallo(Accion, ex);
                return;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            Leer();
        }

        private void ActualizarYa()
        {
            const string Accion = "Mandar a los equipos actualizar DigLab";
            if (Permisos.Bloquear(this, Accion)) return;
            if (!DialogoContrasenaAdmin.Confirmar(this, "¿Actualizar ya las computadoras de «" + nombreLaboratorio + "»?",
                "Las libres instalan la versión publicada en el próximo minuto y se reinician; las que estén en uso, al quedar libres.",
                "Mandar", Accion))
            {
                return;
            }

            Cursor = Cursors.WaitCursor;
            try
            {
                ActualizacionesDatos.MandarActualizarYa(idLaboratorio, nombreLaboratorio);
            }
            catch (Exception ex)
            {
                Fallo(Accion, ex);
                return;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            lblError.Text = "";
            Leer();
        }

        /// <summary>"Apagar/Reiniciar/Suspender sus equipos...": la orden para este laboratorio, con la contrasena.</summary>
        private void MandarOrden(OrdenDeEquipos orden)
        {
            string accion = DialogoApagarEquipos.Accion(orden);
            if (Permisos.Bloquear(this, accion)) return;
            if (!DialogoContrasenaAdmin.Confirmar(this, "¿" + DialogoApagarEquipos.Boton(orden) + " las computadoras de «" + nombreLaboratorio + "»?",
                DialogoApagarEquipos.QueHace(orden), DialogoApagarEquipos.Boton(orden), accion))
            {
                return;
            }

            Cursor = Cursors.WaitCursor;
            try
            {
                OrdenesEquiposDatos.Mandar(orden, idLaboratorio, nombreLaboratorio);
            }
            catch (Exception ex)
            {
                Fallo(accion, ex);
                return;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            Leer();
        }

        private void Fallo(string contexto, Exception ex)
        {
            if (ex is ErrorDeDatos)
            {
                Log.Aviso(contexto + ": " + ex.Message);
                lblError.Text = ex.Message;
                return;
            }

            Log.Error(contexto, ex);
            lblError.Text = AvisoDeFalloAdmin.Texto("No se pudo", ex);
        }
    }
}
