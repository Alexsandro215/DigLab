using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using DigLab.conexion;
using iTextSharp.text;
using iTextSharp.text.pdf;
using iTextSharp.tool.xml;
using MySql.Data.MySqlClient;

namespace DigLab
{
    /// <summary>
    /// El PDF de la bitacora de una sesion: el encabezado de la plantilla
    /// (Resources\plantilla.html) con los logos y la tabla de alumnos. Lo usan
    /// Bitacoras (una sesion o un lote) y la bitacora de una clase
    /// (BitacoraSesion), que antes tenian cada una su copia. Debajo, si los hay,
    /// lo que reporto el profesor desde su panel (db/15) y las asistencias que dio
    /// a quien no pudo registrar (db/22): cada uno en su propia tabla, porque no
    /// son bitacoras de estudiantes.
    /// </summary>
    internal static class PdfBitacora
    {
        // La vista previa de Bitacoras lo genera en segundo plano mientras otra
        // ventana puede pedir el suyo: XMLWorker y sus listas compartidas, de uno en uno.
        private static readonly object Candado = new object();

        /// <summary>
        /// El PDF en destino (pdfDoc.Close lo cierra; ToArray de un MemoryStream sirve
        /// igual). dadas: las que cuentan de esa sesion (LectorDeDadas.DeLaSesion, con
        /// el nombre como en la tabla de bitacoras); reportes: lo que reporto su
        /// docente en esa sesion (ReportesProfesorDatos.DeLaSesion). Vacias o null, el
        /// PDF de siempre. Se puede llamar desde cualquier hilo (los datos ya leidos).
        /// </summary>
        public static void Escribir(EncabezadoPdfSesion datos, DataTable alumnos, IList<AsistenciaDada> dadas,
            IList<ReporteProfesor> reportes, Stream destino)
        {
            lock (Candado)
            {
                EscribirAhora(datos, alumnos, dadas, reportes, destino);
            }
        }

        private static void EscribirAhora(EncabezadoPdfSesion datos, DataTable alumnos, IList<AsistenciaDada> dadas,
            IList<ReporteProfesor> reportes, Stream destino)
        {
            // Lo que falta (el profesor y el grupo del uso libre), con un guion. La
            // plantilla se lee como XHTML: un '&' o un '<' en un nombre la romperia.
            string html = Properties.Resources.plantilla
                .Replace("@HORARIODEENTRADA", Xhtml(datos.HoraEntrada))
                .Replace("@HORARIODESALIDA", Xhtml(datos.HoraSalida))
                .Replace("@FECHA", Xhtml(datos.Fecha))
                .Replace("@PROFESOR", Xhtml(datos.Profesor))
                .Replace("@GRUPO", Xhtml(datos.Grupo))
                .Replace("@MATERIA", Xhtml(datos.Materia))
                .Replace("@LABORATORIO", Xhtml(datos.Laboratorio));

            // Abajo, el hueco para el pie: de que sesion es y "Pagina X de Y" en cada hoja.
            Document pdfDoc = new Document(PageSize.A4, 25, 25, 25, 44);
            PdfWriter writer = PdfWriter.GetInstance(pdfDoc, destino);
            writer.PageEvent = new ReporteAuditoriaPdf.PieDePagina(PieDeLaBitacora(datos));
            pdfDoc.Open();
            pdfDoc.AddTitle("Bitácora DigLab");
            pdfDoc.AddAuthor("DigLab");

            // Los logos van en posicion fija (y = 750), a los lados del titulo; el
            // titulo de la plantilla deja arriba el hueco para que no se encimen.
            AgregarLogo(pdfDoc, Properties.Resources.logoteschi, 470);
            AgregarLogo(pdfDoc, Properties.Resources.estadoMexico, 40);

            using (StringReader sr = new StringReader(html))
            {
                XMLWorkerHelper.GetInstance().ParseXHtml(writer, pdfDoc, sr);
            }

            TablaAlumnosPdf.AgregarResumen(pdfDoc, alumnos, reportes);
            TablaAlumnosPdf.Agregar(pdfDoc, alumnos);
            TablaAlumnosPdf.AgregarReportesDocente(pdfDoc, reportes);
            TablaAlumnosPdf.AgregarDadas(pdfDoc, dadas, alumnos);
            // Hasta abajo: lo que ya se resolvio y lo que falta.
            TablaAlumnosPdf.AgregarResueltas(pdfDoc, alumnos, reportes);
            pdfDoc.Close();
        }

