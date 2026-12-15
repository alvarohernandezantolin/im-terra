using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml.Serialization;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.AxisVisibilityProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 062d (<c>ITPRUEBA062D</c>): monta como <c>.ITSEG</c> los viales de prueba V1 y V2 de <c>ITCP_PRUEBAS25\visib_062d</c>
    /// (eje, longitudinal, transversales, rasante y una sección como la de el programa de referencia), ejecuta la rutina de <c>ITEJEVISIBILIDAD</c> y la compara con los
    /// listados de el programa de referencia; comprueba avisos, ajustes, cuadros y menú. Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr062d_probe.txt</c>) y capturas.
    /// </summary>
    public class AxisVisibilityProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out, _files;

        void Line(string text) { File.AppendAllText(_report, text + Environment.NewLine, new UTF8Encoding(false)); }

        void Check(string name, bool ok, string detail = "")
        {
            Line((ok ? "OK    " : "FALLO ") + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail.Replace("\n", " / ")));
            if (!ok) _bad++;
        }

        void Section(string name, System.Action action)
        {
            Line("-- " + name);
            try { action(); }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción en «" + name + "»: " + ex); }
        }

        [CommandMethod("ITCP", "ITPRUEBA062D", CommandFlags.Modal)]
        public void Run()
        {
            string root = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "";
            _src = Path.Combine(root, "visib_062d");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            _files = Path.Combine(_out, "062d");
            Directory.CreateDirectory(_files);
            _report = Path.Combine(_out, "pr062d_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));

            if (ProbeData.Omit("ITPRUEBA062D", Line, _src, "V1.EJE", "V1.LON", "V1.TRA", "V1.RAS", "V2.EJE", "V2.LON", "V2.TRA", "V2.RAS", "w01_v1_visib.txt", "w02_v2_visib.txt",
                "w04_v2_desp0_visib.txt")) return;
            Section("Segmentos .ITSEG de los viales de prueba", Build);
            Section("V1 frente a el programa de referencia (w01)", V1);
            Section("V2 frente a el programa de referencia (w02, w04)", V2);
            Section("Avisos", Warnings);
            Section("Ajustes en config.xml", Settings);
            Section("Cuadros", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA062D: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        /// <summary>La sección de los viales de prueba de el programa de referencia: calzada de 3,5 m y arcén de 2,5 m por lado, bombeo −2 %.</summary>
        static TypicalSection RefSection()
        {
            var s = new TypicalSection();
            foreach (var side in new[] { s.Left, s.Right })
            {
                side.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2, Superelevated = true });
                side.Add(new PlatformVector { Kind = PlatformKind.Shoulder, Dx = 2.5, SlopePercent = -2, Superelevated = true });
            }
            return s;
        }

        string Seg(string name, bool withSection)
        {
            foreach (var ext in new[] { ".EJE", ".LON", ".TRA", ".RAS" }) File.Copy(Path.Combine(_src, name + ext), Path.Combine(_files, name + ext), true);
            var seg = new RoadSegment { Name = name };
            seg.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Eje, RelativePath = name + ".EJE" });
            seg.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Longitudinal, RelativePath = name + ".LON" });
            seg.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Transversales, RelativePath = name + ".TRA" });
            seg.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Rasante, RelativePath = name + ".RAS" });
            if (withSection)
            {
                SectionFile.Write(Path.Combine(_files, name + ".ITSEC"), RefSection());
                seg.Components.Add(new SegmentComponent { Kind = SegmentComponentKind.Seccion, RelativePath = name + ".ITSEC" });
            }
            string path = Path.Combine(_files, name + (withSection ? "" : "_sinseccion") + ".ITSEG");
            SegmentText.Write(path, seg);
            return path;
        }

        void Build()
        {
            foreach (var n in new[] { "V1", "V2" })
            {
                string p = Seg(n, true);
                var m = AxisVisibilityCommands.LoadModel(p);
                Check(n + ".ITSEG: modelo con " + m.Sections.Count + " secciones", m.Sections.Count > 70, p);
            }
        }

        static List<string[]> Oracle(string path)
        {
            return File.ReadAllLines(path).Where(l => !(l.StartsWith("==") || l.StartsWith("#") || l.StartsWith("(") || l.Trim().Length == 0))
                .Select(l => l.Split(new[] { " ; " }, StringSplitOptions.None).Select(s => s.Trim()).ToArray()).ToList();
        }

        /// <summary>Número de filas cuya D.Disponible difiere del listado de el programa de referencia.</summary>
        int Diff(VisibilityReport rep, string oracle)
        {
            var o = Oracle(oracle); int bad = 0;
            for (int i = 0; i < o.Count && i < rep.Visibility.Count; i++)
            {
                double d = o[i][1].Length == 0 ? double.NaN : double.Parse(o[i][1], Inv);
                var g = rep.Visibility[i].Available;
                if (double.IsNaN(d) != double.IsNaN(g) || (!double.IsNaN(d) && Math.Abs(d - g) > 0.0006)) bad++;
            }
            return bad + Math.Abs(o.Count - rep.Visibility.Count);
        }

        void V1()
        {
            var m = AxisVisibilityCommands.LoadModel(Path.Combine(_files, "V1.ITSEG"));
            VisibilityReport rep;
            string msg = AxisVisibilityCommands.RunStudy(m, new VisibilityRequest(), out rep);
            Line(msg);
            Check("161 filas y todas como el programa de referencia", rep.Visibility.Count == 161 && Diff(rep, Path.Combine(_src, "w01_v1_visib.txt")) == 0, Diff(rep, Path.Combine(_src, "w01_v1_visib.txt")) + " distintas");
            Check("PK 0: ve hasta el 370; PK 405: hasta el final (fila vacía)", Math.Abs(rep.Visibility[0].Available - 370) < 1e-9 && double.IsNaN(rep.Visibility[81].Available));
            Check("el mensaje resume filas y avisos", msg.Contains("161 filas") && msg.Contains("hasta el final del eje"), msg);
        }

        void V2()
        {
            var m = AxisVisibilityCommands.LoadModel(Path.Combine(_files, "V2.ITSEG"));
            VisibilityReport rep, rep0;
            AxisVisibilityCommands.RunStudy(m, new VisibilityRequest(), out rep);
            AxisVisibilityCommands.RunStudy(m, new VisibilityRequest { Offset = 0 }, out rep0);
            int d2 = Diff(rep, Path.Combine(_src, "w02_v2_visib.txt")), d4 = Diff(rep0, Path.Combine(_src, "w04_v2_desp0_visib.txt"));
            Check("desplazamiento 1,5: como el programa de referencia salvo las 3 filas rasantes conocidas (P-1)", d2 <= 3, d2 + " distintas");
            Check("desplazamiento 0: todas como el programa de referencia", d4 == 0, d4 + " distintas");
            var r300 = rep.Visibility.First(v => Math.Abs(v.Pk - 300) < 1e-9);
            Check("PK 300: 90 m, tapa el terreno con despeje −8", Math.Abs(r300.Available - 90) < 1e-9 && r300.Obstacle == "Terreno" && Math.Abs(r300.Clearance + 8) < 1e-9, r300.Available + " " + r300.Obstacle + " " + r300.Clearance);
        }

        void Warnings()
        {
            string p = Seg("V2", false);
            bool threw = false; string text = "";
            try { AxisVisibilityCommands.LoadModel(p); } catch (InvalidOperationException ex) { threw = true; text = ex.Message; }
            Check("segmento sin sección tipo: aviso", threw && text.Contains("sección tipo"), text);
            var m = AxisVisibilityCommands.LoadModel(Path.Combine(_files, "V2.ITSEG"));
            VisibilityReport rep;
            string msg = AxisVisibilityCommands.RunStudy(m, new VisibilityRequest { Speed = 30 }, out rep);
            Check("velocidad fuera de la tabla: aviso en el mensaje", msg.Contains("fuera de la tabla"), msg);
        }

        void Settings()
        {
            var s = new AxisUtilSettings { VisibInterval = 10, VisibReverse = true, VisibEyeHeight = 1.2, VisibTargetHeight = 0.2, VisibOffset = 2, VisibSegment = "x.ITSEG" };
            var ser = new XmlSerializer(typeof(AxisUtilSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            AxisUtilSettings back; using (var r = new StringReader(xml)) back = (AxisUtilSettings)ser.Deserialize(r);
            Check("los datos del cuadro se guardan y se leen en XML", back.VisibInterval == 10 && back.VisibReverse && back.VisibEyeHeight == 1.2 && back.VisibTargetHeight == 0.2 && back.VisibOffset == 2 && back.VisibSegment == "x.ITSEG");
            var def = new AxisUtilSettings();
            Check("valores por defecto de el programa de referencia (5; 1,10; 0,50; 1,50; directo)", def.VisibInterval == 5 && def.VisibEyeHeight == 1.1 && def.VisibTargetHeight == 0.5 && def.VisibOffset == 1.5 && !def.VisibReverse);
        }

        void Forms()
        {
            using (var f = new VisibilityForm("V2", 80, 0, 700, new AxisUtilSettings())) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_estudio_de_visibilidad");
            var m = AxisVisibilityCommands.LoadModel(Path.Combine(_files, "V2.ITSEG"));
            VisibilityReport rep;
            AxisVisibilityCommands.RunStudy(m, new VisibilityRequest(), out rep);
            var tables = VisibilityStudy.ToTables(rep);
            using (var f = new ListingForm(tables, AppSettings.Current.Listing, "Estudio de Visibilidad"))
            {
                var tabs = f.Controls.OfType<TabControl>().FirstOrDefault();
                Check("ventana con las pestañas General, D.Parada y Visibilidad", tabs != null && tabs.TabPages.Count == 3 && tabs.TabPages[2].Text.StartsWith("Visibilidad"), tabs == null ? "sin pestañas" : string.Join(", ", tabs.TabPages.Cast<TabPage>().Select(t => t.Text)));
                if (tabs != null) tabs.SelectedIndex = 2;
                Check("la pestaña activa es la que copian y dibujan los botones", f.SelectedTable.Title == "Visibilidad");
                using (var bmp = TraceUi.Snapshot(f)) Shot(bmp, "lst_estudio_de_visibilidad");
            }
        }

        void Wiring()
        {
            const string cmd = "ITEJEVISIBILIDAD";
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().Select(n => n.Cmd).ToList();
            Check(cmd + " en ITAYUDA, en la cinta y en el menú", help.Contains(cmd) && ribbon.Contains(cmd) && menu.Contains(cmd));
            var missing = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", missing != null && missing.Count == 0, missing == null ? "sin fuente" : (missing.Count == 0 ? "todos" : string.Join(", ", missing)));
        }

        /// <summary>Guarda la captura y exige que no esté en blanco.</summary>
        void Shot(Bitmap bmp, string name)
        {
            string path = Path.Combine(_out, name + ".png");
            bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            var colors = new HashSet<int>();
            for (int x = 0; x < bmp.Width; x += 3) for (int y = 0; y < bmp.Height; y += 3) colors.Add(bmp.GetPixel(x, y).ToArgb());
            Check("captura de «" + name + "» con contenido (" + colors.Count + " colores)", colors.Count > 8, path);
        }
    }
}
