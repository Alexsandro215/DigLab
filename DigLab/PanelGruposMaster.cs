using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using DigLab.conexion;
using DrawingFont = System.Drawing.Font;
using Timer = System.Windows.Forms.Timer;

namespace DigLab
{
    /// <summary>
    /// El color de cada grupo de laboratorios (2026-11-23: "distinguir interfaces"): su columna en
    /// el panel del master y, al entrar, la franja y las tarjetas de sus secciones. Ninguno es
    /// el verde de la administracion general, para que se note donde se esta. Sin grupo, gris.
    /// </summary>
    internal static class ColoresDeGrupo
    {
        private static readonly Color[] Paleta =
        {
            Color.FromArgb(21, 101, 192),   // azul
            Color.FromArgb(106, 27, 154),   // morado
            Color.FromArgb(173, 20, 87),    // vino
            Color.FromArgb(0, 121, 107),    // azul verdoso
            Color.FromArgb(191, 87, 0),     // ambar
            Color.FromArgb(48, 63, 159),    // indigo
            Color.FromArgb(69, 90, 100)     // pizarra
        };

        public static readonly Color SinGrupo = Color.FromArgb(105, 105, 105);

        /// <summary>El de ese grupo (siempre el mismo para el mismo grupo), o gris sin grupo.</summary>
        public static Color De(int? idGrupo)
        {
            return idGrupo.HasValue ? Paleta[(Math.Abs(idGrupo.Value) + Paleta.Length - 1) % Paleta.Length] : SinGrupo;
        }

        /// <summary>El mismo, mas oscuro: al pasar el raton por un boton de ese color.</summary>
        public static Color Oscuro(Color color, float cuanto = 0.18f)
        {
            return Color.FromArgb((int)(color.R * (1 - cuanto)), (int)(color.G * (1 - cuanto)), (int)(color.B * (1 - cuanto)));
        }

        /// <summary>Un boton relleno de ese color con letra blanca (como EstiloAdmin.ComoPrincipal, pero del grupo).</summary>
        public static Button Relleno(Button boton, Color color)
        {
            BotonesApagados.PonerColores(boton, color, color);
            boton.ForeColor = Color.White;
            boton.FlatAppearance.MouseOverBackColor = Oscuro(color);
            boton.FlatAppearance.MouseDownBackColor = Oscuro(color, 0.3f);
            return boton;
        }

        /// <summary>El mismo, casi blanco: para fondos.</summary>
        public static Color Claro(Color color, float blanco = 0.9f)
        {
            return Color.FromArgb((int)(color.R + (255 - color.R) * blanco), (int)(color.G + (255 - color.G) * blanco), (int)(color.B + (255 - color.B) * blanco));
        }
    }

    /// <summary>Lo de un grupo de laboratorios para el panel del master (o los laboratorios sin grupo, con Id null).</summary>
    internal sealed class ResumenDeGrupo
    {
        public int? Id;
        public string Nombre;
        /// <summary>
        /// Los que se ven en el panel: solo los habilitados (pedido del 2026-11-30, DigLab 1.4.2: que los
        /// deshabilitados no aparezcan). Las cifras y la lista salen de aqui.
        /// </summary>
        public List<LaboratorioDeGrupo> Laboratorios = new List<LaboratorioDeGrupo>();
        /// <summary>
        /// Todos los del grupo, tambien los deshabilitados: los que maneja el master al «Entrar al grupo»
        /// (en Laboratorios los puede volver a habilitar).
        /// </summary>
        public List<LaboratorioDeGrupo> Todos = new List<LaboratorioDeGrupo>();
        public List<string> Administradores = new List<string>();
        public List<string> Responsables = new List<string>();
        /// <summary>Clases que se estan dando ahora en sus laboratorios.</summary>
        public int ClasesAhora;
        /// <summary>Por laboratorio, la clase que se esta dando ahora, si hay.</summary>
        public Dictionary<int, SesionAgenda> ClasePorLaboratorio = new Dictionary<int, SesionAgenda>();
        /// <summary>Por laboratorio, la siguiente clase de hoy, si hay ("Libre hasta las 21:00").</summary>
        public Dictionary<int, SesionAgenda> SiguientePorLaboratorio = new Dictionary<int, SesionAgenda>();
        public int Alertas;
        /// <summary>Computadoras que dejan su estado (db/30, DigLab 1.3.5 o mas nueva); null sin db/30.</summary>
        public int? Computadoras;
        /// <summary>De esas, las que dejaron su estado hace menos de 3 minutos.</summary>
        public int EnLinea;
        public Dictionary<int, ResumenDeEquipos> EquiposPorLaboratorio = new Dictionary<int, ResumenDeEquipos>();
        /// <summary>Bitacoras registradas desde que empezo el ciclo de sus clases; null si aun no se leyo.</summary>
        public int? Bitacoras;
        /// <summary>El ciclo de sus clases vigentes (la primera y la ultima fecha); null sin clases vigentes.</summary>
        public DateTime? CicloDesde;
        public DateTime? CicloHasta;
        /// <summary>Docentes con clases vigentes en sus laboratorios y, de ellos, los enlazados con el SIIA; null si aun no se leyo.</summary>
        public int? Docentes;
        public int DocentesEnlazados;