        /// <summary>
        /// "DESARROLLO DE SOFTWARE · Lunes 23/11/2026, 10:00 a 12:00 · DigLab, 23/11/2026 15:20": en
        /// cada hoja, para que una hoja suelta diga de que sesion es y cuando se saco.
        /// </summary>
        private static string PieDeLaBitacora(EncabezadoPdfSesion datos)
        {
            List<string> partes = new List<string>();
            if (!string.IsNullOrWhiteSpace(datos.Laboratorio))
            {
                partes.Add(datos.Laboratorio.Trim());
            }

            string cuando = (datos.Fecha ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(datos.HoraEntrada) && !string.IsNullOrWhiteSpace(datos.HoraSalida))
            {
                cuando += (cuando.Length > 0 ? ", " : "") + datos.HoraEntrada.Trim() + " a " + datos.HoraSalida.Trim();
            }

            if (cuando.Length > 0)
            {
                partes.Add(cuando);
            }

            partes.Add("DigLab, " + System.DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
            return string.Join(" · ", partes);
        }

        /// <summary>
        /// "codigo_2026-09-29_0700_laboratorio_profesor.pdf": las partes vacias no se
        /// ponen y lo que Windows no admite en un nombre de archivo pasa a "_". La
        /// fecha va como aaaa-mm-dd para que los archivos se ordenen solos.
        /// </summary>
        public static string NombreArchivo(params string[] partes)
        {
            string nombre = string.Join("_", partes.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()));
            if (nombre.Length == 0)
            {
                nombre = "Bitacora";
            }

            foreach (char invalido in Path.GetInvalidFileNameChars())
            {
                nombre = nombre.Replace(invalido, '_');
            }

            return nombre + ".pdf";
        }

        /// <summary>El logo a la izquierda (x = 40) o a la derecha (x = 470), de 100 x 60 como mucho.</summary>
        private static void AgregarLogo(Document pdfDoc, System.Drawing.Bitmap imagen, float x)
        {
            // GetInstance copia la imagen: el Bitmap del recurso (uno nuevo en cada lectura) se libera ya.
            using (imagen)
            {
                Image logo = Image.GetInstance(imagen, System.Drawing.Imaging.ImageFormat.Png);
                logo.ScaleToFit(100, 60);
                logo.Alignment = Image.UNDERLYING;
                logo.SetAbsolutePosition(x, 750);
                pdfDoc.Add(logo);
            }
        }

        /// <summary>El texto para la plantilla: un guion si esta vacio, y con los caracteres especiales de XML escapados.</summary>
        private static string Xhtml(string texto)
        {
            return string.IsNullOrWhiteSpace(texto)
                ? "-"
                : texto.Trim().Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }

    /// <summary>
    /// Las tablas de los PDF de bitacoras de una sesion: la del administrador, la de
    /// la sesion del profesor y la de su historial (antes habia tres copias iguales).
    /// Arriba, un resumen en recuadros. La tabla de alumnos lleva la hora a la que
    /// registro cada uno, la de su primer registro: con dos clases seguidas del mismo
    /// profesor es lo que dice si llego al final de una o al principio de la otra.
    /// Todas con el mismo estilo (2026-11-23, "presentar de mejor manera la
    /// bitacora"): encabezado en verde que se repite en cada hoja, rayas finas,
    /// renglones alternados y "Sin novedad" en gris, para que lo que si paso se vea
    /// a la primera.
    /// </summary>
    internal static class TablaAlumnosPdf
    {
        // La fila que reporta algo va en naranja claro y la celda con la falla en
        // naranja intenso, como en las tablas de la aplicacion.
        private static readonly BaseColor Suave = new BaseColor(255, 240, 214);
        private static readonly BaseColor Fuerte = new BaseColor(255, 176, 79);
        // Lo mismo en verde, lo que ya se resolvio (db/26).
        private static readonly BaseColor VerdeSuave = new BaseColor(221, 242, 224);
        private static readonly BaseColor VerdeFuerte = new BaseColor(129, 199, 132);
        // El estilo comun de las tablas: el verde del TESCHI de la aplicacion.
        private static readonly BaseColor VerdeTeschi = new BaseColor(0, 112, 64);
        private static readonly BaseColor Raya = new BaseColor(200, 206, 202);
        private static readonly BaseColor Alterna = new BaseColor(245, 247, 246);
        private static readonly BaseColor FondoResumen = new BaseColor(237, 245, 240);
        private static readonly BaseColor TextoGris = new BaseColor(125, 125, 125);
        private static readonly BaseColor Naranja = new BaseColor(196, 90, 0);
        private const float Tamano = 9.5f;

