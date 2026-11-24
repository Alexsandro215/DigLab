using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;
using DigLab.conexion;
using DigLab.Infraestructura;

namespace DigLab
{
    /// <summary>
    /// En el kiosco, bajo la hora y la fecha: la clase de ahora en este laboratorio
    /// (pedido del 2026-11-13, DigLab 1.3.1: "pone la clase actual, maestro, grupo, como
    /// en la bitacora, en la parte superior del login"). En blanco sobre el verde, como el
    /// reloj, y no en una tarjeta: la unica tarjeta es la del inicio de sesion. Dice si esta
    /// en curso (y cuanto queda) o si empieza pronto (desde 15 minutos antes, el margen
    /// para registrarse), la materia, el grupo, el docente y una barra del inicio al fin.
    /// Sin clase: "Sin clase en este momento". Si no se sabe (sin laboratorio, sin servidor
    /// ni copia local), no se ensena nada. Se lee al abrir y cada minuto, en segundo plano;
    /// sin conexion, de la copia local del horario, como la bitacora.
    /// </summary>
    public partial class Login
    {
        private static readonly Color VerdeEnCurso = Color.FromArgb(170, 235, 180);
        private static readonly Color NaranjaEmpieza = Color.FromArgb(255, 205, 130);
        private const int AnchoMaximoClase = 330;
        private const int AnchoLineaClase = 260;

        private Label lblClaseEstado;
        private Label lblClaseMateria;
        private Label lblClaseDetalle;
        private Timer temporizadorClase;
        private bool leyendoClase;
        // Lo ultimo leido: si se sabe algo, la clase (null: sin clase) y la diferencia entre
        // el reloj de donde se leyo (servidor o copia local) y el de este equipo.
        private bool claseConocida;
        private SesionAgenda claseKiosco;
        private TimeSpan desfaseClase;
        // Lo que pinta el fondo (OnPaintBackground): la raya, el punto y la barra.
        private Rectangle rayaClase;
        private Rectangle puntoClase;
        private Rectangle barraClase;
        private Color colorPuntoClase;
        private double avanceClase;
        private string firmaClase = "";
        // Lo que toca ensenar (Visible de un Label dice false mientras la ventana no se ve).
        private bool verClase;
        private bool verDetalleClase;

        private void ConstruirClaseKiosco()
        {
            lblClaseEstado = TextoFondo(new Font("Century Gothic", 9.5F, FontStyle.Bold));
            lblClaseMateria = TextoFondo(new Font("Century Gothic", 16.5F, FontStyle.Bold));
            lblClaseDetalle = TextoFondo(new Font("Century Gothic", 11F));
            lblClaseDetalle.ForeColor = Color.FromArgb(230, 242, 234);
            foreach (Label texto in new[] { lblClaseEstado, lblClaseMateria, lblClaseDetalle })
            {
                texto.Visible = false;
            }

            Shown += (s, e) => LeerClaseKiosco();
            temporizadorClase = new Timer { Interval = 60000 };
            temporizadorClase.Tick += (s, e) => LeerClaseKiosco();
            temporizadorClase.Start();
            FormClosed += (s, e) => temporizadorClase.Dispose();
        }

