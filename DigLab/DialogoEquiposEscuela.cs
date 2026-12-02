using System;
using System.Drawing;
using System.Windows.Forms;
using DigLab.conexion;
using DigLab.Infraestructura;
using DrawingFont = System.Drawing.Font;

namespace DigLab
{
    /// <summary>
    /// Lo de las computadoras de toda la escuela, solo para la administracion general (pedido del
    /// 2026-11-23: "las actualizaciones ya no seran desde ADMIN, sera desde el master"). Con grupos
    /// de laboratorios (db/31) el master no entra a Laboratorios fuera de un grupo, y dentro de uno
    /// ve lo mismo que sus administradores: por eso esto va en su panel y no en Mantenimiento.
    /// Cada renglon, un boton con lo que hace: publicar la version de DigLab, las memorias de
    /// emergencia y apagar equipos.
    /// </summary>
    internal sealed class DialogoEquiposEscuela : Form
    {
        private const int Ancho = 760;
        private const int AnchoBoton = 250;

        public static void Mostrar(IWin32Window dueno)
        {
            if (!AlcanceDeSesion.EsMaster || Permisos.SoloConsulta)
            {
                return;
            }

            using (DialogoEquiposEscuela dialogo = new DialogoEquiposEscuela())
            {
                dialogo.ShowDialog(dueno);
            }
        }

        private DialogoEquiposEscuela()
        {
            EstiloHorarios.PrepararDialogo(this, "Equipos y versiones", new Size(Ancho, 420));
            Controls.Add(EstiloAdmin.TituloDialogo("Equipos y versiones de toda la escuela", Ancho - 48));
            Controls.Add(new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = Color.FromArgb(80, 80, 80),
                Location = new Point(24, 58),
                Size = new Size(Ancho - 48, 40),
                Text = "Solo la administración general. Lo de un laboratorio (su kiosco, «Actualizar ya» y apagarlo) está en cada grupo: "
                    + "Laboratorios › Mantenimiento."
            });

            int y = 112;
            Renglon(ref y, "Versión de DigLab...", false,
                "Publica una versión nueva: las computadoras de los laboratorios se actualizan solas, y las de la administración y "
                + "los docentes lo ofrecen al abrir DigLab. Desde ahí también se retira o se manda instalar ya.",
                () => DialogoVersionesDigLab.Mostrar(this));
            Renglon(ref y, "Memorias de emergencia...", false,
                "Las memorias USB que abren cualquier computadora sin bitácora, con «Acceso de emergencia».",
                () => DialogoMemoriasEmergencia.Mostrar(this));
            Renglon(ref y, "Apagar equipos...", true,
                "Apaga las computadoras encendidas de todos los laboratorios o de uno; a quien esté usando una, Windows le avisa 2 minutos antes.",
                () => DialogoApagarEquipos.Mostrar(this, 0));
            Renglon(ref y, "Reiniciar equipos...", true,
                "Reinicia las computadoras encendidas de todos los laboratorios o de uno; a quien esté usando una, Windows le avisa 2 minutos antes.",
                () => DialogoApagarEquipos.Mostrar(this, 0, OrdenDeEquipos.Reiniciar));
            Renglon(ref y, "Suspender equipos...", true,
                "Suspende las computadoras de todos los laboratorios o de uno: las libres en el próximo minuto, y las que alguien esté usando "
                + "al terminar su clase. Se despiertan con el botón de encendido.",
                () => DialogoApagarEquipos.Mostrar(this, 0, OrdenDeEquipos.Suspender));

            Button cerrar = EstiloHorarios.CrearBoton("Cerrar", new Point(Ancho - 24 - 120, y + 12), new Size(120, 40));
            cerrar.DialogResult = DialogResult.Cancel;
            CancelButton = cerrar;
            Controls.Add(cerrar);
            ClientSize = new Size(Ancho, cerrar.Bottom + EstiloAdmin.AireBajoBotones);
        }

        private void Renglon(ref int y, string texto, bool peligroso, string explicacion, Action accion)
        {
            Button boton = EstiloHorarios.CrearBoton(texto, new Point(24, y), new Size(AnchoBoton, 44));
            if (peligroso)
            {
                EstiloAdmin.Peligroso(boton);
            }

            boton.Click += (s, e) => accion();
            Controls.Add(boton);
            // Del alto que pida su texto: una explicacion larga no se corta.
            DrawingFont letra = new DrawingFont("Century Gothic", 9.5F);
            int ancho = Ancho - 48 - AnchoBoton - 18;
            int alto = Math.Max(44, TextRenderer.MeasureText(explicacion, letra, new Size(ancho, 0), TextFormatFlags.WordBreak).Height + 4);
            Controls.Add(new Label
            {
                AutoSize = false,
                Font = letra,
                ForeColor = EstiloAdmin.TextoOscuro,
                Location = new Point(24 + AnchoBoton + 18, y),
                Size = new Size(ancho, alto),
                TextAlign = ContentAlignment.TopLeft,
                Text = explicacion
            });
            y += Math.Max(44, alto) + 20;
        }
    }
}