        // Siempre con fuente: una Phrase con fuente null hace fallar a iTextSharp
        // al anadir la tabla (asi fallaban antes dos de las tres copias).
        private static Font Normal
        {
            get { return FontFactory.GetFont(FontFactory.HELVETICA, Tamano); }
        }

        private static Font Negrita
        {
            get { return FontFactory.GetFont(FontFactory.HELVETICA_BOLD, Tamano); }
        }

        /// <summary>
        /// Debajo del encabezado, cuatro recuadros con lo que paso en la sesion:
        /// cuantos registraron, cuantos sin novedad, las fallas por resolver (tambien
        /// las que reporto su docente) y los equipos sin internet. Sin nadie no se
        /// pone: la tabla ya lo dice.
        /// </summary>
        public static void AgregarResumen(Document pdfDoc, DataTable alumnos, IList<ReporteProfesor> reportes)
        {
            if (alumnos == null || alumnos.Rows.Count == 0)
            {
                return;
            }

            List<DataRow> filas = alumnos.Rows.Cast<DataRow>().ToList();
            int registraron = filas.Count;
            int sinNovedad = filas.Count(f => !FallasResueltasDatos.ReportaAlgo(f));
            int fallas = filas.Count(Consultas.FallaPendiente) + (reportes == null ? 0 : reportes.Count(r => !r.Resuelta));
            int resueltas = filas.Count(Consultas.Resuelta) + (reportes == null ? 0 : reportes.Count(r => r.Resuelta));
            int equipos = EquiposSinInternet(alumnos).Count;

            PdfPTable cajas = new PdfPTable(4) { WidthPercentage = 100, SpacingBefore = 10f };
            Caja(cajas, registraron, registraron == 1 ? "estudiante registró su bitácora" : "estudiantes registraron su bitácora", VerdeTeschi);
            Caja(cajas, sinNovedad, "sin novedad", VerdeTeschi);
            Caja(cajas, fallas, (fallas == 1 ? "falla por resolver" : "fallas por resolver")
                + (resueltas == 0 ? "" : resueltas == 1 ? " (1 ya resuelta)" : " (" + resueltas.ToString(CultureInfo.InvariantCulture) + " ya resueltas)"),
                fallas > 0 ? Naranja : TextoGris);
            Caja(cajas, equipos, equipos == 1 ? "equipo sin internet" : "equipos sin internet", equipos > 0 ? Naranja : TextoGris);
            pdfDoc.Add(cajas);
        }

        private static void Caja(PdfPTable cajas, int numero, string texto, BaseColor color)
        {
            Paragraph contenido = new Paragraph { Alignment = Element.ALIGN_CENTER };
            contenido.SetLeading(0f, 1.15f);
            contenido.Add(new Chunk(numero.ToString(CultureInfo.InvariantCulture), FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 17f, color)));
            contenido.Add(Chunk.NEWLINE);
            contenido.Add(new Chunk(texto, FontFactory.GetFont(FontFactory.HELVETICA, 8.5f, TextoGris)));

            // El borde blanco y grueso separa los recuadros entre si.
            PdfPCell caja = new PdfPCell { BackgroundColor = FondoResumen, BorderColor = BaseColor.WHITE, BorderWidth = 3f, PaddingTop = 2f, PaddingBottom = 8f };
            caja.AddElement(contenido);
            cajas.AddCell(caja);
        }

