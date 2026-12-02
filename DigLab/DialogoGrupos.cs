using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DigLab.conexion;
using DigLab.Infraestructura;
using DrawingFont = System.Drawing.Font;

namespace DigLab
{
    /// <summary>
    /// «Grupos y administradores» (db/31, pedido del 2026-11-23): solo la administracion
    /// general (master). Master -> grupos de laboratorios -> administradores y personas
    /// responsables de cada grupo. A la izquierda los grupos; a la derecha, del elegido, sus
    /// laboratorios (marcados) y quien esta en el. Cada cambio se guarda al momento, con su
    /// renglon del historial; los que dan o quitan acceso a alguien piden la contrasena.
    /// </summary>
    internal class DialogoGrupos : Form
    {
        private const int Ancho = 1100;
        private const int Izquierda = 24;
        private const int AnchoGrupos = 300;
        private const int Derecha = Izquierda + AnchoGrupos + 20;
        private const int AnchoDerecha = Ancho - Derecha - 24;
        private static readonly Color Gris = Color.FromArgb(90, 90, 90);
        // Mas oscura que EstiloHorarios.LineaSuave: aqui tiene que verse que botones van con que cuadro.
        private static readonly Color ColorLinea = Color.FromArgb(200, 209, 203);
        // La ultima fila de botones de las dos columnas ("Borrar grupo" y los de las cuentas).
        private const int FilaBotones = 522;

        private readonly ListBox lstGrupos;
        private readonly Label lblLaboratorios;
        private readonly CheckedListBox chkLaboratorios;
        private readonly Label lblCuentas;
        private readonly DataGridView gridCuentas;
        private readonly Label lblMaster;
        private readonly Label lblError;
        private readonly Button btnRenombrar;
        private readonly Button btnBorrar;
        private readonly Button btnAgregar;
        private readonly Button btnQuitar;
        private readonly Button btnEditar;
        private readonly Button btnNuevoAdmin;
        private MapaDeGrupos mapa = new MapaDeGrupos();
        // Mientras se llena la lista de laboratorios, marcar no es un cambio del usuario.
        private bool llenando;

        public static void Mostrar(IWin32Window dueno)
        {
            using (DialogoGrupos dialogo = new DialogoGrupos())
            {
                dialogo.ShowDialog(dueno);
            }
        }

        private DialogoGrupos()
        {
            EstiloHorarios.PrepararDialogo(this, "Grupos y administradores", new Size(Ancho, 652));
            Controls.Add(EstiloAdmin.TituloDialogo("Grupos y administradores", 600));
            Controls.Add(new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = Gris,
                Location = new Point(Izquierda, 56),
                Size = new Size(Ancho - 48, 40),
                Text = "Cada administrador de un grupo solo ve y cambia los laboratorios de su grupo; los del mismo grupo comparten todo. "
                    + "La administración general (master) son las cuentas de «Masters...» y ve todo. Los cambios se guardan al momento."
            });

            // Los grupos.
            Controls.Add(EstiloHorarios.CrearEtiqueta("Grupos", new Point(Izquierda, 104)));
            lstGrupos = new ListBox
            {
                Font = new DrawingFont("Century Gothic", 10.5F),
                IntegralHeight = false,
                ItemHeight = 22,
                Location = new Point(Izquierda, 128),
                Size = new Size(AnchoGrupos, 338)
            };
            lstGrupos.SelectedIndexChanged += (s, e) => MostrarGrupo();
            Controls.Add(lstGrupos);
            Button btnNuevo = EstiloHorarios.CrearBoton("Nuevo grupo...", new Point(Izquierda, 476), new Size(145, 38));
            btnNuevo.Click += (s, e) => NuevoGrupo();
            btnRenombrar = EstiloHorarios.CrearBoton("Renombrar...", new Point(Izquierda + 155, 476), new Size(145, 38));
            btnRenombrar.Click += (s, e) => RenombrarGrupo();
            btnBorrar = EstiloAdmin.Peligroso(EstiloHorarios.CrearBoton("Borrar grupo", new Point(Izquierda, FilaBotones), new Size(145, 38)));
            btnBorrar.Click += (s, e) => BorrarGrupo();
            Controls.AddRange(new Control[] { btnNuevo, btnRenombrar, btnBorrar });

            // Lineas que dicen que botones son de que cuadro (pedido del 2026-11-24: "confunde un poco"):
            // una vertical entre los grupos y lo del grupo elegido, y otra entre sus laboratorios y sus cuentas.
            Controls.Add(Linea(new Point(Derecha - 11, 104), new Size(1, FilaBotones + 38 - 104)));
            Controls.Add(Linea(new Point(Derecha, 300), new Size(AnchoDerecha, 1)));

            // Sus laboratorios.
            lblLaboratorios = EstiloHorarios.CrearEtiqueta("Laboratorios del grupo", new Point(Derecha, 104));
            lblLaboratorios.AutoSize = false;
            lblLaboratorios.Size = new Size(AnchoDerecha, 22);
            Controls.Add(lblLaboratorios);
            chkLaboratorios = new CheckedListBox
            {
                CheckOnClick = true,
                Font = new DrawingFont("Century Gothic", 10F),
                IntegralHeight = false,
                Location = new Point(Derecha, 128),
                Size = new Size(AnchoDerecha, 160),
                MultiColumn = true,
                ColumnWidth = AnchoDerecha / 2 - 4
            };
            chkLaboratorios.ItemCheck += CambiarLaboratorio;
            Controls.Add(chkLaboratorios);

