using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace DigLab.Infraestructura
{
    /// <summary>
    /// Las animaciones de DigLab (pedido del 2026-11-23: "aplicas las animaciones de ese tipo
    /// en todo el programa"), en un solo sitio para que todas se vean igual:
    ///   - Aparecer: una ventana o un dialogo se desvanece al abrirse (unos 160 ms).
    ///   - Deslizar: al cambiar de vista, de pestana o de paso, lo nuevo llega desde el lado
    ///     al que se avanza (unos 300 ms; CapaDeTransicion), como al entrar a un grupo.
    ///   - DeslizarPestanas: lo mismo, solo, en cada cambio de pestana de un TabControl.
    /// No se anima en el kiosco (las computadoras del laboratorio, a veces viejas: ahi
    /// cuenta la rapidez), ni si Windows tiene apagados los efectos visuales, ni en una
    /// sesion de escritorio remoto. Si algo falla, el cambio se hace sin animar.
    /// </summary>
    internal static class Animaciones
    {
        private const int DuracionAparecer = 160;

        /// <summary>True si se anima en este equipo.</summary>
        public static bool Activas
        {
            get { return !Kiosco.Activo && SystemInformation.UIEffectsEnabled && !SystemInformation.TerminalServerSession; }
        }

        /// <summary>La ventana se desvanece al mostrarse. Llamar antes de mostrarla.</summary>
        public static void Aparecer(Form ventana)
        {
            if (ventana == null || !Activas)
            {
                return;
            }

            ventana.Opacity = 0;
            ventana.Shown += (s, e) =>
            {
                int inicio = Environment.TickCount;
                Timer reloj = new Timer { Interval = 15 };
                reloj.Tick += (o, a) =>
                {
                    float p = Math.Min(1f, (Environment.TickCount - inicio) / (float)DuracionAparecer);
                    if (ventana.IsDisposed)
                    {
                        reloj.Dispose();
                        return;
                    }

                    // Rapido al principio y suave al final. Al llegar a 1, Windows le quita la
                    // capa transparente y la ventana vuelve a pintarse como siempre.
                    ventana.Opacity = p >= 1f ? 1d : 1d - Math.Pow(1d - p, 3);
                    if (p >= 1f)
                    {
                        reloj.Dispose();
                    }
                };
                reloj.Start();
            };
        }

        /// <summary>
        /// Cambia lo que se ve en "area" (coordenadas de zona) con un deslizamiento: hacia la
        /// izquierda si se avanza, hacia la derecha si se regresa. Se fotografia como estaba (de
        /// la pantalla) y como queda (DrawToBitmap) y una capa encima mueve las dos fotos.
        /// </summary>
        public static void Deslizar(Control zona, Rectangle area, bool adelante, Action cambiar)
        {
            Bitmap antes = Activas ? Fotografiar(zona, area) : null;
            cambiar();
            if (antes == null)
            {
                return;
            }

            Despues(zona, area, adelante, antes);
        }

        /// <summary>Cada cambio de pestana de ese TabControl, deslizandose hacia el lado al que se va.</summary>
        public static void DeslizarPestanas(TabControl pestanas)
        {
            if (pestanas == null)
            {
                return;
            }

            Bitmap antes = null;
            // La pestana de antes, guardada aqui: en Selecting, SelectedIndex ya puede ser la nueva.
            int ultima = pestanas.SelectedIndex;
            pestanas.Selecting += (s, e) =>
            {
                antes?.Dispose();
                antes = Activas && pestanas.IsHandleCreated && pestanas.Visible ? Fotografiar(pestanas, pestanas.DisplayRectangle) : null;
            };
            pestanas.SelectedIndexChanged += (s, e) =>
            {
                bool adelante = pestanas.SelectedIndex > ultima;
                ultima = pestanas.SelectedIndex;
                Bitmap foto = antes;
                antes = null;
                if (foto == null)
                {
                    return;
                }

                // Despues de que los demas manejadores llenen la pestana nueva.
                pestanas.BeginInvoke((Action)(() => Despues(pestanas, pestanas.DisplayRectangle, adelante, foto)));
            };
        }

        /// <summary>Lo que se ve ahora en esa parte de la pantalla, o null si no se puede (minimizada, sin pantalla).</summary>
        private static Bitmap Fotografiar(Control zona, Rectangle area)
        {
            try
            {
                Form ventana = zona.FindForm();
                if (ventana == null || !ventana.Visible || ventana.WindowState == FormWindowState.Minimized || area.Width < 80 || area.Height < 80)
                {
                    return null;
                }

                Bitmap foto = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(foto))
                {
                    g.CopyFromScreen(zona.PointToScreen(area.Location), Point.Empty, area.Size);
                }

                return foto;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void Despues(Control zona, Rectangle area, bool adelante, Bitmap antes)
        {
            Bitmap despues = null;
            try
            {
                Form ventana = zona.FindForm();
                if (ventana == null || ventana.IsDisposed)
                {
                    antes.Dispose();
                    return;
                }

                zona.PerformLayout();
                using (Bitmap entera = new Bitmap(zona.Width, zona.Height, PixelFormat.Format32bppPArgb))
                {
                    zona.DrawToBitmap(entera, new Rectangle(Point.Empty, zona.Size));
                    despues = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(despues))
                    {
                        // DrawToBitmap dibuja desde la esquina del control (con su borde, si tiene);
                        // el area viene en coordenadas de su interior: se corre lo que mide el borde.
                        Point interior = zona.PointToScreen(Point.Empty);
                        Point esquina = zona.Parent != null ? zona.Parent.PointToScreen(zona.Location) : interior;
                        g.DrawImage(entera, new Rectangle(0, 0, area.Width, area.Height),
                            new Rectangle(area.X + interior.X - esquina.X, area.Y + interior.Y - esquina.Y, area.Width, area.Height), GraphicsUnit.Pixel);
                    }
                }

                Rectangle enLaVentana = ventana.RectangleToClient(zona.RectangleToScreen(area));
                CapaDeTransicion capa = new CapaDeTransicion(antes, despues, new Rectangle(Point.Empty, area.Size), adelante) { Bounds = enLaVentana };
                capa.Terminada += () =>
                {
                    ventana.Controls.Remove(capa);
                    capa.Dispose();
                };
                ventana.Controls.Add(capa);
                capa.BringToFront();
                capa.Empezar();
            }
            catch (Exception ex)
            {
                Log.Aviso("Sin animacion al cambiar de vista (" + ex.Message + ").");
                antes.Dispose();
                despues?.Dispose();
            }
        }
    }
}