        public static void Agregar(Document pdfDoc, DataTable detalles)
        {
            PdfPTable tabla = NuevaTabla(null, new float[] { 5f, 33f, 8f, 9f, 45f },
                new[] { "No.", "Nombre completo", "Hora", "Equipo", "Observaciones" }, 0, 2, 3);
            Font normal = Normal;
            Font negrita = Negrita;
            Font gris = FontFactory.GetFont(FontFactory.HELVETICA, Tamano, TextoGris);
            bool hayFallas = false;
            bool hayResueltas = false;
            int numeroFila = 1;
            foreach (DataRow fila in detalles.Rows)
            {
                // Lo ya resuelto (db/26) sale en verde; el detalle, abajo, en AgregarResueltas.
                bool conFalla = Consultas.FallaPendiente(fila);
                bool resuelta = Consultas.Resuelta(fila);
                hayFallas |= conFalla;
                hayResueltas |= resuelta;

                BaseColor fondo = conFalla ? Suave : resuelta ? VerdeSuave : Renglon(numeroFila);
                BaseColor fondoDeLaFalla = conFalla ? Fuerte : resuelta ? VerdeFuerte : fondo;
                Font letraDeLaFalla = conFalla || resuelta ? negrita : FallasResueltasDatos.ReportaAlgo(fila) ? normal : gris;

                tabla.AddCell(Celda(numeroFila.ToString(CultureInfo.InvariantCulture), normal, fondo, true));
                tabla.AddCell(Celda(fila["nombre_completo"].ToString(), normal, fondo, false));
                tabla.AddCell(Celda(fila["hora_registro"].ToString(), normal, fondo, true));
                tabla.AddCell(Celda(fila["numero_computadora"].ToString(), normal, fondo, true));
                tabla.AddCell(Celda(Consultas.DescribirFallas(fila) + (resuelta ? " (resuelta)" : ""), letraDeLaFalla, fondoDeLaFalla, false));
                numeroFila++;
            }

            if (detalles.Rows.Count == 0)
            {
                // Bitacoras deja descargar una sesion sin nadie: que no parezca que falta la tabla.
                PdfPCell nadie = Celda("Nadie registró su bitácora en esta sesión.", normal, null, true);
                nadie.Colspan = 5;
                nadie.Padding = 8f;
                tabla.AddCell(nadie);
            }

            pdfDoc.Add(tabla);

            if (hayFallas || hayResueltas)
            {
                Nota(pdfDoc, (hayFallas ? "En naranja: una falla por resolver; en naranja intenso, lo que se reportó. " : "")
                    + (hayResueltas ? "En verde: lo que ya se resolvió (el detalle va al final)." : ""));
            }

            // Lo que avisaron de los equipos de alrededor (db/10), contado por equipo:
            // en su propia tabla, mas facil de leer que un parrafo.
            List<EquipoSinInternet> equipos = EquiposSinInternet(detalles);
            if (equipos.Count > 0)
            {
                PdfPTable sinInternet = NuevaTabla("Equipos sin internet", new float[] { 14f, 26f }, new[] { "Equipo", "Lo avisaron" }, 0);
                sinInternet.WidthPercentage = 45f;
                sinInternet.HorizontalAlignment = Element.ALIGN_LEFT;
                int numero = 1;
                foreach (EquipoSinInternet equipo in equipos)
                {
                    BaseColor fondo = Renglon(numero++);
                    sinInternet.AddCell(Celda(equipo.Equipo, negrita, fondo, true));
                    sinInternet.AddCell(Celda(equipo.Alumnos == 1 ? "1 estudiante" : equipo.Alumnos.ToString(CultureInfo.InvariantCulture) + " estudiantes", normal, fondo, false));
                }

                pdfDoc.Add(sinInternet);
                Nota(pdfDoc, "Lo avisaron, al registrar su bitácora, estudiantes sentados en los equipos de alrededor.");
            }
        }