        public bool SinGrupo
        {
            get { return !Id.HasValue; }
        }
    }

    /// <summary>
    /// El panel del master (pedido del 2026-11-23): en lugar de la cuadricula «Los laboratorios
    /// ahora», una columna por grupo que lo resume todo: sus administradores encargados, sus
    /// laboratorios y computadoras, cuantas estan en linea (con el punto que late, como en
    /// Mantenimiento), las bitacoras del ciclo y sus docentes enlazados con el SIIA, y «Entrar al
    /// grupo», que abre lo mismo que ven sus administradores. Dentro de un grupo, sin cuadricula:
    /// sus laboratorios en una lista y quien lo administra.
    /// </summary>
    internal sealed class PanelGruposMaster : Panel
    {
        private const int AnchoTarjeta = 400;
        // Laboratorios que se listan en cada columna, como mucho (con mas: "y N mas").
        private const int MaximoRenglones = 8;
        private const int PeriodoLatido = 1400;
        private static readonly CultureInfo Mexico = CultureInfo.GetCultureInfo("es-MX");

        private readonly FlowLayoutPanel tarjetas;
        private readonly Panel vistaGrupo;
        private readonly Label lblCuentas;
        private readonly DataGridView grid;
        // Una sola letra en negrita para la hora de la clase: CellFormatting corre en cada repintado.
        private DrawingFont negritaHorario;
        private readonly Label lblAviso;
        // El latido del punto "en linea": solo esa zona de las tarjetas con alguna en linea.
        private readonly Timer latido;
        private string firma;

        /// <summary>«Entrar al grupo» en una tarjeta.</summary>
        public event Action<ResumenDeGrupo> EntrarPedido;

        public PanelGruposMaster()
        {
            BackColor = Color.White;
            DoubleBuffered = true;
            lblAviso = new Label
            {
                Dock = DockStyle.Top,
                Height = 0,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = Estilo.Naranja
            };

            tarjetas = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                Padding = new Padding(0, 6, 0, 6),
                BackColor = Color.White
            };