        /// <summary>Cada minuto, sin congelar la pantalla: la clase de ahora en este laboratorio.</summary>
        private void LeerClaseKiosco()
        {
            // Oculto (hay una sesion abierta encima), nadie la ve: no se consulta al servidor.
            if (leyendoClase || lblClaseEstado == null || IsDisposed || !Visible)
            {
                return;
            }

            leyendoClase = true;
            bool conocida = false;
            DateTime ahora = DateTime.Now;
            Task.Run(() =>
            {
                try
                {
                    if (!LaboratorioEquipo.Resuelto)
                    {
                        return null;
                    }

                    SesionAgenda clase;
                    if (SinConexion.Activo)
                    {
                        CacheHorario copia = SinConexion.Cache;
                        if (copia == null)
                        {
                            return null;
                        }

                        ahora = copia.AhoraEstimado;
                        clase = copia.ClaseEnCurso(ahora);
                    }
                    else
                    {
                        clase = new HorariosDatos().ClaseEnCurso(LaboratorioEquipo.Id, out ahora);
                    }

                    conocida = true;
                    return clase;
                }
                catch (Exception ex)
                {
                    // Sin servidor (y aun sin modo sin conexion): se deja de ensenar.
                    Log.Aviso("Kiosco: no se pudo leer la clase de ahora: " + ex.Message);
                    return null;
                }
            }).ContinueWith(tarea =>
            {
                leyendoClase = false;
                if (IsDisposed)
                {
                    return;
                }

                claseConocida = conocida;
                claseKiosco = tarea.Result;
                desfaseClase = conocida ? ahora - DateTime.Now : TimeSpan.Zero;
                PonerTextosClase();
                ColocarInfoKiosco();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Los textos con la hora de ahora (lo llama tambien el reloj, cada 15 s: "quedan" cambia).</summary>
        private void PonerTextosClase()
        {
            if (lblClaseEstado == null)
            {
                return;
            }

            TimeSpan ahora = (DateTime.Now + desfaseClase).TimeOfDay;
            SesionAgenda clase = claseKiosco;
            if (clase != null && ahora > clase.Fin)
            {
                // Termino antes de la siguiente lectura: hasta entonces, sin clase.
                clase = null;
            }

            bool conClase = claseConocida && clase != null;
            verClase = conClase;
            verDetalleClase = claseConocida;
            if (!claseConocida)
            {
                return;
            }

            if (!conClase)
            {
                lblClaseDetalle.Text = "Sin clase en este momento";
                avanceClase = 0;
                return;
            }

            bool enCurso = ahora >= clase.Inicio;
            string estado = enCurso ? "EN CURSO · " + Quedan(clase.Fin - ahora).ToUpper(CultureInfo.GetCultureInfo("es-MX"))
                : "EMPIEZA A LAS " + HorariosDatos.Hora(clase.Inicio);
            if (clase.EsExtra)
            {
                estado += " · SESIÓN EXTRA";
            }

            lblClaseEstado.Text = estado;
            colorPuntoClase = enCurso ? VerdeEnCurso : NaranjaEmpieza;
            lblClaseEstado.ForeColor = colorPuntoClase;
            lblClaseMateria.Text = clase.Materia ?? "";
            string grupo = string.IsNullOrWhiteSpace(clase.Grupo) ? "" : "Grupo " + clase.Grupo.Trim();
            string docente = (clase.Profesor ?? "").Trim();
            lblClaseDetalle.Text = grupo + (grupo.Length > 0 && docente.Length > 0 ? Environment.NewLine : "") + docente;
            double total = (clase.Fin - clase.Inicio).TotalMinutes;
            avanceClase = total <= 0 ? 0 : Math.Max(0, Math.Min(1, (ahora - clase.Inicio).TotalMinutes / total));
        }

        /// <summary>"quedan 1 h 20 min", "quedan 5 min", "queda 1 min" (como la ficha de la bitacora).</summary>
        private static string Quedan(TimeSpan falta)
        {
            int minutos = Math.Max(1, (int)Math.Ceiling(falta.TotalMinutes));
            int horas = minutos / 60;
            int resto = minutos % 60;
            string texto = horas > 0 ? horas + " h" + (resto > 0 ? " " + resto + " min" : "") : resto + " min";
            return (minutos == 1 ? "queda " : "quedan ") + texto;
        }

        /// <summary>
        /// Bajo la fecha, y nunca encima de la tarjeta: con poco espacio a su izquierda (una
        /// pantalla angosta), se angosta, y si no cabe ni asi, no se ensena. Solo repinta si
        /// algo cambio (lo llaman el reloj y el indicador de internet cada pocos segundos).
        /// </summary>
        private void ColocarClaseKiosco()
        {
            if (lblClaseEstado == null || lblFecha == null)
            {
                return;
            }

            const int x = 42;
            int libre = panelTarjeta.Width > 0 ? panelTarjeta.Left - Orilla - 24 - x : AnchoMaximoClase;
            int ancho = Math.Min(AnchoMaximoClase, libre);
            bool cabe = ancho >= 180;
            lblClaseEstado.Visible = cabe && verClase;
            lblClaseMateria.Visible = cabe && verClase;
            lblClaseDetalle.Visible = cabe && verDetalleClase;

            Rectangle raya = Rectangle.Empty;
            Rectangle punto = Rectangle.Empty;
            Rectangle barra = Rectangle.Empty;
            if (cabe && verDetalleClase)
            {
                int linea = Math.Min(AnchoLineaClase, ancho);
                int y = lblFecha.Bottom + 18;
                raya = new Rectangle(x, y, linea, 1);
                y += 15;
                if (verClase)
                {
                    lblClaseEstado.MaximumSize = new Size(ancho - 16, 0);
                    lblClaseEstado.Location = new Point(x + 14, y);
                    int centro = lblClaseEstado.Top + lblClaseEstado.Height / 2;
                    punto = new Rectangle(x, centro - 4, 8, 8);
                    y = lblClaseEstado.Bottom + 6;
                    lblClaseMateria.MaximumSize = new Size(ancho, 0);
                    lblClaseMateria.Location = new Point(x - 3, y);
                    y = lblClaseMateria.Bottom + 4;
                }

                lblClaseDetalle.MaximumSize = new Size(ancho, 0);
                lblClaseDetalle.Location = new Point(x - 1, y);
                y = lblClaseDetalle.Bottom + 12;
                if (verClase)
                {
                    barra = new Rectangle(x, y, linea, 14);
                }
            }

            string firma = string.Join("|", raya, punto, barra, colorPuntoClase.ToArgb(), Math.Round(avanceClase, 3),
                claseKiosco == null ? "" : HorariosDatos.Hora(claseKiosco.Inicio) + HorariosDatos.Hora(claseKiosco.Fin));
            if (firma == firmaClase)
            {
                return;
            }

            Rectangle antes = Rectangle.Union(Rectangle.Union(rayaClase, puntoClase), barraClase);
            rayaClase = raya;
            puntoClase = punto;
            barraClase = barra;
            firmaClase = firma;
            Rectangle ahora = Rectangle.Union(Rectangle.Union(raya, punto), barra);
            Invalidate(Rectangle.Inflate(Rectangle.Union(antes, ahora), 4, 4), true);
        }

        /// <summary>La raya bajo la fecha, el punto del estado y la barra (desde OnPaintBackground).</summary>
        private void PintarClaseKiosco(Graphics g)
        {
            if (rayaClase.Width > 0)
            {
                using (SolidBrush raya = new SolidBrush(Color.FromArgb(90, 255, 255, 255)))
                {
                    g.FillRectangle(raya, rayaClase);
                }
            }

            if (puntoClase.Width > 0)
            {
                using (SolidBrush punto = new SolidBrush(colorPuntoClase))
                {
                    g.FillEllipse(punto, puntoClase);
                }
            }

            SesionAgenda clase = claseKiosco;
            if (barraClase.Width <= 0 || clase == null)
            {
                return;
            }

            using (Font letra = new Font("Century Gothic", 8.5F, FontStyle.Bold))
            {
                Color texto = Color.FromArgb(230, 242, 234);
                string desde = HorariosDatos.Hora(clase.Inicio);
                string hasta = HorariosDatos.Hora(clase.Fin);
                int anchoHora = TextRenderer.MeasureText(g, "00:00", letra, Size.Empty, TextFormatFlags.NoPadding).Width + 2;
                TextRenderer.DrawText(g, desde, letra, new Rectangle(barraClase.X, barraClase.Y, anchoHora, barraClase.Height), texto,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, hasta, letra, new Rectangle(barraClase.Right - anchoHora, barraClase.Y, anchoHora, barraClase.Height), texto,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                Rectangle pista = new Rectangle(barraClase.X + anchoHora + 8, barraClase.Y + barraClase.Height / 2 - 2,
                    Math.Max(10, barraClase.Width - 2 * anchoHora - 16), 4);
                using (GraphicsPath camino = Redondeado(pista, 2))
                using (SolidBrush fondo = new SolidBrush(Color.FromArgb(64, 255, 255, 255)))
                {
                    g.FillPath(fondo, camino);
                }

                if (avanceClase > 0)
                {
                    Rectangle lleno = new Rectangle(pista.X, pista.Y, Math.Max(4, (int)Math.Round(pista.Width * avanceClase)), pista.Height);
                    using (GraphicsPath camino = Redondeado(lleno, 2))
                    {
                        g.FillPath(Brushes.White, camino);
                    }
                }
            }
        }
    }
}