        /// <summary>
        /// Lo que reporto el profesor desde su panel durante la clase (db/15), debajo
        /// de la tabla de bitacoras y en la suya: no es de ningun estudiante. Con los
        /// naranjas de las fallas de la tabla de arriba. Sin ninguno (o sin la 15) no
        /// se anade nada y el PDF queda como siempre.
        /// </summary>
        public static void AgregarReportesDocente(Document pdfDoc, IList<ReporteProfesor> reportes)
        {
            if (reportes == null || reportes.Count == 0)
            {
                return;
            }

            Font normal = Normal;
            Font negrita = Negrita;
            PdfPTable tabla = NuevaTabla("Fallas que reportó su docente", new float[] { 5f, 8f, 18f, 12f, 57f },
                new[] { "No.", "Hora", "Equipo", "Área", "Falla" }, 0, 1);

            int numeroFila = 1;
            foreach (ReporteProfesor reporte in reportes)
            {
                string falla = (reporte.Falla ?? "").Trim().TrimEnd('.');
                string detalle = (reporte.Comentarios ?? "").Trim();
                // Lo ya resuelto (db/26) sale en verde; el detalle, abajo, en AgregarResueltas.
                BaseColor fondo = reporte.Resuelta ? VerdeSuave : Suave;
                tabla.AddCell(Celda(numeroFila.ToString(CultureInfo.InvariantCulture), normal, fondo, true));
                tabla.AddCell(Celda(reporte.RegistradoEn.ToString("HH:mm", CultureInfo.InvariantCulture), normal, fondo, true));
                tabla.AddCell(Celda(string.IsNullOrWhiteSpace(reporte.Equipo) ? "Todo el laboratorio" : reporte.Equipo.Trim(), normal, fondo, false));
                tabla.AddCell(Celda(ReportesProfesorDatos.NombreDeArea(reporte.Area), normal, fondo, false));
                tabla.AddCell(Celda(falla + (detalle.Length > 0 ? ". " + detalle : "") + (reporte.Resuelta ? " (resuelta)" : ""),
                    negrita, reporte.Resuelta ? VerdeFuerte : Fuerte, false));
                numeroFila++;
            }

            pdfDoc.Add(tabla);
            Nota(pdfDoc, "Las reportó su docente durante la clase, desde su panel de DigLab.");
        }

        /// <summary>
        /// Las asistencias que dio el profesor a quien no pudo registrar su bitacora
        /// (db/22), debajo de la de bitacoras y en su propia tabla: cuentan como
        /// asistencia, pero no son bitacoras. Sin ninguna (o sin la 22) no se anade
        /// nada y el PDF queda como siempre. alumnos (la tabla de bitacoras de la
        /// misma sesion) dice si despues llego tambien su bitacora.
        /// </summary>
        public static void AgregarDadas(Document pdfDoc, IList<AsistenciaDada> dadas, DataTable alumnos)
        {
            if (dadas == null || dadas.Count == 0)
            {
                return;
            }

            Font normal = Normal;
            PdfPTable tabla = NuevaTabla("Asistencias que dio su docente sin bitácora (no son bitácoras)", new float[] { 5f, 13f, 29f, 8f, 33f, 12f },
                new[] { "No.", "Matrícula", "Nombre completo", "Hora", "Motivo", "Equipo" }, 0, 3, 5);

            HashSet<string> conBitacora = new HashSet<string>();
            if (alumnos != null && alumnos.Columns.Contains("fk_usuario"))
            {
                foreach (DataRow fila in alumnos.Rows)
                {
                    conBitacora.Add(fila["fk_usuario"].ToString());
                }
            }

            int numeroFila = 1;
            foreach (AsistenciaDada dada in dadas)
            {
                // Si su bitacora llego despues (la cola sin conexion), cuenta una sola vez;
                // se dice para que no parezca un error verlo en las dos tablas.
                string motivo = MotivoDeLaDada(dada)
                    + (conBitacora.Contains(dada.AlumnoId.ToString(CultureInfo.InvariantCulture)) ? " (después llegó su bitácora)" : "");
                BaseColor fondo = Renglon(numeroFila);
                tabla.AddCell(Celda(numeroFila.ToString(CultureInfo.InvariantCulture), normal, fondo, true));
                tabla.AddCell(Celda(dada.Matricula, normal, fondo, false));
                tabla.AddCell(Celda(dada.Nombre, normal, fondo, false));
                tabla.AddCell(Celda(dada.DadaEn.ToString("HH:mm", CultureInfo.InvariantCulture), normal, fondo, true));
                tabla.AddCell(Celda(motivo, normal, fondo, false));
                tabla.AddCell(Celda(string.IsNullOrWhiteSpace(dada.Equipo) ? "—" : dada.Equipo, normal, fondo, true));
                numeroFila++;
            }

            pdfDoc.Add(tabla);
            Nota(pdfDoc, "Su docente las dio durante la clase a quien estaba en el salón y no pudo registrar su bitácora. "
                + "Cada una cuenta como asistencia, pero no es una bitácora: no registra el uso de un equipo ni sus fallas.");
        }

