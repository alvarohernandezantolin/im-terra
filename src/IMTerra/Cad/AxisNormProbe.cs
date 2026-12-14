using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Serialization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.AxisNormProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 062b (<c>ITPRUEBA062B</c>): <i>Comprobar Normativa</i> sobre <c>Eje1.EJE</c> (<c>ITCP_PRUEBAS25\ejes_062</c>) y los ejes
    /// <c>N1</c>…<c>N9</c> (<c>ITCP_PRUEBAS25\normativa_062b</c>), con un eje del dibujo, los ajustes y la ventana de listados. Borra el dibujo abierto:
    /// se lanza en uno de pruebas. Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr062b_probe.txt</c>) y captura de la ventana.
    /// </summary>
    public class AxisNormProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _src2, _out;
        Database _db;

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

        [CommandMethod("ITCP", "ITPRUEBA062B", CommandFlags.Modal)]
        public void Run()
        {
            string root = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "";
            _src = Path.Combine(root, "ejes_062");
            _src2 = Path.Combine(root, "normativa_062b");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr062b_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA062B", Line, _src, "Eje1.EJE")
                || ProbeData.Omit("ITPRUEBA062B", Line, _src2, "N1_coord.EJE", "N3_clotmax.EJE", "N6_rmin.EJE", "N9_rectalarga.EJE")) return;
            Section("Eje1.EJE frente a el programa de referencia", FileAxis);
            Section("Eje del dibujo", DrawingAxis);
            Section("Ejes de prueba N1…N9", TestAxes);
            Section("Ajustes en config.xml", Settings);
            Section("Ventana de listados", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA062B: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        static NormRequest Req(PlanAxis a, double vp, int g, bool su = false) { return new NormRequest { StartPk = a.StartPk, EndPk = a.EndPk, Speed = vp, Group = g, OneWay = su }; }

        void FileAxis()
        {
            var axis = CrossCommands.LoadAxisFile(Path.Combine(_src, "Eje1.EJE"));
            NormReport rep;
            string msg = AxisNormCommands.RunCheck(axis, Req(axis, 80, 1), out rep);
            Line(msg);
            // 16 filas de el programa de referencia (§78.4) + 8 de 4.4.1 que el programa de referencia omite en el grupo 1 (D-2)
            Check("24 filas: las 16 de el programa de referencia y 8 de 4.4.1", rep.Rows.Count == 24 && rep.Rows.Count(r => r.Section == "4.4.1") == 8, rep.Rows.Count + " filas");
            Check("el mensaje resume errores y advertencias", msg.StartsWith("Comprobación de normativa (3.1-IC, 80.0000 km/h, grupo 1, doble sentido): ") && msg.Contains("errores") && msg.Contains("advertencias"), msg);
            Check("primera fila: advertencia de recta final (alineación 9, PK 736.729)", rep.Rows[0].Alignment == 9 && Math.Abs(rep.Rows[0].Pk - 736.729) < 0.0015 && rep.Rows[0].Warning);
            Check("textos corregidos (sin «siguente» ni «ooordinacion»)", rep.Rows.All(r => !r.Message.Contains("siguente") && !r.Message.Contains("ooordinacion")));
        }

        void DrawingAxis()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null) e.Erase(); }
                tr.Commit();
            }
            var file = CrossCommands.LoadAxisFile(Path.Combine(_src, "Eje1.EJE"));
            var id2 = AxisCreateCommands.RunNewAxis(_db, file, null);
            var loaded = AxisCreateCommands.LoadAxis(_db, id2, null);
            NormReport a, b;
            AxisNormCommands.RunCheck(file, Req(file, 80, 1), out a);
            AxisNormCommands.RunCheck(loaded, Req(loaded, 80, 1), out b);
            bool same = a.Rows.Count == b.Rows.Count && a.Rows.Zip(b.Rows, (x, y) => x.Alignment == y.Alignment && Math.Abs(x.Pk - y.Pk) < 0.0015 && x.Message == y.Message && x.Value == y.Value && x.Reference == y.Reference).All(z => z);
            Check("el eje del dibujo da las mismas filas que el .EJE", same, a.Rows.Count + " / " + b.Rows.Count);
            NormReport c;
            Check("tramo de PK 300 a 500: solo alineaciones que lo tocan (3 a 6)", AxisNormCommands.RunCheck(loaded, new NormRequest { StartPk = 300, EndPk = 500, Speed = 80, Group = 1 }, out c) != null
                && c.Rows.All(r => r.Alignment == -1 || (r.Alignment >= 3 && r.Alignment <= 6)), string.Join(",", c.Rows.Select(r => r.Alignment).Distinct()));
            bool threw = false;
            try { AxisNormCommands.RunCheck(loaded, new NormRequest { StartPk = 500, EndPk = 300, Speed = 80, Group = 1 }, out c); } catch (ArgumentException) { threw = true; }
            Check("PK inicial mayor que el final: aviso", threw);
        }

        void TestAxes()
        {
            var expect = new[] { Tuple.Create("N1_coord", 80.0, 1, false, 64), Tuple.Create("N3_clotmax", 80.0, 1, false, 16), Tuple.Create("N6_rmin", 80.0, 2, false, 17), Tuple.Create("N9_rectalarga", 60.0, 3, false, 12) };
            foreach (var e in expect)
            {
                var axis = CrossCommands.LoadAxisFile(Path.Combine(_src2, e.Item1 + ".EJE"));
                NormReport rep;
                AxisNormCommands.RunCheck(axis, Req(axis, e.Item2, e.Item3, e.Item4), out rep);
                int n = rep.Rows.Count(r => e.Item3 == 3 || r.Section != "4.4.1");
                Check(e.Item1 + " a " + e.Item2 + " km/h, grupo " + e.Item3 + ": " + e.Item5 + " filas como el programa de referencia (sin 4.4.1 en grupos 1-2)", n == e.Item5, n + " filas");
            }
            var n1 = CrossCommands.LoadAxisFile(Path.Combine(_src2, "N1_coord.EJE"));
            NormReport su;
            AxisNormCommands.RunCheck(n1, Req(n1, 80, 1, true), out su);
            Check("sentido único: solo «siguiente» y 44 filas", su.Rows.Count(r => r.Section != "4.4.1") == 44 && !su.Rows.Any(r => r.Message.StartsWith("El radio anterior")) && su.Rows.Any(r => r.Message.Contains("(coordinación sentido único)")));
        }

        void Settings()
        {
            var s = new AxisUtilSettings { NormSpeed = 100, NormGroup = 3, NormOneWay = true, NormShowPassed = true };
            var ser = new XmlSerializer(typeof(AxisUtilSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            AxisUtilSettings back; using (var r = new StringReader(xml)) back = (AxisUtilSettings)ser.Deserialize(r);
            Check("las opciones de normativa se guardan y se leen en XML", back.NormSpeed == 100 && back.NormGroup == 3 && back.NormOneWay && back.NormShowPassed);
            var def = new AxisUtilSettings();
            Check("valores por defecto de el programa de referencia (80 km/h, grupo 1, doble sentido)", def.NormSpeed == 80 && def.NormGroup == 1 && !def.NormOneWay && !def.NormShowPassed);
            using (var r = new StringReader("<AxisUtilSettings><PolyInterval>2</PolyInterval></AxisUtilSettings>")) back = (AxisUtilSettings)ser.Deserialize(r);
            Check("un config.xml antiguo sin las opciones de normativa se lee con los valores por defecto", back.PolyInterval == 2 && back.NormSpeed == 80 && back.NormGroup == 1);
        }

        void Forms()
        {
            var axis = CrossCommands.LoadAxisFile(Path.Combine(_src, "Eje1.EJE"));
            NormReport rep;
            AxisNormCommands.RunCheck(axis, Req(axis, 80, 1), out rep);
            var t = NormCheck31IC.ToTable(rep.Rows, false);
            Check("listado con las 8 columnas de el programa de referencia", string.Join("|", t.Columns.Select(c => c.Header)) == "Alin.|P.K|Tipo Aviso|Nivel|Mensaje|Apartado|Valor|ValorRef" && t.Rows.Count == rep.Rows.Count);
            using (var f = new ListingForm(t, AppSettings.Current.Listing)) using (var bmp = TraceUi.Snapshot(f)) Shot(bmp, "lst_comprobacion_de_normativa");
            var tp = NormCheck31IC.ToTable(rep.Passed, true);
            Check("cumplimientos con 6 columnas", tp.Columns.Count == 6 && tp.Rows.Count == rep.Passed.Count && rep.Passed.Count > 0, rep.Passed.Count + " filas");
            using (var f = new ListingForm(tp, AppSettings.Current.Listing)) using (var bmp = TraceUi.Snapshot(f)) Shot(bmp, "lst_cumplimiento_de_normativa");
        }

        void Wiring()
        {
            const string cmd = "ITEJENORMATIVA";
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Utilidades")).Select(n => n.Cmd).ToList();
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