            // Quien esta en el.
            lblCuentas = EstiloHorarios.CrearEtiqueta("Administradores y responsables del grupo", new Point(Derecha, 312));
            lblCuentas.AutoSize = false;
            lblCuentas.Size = new Size(AnchoDerecha, 22);
            Controls.Add(lblCuentas);
            // Cuatro renglones a la vista (con 132 px se veian dos y medio).
            gridCuentas = EstiloHorarios.CrearGrid(new Point(Derecha, 336), new Size(AnchoDerecha, FilaBotones - 10 - 336));
            gridCuentas.Columns.Add("nombre", "Nombre");
            gridCuentas.Columns.Add("numero", "Usuario");
            gridCuentas.Columns.Add("tipo", "Cuenta");
            gridCuentas.Columns.Add("estado", "Estado");
            // "Responsable (solo ve)" entero.
            EstiloHorarios.Pesos(gridCuentas, 270, 130, 210, 100);
            gridCuentas.SelectionChanged += (s, e) => ActivarBotonesDeCuenta();
            // Doble clic: como "Editar..." (un administrador se edita aqui; una responsable, en Docentes).
            gridCuentas.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) EditarCuenta(); };
            Controls.Add(gridCuentas);
            btnAgregar = EstiloHorarios.CrearBoton("Agregar al grupo...", new Point(Derecha, FilaBotones), new Size(180, 38));
            btnAgregar.Click += (s, e) => AgregarCuenta();
            btnQuitar = EstiloHorarios.CrearBoton("Quitar del grupo...", new Point(Derecha + 190, FilaBotones), new Size(170, 38));
            btnQuitar.Click += (s, e) => QuitarCuenta();
            btnEditar = EstiloHorarios.CrearBoton("Editar...", new Point(Derecha + 370, FilaBotones), new Size(110, 38));
            btnEditar.Click += (s, e) => EditarCuenta();
            btnEditar.Enabled = false;
            btnNuevoAdmin = EstiloHorarios.CrearBoton("Registrar administrador...", new Point(Derecha + AnchoDerecha - 230, FilaBotones), new Size(230, 38));
            btnNuevoAdmin.Click += (s, e) => RegistrarAdministrador();
            Controls.AddRange(new Control[] { btnAgregar, btnQuitar, btnEditar, btnNuevoAdmin });

            // Abajo, de lado a lado: no son de un cuadro sino de toda la ventana (quien es la
            // administracion general y lo que salio de cualquier cambio), junto a Cerrar.
            int pie = FilaBotones + 38 + 14;
            Controls.Add(Linea(new Point(Izquierda, pie), new Size(Ancho - 2 * Izquierda, 1)));
            // «Masters...» (DigLab 1.4.2): quienes son la administracion general, junto a la linea que los nombra.
            int anchoPie = Ancho - 2 * Izquierda - 120 - 20 - 130 - 10;
            Button btnMasters = EstiloHorarios.CrearBoton("Masters...", new Point(Ancho - 24 - 120 - 10 - 130, pie + 18), new Size(130, 40));
            btnMasters.Click += (s, e) => ElegirMasters();
            Controls.Add(btnMasters);
            lblMaster = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = EstiloAdmin.TextoSecundario,
                Location = new Point(Izquierda, pie + 10),
                Size = new Size(anchoPie, 22)
            };
            Controls.Add(lblMaster);
            lblError = EstiloAdmin.LineaError(new Point(Izquierda, pie + 34), anchoPie, 36);
            Controls.Add(lblError);

            Button btnCerrar = EstiloHorarios.CrearBoton("Cerrar", new Point(Ancho - 24 - 120, pie + 18), new Size(120, 40));
            btnCerrar.DialogResult = DialogResult.Cancel;
            CancelButton = btnCerrar;
            Controls.Add(btnCerrar);
            ClientSize = new Size(Ancho, ClientSize.Height + EstiloAdmin.AireBajoBotones);

            Shown += (s, e) =>
            {
                // La primera vez con la 1.4.2, la lista de masters se fija con los de hoy (GruposDatos).
                try
                {
                    GruposDatos.FijarListaDeMasters();
                }
                catch (Exception ex)
                {
                    Log.Error("Fijar la lista de masters", ex);
                }

                Leer(null);
            };
        }

        private static Label Linea(Point posicion, Size tamano)
        {
            return new Label { AutoSize = false, BackColor = ColorLinea, Location = posicion, Size = tamano };
        }

        private GrupoInfo GrupoElegido()
        {
            ElementoGrupo elemento = lstGrupos.SelectedItem as ElementoGrupo;
            return elemento == null ? null : elemento.Grupo;
        }

        /// <summary>Un renglon de la lista de grupos: "Edificio A  (3 laboratorios, 2 cuentas)".</summary>
        private sealed class ElementoGrupo
        {
            public GrupoInfo Grupo;
            public string Texto;

            public override string ToString()
            {
                return Texto;
            }
        }

        private CuentaDeGrupo CuentaElegida()
        {
            return gridCuentas.CurrentRow == null ? null : gridCuentas.CurrentRow.Tag as CuentaDeGrupo;
        }

        private string NombreDe(int? grupo)
        {
            GrupoInfo g = grupo.HasValue ? mapa.Grupos.FirstOrDefault(x => x.Id == grupo.Value) : null;
            return g == null ? null : g.Nombre;
        }

        /// <summary>Vuelve a leer todo y deja elegido ese grupo (o el que estaba).</summary>
        /// <summary>Vuelve a leer los grupos. False si no pudo: el aviso rojo ya lo dice y no se tapa con un «listo».</summary>
        private bool Leer(int? elegir)
        {
            int? antes = elegir ?? GrupoElegido()?.Id;
            try
            {
                Cursor = Cursors.WaitCursor;
                mapa = GruposDatos.Leer();
            }
            catch (ErrorDeDatos ex)
            {
                lblError.ForeColor = RojoError;
                lblError.Text = ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                Log.Error("Leer los grupos de laboratorios", ex);
                lblError.ForeColor = RojoError;
                lblError.Text = AvisoDeFalloAdmin.Texto("No se pudieron leer los grupos", ex);
                return false;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            lstGrupos.BeginUpdate();
            lstGrupos.Items.Clear();
            foreach (GrupoInfo grupo in mapa.Grupos)
            {
                int laboratorios = mapa.Laboratorios.Count(l => l.Grupo == grupo.Id);
                int cuentas = mapa.Cuentas.Count(c => c.Grupo == grupo.Id && c.Activo);
                lstGrupos.Items.Add(new ElementoGrupo
                {
                    Grupo = grupo,
                    Texto = grupo.Nombre + "  (" + laboratorios + (laboratorios == 1 ? " lab., " : " labs., ")
                        + cuentas + (cuentas == 1 ? " cuenta)" : " cuentas)")
                });
            }

            lstGrupos.EndUpdate();
            int indice = antes.HasValue ? mapa.Grupos.FindIndex(g => g.Id == antes.Value) : -1;
            lstGrupos.SelectedIndex = indice >= 0 ? indice : (mapa.Grupos.Count > 0 ? 0 : -1);

            List<CuentaDeGrupo> masters = mapa.Cuentas.Where(c => c.EsMaster && c.Activo).ToList();
            lblMaster.Text = "Administración general (master): " + (masters.Count == 0 ? "nadie" : string.Join(", ", masters.Select(c => c.Nombre)))
                + ". Laboratorios sin grupo: " + mapa.Laboratorios.Count(l => !l.Grupo.HasValue) + ".";
            MostrarGrupo();
            return true;
        }

        /// <summary>Los laboratorios y las cuentas del grupo elegido.</summary>
        private void MostrarGrupo()
        {
            GrupoInfo grupo = GrupoElegido();
            bool hay = grupo != null;
            btnRenombrar.Enabled = hay;
            btnBorrar.Enabled = hay;
            btnAgregar.Enabled = hay;
            btnNuevoAdmin.Enabled = hay;
            chkLaboratorios.Enabled = hay;

            llenando = true;
            chkLaboratorios.BeginUpdate();
            chkLaboratorios.Items.Clear();
            foreach (LaboratorioDeGrupo laboratorio in mapa.Laboratorios)
            {
                string otro = laboratorio.Grupo.HasValue && (!hay || laboratorio.Grupo.Value != grupo.Id) ? NombreDe(laboratorio.Grupo) : null;
                string texto = laboratorio.Nombre + (laboratorio.Activo ? "" : " (deshabilitado)") + (otro != null ? "  — en «" + otro + "»" : "");
                chkLaboratorios.Items.Add(texto, hay && laboratorio.Grupo == grupo.Id);
            }

            chkLaboratorios.EndUpdate();
            llenando = false;

            gridCuentas.Rows.Clear();
            if (hay)
            {
                lblLaboratorios.Text = "Laboratorios del grupo «" + grupo.Nombre + "» (marca los suyos)";
                lblCuentas.Text = "Administradores y responsables del grupo «" + grupo.Nombre + "»";
                foreach (CuentaDeGrupo cuenta in mapa.Cuentas.Where(c => c.Grupo == grupo.Id))
                {
                    int fila = gridCuentas.Rows.Add(cuenta.Nombre, cuenta.Numero,
                        cuenta.EsAdministrador ? "Administrador" : "Responsable (solo ve)", cuenta.Activo ? "Activa" : "De baja");
                    gridCuentas.Rows[fila].Tag = cuenta;
                }

                if (gridCuentas.Rows.Count == 0)
                {
                    ListaDigLab.PonerTextoVacio(gridCuentas, "Nadie todavía: «Agregar al grupo...» o «Registrar administrador...».");
                }
            }
            else
            {
                lblLaboratorios.Text = "Laboratorios del grupo";
                lblCuentas.Text = "Administradores y responsables del grupo";
                ListaDigLab.PonerTextoVacio(gridCuentas, mapa.Grupos.Count == 0 ? "Todavía no hay grupos: empieza con «Nuevo grupo...»." : "Elige un grupo.");
            }

            ActivarBotonesDeCuenta();
        }

        /// <summary>"Quitar" y "Editar" con cualquier cuenta elegida ("Editar" con una responsable dice donde se edita).</summary>
        private void ActivarBotonesDeCuenta()
        {
            CuentaDeGrupo cuenta = CuentaElegida();
            btnQuitar.Enabled = cuenta != null;
            if (btnEditar != null)
            {
                // Tambien con una responsable: en gris no decia por que; asi dice donde se edita (EditarCuenta).
                btnEditar.Enabled = cuenta != null;
            }
        }

        private void NuevoGrupo()
        {
            if (Permisos.Bloquear(this, "Crear un grupo de laboratorios")) return;
            string nombre = DialogoNombreGrupo.Pedir(this, null);
            if (nombre == null)
            {
                return;
            }

            try
            {
                int id = GruposDatos.CrearGrupo(nombre);
                lblError.Text = "";
                if (Leer(id))
                    Listo("Grupo «" + nombre + "» creado. Ahora marca sus laboratorios y agrega a sus administradores.");
            }
            catch (Exception ex)
            {
                Fallo("Crear el grupo", ex);
            }
        }

        private void RenombrarGrupo()
        {
            GrupoInfo grupo = GrupoElegido();
            if (grupo == null || Permisos.Bloquear(this, "Cambiar el nombre de un grupo de laboratorios")) return;
            string nombre = DialogoNombreGrupo.Pedir(this, grupo.Nombre);
            if (nombre == null || nombre == grupo.Nombre)
            {
                return;
            }

            try
            {
                GruposDatos.RenombrarGrupo(grupo.Id, grupo.Nombre, nombre);
                lblError.Text = "";
                if (Leer(grupo.Id))
                    Listo("Ahora se llama «" + nombre + "».");
            }
            catch (Exception ex)
            {
                Fallo("Cambiar el nombre del grupo", ex);
            }
        }

        private void BorrarGrupo()
        {
            GrupoInfo grupo = GrupoElegido();
            if (grupo == null || Permisos.Bloquear(this, "Borrar un grupo de laboratorios")) return;
            int laboratorios = mapa.Laboratorios.Count(l => l.Grupo == grupo.Id);
            if (!DialogoConfirmacion.Preguntar(this, "Borrar grupo", "¿Borrar el grupo «" + grupo.Nombre + "»?",
                laboratorios == 0 ? "No tiene laboratorios." : "Sus " + laboratorios + (laboratorios == 1 ? " laboratorio queda" : " laboratorios quedan")
                    + " sin grupo: solo los verá la administración general hasta que los pases a otro grupo.",
                "Borrar"))
            {
                return;
            }

            try
            {
                GruposDatos.BorrarGrupo(grupo.Id, grupo.Nombre);
                lblError.Text = "";
                if (Leer(null))
                    Listo("Se borró el grupo «" + grupo.Nombre + "».");
            }
            catch (Exception ex)
            {
                Fallo("Borrar el grupo", ex);
            }
        }

        /// <summary>Marcar o desmarcar un laboratorio: lo pone en el grupo elegido o lo deja sin grupo.</summary>
        private void CambiarLaboratorio(object sender, ItemCheckEventArgs e)
        {
            GrupoInfo grupo = GrupoElegido();
            if (llenando || grupo == null || e.Index < 0 || e.Index >= mapa.Laboratorios.Count)
            {
                return;
            }

            LaboratorioDeGrupo laboratorio = mapa.Laboratorios[e.Index];
            bool meter = e.NewValue == CheckState.Checked;
            const string Accion = "Cambiar el grupo de un laboratorio";
            if (Permisos.Bloquear(this, Accion))
            {
                e.NewValue = e.CurrentValue;
                return;
            }

            string antes = NombreDe(laboratorio.Grupo);
            if (meter && antes != null && !DialogoConfirmacion.Preguntar(this, "Cambiar de grupo",
                "¿Pasar «" + laboratorio.Nombre + "» de «" + antes + "» a «" + grupo.Nombre + "»?",
                "Los administradores de «" + antes + "» dejarán de verlo, y lo verán los de «" + grupo.Nombre + "».", "Pasar", false))
            {
                e.NewValue = e.CurrentValue;
                return;
            }

            // Quitarlo tambien se pregunta (pedido del 2026-11-24): con un solo clic se iba sin querer.
            if (!meter && !DialogoConfirmacion.Preguntar(this, "Quitar del grupo",
                "¿Quitar «" + laboratorio.Nombre + "» de «" + grupo.Nombre + "»?",
                "Los administradores de «" + grupo.Nombre + "» dejarán de verlo. Quedará sin grupo: solo lo verá la administración general.", "Quitar"))
            {
                e.NewValue = e.CurrentValue;
                return;
            }

            string hecho = meter ? "«" + laboratorio.Nombre + "» ya es de «" + grupo.Nombre + "»." : "«" + laboratorio.Nombre + "» quedó sin grupo.";
            try
            {
                GruposDatos.PonerLaboratorio(laboratorio.Id, laboratorio.Nombre, meter ? grupo.Id : (int?)null, antes, meter ? grupo.Nombre : null);
                lblError.Text = "";
            }
            catch (Exception ex)
            {
                e.NewValue = e.CurrentValue;
                Fallo(Accion, ex);
                return;
            }

            // Despues de que la lista termine de marcarse: Leer la vuelve a llenar.
            BeginInvoke((Action)(() =>
            {
                if (Leer(grupo.Id))
                    Listo(hecho);
            }));
        }

        private void AgregarCuenta()
        {
            GrupoInfo grupo = GrupoElegido();
            if (grupo == null || Permisos.Bloquear(this, "Cambiar el grupo de un administrador o de una persona responsable")) return;
            List<CuentaDeGrupo> fuera = mapa.Cuentas.Where(c => c.Activo && c.Grupo != grupo.Id).ToList();
            CuentaDeGrupo cuenta = DialogoElegirCuenta.Elegir(this, grupo.Nombre, fuera, NombreDe);
            if (cuenta == null)
            {
                return;
            }

            string antes = NombreDe(cuenta.Grupo);
            string detalle = cuenta.EsMaster
                ? cuenta.Nombre + " deja de ser administración general: solo verá y cambiará los laboratorios de «" + grupo.Nombre + "»."
                : antes != null
                    ? cuenta.Nombre + " deja de ver «" + antes + "» y pasa a ver solo los laboratorios de «" + grupo.Nombre + "»."
                    : cuenta.Nombre + " pasa a ver solo los laboratorios de «" + grupo.Nombre + "».";
            if (!DialogoContrasenaAdmin.Confirmar(this, "¿Agregar a " + cuenta.Nombre + " al grupo «" + grupo.Nombre + "»?",
                detalle + " Lo verá la próxima vez que entre.", "Agregar", "Cambiar el grupo de una cuenta"))
            {
                return;
            }

            try
            {
                GruposDatos.PonerCuenta(cuenta.Id, cuenta.Nombre, grupo.Id, antes, grupo.Nombre);
                lblError.Text = "";
                if (Leer(grupo.Id))
                    Listo(cuenta.Nombre + " ya está en «" + grupo.Nombre + "».");
            }
            catch (Exception ex)
            {
                Fallo("Agregar al grupo", ex);
            }
        }

        private void QuitarCuenta()
        {
            GrupoInfo grupo = GrupoElegido();
            CuentaDeGrupo cuenta = CuentaElegida();
            if (grupo == null || cuenta == null || Permisos.Bloquear(this, "Cambiar el grupo de un administrador o de una persona responsable")) return;
            string detalle = !cuenta.EsAdministrador
                ? "Sin grupo, " + cuenta.Nombre + " verá todos los laboratorios (sin poder cambiar nada)."
                : mapa.ConListaDeMasters
                    ? "Sin grupo, " + cuenta.Nombre + " no podrá entrar a DigLab hasta que lo agregues a otro grupo o lo marques en «Masters...». "
                      + "Si solo quieres cambiarlo de grupo, usa «Agregar al grupo...» en el otro grupo."
                    : "Sin grupo, " + cuenta.Nombre + " pasa a ser administración general (master): verá y cambiará TODOS los laboratorios, "
                      + "y podrá manejar los grupos. Si solo quieres cambiarlo de grupo, usa «Agregar al grupo...» en el otro grupo.";
            if (!DialogoContrasenaAdmin.Confirmar(this, "¿Quitar a " + cuenta.Nombre + " del grupo «" + grupo.Nombre + "»?",
                detalle, "Quitar del grupo", "Quitar a una cuenta de su grupo"))
            {
                return;
            }

            try
            {
                GruposDatos.PonerCuenta(cuenta.Id, cuenta.Nombre, null, grupo.Nombre, null);
                lblError.Text = "";
                if (Leer(grupo.Id))
                    Listo(cuenta.Nombre + " ya no está en «" + grupo.Nombre + "»"
                    + (!cuenta.EsAdministrador ? "." : mapa.ConListaDeMasters ? ": no podrá entrar hasta que esté en un grupo o sea master." : ": ahora es administración general."));
            }
            catch (Exception ex)
            {
                Fallo("Quitar del grupo", ex);
            }
        }

        /// <summary>Una cuenta de administrador nueva, ya dentro del grupo elegido.</summary>
        private void RegistrarAdministrador()
        {
            GrupoInfo grupo = GrupoElegido();
            if (grupo == null || Permisos.Bloquear(this, "Registrar un administrador")) return;
            string numero;
            using (DialogoUsuario dialogo = new DialogoUsuario(new AdministradoresDatos(), null, 0))
            {
                dialogo.Text = "Registrar administrador del grupo «" + grupo.Nombre + "»";
                if (dialogo.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                numero = dialogo.IdentificadorGuardado;
            }

            try
            {
                GruposDatos.PonerCuentaNueva(numero, grupo.Id, grupo.Nombre);
                lblError.Text = "";
                if (Leer(grupo.Id))
                    Listo("Se registró la cuenta " + numero + " como administrador de «" + grupo.Nombre + "». Ya puede entrar con su contraseña.");
                return;
            }
            catch (Exception ex)
            {
                // La cuenta ya se creo: sin grupo no entra (o, sin lista de masters, seria master). Se avisa fuerte.
                Fallo(mapa.ConListaDeMasters
                    ? "Poner en el grupo al administrador nuevo (la cuenta ya existe y, sin grupo, no puede entrar: agrégala al grupo)"
                    : "Poner en el grupo al administrador nuevo (la cuenta ya existe y, sin grupo, es administración general: agrégala al grupo)", ex);
            }

            Leer(grupo.Id);
        }

        private static readonly Color VerdeListo = Color.FromArgb(0, 120, 60);
        private static readonly Color RojoError = Color.FromArgb(190, 30, 30);

        /// <summary>
        /// El usuario, el nombre y la contrasena de un administrador del grupo (pedido del 2026-11-24):
        /// no dependen del SIIA, asi que el master los cambia cuando quiera. Si cambia el usuario, entra
        /// con el nuevo la proxima vez que inicie sesion. Las responsables se editan en Docentes.
        /// </summary>
        private void EditarCuenta()
        {
            GrupoInfo grupo = GrupoElegido();
            CuentaDeGrupo cuenta = CuentaElegida();
            if (grupo == null || cuenta == null) return;
            if (!cuenta.EsAdministrador)
            {
                // Con «Editar...» o doble clic en una responsable: se edita en Docentes, no aqui.
                lblError.ForeColor = Gris;
                lblError.Text = "A las personas responsables se les edita en Docentes › «Responsables de laboratorio...».";
                return;
            }

            if (Permisos.Bloquear(this, "Editar un administrador")) return;
            UsuarioInfo existente;
            try
            {
                existente = GruposDatos.LeerAdministrador(cuenta.Id);
            }
            catch (Exception ex)
            {
                Fallo("Leer la cuenta de " + cuenta.Nombre, ex);
                return;
            }

            if (existente == null)
            {
                Leer(grupo.Id);
                lblError.ForeColor = RojoError;
                lblError.Text = cuenta.Nombre + " ya no es administrador o se borró su cuenta mientras tanto.";
                return;
            }

            string usuario;
            string nombre;
            using (DialogoUsuario dialogo = new DialogoUsuario(new AdministradoresDatos(), existente, 0))
            {
                dialogo.Text = "Editar administrador del grupo «" + grupo.Nombre + "»";
                if (dialogo.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                usuario = dialogo.IdentificadorGuardado;
                nombre = dialogo.NombreGuardado;
            }

            lblError.Text = "";
            bool releido = Leer(grupo.Id);
            // Sin distinguir mayusculas, como la base: "Ana" y "ana" son la misma cuenta.
            bool otroUsuario = !string.Equals(usuario, existente.Matricula, StringComparison.OrdinalIgnoreCase);
            if (releido) Listo("Se guardaron los cambios de " + nombre + (otroUsuario ? ": ahora entra con el usuario " + usuario + "." : "."));
            if (otroUsuario)
            {
                // Su sesion abierta sigue con el usuario de antes (Datos_User): no le aceptaria la
                // contrasena para los cambios y, a los 3 intentos, la cerraria.
                MessageBox.Show(this, "Desde ahora " + nombre + " entra con el usuario " + usuario + "." + Environment.NewLine + Environment.NewLine
                    + "Si tiene DigLab abierto, que cierre sesión y vuelva a entrar con él: hasta entonces, "
                    + "DigLab no le aceptará su contraseña cuando se la pida para un cambio.",
                    "Usuario cambiado", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        /// <summary>
        /// «Masters...» (pedido del 2026-11-30, DigLab 1.4.2): quienes son la administracion general.
        /// Uno que estaba en un grupo sale de el; uno que deja de serlo se queda sin grupo y no entra
        /// hasta que lo metan en uno. Pide la contrasena, como lo demas que da o quita acceso.
        /// </summary>
        private void ElegirMasters()
        {
            const string Accion = "Elegir quién es la administración general (master)";
            if (Permisos.Bloquear(this, Accion)) return;
            List<CuentaDeGrupo> administradores = mapa.Cuentas.Where(c => c.EsAdministrador && c.Activo).ToList();
            HashSet<int> elegidos = DialogoMasters.Elegir(this, administradores, NombreDe);
            if (elegidos == null)
            {
                return;
            }

            List<CuentaDeGrupo> entran = administradores.Where(c => elegidos.Contains(c.Id) && !c.EsMaster).ToList();
            List<CuentaDeGrupo> salen = administradores.Where(c => !elegidos.Contains(c.Id) && c.EsMaster).ToList();
            if (entran.Count == 0 && salen.Count == 0)
            {
                return;
            }

            List<string> cambios = new List<string>();
            foreach (CuentaDeGrupo cuenta in entran)
            {
                cambios.Add(cuenta.Nombre + " pasa a ser master" + (cuenta.Grupo.HasValue ? " y sale de «" + NombreDe(cuenta.Grupo) + "»" : "") + ".");
            }

            foreach (CuentaDeGrupo cuenta in salen)
            {
                cambios.Add(cuenta.Nombre + " deja de ser master: no podrá entrar hasta que lo agregues a un grupo.");
            }

            if (!DialogoContrasenaAdmin.Confirmar(this, "¿Cambiar la administración general (master)?", string.Join(" ", cambios), "Guardar", Accion))
            {
                return;
            }

            try
            {
                GruposDatos.GuardarMasters(elegidos);
                lblError.Text = "";
                if (Leer(null))
                    Listo("La administración general (master) ahora es: "
                        + string.Join(", ", administradores.Where(c => elegidos.Contains(c.Id)).Select(c => c.Nombre)) + ". Lo verán la próxima vez que entren.");
            }
            catch (Exception ex)
            {
                Fallo(Accion, ex);
            }
        }

        /// <summary>Lo que salio bien, en verde en la linea de avisos (criterio "operacion exitosa").</summary>
        private void Listo(string texto)
        {
            lblError.ForeColor = VerdeListo;
            lblError.Text = "✓ " + texto;
        }

        private void Fallo(string accion, Exception ex)
        {
            lblError.ForeColor = RojoError;
            if (ex is ErrorDeDatos)
            {
                lblError.Text = ex.Message;
                return;
            }

            Log.Error("Grupos y administradores: " + accion, ex);
            lblError.Text = AvisoDeFalloAdmin.Texto("No se pudo " + char.ToLower(accion[0]) + accion.Substring(1), ex);
        }
    }

    /// <summary>El nombre de un grupo, nuevo o para cambiarlo.</summary>
    internal class DialogoNombreGrupo : Form
    {
        private readonly TextBox txtNombre;
        private readonly Label lblError;

        public static string Pedir(IWin32Window dueno, string actual)
        {
            using (DialogoNombreGrupo dialogo = new DialogoNombreGrupo(actual))
            {
                return dialogo.ShowDialog(dueno) == DialogResult.OK ? dialogo.Nombre : null;
            }
        }

        public string Nombre { get; private set; }

        private DialogoNombreGrupo(string actual)
        {
            bool nuevo = actual == null;
            EstiloHorarios.PrepararDialogo(this, nuevo ? "Nuevo grupo" : "Renombrar grupo", new Size(520, 300));
            Controls.Add(EstiloAdmin.TituloDialogo(nuevo ? "Nuevo grupo de laboratorios" : "Cambiar el nombre de «" + actual + "»", 472));
            Controls.Add(EstiloHorarios.CrearEtiqueta("Nombre *", new Point(24, 62)));
            txtNombre = EstiloHorarios.CrearTexto(new Point(24, 85), 472);
            txtNombre.MaxLength = 80;
            txtNombre.Text = actual ?? "";
            txtNombre.TextChanged += (s, e) => { txtNombre.BackColor = SystemColors.Window; lblError.Text = ""; };
            Controls.Add(txtNombre);
            Controls.Add(new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = Color.FromArgb(80, 80, 80),
                Location = new Point(24, 122),
                Size = new Size(472, 44),
                Text = nuevo ? "Por ejemplo, «Edificio A» o «Redes y telecomunicaciones». Después marca sus laboratorios y agrega a sus administradores." : ""
            });
            lblError = EstiloAdmin.LineaError(new Point(24, 170), 472, 40);
            Controls.Add(lblError);
            EstiloAdmin.BotonesDialogo(this, nuevo ? "Crear" : "Cambiar nombre", Guardar);
            ActiveControl = txtNombre;
        }

        private void Guardar()
        {
            string nombre = string.Join(" ", txtNombre.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            if (nombre.Length == 0)
            {
                lblError.Text = "Escribe el nombre del grupo.";
                txtNombre.BackColor = EstiloAdmin.FondoError;
                txtNombre.Focus();
                return;
            }

            Nombre = nombre;
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>
    /// Quienes son la administracion general (DigLab 1.4.2): los administradores activos, marcados los
    /// que hoy son master. Devuelve los ids marcados, o null si se cancela. Siempre al menos uno, y
    /// quien tiene la sesion no se puede desmarcar (GruposDatos.GuardarMasters lo vuelve a comprobar).
    /// </summary>
    internal class DialogoMasters : Form
    {
        private readonly CheckedListBox lista;
        private readonly List<CuentaDeGrupo> cuentas;
        private readonly Label lblError;

        public static HashSet<int> Elegir(IWin32Window dueno, List<CuentaDeGrupo> cuentas, Func<int?, string> nombreDeGrupo)
        {
            using (DialogoMasters dialogo = new DialogoMasters(cuentas, nombreDeGrupo))
            {
                return dialogo.ShowDialog(dueno) == DialogResult.OK ? dialogo.Elegidos : null;
            }
        }

        public HashSet<int> Elegidos { get; private set; }

        private DialogoMasters(List<CuentaDeGrupo> cuentas, Func<int?, string> nombreDeGrupo)
        {
            this.cuentas = cuentas;
            EstiloHorarios.PrepararDialogo(this, "Masters", new Size(620, 500));
            Controls.Add(EstiloAdmin.TituloDialogo("Administración general (master)", 572));
            Controls.Add(new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = Color.FromArgb(80, 80, 80),
                Location = new Point(24, 58),
                Size = new Size(572, 58),
                Text = "Marca las cuentas que son master: ven todo y manejan los grupos, las versiones y lo de toda la escuela. "
                    + "Un administrador sin grupo que no es master no puede entrar. Si marcas a uno que está en un grupo, sale de él."
            });
            lista = new CheckedListBox
            {
                CheckOnClick = true,
                Font = new DrawingFont("Century Gothic", 10F),
                IntegralHeight = false,
                Location = new Point(24, 122),
                Size = new Size(572, 240)
            };
            foreach (CuentaDeGrupo cuenta in cuentas)
            {
                string donde = cuenta.EsMaster ? "master" : cuenta.Grupo.HasValue ? "en «" + nombreDeGrupo(cuenta.Grupo) + "»" : "sin grupo (no puede entrar)";
                lista.Items.Add(cuenta.Nombre + "  (" + cuenta.Numero + ") — " + donde, cuenta.EsMaster);
            }

            lista.ItemCheck += (s, e) => lblError.Text = "";
            Controls.Add(lista);
            lblError = EstiloAdmin.LineaError(new Point(24, 368), 572, 40);
            Controls.Add(lblError);
            EstiloAdmin.BotonesDialogo(this, "Guardar", Aceptar);
            ActiveControl = lista;
        }

        private void Aceptar()
        {
            HashSet<int> elegidos = new HashSet<int>();
            for (int i = 0; i < cuentas.Count; i++)
            {
                if (lista.GetItemChecked(i))
                {
                    elegidos.Add(cuentas[i].Id);
                }
            }

            if (elegidos.Count == 0)
            {
                lblError.Text = "Marca al menos una cuenta: la escuela no puede quedarse sin master.";
                return;
            }

            CuentaDeGrupo yo = cuentas.FirstOrDefault(c => string.Equals(c.Numero, Datos_User.getUser() ?? "", StringComparison.OrdinalIgnoreCase));
            if (yo != null && !elegidos.Contains(yo.Id))
            {
                lblError.Text = "No puedes quitarte a ti mismo: pídeselo a otro master.";
                return;
            }

            Elegidos = elegidos;
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>A quien agregar a un grupo: los administradores y las personas responsables que no estan en el.</summary>
    internal class DialogoElegirCuenta : Form
    {
        private readonly ListBox lista;
        private readonly List<CuentaDeGrupo> cuentas;

        public static CuentaDeGrupo Elegir(IWin32Window dueno, string grupo, List<CuentaDeGrupo> cuentas, Func<int?, string> nombreDeGrupo)
        {
            using (DialogoElegirCuenta dialogo = new DialogoElegirCuenta(grupo, cuentas, nombreDeGrupo))
            {
                return dialogo.ShowDialog(dueno) == DialogResult.OK ? dialogo.Elegida : null;
            }
        }

        public CuentaDeGrupo Elegida { get; private set; }

        private DialogoElegirCuenta(string grupo, List<CuentaDeGrupo> cuentas, Func<int?, string> nombreDeGrupo)
        {
            this.cuentas = cuentas;
            EstiloHorarios.PrepararDialogo(this, "Agregar al grupo", new Size(620, 470));
            Controls.Add(EstiloAdmin.TituloDialogo("¿A quién agregar a «" + grupo + "»?", 572));
            Controls.Add(new Label
            {
                AutoSize = false,
                Font = new DrawingFont("Century Gothic", 9.5F),
                ForeColor = Color.FromArgb(80, 80, 80),
                Location = new Point(24, 58),
                Size = new Size(572, 40),
                Text = "Administradores y personas responsables de otros grupos o sin grupo. Las personas responsables se registran en Docentes › Responsables."
            });
            lista = new ListBox
            {
                Font = new DrawingFont("Century Gothic", 10F),
                IntegralHeight = false,
                Location = new Point(24, 104),
                Size = new Size(572, 250)
            };
            foreach (CuentaDeGrupo cuenta in cuentas)
            {
                string donde = cuenta.EsMaster ? "administración general (master)"
                    : cuenta.Grupo.HasValue ? "en «" + nombreDeGrupo(cuenta.Grupo) + "»"
                    : cuenta.EsAdministrador ? "sin grupo (no puede entrar)" : "sin grupo";
                lista.Items.Add(cuenta.Nombre + "  (" + cuenta.Numero + ") — " + (cuenta.EsAdministrador ? "administrador" : "responsable") + ", " + donde);
            }

            if (cuentas.Count == 0)
            {
                lista.Items.Add("No hay más cuentas: usa «Registrar administrador...».");
                lista.Enabled = false;
            }

            lista.DoubleClick += (s, e) => Aceptar();
            Controls.Add(lista);
            EstiloAdmin.BotonesDialogo(this, "Elegir", Aceptar);
            ActiveControl = lista;
        }

        private void Aceptar()
        {
            if (cuentas.Count == 0 || lista.SelectedIndex < 0)
            {
                return;
            }

            Elegida = cuentas[lista.SelectedIndex];
            DialogResult = DialogResult.OK;
        }
    }
}