        /// <summary>
        /// Hasta abajo del PDF: lo que la administracion ya dio por resuelto (db/26),
        /// quien lo reporto, en que equipo, que era, cuando se resolvio y que se hizo,
        /// y si falta algo. Sin nada resuelto no se anade nada y el PDF queda como siempre.
        /// </summary>
        public static void AgregarResueltas(Document pdfDoc, DataTable alumnos, IList<ReporteProfesor> reportes)
        {
            List<DataRow> deBitacoras = alumnos == null ? new List<DataRow>() : alumnos.Rows.Cast<DataRow>().Where(Consultas.Resuelta).ToList();
            List<ReporteProfesor> delDocente = reportes == null ? new List<ReporteProfesor>() : reportes.Where(r => r.Resuelta).ToList();
            if (deBitacoras.Count + delDocente.Count == 0)
            {
                return;
            }

            Font normal = Normal;
            PdfPTable tabla = NuevaTabla("Fallas resueltas", new float[] { 5f, 24f, 12f, 30f, 29f },
                new[] { "No.", "Quién la reportó", "Equipo", "Falla", "Se resolvió" }, 0, 2);

            int numeroFila = 1;
            foreach (DataRow fila in deBitacoras)
            {
                AgregarResuelta(tabla, normal, numeroFila++, fila["nombre_completo"].ToString(), fila["numero_computadora"].ToString(),
                    Consultas.DescribirFallas(fila), Consultas.TextoResuelta(fila));
            }

            foreach (ReporteProfesor reporte in delDocente)
            {
                string detalle = (reporte.Comentarios ?? "").Trim();
                AgregarResuelta(tabla, normal, numeroFila++, "Su docente", string.IsNullOrWhiteSpace(reporte.Equipo) ? "Todo el laboratorio" : reporte.Equipo.Trim(),
                    ReportesProfesorDatos.NombreDeArea(reporte.Area) + ": " + (reporte.Falla ?? "").Trim().TrimEnd('.') + (detalle.Length > 0 ? ". " + detalle : ""),
                    reporte.TextoResuelta);
            }

            List<DataRow> sinResolver = alumnos == null ? new List<DataRow>()
                : alumnos.Rows.Cast<DataRow>().Where(f => FallasResueltasDatos.ReportaAlgo(f) && !Consultas.Resuelta(f)).ToList();
            int fallas = sinResolver.Count(Consultas.ConFalla) + (reportes == null ? 0 : reportes.Count(r => !r.Resuelta));
            int avisos = sinResolver.Count(f => !Consultas.ConFalla(f));
            List<string> faltan = new List<string>();
            if (fallas > 0)
            {
                faltan.Add(fallas == 1 ? "1 falla" : fallas.ToString(CultureInfo.InvariantCulture) + " fallas");
            }

            if (avisos > 0)
            {
                faltan.Add(avisos == 1 ? "1 aviso de equipos sin internet" : avisos.ToString(CultureInfo.InvariantCulture) + " avisos de equipos sin internet");
            }

            pdfDoc.Add(tabla);
            Nota(pdfDoc, faltan.Count == 0 ? "Todo lo que se reportó en esta sesión ya se resolvió."
                : "Falta" + (fallas + avisos == 1 ? "" : "n") + " por resolver " + string.Join(" y ", faltan) + ".");
        }

        private static void AgregarResuelta(PdfPTable tabla, Font letra, int numero, string quien, string equipo, string falla, string resuelta)
        {
            tabla.AddCell(Celda(numero.ToString(CultureInfo.InvariantCulture), letra, VerdeSuave, true));
            tabla.AddCell(Celda(quien, letra, VerdeSuave, false));
            tabla.AddCell(Celda(equipo, letra, VerdeSuave, true));
            tabla.AddCell(Celda(falla, letra, VerdeSuave, false));
            tabla.AddCell(Celda(resuelta, letra, VerdeFuerte, false));
        }

        /// <summary>Los equipos sin internet que avisaron en las bitacoras sin resolver, contados por equipo.</summary>
        private static List<EquipoSinInternet> EquiposSinInternet(DataTable alumnos)
        {
            return alumnos.Columns.Contains("avisa_sin_internet")
                ? Consultas.ContarSinInternet(alumnos.Rows.Cast<DataRow>().Where(f => !Consultas.Resuelta(f)).Select(f => f["avisa_sin_internet"].ToString()))
                : new List<EquipoSinInternet>();
        }

