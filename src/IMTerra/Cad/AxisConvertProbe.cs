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

[assembly: CommandClass(typeof(IMTerra.Cad.AxisConvertProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 062c (<c>ITPRUEBA062C</c>): <i>Convertir Ejes</i> y <i>Revisar Eje</i> con <c>Eje1.EJE</c> y los ficheros de el programa de referencia de
    /// <c>ITCP_PRUEBAS25\ejes_062c</c>, con un eje del dibujo, los ajustes, los cuadros y el menú. Borra el dibujo abierto: se lanza en uno de pruebas.
    /// Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr062c_probe.txt</c>), capturas de los cuadros y ficheros escritos en su subcarpeta <c>062c</c>.
    /// </summary>
    public class AxisConvertProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out, _files;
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

        [CommandMethod("ITCP", "ITPRUEBA062C", CommandFlags.Modal)]
        public void Run()
        {
            string root = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "";
            _src = Path.Combine(root, "ejes_062c");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            _files = Path.Combine(_out, "062c");
            Directory.CreateDirectory(_files);
            _report = Path.Combine(_out, "pr062c_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA062C", Line, _src, "Eje1.EJE", "c01_Eje1_landxml.xml", "c02_Eje1_clipplt.asc", "c03_Eje1_inroads.asc",
                "c04_Eje1_topograph.TGH", "c05_Eje1_triton.CL", "c06_Eje1_ferrovial.ODB", "e02_editor_landxml.xml")) return;
            Section("Desde REF: Eje1.EJE en los seis formatos", FromFile);
            Section("Desde REF: eje del dibujo", FromDrawing);
            Section("A REF: los ficheros de el programa de referencia, .EJE y dibujo", ToRefFormat);
            Section("Revisar Eje: tabla, Insertar, Desplazar P.K., Invertir y guardar", Review);
            Section("Ajustes en config.xml", Settings);
            Section("Cuadros", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA062C: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        void Clear()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null) e.Erase(); }
                tr.Commit();
            }
        }

        static readonly string[] Oracles = { "c01_Eje1_landxml.xml", "c02_Eje1_clipplt.asc", "c03_Eje1_inroads.asc", "c04_Eje1_topograph.TGH", "c05_Eje1_triton.CL", "c06_Eje1_ferrovial.ODB" };

        void FromFile()
        {
            var doc = EjeFile.Read(Path.Combine(_src, "Eje1.EJE"));
            for (int i = 0; i < 6; i++)
            {
                var f = AxisFormats.All[i];
                string path = Path.Combine(_files, Oracles[i]);
                string msg = AxisConvertCommands.RunFromRefFormat(doc, f, path);
                var back = AxisConverter.Read(path, f, 0);
                var oracle = AxisConverter.Read(Path.Combine(_src, Oracles[i]), f, 0);
                // c03/c04 de el programa de referencia llevan la curva inicial como recta (D-4): se comparan desde el tercer nodo
                int skip = f == AxisFormat.Inroads || f == AxisFormat.Topograph ? 2 : 0;
                int off = f == AxisFormat.Topograph ? 1 : 0;
                bool same = back.Elements.Count - skip == oracle.Elements.Count - skip + off
                    && back.Elements.Skip(skip).Zip(oracle.Elements.Skip(skip - off), (a, b) => Math.Abs(a.Pk - b.Pk) < 0.002 && Math.Abs(a.X - b.X) < 0.002 && Math.Abs(a.Y - b.Y) < 0.002).All(z => z);
                Check(AxisFormats.Name(f) + ": " + Oracles[i] + " escrito y con los nodos del de el programa de referencia", File.Exists(path) && same && back.Elements.Count == 14, msg);
            }
        }

        void FromDrawing()
        {
            Clear();
            var axis = AxisEje.Read(Path.Combine(_src, "Eje1.EJE"));
            var id = AxisCreateCommands.RunNewAxis(_db, axis, null);
            var loaded = AxisCreateCommands.LoadAxis(_db, id, null);
            string path = Path.Combine(_files, "dibujo_Eje1.xml");
            Line(AxisConvertCommands.RunFromRefFormat(AxisEje.ToDocument(loaded), AxisFormat.LandXml, path));
            var back = AxisConverter.Read(path, AxisFormat.LandXml, 0);
            // la conversión, a la precisión del LandXML, con los nodos del eje del dibujo (que no son exactamente los de Eje1.EJE: el eje del dibujo
            // recalcula los nodos con su geometría y Eje1 tiene quiebros de el programa de referencia, 0,0033 gon en el PK 469,788; se informa la diferencia)
            string d1 = NodeDiff(back.Elements, AxisEje.ToDocument(loaded).Elements, 2e-6, 2e-5);
            Check("el eje del dibujo escrito en LandXML y leído da sus nodos", d1.Length == 0, back.Elements.Count + " nodos " + d1);
            Line("       (frente a Eje1.EJE: " + NodeDiff(back.Elements, EjeFile.Read(Path.Combine(_src, "Eje1.EJE")).Elements, 1e-3, 1e-3) + ")");
            Check("el LandXML dice IM-Terra y no REF", File.ReadAllText(path).Contains("<Application name=\"IM-Terra\"") && !File.ReadAllText(path).Contains("el editor del programa de referencia"));
        }

        /// <summary>Primer nodo que difiere (PK, X, Y a <paramref name="tol"/>; R y A a <paramref name="tolRA"/>), o "" si todos coinciden.</summary>
        static string NodeDiff(IList<EjeElement> got, IList<EjeElement> exp, double tol, double tolRA)
        {
            if (got.Count != exp.Count) return got.Count + " nodos en lugar de " + exp.Count;
            for (int i = 0; i < exp.Count; i++)
            {
                var a = got[i]; var b = exp[i];
                if (Math.Abs(a.Pk - b.Pk) >= tol || Math.Abs(a.X - b.X) >= tol || Math.Abs(a.Y - b.Y) >= tol || Math.Abs(a.Radius - b.Radius) >= tolRA || Math.Abs(a.ClothoidParameter - b.ClothoidParameter) >= tolRA)
                    return "nodo " + (i + 1) + ": PK " + a.Pk.ToString("R", Inv) + "/" + b.Pk.ToString("R", Inv) + ", X " + a.X.ToString("R", Inv) + "/" + b.X.ToString("R", Inv) + ", Y " + a.Y.ToString("R", Inv) + "/" + b.Y.ToString("R", Inv)
                        + ", R " + a.Radius.ToString("R", Inv) + "/" + b.Radius.ToString("R", Inv) + ", A " + a.ClothoidParameter.ToString("R", Inv) + "/" + b.ClothoidParameter.ToString("R", Inv);
            }
            return "";
        }

        void ToRefFormat()
        {
            Clear();
            int drawn = 0;
            for (int i = 0; i < 6; i++)
            {
                var f = AxisFormats.All[i];
                string eje = Path.Combine(_files, "a_REF_" + i + ".EJE");
                ObjectId created;
                string msg = AxisConvertCommands.RunToRefFormat(_db, Path.Combine(_src, Oracles[i]), f, 0, eje, 100, "Carretera general", i == 2, out created);
                var d = EjeFile.Read(eje);
                Check(AxisFormats.Name(f) + " a .EJE: cabecera «Carretera_general 100» y " + d.Elements.Count + " nodos", d.HasHeader && d.Norm == "Carretera_general" && Math.Abs(d.Speed - 100) < 1e-9
                    && d.Elements.Count == (f == AxisFormat.Topograph ? 13 : 14), msg);
                if (!created.IsNull) drawn++;
            }
            Check("el de Inroads se ha dibujado como eje (D-7)", drawn == 1);
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                int axes = 0;
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) if (tr.GetObject(id, OpenMode.ForRead) is Polyline && AxisService.IsAxis(tr, id)) axes++;
                Check("un eje en el dibujo", axes == 1, axes.ToString(Inv));
            }
        }

        void Review()
        {
            // .EJE sin tocar: se guarda con sus alineaciones (P-3)
            var doc = AxisCreateCommands.ReadReviewFile(Path.Combine(_src, "Eje1.EJE"), n => 0);
            var t = AxisEntryTable.FromNodes(doc.Elements, doc.Speed, doc.Norm);
            string p1 = Path.Combine(_files, "revisar_sin_cambios.EJE");
            Line(AxisCreateCommands.RunReviewSave(doc, t, false, p1));
            Check("sin cambios: conserva las 9 alineaciones", EjeFile.Read(p1).Alignments.Count == 9 && EjeFile.Read(p1).Elements.Count == 14);
            // con cambios: Invertir, Desplazar P.K. e Insertar; se guarda sin alineaciones
            t.Reverse(); t.ShiftPk(1000); t.Append(0, 0, 25);
            string p2 = Path.Combine(_files, "revisar_cambiado.xml");
            Line(AxisCreateCommands.RunReviewSave(doc, t, true, p2));
            var back = AxisConverter.Read(p2, AxisFormat.LandXml, 0);
            var rev = AxisEdit.ShiftPk(AxisEdit.Reverse(AxisEje.FromDocument(doc)), 1000).ToNodes();
            Check("invertido, desde el PK 1000 y con 25 m más, guardado en LandXML", back.Elements.Count == 15 && Math.Abs(back.Elements[0].Pk - 1000) < 1e-6
                && Math.Abs(back.Elements[0].X - rev[0].X) < 1e-5 && Math.Abs(back.Elements[14].Pk - (rev[13].Pk + 25)) < 1e-5, back.Elements.Count + " nodos");
            // LandXML de entrada (el del editor de el programa de referencia)
            var e02 = AxisCreateCommands.ReadReviewFile(Path.Combine(_src, "e02_editor_landxml.xml"), n => 0);
            Check("abre el LandXML del editor de ejes de el programa de referencia", e02 != null && e02.Elements.Count == 14);
            // eje del dibujo
            Clear();
            var id = AxisCreateCommands.RunNewAxis(_db, AxisEje.FromDocument(doc), null);
            var axis = AxisCreateCommands.LoadAxis(_db, id, null);
            var td = AxisEntryTable.FromNodes(axis.ToNodes(), axis.Speed, axis.Category);
            td.ShiftPk(500);
            ObjectId created;
            Line(AxisCreateCommands.RunEntry(_db, td, axis.Name, id, null, out created));
            var after = AxisCreateCommands.LoadAxis(_db, created, null);
            Check("el eje del dibujo se actualiza (PK inicial 500)", Math.Abs(after.StartPk - 500) < 1e-6 && after.Elements.Count == axis.Elements.Count);
        }

        void Settings()
        {
            var s = new AxisUtilSettings { ConvertInput = 3, ConvertOutput = 5 };
            var ser = new XmlSerializer(typeof(AxisUtilSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            AxisUtilSettings back; using (var r = new StringReader(xml)) back = (AxisUtilSettings)ser.Deserialize(r);
            Check("los formatos elegidos se guardan y se leen en XML", back.ConvertInput == 3 && back.ConvertOutput == 5);
            using (var r = new StringReader("<AxisUtilSettings><PolyInterval>2</PolyInterval></AxisUtilSettings>")) back = (AxisUtilSettings)ser.Deserialize(r);
            Check("un config.xml antiguo se lee con LandXML por defecto", back.PolyInterval == 2 && back.ConvertInput == 0 && back.ConvertOutput == 0);
        }

        void Forms()
        {
            using (var f = new AxisConvertForm(1, 4)) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_conversion_de_ejes");
            var doc = EjeFile.Read(Path.Combine(_src, "Eje1.EJE"));
            using (var f = new AxisEntryForm(AxisEntryTable.FromNodes(doc.Elements, 80, "Generica")))
            {
                f.Text = "Revisar Eje - Eje1.EJE";
                var names = new List<string>(); foreach (System.Windows.Forms.Control c in f.Controls) if (c is System.Windows.Forms.Button) names.Add(c.Text);
                Check("la tabla tiene Borrar, Insertar, Desplazar P.K., Invertir, Aceptar y Anular", names.SequenceEqual(new[] { "Borrar", "Insertar...", "Desplazar P.K....", "Invertir", "Aceptar", "Anular" }), string.Join(", ", names));
                using (var bmp = f.Snapshot()) Shot(bmp, "dlg_revisar_eje");
            }
        }

        void Wiring()
        {
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().Select(n => n.Cmd).ToList();
            foreach (var cmd in new[] { "ITEJECONVERTIR", "ITEJEREVISAR" })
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