            vistaGrupo = new Panel { Dock = DockStyle.Fill, Visible = false, BackColor = Color.White };
            lblCuentas = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Top,
                Height = 52,
                Font = new DrawingFont("Century Gothic", 10.5F),
                ForeColor = EstiloAdmin.TextoOscuro,
                Padding = new Padding(0, 6, 0, 0)
            };
            grid = EstiloHorarios.CrearGrid(new Point(0, 0), new Size(800, 300));
            grid.Dock = DockStyle.Fill;
            grid.Columns.Add("laboratorio", "Laboratorio");
            grid.Columns.Add("horario", "Ahora");
            grid.Columns.Add("docente", "Docente");
            grid.Columns.Add("materia", "Materia");
            grid.Columns.Add("grupo", "Grupo");
            grid.Columns.Add("equipos", "En línea");
            EstiloHorarios.Pesos(grid, 230, 190, 260, 300, 100, 110);
            // Con clase, en negro y el horario en negrita; libre, en gris.
            grid.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || !(grid.Rows[e.RowIndex].Tag is bool))
                {
                    return;
                }

                bool conClase = (bool)grid.Rows[e.RowIndex].Tag;
                if (!conClase && grid.Columns[e.ColumnIndex].Name != "laboratorio" && grid.Columns[e.ColumnIndex].Name != "equipos")
                {
                    e.CellStyle.ForeColor = Estilo.Gris;
                }
                else if (conClase && grid.Columns[e.ColumnIndex].Name == "horario")
                {
                    e.CellStyle.Font = negritaHorario ?? (negritaHorario = new DrawingFont(grid.Font, FontStyle.Bold));
                }
            };
            vistaGrupo.Controls.Add(grid);
            vistaGrupo.Controls.Add(lblCuentas);

            Controls.Add(tarjetas);
            Controls.Add(vistaGrupo);
            Controls.Add(lblAviso);
            // Hasta la primera lectura (unos segundos con la base remota): que se note que carga.
            tarjetas.Controls.Add(new Label
            {
                AutoSize = false,
                Size = new Size(700, 60),
                Font = new DrawingFont("Century Gothic", 11F),
                ForeColor = Estilo.Gris,
                Text = "Cargando los grupos…"
            });

            latido = new Timer { Interval = 50 };
            latido.Tick += (s, e) =>
            {
                if (!tarjetas.Visible || FindForm() == null || FindForm().WindowState == FormWindowState.Minimized)
                {
                    return;
                }

                foreach (TarjetaGrupo tarjeta in tarjetas.Controls.OfType<TarjetaGrupo>().Where(t => t.Late))
                {
                    tarjeta.Invalidate(tarjeta.ZonaPunto);
                }
            };
            latido.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                latido.Dispose();
                negritaHorario?.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>Una linea arriba (sin conexion, por ejemplo); vacia, se quita.</summary>
        public void Avisar(string texto)
        {
            lblAviso.Text = texto ?? "";
            lblAviso.Height = string.IsNullOrEmpty(texto) ? 0 : 24;
        }

        /// <summary>El panel del master: una columna por grupo, y la de los laboratorios sin grupo si hay.</summary>
        public void MostrarGrupos(List<ResumenDeGrupo> grupos)
        {
            // Cada 30 s llega lo mismo casi siempre: sin cambios no se rehacen (ni parpadean).
            string nueva = string.Join("|", grupos.Select(g => g.Id + ";" + g.Nombre + ";" + string.Join(",", g.Laboratorios.Select(l => l.Nombre))
                + ";" + string.Join(",", g.ClasePorLaboratorio.Select(c => c.Key + "=" + c.Value.Profesor + c.Value.Inicio))
                + ";" + string.Join(",", g.SiguientePorLaboratorio.Select(c => c.Key + "=" + c.Value.Inicio))
                + ";" + string.Join(",", g.Administradores) + ";" + g.ClasesAhora + ";" + g.Alertas + ";" + g.EnLinea + ";" + g.Computadoras
                + ";" + g.Bitacoras + ";" + g.Docentes + ";" + g.DocentesEnlazados + ";" + g.CicloDesde + ";" + g.CicloHasta));
            if (tarjetas.Visible && nueva == firma)
            {
                return;
            }

            firma = nueva;
            vistaGrupo.Visible = false;
            tarjetas.Visible = true;
            tarjetas.SuspendLayout();
            foreach (Control viejo in tarjetas.Controls.Cast<Control>().ToList())
            {
                viejo.Dispose();
            }

            tarjetas.Controls.Clear();
            // Todas del mismo alto, el de la que lista mas laboratorios: quedan parejas.
            int renglones = grupos.Count == 0 ? 0 : Math.Min(MaximoRenglones, grupos.Max(g => g.Laboratorios.Count));
            int alto = TarjetaGrupo.AltoPara(renglones);
            foreach (ResumenDeGrupo grupo in grupos)
            {
                TarjetaGrupo tarjeta = new TarjetaGrupo(grupo, renglones)
                {
                    Size = new Size(AnchoTarjeta, alto),
                    Margin = new Padding(0, 0, 16, 16)
                };
                Rectangle sitio = TarjetaGrupo.SitioDelBoton(tarjeta.Size);
                Button entrar = ColoresDeGrupo.Relleno(EstiloHorarios.CrearBoton(grupo.SinGrupo ? "Entrar" : "Entrar al grupo",
                    sitio.Location, sitio.Size), ColoresDeGrupo.De(grupo.Id));
                // Con las esquinas redondeadas, como la tarjeta.
                using (GraphicsPath forma = TarjetaGrupo.Redondeado(new Rectangle(Point.Empty, sitio.Size), 10))
                {
                    entrar.Region = new Region(forma);
                }

                entrar.Click += (s, e) => EntrarPedido?.Invoke(grupo);
                tarjeta.Controls.Add(entrar);
                tarjeta.DoubleClick += (s, e) => EntrarPedido?.Invoke(grupo);
                tarjetas.Controls.Add(tarjeta);
            }

            if (grupos.Count == 0)
            {
                tarjetas.Controls.Add(new Label
                {
                    AutoSize = false,
                    Size = new Size(700, 60),
                    Font = new DrawingFont("Century Gothic", 11F),
                    ForeColor = Estilo.Gris,
                    Text = "Todavía no hay grupos: créalos en «Grupos y administradores»."
                });
            }

            tarjetas.ResumeLayout();
        }

        /// <summary>Dentro de un grupo: sus laboratorios en una lista (sin cuadricula) y quien lo administra.</summary>
        public void MostrarGrupo(ResumenDeGrupo grupo)
        {
            tarjetas.Visible = false;
            vistaGrupo.Visible = true;
            if (grupo == null)
            {
                lblCuentas.Text = "";
                grid.Rows.Clear();
                return;
            }

            lblCuentas.Text = grupo.SinGrupo
                ? "Estos laboratorios no están en ningún grupo: solo los ve la administración general."
                : "Administradores encargados: " + Lista(grupo.Administradores, "nadie todavía") + ".\nPersonas responsables (solo ven): "
                  + Lista(grupo.Responsables, "ninguna") + ".";

            string elegido = grid.CurrentRow == null ? null : grid.CurrentRow.Cells[0].Value as string;
            grid.Rows.Clear();
            foreach (LaboratorioDeGrupo laboratorio in grupo.Laboratorios)
            {
                SesionAgenda clase;
                SesionAgenda siguiente;
                bool conClase = grupo.ClasePorLaboratorio.TryGetValue(laboratorio.Id, out clase);
                grupo.SiguientePorLaboratorio.TryGetValue(laboratorio.Id, out siguiente);
                string horario = !laboratorio.Activo ? "Deshabilitado"
                    : conClase ? HorariosDatos.Hora(clase.Inicio) + " a " + HorariosDatos.Hora(clase.Fin)
                    : siguiente != null ? "Libre hasta las " + HorariosDatos.Hora(siguiente.Inicio)
                    : "Libre el resto del día";
                string docente = conClase ? Texto(clase.Profesor) : siguiente != null ? "Sigue: " + Texto(siguiente.Profesor) : "—";
                string materia = conClase ? Texto(clase.Materia) : siguiente != null ? Texto(siguiente.Materia) : "—";
                string grupoDeLaClase = conClase ? Texto(clase.Grupo) : siguiente != null ? Texto(siguiente.Grupo) : "—";

                ResumenDeEquipos equipos;
                string enLinea = grupo.EquiposPorLaboratorio.TryGetValue(laboratorio.Id, out equipos) && equipos.Total > 0
                    ? equipos.Encendidos + " de " + equipos.Total
                    : "—";
                int fila = grid.Rows.Add(laboratorio.Nombre, horario, docente, materia, grupoDeLaClase, enLinea);
                grid.Rows[fila].Tag = conClase;
                if (laboratorio.Nombre == elegido)
                {
                    grid.CurrentCell = grid.Rows[fila].Cells[0];
                }
            }

            if (grid.Rows.Count == 0)
            {
                ListaDigLab.PonerTextoVacio(grid, "Este grupo todavía no tiene laboratorios: márcalos en «Grupos y administradores».");
            }
        }

        private static string Texto(string texto)
        {
            return string.IsNullOrWhiteSpace(texto) ? "—" : texto.Trim();
        }

        private static string Lista(IList<string> nombres, string sinNada)
        {
            return nombres.Count == 0 ? sinNada : string.Join(", ", nombres);
        }

        /// <summary>
        /// Arma las columnas: un resumen por grupo y, si hay laboratorios sin grupo, uno con ellos al
        /// final. Clases de ahora de la agenda del dia; alertas, por laboratorio; bitacoras, ciclo y
        /// docentes, de los indicadores (que se leen cada pocos minutos).
        /// </summary>
        public static List<ResumenDeGrupo> Armar(MapaDeGrupos mapa, PanoramaLaboratorios panorama, Dictionary<int, ResumenDeEquipos> equipos,
            Dictionary<int, IndicadoresDeLaboratorio> indicadores, ResultadoAlertas alertas, DateTime ahora)
        {
            List<ResumenDeGrupo> resumenes = new List<ResumenDeGrupo>();
            if (mapa == null)
            {
                return resumenes;
            }

            Dictionary<int, SesionAgenda> claseDeAhora = new Dictionary<int, SesionAgenda>();
            Dictionary<int, SesionAgenda> siguiente = new Dictionary<int, SesionAgenda>();
            if (panorama != null && panorama.Fecha == ahora.Date)
            {
                foreach (SesionAgenda sesion in panorama.Agenda.Where(s => !s.Cancelada).OrderBy(s => s.Inicio))
                {
                    if (sesion.Inicio <= ahora.TimeOfDay && ahora.TimeOfDay < sesion.Fin)
                    {
                        if (!claseDeAhora.ContainsKey(sesion.LaboratorioId))
                        {
                            claseDeAhora[sesion.LaboratorioId] = sesion;
                        }
                    }
                    else if (sesion.Inicio > ahora.TimeOfDay && !siguiente.ContainsKey(sesion.LaboratorioId))
                    {
                        siguiente[sesion.LaboratorioId] = sesion;
                    }
                }
            }

            Dictionary<int, int> alertasPorLaboratorio = new Dictionary<int, int>();
            if (alertas != null)
            {
                foreach (Alerta alerta in alertas.Alertas.Where(a => a.LaboratorioId > 0))
                {
                    int cuantas;
                    alertasPorLaboratorio.TryGetValue(alerta.LaboratorioId, out cuantas);
                    alertasPorLaboratorio[alerta.LaboratorioId] = cuantas + 1;
                }
            }

            foreach (GrupoInfo grupo in mapa.Grupos)
            {
                resumenes.Add(Resumen(grupo.Id, grupo.Nombre, mapa.Laboratorios.Where(l => l.Grupo == grupo.Id).ToList(), mapa,
                    claseDeAhora, siguiente, alertasPorLaboratorio, equipos, indicadores));
            }

            // La columna «Sin grupo» solo si alguno de esos esta habilitado: los deshabilitados no se
            // ven en el panel (1.4.2). Siguen en Grupos, donde se pueden pasar a un grupo.
            List<LaboratorioDeGrupo> sueltos = mapa.Laboratorios.Where(l => !l.Grupo.HasValue).ToList();
            if (sueltos.Any(l => l.Activo))
            {
                resumenes.Add(Resumen(null, "Sin grupo", sueltos, mapa, claseDeAhora, siguiente, alertasPorLaboratorio, equipos, indicadores));
            }

            return resumenes;
        }

        private static ResumenDeGrupo Resumen(int? id, string nombre, List<LaboratorioDeGrupo> laboratorios, MapaDeGrupos mapa,
            Dictionary<int, SesionAgenda> claseDeAhora, Dictionary<int, SesionAgenda> siguiente, Dictionary<int, int> alertasPorLaboratorio,
            Dictionary<int, ResumenDeEquipos> equipos,
            Dictionary<int, IndicadoresDeLaboratorio> indicadores)
        {
            ResumenDeGrupo resumen = new ResumenDeGrupo { Id = id, Nombre = nombre, Todos = laboratorios, Laboratorios = laboratorios.Where(l => l.Activo).ToList() };
            if (id.HasValue)
            {
                List<CuentaDeGrupo> suyas = mapa.Cuentas.Where(c => c.Activo && c.Grupo == id.Value).ToList();
                resumen.Administradores = suyas.Where(c => c.EsAdministrador).Select(c => c.Nombre).ToList();
                resumen.Responsables = suyas.Where(c => !c.EsAdministrador).Select(c => c.Nombre).ToList();
            }

            resumen.Computadoras = equipos == null ? (int?)null : 0;
            HashSet<int> docentes = new HashSet<int>();
            HashSet<int> enlazados = new HashSet<int>();
            if (indicadores != null)
            {
                resumen.Bitacoras = 0;
            }

            foreach (LaboratorioDeGrupo laboratorio in resumen.Laboratorios)
            {
                SesionAgenda clase;
                if (claseDeAhora.TryGetValue(laboratorio.Id, out clase))
                {
                    resumen.ClasesAhora++;
                    resumen.ClasePorLaboratorio[laboratorio.Id] = clase;
                }

                SesionAgenda despues;
                if (siguiente.TryGetValue(laboratorio.Id, out despues))
                {
                    resumen.SiguientePorLaboratorio[laboratorio.Id] = despues;
                }

                int cuantas;
                if (alertasPorLaboratorio.TryGetValue(laboratorio.Id, out cuantas))
                {
                    resumen.Alertas += cuantas;
                }

                ResumenDeEquipos deEse;
                if (equipos != null && equipos.TryGetValue(laboratorio.Id, out deEse))
                {
                    resumen.Computadoras += deEse.Total;
                    resumen.EnLinea += deEse.Encendidos;
                    resumen.EquiposPorLaboratorio[laboratorio.Id] = deEse;
                }

                IndicadoresDeLaboratorio suyos;
                if (indicadores != null && indicadores.TryGetValue(laboratorio.Id, out suyos))
                {
                    resumen.Bitacoras += suyos.Bitacoras;
                    docentes.UnionWith(suyos.Docentes);
                    enlazados.UnionWith(suyos.Enlazados);
                    if (suyos.CicloDesde.HasValue && (!resumen.CicloDesde.HasValue || suyos.CicloDesde.Value < resumen.CicloDesde.Value))
                    {
                        resumen.CicloDesde = suyos.CicloDesde;
                    }

                    if (suyos.CicloHasta.HasValue && (!resumen.CicloHasta.HasValue || suyos.CicloHasta.Value > resumen.CicloHasta.Value))
                    {
                        resumen.CicloHasta = suyos.CicloHasta;
                    }
                }
            }

            if (indicadores != null)
            {
                resumen.Docentes = docentes.Count;
                resumen.DocentesEnlazados = enlazados.Count;
            }

            return resumen;
        }

        private static class Estilo
        {
            public static readonly Color Verde = Color.FromArgb(0, 112, 64);
            public static readonly Color VerdeClaro = Color.FromArgb(237, 245, 240);
            public static readonly Color GrisClaro = Color.FromArgb(242, 243, 244);
            public static readonly Color Borde = Color.FromArgb(214, 220, 216);
            public static readonly Color Naranja = Color.FromArgb(190, 85, 0);
            public static readonly Color Gris = Color.FromArgb(110, 110, 110);
            public static readonly Color PuntoVerde = Color.FromArgb(22, 163, 74);
            public static readonly Color PuntoGris = Color.FromArgb(175, 175, 175);
        }

        /// <summary>
        /// Una columna (2026-11-23: "es filosamente cuadrado": ahora redondeada y con sombra suave):
        /// arriba el nombre del grupo y sus alertas; los administradores encargados; seis cifras
        /// grandes (laboratorios, computadoras, en linea con su punto, bitacoras del ciclo, docentes
        /// enlazados y clases de ahora); sus laboratorios con el docente que esta ahora en cada uno
        /// ("para ubicarlos rapido"); el ciclo y «Entrar al grupo». Todo pintado.
        /// </summary>
        private sealed class TarjetaGrupo : Panel
        {
            private const int Radio = 16;
            private const int AltoCabecera = 60;
            private const int AltoCifra = 58;
            // Dos renglones por laboratorio: su nombre entero y, debajo, quien esta (o "Libre").
            private const int AltoRenglon = 40;
            // La sombra: la caja deja estos pixeles alrededor.
            private const int Margen = 4;
            private readonly ResumenDeGrupo grupo;
            private readonly int renglones;

            public TarjetaGrupo(ResumenDeGrupo grupo, int renglones)
            {
                this.grupo = grupo;
                this.renglones = renglones;
                BackColor = Color.White;
                DoubleBuffered = true;
                Cursor = Cursors.Hand;
            }

            /// <summary>El alto para listar tantos laboratorios (todas las columnas van del mismo).</summary>
            public static int AltoPara(int renglones)
            {
                return Margen + AltoCabecera + 14 + 20 + 44 + 12 + 3 * AltoCifra + 8 + 26 + Math.Max(1, renglones) * AltoRenglon + 10 + 18 + 14 + 40 + 18 + Margen + 4;
            }

            /// <summary>Donde va «Entrar al grupo» en una tarjeta de ese tamano.</summary>
            public static Rectangle SitioDelBoton(Size tamano)
            {
                return new Rectangle(Margen + 20, tamano.Height - Margen - 4 - 18 - 40, tamano.Width - 2 * Margen - 40, 40);
            }

            /// <summary>True si tiene computadoras en linea: su punto late.</summary>
            public bool Late
            {
                get { return grupo.EnLinea > 0; }
            }

            /// <summary>Donde se pinta el punto de "en linea" (lo que el latido vuelve a pintar).</summary>
            public Rectangle ZonaPunto { get; private set; }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color color = ColoresDeGrupo.De(grupo.Id);
                Rectangle caja = new Rectangle(Margen, Margen - 1, Width - 2 * Margen - 1, Height - 2 * Margen - 3);

                // Una sombra suave debajo, en tres pasadas.
                for (int i = 3; i >= 1; i--)
                {
                    using (GraphicsPath sombra = Redondeado(new Rectangle(caja.X, caja.Y + i, caja.Width, caja.Height), Radio))
                    using (SolidBrush gris = new SolidBrush(Color.FromArgb(9 + (3 - i) * 5, 0, 0, 0)))
                    {
                        g.FillPath(gris, sombra);
                    }
                }

                using (GraphicsPath forma = Redondeado(caja, Radio))
                {
                    g.FillPath(Brushes.White, forma);
                    Region antes = g.Clip;
                    g.SetClip(forma, CombineMode.Intersect);
                    using (SolidBrush tinte = new SolidBrush(ColoresDeGrupo.Claro(color, 0.9f)))
                    {
                        g.FillRectangle(tinte, caja.X, caja.Y, caja.Width, AltoCabecera);
                    }

                    // Una linea del color del grupo arriba, en lugar de la franja dura de antes.
                    using (SolidBrush acento = new SolidBrush(color))
                    {
                        g.FillRectangle(acento, caja.X, caja.Y, caja.Width, 5);
                    }

                    g.Clip = antes;
                    using (Pen borde = new Pen(Color.FromArgb(222, 227, 224)))
                    {
                        g.DrawPath(borde, forma);
                    }
                }

                int izquierda = caja.X + 20;
                int ancho = caja.Width - 40;
                string alertas = grupo.Alertas == 0 ? "Sin alertas" : grupo.Alertas == 1 ? "1 alerta" : grupo.Alertas + " alertas";
                using (DrawingFont chica = new DrawingFont("Century Gothic", 8.5F, FontStyle.Bold))
                using (DrawingFont normal = new DrawingFont("Century Gothic", 9.5F))
                {
                    Size medida = TextRenderer.MeasureText(alertas, chica);
                    Rectangle pastilla = new Rectangle(caja.Right - 18 - medida.Width - 16, caja.Y + (AltoCabecera - 24) / 2 + 2, medida.Width + 16, 24);
                    if (grupo.Alertas > 0)
                    {
                        using (GraphicsPath redonda = Redondeado(pastilla, 12))
                        using (SolidBrush relleno = new SolidBrush(Estilo.Naranja))
                        {
                            g.FillPath(relleno, redonda);
                        }
                    }

                    TextRenderer.DrawText(g, alertas, chica, pastilla, grupo.Alertas > 0 ? Color.White : Estilo.Gris,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    using (DrawingFont titulo = new DrawingFont("Century Gothic", 15F, FontStyle.Bold))
                    {
                        TextRenderer.DrawText(g, grupo.Nombre, titulo, new Rectangle(izquierda, caja.Y + 2, pastilla.Left - izquierda - 8, AltoCabecera),
                            color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }

                    // Los administradores encargados.
                    int y = caja.Y + AltoCabecera + 14;
                    TextRenderer.DrawText(g, "ADMINISTRADORES ENCARGADOS", chica, new Point(izquierda, y), Estilo.Gris, TextFormatFlags.NoPrefix);
                    y += 20;
                    string encargados = grupo.SinGrupo ? "Solo la administración general"
                        : grupo.Administradores.Count == 0 ? "Nadie todavía" : string.Join(", ", grupo.Administradores);
                    using (DrawingFont nombres = new DrawingFont("Century Gothic", 10.5F, FontStyle.Bold))
                    {
                        TextRenderer.DrawText(g, encargados, nombres, new Rectangle(izquierda, y, ancho, 40),
                            !grupo.SinGrupo && grupo.Administradores.Count == 0 ? Estilo.Naranja : EstiloAdmin.TextoOscuro,
                            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }

                    y += 44;
                    Raya(g, izquierda, y, ancho);

                    // Seis cifras, en dos columnas.
                    y += 12;
                    int columna = ancho / 2;
                    Cifra(g, izquierda, y, columna, grupo.Laboratorios.Count.ToString(Mexico), grupo.Laboratorios.Count == 1 ? "Laboratorio" : "Laboratorios", false);
                    Cifra(g, izquierda + columna, y, columna, grupo.Computadoras.HasValue ? grupo.Computadoras.Value.ToString("N0", Mexico) : "—", "Computadoras", false);
                    y += AltoCifra;
                    Cifra(g, izquierda, y, columna, grupo.Computadoras.HasValue ? grupo.EnLinea.ToString("N0", Mexico) : "—", "En línea", true);
                    Cifra(g, izquierda + columna, y, columna, grupo.Bitacoras.HasValue ? grupo.Bitacoras.Value.ToString("N0", Mexico) : "…", "Bitácoras del ciclo", false);
                    y += AltoCifra;
                    Cifra(g, izquierda, y, columna, grupo.Docentes.HasValue ? grupo.DocentesEnlazados + " de " + grupo.Docentes.Value : "…",
                        "Docentes enlazados (SIIA)", false);
                    Cifra(g, izquierda + columna, y, columna, grupo.ClasesAhora == 0 ? "Libre" : grupo.ClasesAhora.ToString(Mexico),
                        grupo.ClasesAhora == 1 ? "Clase ahora" : "Clases ahora", false);
                    y += AltoCifra + 8;
                    Raya(g, izquierda, y, ancho);

                    // Sus laboratorios con quien esta ahora: para ubicarlos rapido.
                    y += 8;
                    TextRenderer.DrawText(g, "AHORA EN SUS LABORATORIOS", chica, new Point(izquierda, y), Estilo.Gris, TextFormatFlags.NoPrefix);
                    y += 18;
                    int cuantos = Math.Min(grupo.Laboratorios.Count, renglones);
                    bool cortados = grupo.Laboratorios.Count > renglones;
                    if (cortados)
                    {
                        cuantos = Math.Max(0, renglones - 1);
                    }

                    using (DrawingFont negrita = new DrawingFont("Century Gothic", 9.5F, FontStyle.Bold))
                    {
                        for (int i = 0; i < cuantos; i++)
                        {
                            LaboratorioDeGrupo laboratorio = grupo.Laboratorios[i];
                            SesionAgenda clase;
                            SesionAgenda siguiente;
                            bool conClase = grupo.ClasePorLaboratorio.TryGetValue(laboratorio.Id, out clase);
                            grupo.SiguientePorLaboratorio.TryGetValue(laboratorio.Id, out siguiente);
                            string quien = !laboratorio.Activo ? "Deshabilitado"
                                : conClase ? (string.IsNullOrWhiteSpace(clase.Profesor) ? clase.Materia : clase.Profesor) + " · hasta las " + HorariosDatos.Hora(clase.Fin)
                                : siguiente != null ? "Libre hasta las " + HorariosDatos.Hora(siguiente.Inicio)
                                : "Libre";
                            // Un punto: del color del grupo si hay clase, gris si no.
                            using (SolidBrush punto = new SolidBrush(conClase ? color : Color.FromArgb(200, 200, 200)))
                            {
                                g.FillEllipse(punto, izquierda, y + 6, 8, 8);
                            }

                            TextRenderer.DrawText(g, laboratorio.Nombre, negrita, new Rectangle(izquierda + 14, y, ancho - 14, 19),
                                EstiloAdmin.TextoOscuro, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                            TextRenderer.DrawText(g, quien, normal, new Rectangle(izquierda + 14, y + 18, ancho - 14, 19),
                                conClase ? color : Estilo.Gris, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                            y += AltoRenglon;
                        }

                        if (cortados)
                        {
                            int resto = grupo.Laboratorios.Count - cuantos;
                            TextRenderer.DrawText(g, "y " + resto + (resto == 1 ? " laboratorio más" : " laboratorios más") + ": «Entrar al grupo»",
                                normal, new Rectangle(izquierda, y, ancho, AltoRenglon), Estilo.Gris,
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                            y += AltoRenglon;
                        }
                        else if (grupo.Laboratorios.Count == 0)
                        {
                            TextRenderer.DrawText(g, "Todavía sin laboratorios.", normal, new Rectangle(izquierda, y, ancho, AltoRenglon), Estilo.Gris,
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        }
                    }

                    // El ciclo, justo encima del boton.
                    string ciclo = grupo.CicloDesde.HasValue
                        ? "Ciclo del " + grupo.CicloDesde.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                          + (grupo.CicloHasta.HasValue ? " al " + grupo.CicloHasta.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "")
                        : grupo.Bitacoras.HasValue ? "Sin clases vigentes hoy" : "";
                    Rectangle boton = SitioDelBoton(Size);
                    using (DrawingFont nota = new DrawingFont("Century Gothic", 8.5F))
                    {
                        TextRenderer.DrawText(g, ciclo, nota, new Rectangle(izquierda, boton.Top - 26, ancho, 20), Estilo.Gris,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                }
            }

            private static void Raya(Graphics g, int x, int y, int ancho)
            {
                using (Pen raya = new Pen(Color.FromArgb(232, 235, 233)))
                {
                    g.DrawLine(raya, x, y, x + ancho, y);
                }
            }

            /// <summary>Una cifra grande con su rotulo debajo; con punto, el de "en linea" (verde que late si hay alguna).</summary>
            private void Cifra(Graphics g, int x, int y, int ancho, string numero, string rotulo, bool conPunto)
            {
                int texto = x;
                if (conPunto)
                {
                    const float Radio = 6f;
                    float cx = x + Radio + 2;
                    float cy = y + 17;
                    ZonaPunto = new Rectangle((int)(cx - Radio - 10), (int)(cy - Radio - 10), (int)(Radio * 2 + 20), (int)(Radio * 2 + 20));
                    using (SolidBrush limpio = new SolidBrush(BackColor))
                    {
                        g.FillRectangle(limpio, ZonaPunto);
                    }

                    if (Late)
                    {
                        float fase = (Environment.TickCount & int.MaxValue) % PeriodoLatido / (float)PeriodoLatido;
                        float halo = Radio + 8f * fase;
                        using (SolidBrush brillo = new SolidBrush(Color.FromArgb((int)(120 * (1 - fase)), Estilo.PuntoVerde)))
                        {
                            g.FillEllipse(brillo, cx - halo, cy - halo, halo * 2, halo * 2);
                        }
                    }

                    using (SolidBrush punto = new SolidBrush(Late ? Estilo.PuntoVerde : Estilo.PuntoGris))
                    {
                        g.FillEllipse(punto, cx - Radio, cy - Radio, Radio * 2, Radio * 2);
                    }

                    texto = x + 26;
                }

                using (DrawingFont grande = new DrawingFont("Century Gothic", 18F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, numero, grande, new Rectangle(texto, y, ancho - (texto - x), 34),
                        conPunto && Late ? Estilo.PuntoVerde : EstiloAdmin.TextoOscuro,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }

                using (DrawingFont chica = new DrawingFont("Century Gothic", 8.5F))
                {
                    TextRenderer.DrawText(g, rotulo, chica, new Rectangle(x, y + 34, ancho, 20), Estilo.Gris,
                        TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }

            public static GraphicsPath Redondeado(Rectangle r, int radio)
            {
                GraphicsPath forma = new GraphicsPath();
                int d = radio * 2;
                forma.AddArc(r.X, r.Y, d, d, 180, 90);
                forma.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                forma.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                forma.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                forma.CloseFigure();
                return forma;
            }
        }
    }

    /// <summary>
    /// La animacion al entrar a un grupo o volver al panel del master (2026-11-23: "una animacion
    /// para distinguir interfaces"): encima de todo, dos fotos de la pantalla. Al entrar, la nueva
    /// llega desde la derecha sobre la de antes, que se corre un poco y se oscurece; al volver, al
    /// reves. Unos 300 ms; al terminar avisa (Terminada) y quien la puso la quita.
    /// </summary>
    internal sealed class CapaDeTransicion : Control
    {
        private const int Duracion = 300;
        private readonly Bitmap antes;
        private readonly Bitmap despues;
        private readonly Rectangle origen;
        private readonly bool entrando;
        private readonly Timer reloj = new Timer { Interval = 15 };
        private int inicio;
        private bool terminada;
        // Cuantos cuadros se pintaron: queda en el registro al terminar (si fueron 1 o 2, no se vio).
        private int cuadros;

        public event Action Terminada;

        /// <param name="origen">La parte de las fotos que se mueve (lo de debajo de la cabecera), en sus coordenadas.</param>
        public CapaDeTransicion(Bitmap antes, Bitmap despues, Rectangle origen, bool entrando)
        {
            this.antes = antes;
            this.despues = despues;
            this.origen = origen;
            this.entrando = entrando;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            reloj.Tick += (s, e) =>
            {
                Invalidate();
                if (Avance() >= 1f && !terminada)
                {
                    terminada = true;
                    reloj.Stop();
                    Infraestructura.Log.Info("Animacion de " + cuadros + " cuadros (" + (entrando ? "adelante" : "atras") + ").");
                    BeginInvoke((Action)(() => Terminada?.Invoke()));
                }
            };
        }

        public void Empezar()
        {
            inicio = Environment.TickCount;
            reloj.Start();
        }

        private float Avance()
        {
            return Math.Min(1f, Math.Max(0f, (Environment.TickCount - inicio) / (float)Duracion));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            cuadros++;
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            float p = Avance();
            // Rapido al principio y suave al llegar.
            float t = 1f - (float)Math.Pow(1f - p, 3);
            int ancho = Width;
            int alto = Height;

            // Debajo, la que se queda quieta (corrida un poco); encima, la que se desliza.
            Bitmap fondo = entrando ? antes : despues;
            Bitmap encima = entrando ? despues : antes;
            float corrimiento = entrando ? -0.3f * ancho * t : -0.3f * ancho * (1f - t);
            float sombra = entrando ? t : 1f - t;
            int x = entrando ? (int)(ancho * (1f - t)) : (int)(ancho * t);

            g.DrawImage(fondo, new Rectangle((int)corrimiento, 0, ancho, alto), origen, GraphicsUnit.Pixel);
            using (SolidBrush oscuro = new SolidBrush(Color.FromArgb((int)(70 * sombra), 0, 0, 0)))
            {
                g.FillRectangle(oscuro, 0, 0, ancho, alto);
            }

            if (x < ancho)
            {
                // Una sombra corta a la izquierda de la que llega.
                Rectangle borde = new Rectangle(x - 14, 0, 14, alto);
                if (borde.Right > 0)
                {
                    using (LinearGradientBrush degradado = new LinearGradientBrush(borde, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(60, 0, 0, 0), LinearGradientMode.Horizontal))
                    {
                        g.FillRectangle(degradado, borde);
                    }
                }

                g.DrawImage(encima, new Rectangle(x, 0, ancho, alto), origen, GraphicsUnit.Pixel);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                reloj.Dispose();
                antes.Dispose();
                despues.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