        /// <summary>
        /// Una tabla con el estilo comun. Si lleva titulo, es su primer renglon (asi no
        /// se queda solo al final de una hoja) y se repite con el encabezado en cada
        /// hoja. centradas: las columnas cortas (numero, hora, equipo).
        /// </summary>
        private static PdfPTable NuevaTabla(string titulo, float[] anchos, string[] encabezados, params int[] centradas)
        {
            PdfPTable tabla = new PdfPTable(anchos.Length)
            {
                WidthPercentage = 100,
                SpacingBefore = titulo == null ? 10f : 14f,
                HeaderRows = titulo == null ? 1 : 2
            };
            tabla.SetWidths(anchos);
            if (titulo != null)
            {
                tabla.AddCell(new PdfPCell(new Phrase(titulo, FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 11f, VerdeTeschi)))
                {
                    Colspan = anchos.Length,
                    Border = Rectangle.NO_BORDER,
                    PaddingLeft = 0f,
                    PaddingBottom = 5f
                });
            }

            Font letra = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, Tamano, BaseColor.WHITE);
            for (int i = 0; i < encabezados.Length; i++)
            {
                tabla.AddCell(new PdfPCell(new Phrase(encabezados[i], letra))
                {
                    BackgroundColor = VerdeTeschi,
                    BorderColor = VerdeTeschi,
                    BorderWidth = 0.5f,
                    Padding = 4f,
                    PaddingBottom = 6f,
                    HorizontalAlignment = centradas.Contains(i) ? Element.ALIGN_CENTER : Element.ALIGN_LEFT,
                    VerticalAlignment = Element.ALIGN_MIDDLE
                });
            }

