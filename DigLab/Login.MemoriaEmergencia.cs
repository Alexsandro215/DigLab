using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using DigLab.Infraestructura;

namespace DigLab
{
    /// <summary>
    /// En el kiosco, la memoria de emergencia sin pulsar "Acceso de emergencia" (pedido del
    /// 2026-11-13, DigLab 1.3.2: "ya no es necesario que le de en el apartado de memoria, con
    /// que la detecte"). Cada 2 segundos se mira que memorias hay conectadas; cuando cambian,
    /// se comparan en segundo plano con las autorizadas (las mismas reglas que
    /// DialogoEmergencia) y, si una lo es, se abre el escritorio. Una memoria cualquiera (la
    /// de un estudiante) se ignora sin decir nada. El boton sigue, para quien quiera ver por
    /// que no la reconoce. El numero de serie nunca va al log.
    /// </summary>
    public partial class Login
    {
        private Timer vigilarMemorias;
        private bool comparandoMemorias;
        private string memoriasVistas = "";

        private void IniciarDeteccionDeMemoria()
        {
            if (!Kiosco.Activo || vigilarMemorias != null)
            {
                return;
            }

            vigilarMemorias = new Timer { Interval = 2000 };
            vigilarMemorias.Tick += (s, e) => RevisarMemorias();
            vigilarMemorias.Start();
            FormClosed += (s, e) => vigilarMemorias.Dispose();
        }

        private void RevisarMemorias()
        {
            // Solo en la pantalla de inicio de sesion, a la vista y sin otro dialogo encima.
            if (comparandoMemorias || IsDisposed || !Visible || OwnedForms.Length > 0)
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
                    Log.Aviso("Kiosco: no se pudo revisar las memorias conectadas: " + ex.Message);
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

                Log.Aviso("Memoria de emergencia reconocida al conectarla en el inicio de sesion: " + (tarea.Result.Value == 0
                    ? "la que se autorizo al instalar este equipo" : "la n.o " + tarea.Result.Value) + ".");
                LiberarPorEmergencia();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }
    }
}