            return tabla;
        }

        private static PdfPCell Celda(string texto, Font letra, BaseColor fondo, bool centrada)
        {
            return new PdfPCell(new Phrase(texto ?? "", letra))
            {
                BackgroundColor = fondo,
                BorderColor = Raya,
                BorderWidth = 0.5f,
                Padding = 4f,
                PaddingBottom = 5f,
                HorizontalAlignment = centrada ? Element.ALIGN_CENTER : Element.ALIGN_LEFT,
                VerticalAlignment = Element.ALIGN_MIDDLE
            };
        }

        /// <summary>El fondo de un renglon sin nada que resaltar: uno blanco y el siguiente gris muy claro.</summary>
        private static BaseColor Renglon(int numero)
        {
            return numero % 2 == 0 ? Alterna : null;
        }

        /// <summary>Una aclaracion chica y gris debajo de una tabla.</summary>
        private static void Nota(Document pdfDoc, string texto)
        {
            pdfDoc.Add(new Paragraph(texto, FontFactory.GetFont(FontFactory.HELVETICA_OBLIQUE, 8f, TextoGris)) { SpacingBefore = 5f });
        }

        /// <summary>
        /// Por que se dio, para una tabla: "Su equipo no tenia internet" (con su
        /// acento) y, si el profesor escribio algo, ": lo que escribio"; con "otro",
        /// solo lo que escribio.
        /// </summary>
        internal static string MotivoDeLaDada(AsistenciaDada dada)
        {
            if (dada.Motivo == AsistenciasDadas.Otro)
            {
                string frase = AsistenciasDadas.EnFrase(dada);
                return frase.Length == 0 ? AsistenciasDadas.NombreDeMotivo(dada.Motivo) : char.ToUpper(frase[0]) + frase.Substring(1);
            }

            string detalle = (dada.Comentario ?? "").Trim();
            return AsistenciasDadas.NombreDeMotivo(dada.Motivo) + (detalle.Length > 0 ? ": " + detalle : "");
        }
    }

    /// <summary>
    /// Las asistencias dadas de una sesion para las vistas de bitacoras
    /// (BitacoraSesion cada 10 s, el detalle y los PDF de Bitacoras). Recuerda si
    /// la base tiene db/22: sin ella, despues de la primera vez ni siquiera abre
    /// una conexion, y todo queda como antes. Lo recordado vale para la cuenta con
    /// la que se vio (la del equipo o la de solo consulta, Conexion): si cambia,
    /// se vuelve a preguntar. Una ventana nueva tambien pregunta: asi se nota la
    /// migracion sin reiniciar.
    /// </summary>
    internal sealed class LectorDeDadas
    {
        // null: aun no se sabe (la primera lectura, o la anterior fallo antes de saberlo).
        private bool? conDadas;
        // Con que cuenta se supo (Conexion.ConCuentaDeSesion).
        private bool conCuentaDeSesion;

        /// <summary>
        /// Las que cuentan de esa sesion (AsistenciasDadas.DeLaSesion), de la primera a
        /// la ultima, con el nombre como en la tabla de bitacoras del PDF ("Nombre
        /// Apellidos") y, para las pantallas, NombreLista como la lista oficial
        /// ("Apellidos Nombre"), o vacia sin db/22.
        /// </summary>
        public List<AsistenciaDada> DeLaSesion(int idSesion)
        {
            if (!PuedeHaber(idSesion))
            {
                return new List<AsistenciaDada>();
            }

            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                if (!ConDadas(conexion))
                {
                    return new List<AsistenciaDada>();
                }

                List<AsistenciaDada> dadas = AsistenciasDadas.DeLaSesion(conexion, idSesion);
                // El de la lista oficial, para las pantallas, antes de que PonerNombres lo cambie para el PDF.
                foreach (AsistenciaDada dada in dadas)
                {
                    dada.NombreLista = dada.Nombre;
                }

                PonerNombres(conexion, dadas);
                return dadas;
            }
        }

        /// <summary>Cuantas cuentan en esa sesion (0 sin db/22), sin leerlas una por una.</summary>
        public int Contar(int idSesion)
        {
            if (!PuedeHaber(idSesion))
            {
                return 0;
            }

            using (MySqlConnection conexion = new Conexion().GetConexion())
            {
                int cuantas;
                return ConDadas(conexion) && AsistenciasDadas.ContarPorSesion(conexion, new[] { idSesion }).TryGetValue(idSesion, out cuantas)
                    ? cuantas : 0;
            }
        }

        /// <summary>Si vale la pena abrir una conexion: no, si ya se sabe que esta cuenta no ve la tabla.</summary>
        private bool PuedeHaber(int idSesion)
        {
            if (conDadas.HasValue && conCuentaDeSesion != Conexion.ConCuentaDeSesion)
            {
                conDadas = null;
            }

            return idSesion > 0 && conDadas != false;
        }

        private bool ConDadas(MySqlConnection conexion)
        {
            if (!conDadas.HasValue)
            {
                conCuentaDeSesion = Conexion.ConCuentaDeSesion;
                conDadas = Esquema.AsistenciaDada(conexion);
            }

            return conDadas.Value;
        }

        /// <summary>
        /// El nombre de cada alumno como lo pone la tabla de bitacoras de la misma
        /// sesion (consultaRegistroSesion: nombre, apellido paterno y materno), en
        /// una sola consulta: DeLaSesion lo trae como "Apellidos Nombre" y en el PDF
        /// y en la Bitacora de la clase las dos tablas deben decirlo igual. Si una
        /// cuenta no aparece, se queda el que traia.
        /// </summary>
        private static void PonerNombres(MySqlConnection conexion, List<AsistenciaDada> dadas)
        {
            List<int> ids = dadas.Select(d => d.AlumnoId).Where(id => id > 0).Distinct().ToList();
            if (ids.Count == 0)
            {
                return;
            }

            Dictionary<int, string> nombres = new Dictionary<int, string>();
            using (MySqlCommand comando = new MySqlCommand(
                "SELECT idusuarios, nombre, apellido_paterno, apellido_materno FROM usuarios WHERE idusuarios IN ("
                + string.Join(",", ids.Select(id => id.ToString(CultureInfo.InvariantCulture))) + ")", conexion))
            using (MySqlDataReader reader = comando.ExecuteReader())
            {
                while (reader.Read())
                {
                    string nombre = (System.Convert.ToString(reader["nombre"], CultureInfo.InvariantCulture) + " "
                        + System.Convert.ToString(reader["apellido_paterno"], CultureInfo.InvariantCulture) + " "
                        + System.Convert.ToString(reader["apellido_materno"], CultureInfo.InvariantCulture)).Trim();
                    nombres[System.Convert.ToInt32(reader["idusuarios"], CultureInfo.InvariantCulture)] = nombre;
                }
            }

            foreach (AsistenciaDada dada in dadas)
            {
                string nombre;
                if (nombres.TryGetValue(dada.AlumnoId, out nombre) && nombre.Length > 0)
                {
                    dada.Nombre = nombre;
                }
            }
        }
    }
}
