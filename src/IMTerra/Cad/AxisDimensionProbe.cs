using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Serialization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.AxisDimensionProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 061 (<c>ITPRUEBA061</c>): <i>Acotar Eje</i>, <i>Borrar acotación</i>, <i>Rotular Alineaciones</i> y <i>Dibujar Diagrama
    /// Curvatura</i> sobre el eje <c>t09b_adaptar_recta.EJE</c> (<c>ITCP_PRUEBAS25\ejes_060</c>) con los recuentos de el programa de referencia de §77. Borra el dibujo abierto: se
    /// lanza en uno de pruebas. Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr061_probe.txt</c>) y capturas de los cuadros.
    /// </summary>
    public class AxisDimensionProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out;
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

        [CommandMethod("ITCP", "ITPRUEBA061", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "ejes_060");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr061_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA061", Line, _src, "t09b_adaptar_recta.EJE")) return;
            Section("Acotar Eje con los valores de el programa de referencia", Dimension);
            Section("Reacotar sustituye y Borrar acotación", ClearAndRedo);
            Section("Varios ejes: borrar uno no toca los otros", SeveralAxes);
            Section("Editar un eje borra su acotación", EditClears);
            Section("Rotular Alineaciones (estilo REF)", Tables);
            Section("Dibujar Diagrama Curvatura", Curvature);
            Section("Ajustes de la acotación en config.xml", Settings);
            Section("Cuadros", Forms);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA061: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        // ------------------------------------------------------------- utilidades

        void EraseAll()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null) e.Erase(); }
                tr.Commit();
            }
        }

        PlanAxis Axis()
        {
            var a = AxisEje.Read(Path.Combine(_src, "t09b_adaptar_recta.EJE"));
            a.Name = "t09b_adaptar_recta";
            return a;
        }

        ObjectId Fresh(bool erase = true)
        {
            if (erase) EraseAll();
            return AxisCreateCommands.RunNewAxis(_db, Axis(), null);
        }

        /// <summary>Entidades del espacio modelo (no borradas) con el tipo y la capa dados (capa null = cualquiera).</summary>
        int Count(Type type, string layer)
        {
            int n = 0;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null || e.IsErased || e.GetType() != type) continue;
                    if (layer == null || string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase)) n++;
                }
                tr.Commit();
            }
            return n;
        }

        // ------------------------------------------------------------- secciones

        void Dimension()
        {
            var id = Fresh();
            string m = AxisDimensionService.RunDimension(_db, id, new AxisDimOptions());
            Line(m);
            Check("125 entidades en EJE-ACOTACION (87 líneas y 38 textos)", Count(typeof(Line), "EJE-ACOTACION") == 87 && Count(typeof(DBText), "EJE-ACOTACION") == 38,
                Count(typeof(Line), "EJE-ACOTACION") + " líneas y " + Count(typeof(DBText), "EJE-ACOTACION") + " textos");
            // el dibujo guarda los elementos encadenados (sin los quiebros del .EJE de prueba): el texto de PK final se compara con el que da el núcleo sobre el eje cargado
            var loaded = AxisCreateCommands.LoadAxis(_db, id, null);
            var want = AxisDimensioning.Build(loaded, new AxisDimOptions()).Texts.First(x => x.Text == AxisDimFormat.Pk(loaded.EndPk));
            string first = null; bool rot = false, align = false;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId oid in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                {
                    var t = tr.GetObject(oid, OpenMode.ForRead) as DBText;
                    if (t == null || t.TextString != want.Text) continue;
                    first = t.TextString;
                    Line("   texto: rot " + t.Rotation.ToString("0.00000", Inv) + ", H " + t.HorizontalMode + ", V " + t.VerticalMode + ", punto " + t.AlignmentPoint.X.ToString("0.000", Inv) + "," + t.AlignmentPoint.Y.ToString("0.000", Inv));
                    rot = Math.Abs(t.Rotation - want.Rotation) < 1e-6;
                    align = t.HorizontalMode == TextHorizontalMode.TextLeft && t.VerticalMode == TextVerticalMode.TextVerticalMid && Math.Abs(t.AlignmentPoint.X - want.X) < 0.003 && Math.Abs(t.AlignmentPoint.Y - want.Y) < 0.003;
                }
                tr.Commit();
            }
            Check("el texto de PK final existe con el giro del núcleo", first != null && rot, want.Rotation.ToString("0.00000", Inv));
            Check("el texto de PK se alinea a la izquierda y centrado en el punto del núcleo", align, want.X.ToString("0.000", Inv) + "," + want.Y.ToString("0.000", Inv));
            // sin la escala por defecto: escala 500 con nombre
            var o = new AxisDimOptions { Scale = 500, TextHeight = 0.75, AxisName = true };
            AxisDimensionService.RunDimension(_db, id, o);
            Check("escala 500: 125 entidades más el nombre en EJE_PK", Count(typeof(Line), "EJE-ACOTACION") == 87 && Count(typeof(DBText), "EJE_PK") == 1);
        }

        void ClearAndRedo()
        {
            var id = Fresh();
            AxisDimensionService.RunDimension(_db, id, new AxisDimOptions());
            var o = new AxisDimOptions { Intersections = true };
            string m = AxisDimensionService.RunDimension(_db, id, o);
            Line(m);
            int lines = Count(typeof(Line), "EJE-ACOTACION");
            Check("reacotar sustituye: 95 líneas (87 + 8 tangentes de PI), no el doble", lines == 95, lines + " líneas");
            bool dashed = false;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId oid in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                { var l = tr.GetObject(oid, OpenMode.ForRead) as Line; if (l != null && !string.IsNullOrEmpty(l.Linetype) && !l.Linetype.Equals("ByLayer", StringComparison.OrdinalIgnoreCase) && !l.Linetype.Equals("Continuous", StringComparison.OrdinalIgnoreCase)) dashed = true; }
                tr.Commit();
            }
            Check("las tangentes de los PI llevan un tipo de línea discontinuo", dashed);
            int n; string r = AxisDimensionService.RunClear(_db, id, out n);
            Check("Borrar acotación quita todas las entidades", n == 95 + 38 && Count(typeof(Line), "EJE-ACOTACION") == 0 && Count(typeof(DBText), "EJE-ACOTACION") == 0, n + " entidades");
            r = AxisDimensionService.RunClear(_db, id, out n);
            Check("con un eje sin acotar: «El eje no esta acotado»", n == 0 && r == "El eje no esta acotado", r);
            bool thrown = false;
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var pl = new Polyline(); pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0); pl.AddVertexAt(1, new Point2d(10, 0), 0, 0, 0);
                var pid = CadUtil.Add(tr, CadUtil.ModelSpace(tr, _db), pl); tr.Commit();
                try { AxisDimensionService.RunDimension(_db, pid, new AxisDimOptions()); } catch (InvalidOperationException) { thrown = true; }
            }
            Check("acotar algo que no es un eje se rechaza", thrown);
        }

        void SeveralAxes()
        {
            EraseAll();
            var a1 = Fresh(false);
            var a2 = AxisCreateCommands.RunNewAxis(_db, AxisCreate.Circular(418700, 4167300, 50, 418750, 4167300, 0, true), null);
            var shifted = Axis(); shifted = AxisEdit.ShiftPk(shifted, 5000); shifted.Name = "Eje3";
            var a3 = AxisCreateCommands.RunNewAxis(_db, shifted, null);
            AxisDimensionService.RunDimension(_db, a1, new AxisDimOptions());
            AxisDimensionService.RunDimension(_db, a2, new AxisDimOptions());
            AxisDimensionService.RunDimension(_db, a3, new AxisDimOptions());
            int total = Count(typeof(Line), "EJE-ACOTACION") + Count(typeof(DBText), "EJE-ACOTACION");
            int n; AxisDimensionService.RunClear(_db, a2, out n);
            int rest = Count(typeof(Line), "EJE-ACOTACION") + Count(typeof(DBText), "EJE-ACOTACION");
            Check("tres ejes acotados y borrar el del medio deja los otros dos", n > 0 && rest == total - n && rest > 200, "total " + total + ", borradas " + n + ", quedan " + rest);
        }

        void EditClears()
        {
            var id = Fresh();
            AxisDimensionService.RunDimension(_db, id, new AxisDimOptions());
            ObjectId created;
            string m = AxisCreateCommands.RunShiftPk(_db, id, 1000, out created);
            Line(m);
            Check("Desplazar PK borra la acotación del eje y lo avisa", Count(typeof(Line), "EJE-ACOTACION") == 0 && m.Contains("acotación"), m);
            AxisDimensionService.RunDimension(_db, created, new AxisDimOptions());
            Check("el eje desplazado se vuelve a acotar con sus PK nuevos", Count(typeof(DBText), "EJE-ACOTACION") == 38);
        }

        void Tables()
        {
            var id = Fresh();
            string m = AxisDimensionService.RunTables(_db, id, 418567.716535433, 4167104.96062992, 1);
            Line(m);
            var tabs = new List<Tuple<string, Dictionary<string, string>>>();
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId oid in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                {
                    var br = tr.GetObject(oid, OpenMode.ForRead) as BlockReference;
                    if (br == null) continue;
                    var d = new Dictionary<string, string>();
                    foreach (ObjectId aid in br.AttributeCollection) { var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead); d[ar.Tag] = ar.TextString; }
                    tabs.Add(Tuple.Create(br.Name, d));
                }
                tr.Commit();
            }
            Check("4 cuadros (uno por unidad de curva)", tabs.Count == 4, tabs.Count.ToString());
            Check("los bloques son ITCP_VERTICE3 (2) e ITCP_VERTICE6 (2)", tabs.Count(t => t.Item1.Equals("ITCP_VERTICE3", StringComparison.OrdinalIgnoreCase)) == 2 && tabs.Count(t => t.Item1.Equals("ITCP_VERTICE6", StringComparison.OrdinalIgnoreCase)) == 2,
                string.Join(",", tabs.Select(t => t.Item1)));
            var withClot = tabs.FirstOrDefault(t => t.Item2.ContainsKey("T") && t.Item2["T"] == "Clotoide-Circular");
            Check("Clotoide-Circular: Long.Total 60.984, Parametro 47.190, Radio 97.727, Tang.Cir -19.345",
                withClot != null && withClot.Item2["V1"] == "60.984" && withClot.Item2["V2"] == "47.190" && withClot.Item2["V4"] == "97.727" && withClot.Item2["V6"] == "-19.345" && withClot.Item2["C6"] == "Tang.Cir=",
                withClot == null ? "no hay cuadro" : string.Join(" ", withClot.Item2.Select(k => k.Key + "=" + k.Value)));
            var circ = tabs.FirstOrDefault(t => t.Item2.ContainsKey("V1") && t.Item2["V1"] == "400.000");
            Check("Curva Circular R 400: Longitud 118.816 y Tangente 59.849", circ != null && circ.Item2["V2"] == "118.816" && circ.Item2["V3"] == "59.849");
            // sin curvas
            EraseAll();
            var line = new PlanAxis { Name = "Recta" }; line.Elements.Add(AxisElement.NewLine(0, 0, 0, 100, 100));
            var lid = AxisCreateCommands.RunNewAxis(_db, line, null);
            Check("un eje sin curvas: «no tiene curvas que rotular»", AxisDimensionService.RunTables(_db, lid, 0, -20, 1).Contains("no tiene curvas"));
        }

        void Curvature()
        {
            var id = Fresh();
            string m = AxisDimensionService.RunCurvature(_db, id, 0, 762.797, 1000, 3, 418451.811023622, 4167346.22047244);
            Line(m);
            Check("línea base y polilínea en PERLONG-CURVATURA", Count(typeof(Line), "PERLONG-CURVATURA") == 1 && Count(typeof(Polyline), "PERLONG-CURVATURA") == 1);
            Check("31 textos en PERLONG-CURVATURA_TEXTOS", Count(typeof(DBText), "PERLONG-CURVATURA_TEXTOS") == 31, Count(typeof(DBText), "PERLONG-CURVATURA_TEXTOS").ToString());
            double ymin = double.MaxValue; int verts = 0;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId oid in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                {
                    var pl = tr.GetObject(oid, OpenMode.ForRead) as Polyline;
                    if (pl == null || pl.Layer != "PERLONG-CURVATURA") continue;
                    verts = pl.NumberOfVertices;
                    for (int i = 0; i < verts; i++) ymin = Math.Min(ymin, pl.GetPoint2dAt(i).Y);
                }
                tr.Commit();
            }
            Check("la polilínea tiene 20 vértices y baja hasta -25 (R = -40, factor 1000)", verts == 20 && Math.Abs(ymin - (4167346.22047244 - 25)) < 1e-6, verts + " vértices, ymin " + ymin.ToString("0.000", Inv));
            bool bad = false;
            try { AxisDimensionService.RunCurvature(_db, id, 100, 50, 1000, 3, 0, 0); } catch (ArgumentException) { bad = true; }
            Check("PK final menor que el inicial se rechaza", bad);
        }

        void Settings()
        {
            var s = new AxisDimSettings { ShortInterval = 5, LongInterval = 50, Scale = 500, TextHeight = 0.75, LongText = 3, SingularText = 1, CurveSide = 1, Intersections = true, InvertVertically = true, UseSpecific = true, SpecificPks = "55;275.25", AxisName = true, OnDraw = false };
            var ser = new XmlSerializer(typeof(AxisDimSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            AxisDimSettings back; using (var r = new StringReader(xml)) back = (AxisDimSettings)ser.Deserialize(r);
            var o = back.ToOptions();
            Check("las opciones se guardan y se leen en XML", o.Short.Interval == 5 && o.Long.Interval == 50 && o.Scale == 500 && o.Long.Text == DimTextMode.Right && o.Singular.Text == DimTextMode.Left && o.CurveSide == DimCurveSide.Exterior
                && o.Intersections && o.InvertVertically && o.UseSpecific && o.SpecificPks.Count == 2 && o.SpecificPks[1] == 275.25 && o.AxisName && !back.OnDraw);
            var def = new AxisDimSettings().ToOptions();
            Check("los valores por defecto son los de el programa de referencia", def.Short.Interval == 10 && def.Long.Interval == 100 && def.Short.Length == 3 && def.Long.Prolongation == 15 && def.Singular.Prolongation == 30 && def.Scale == 1000 && def.TextHeight == 1.5 && def.Layer == "EJE-ACOTACION");
            var rt = new AxisDimSettings(); rt.Set(o);
            Check("Set y ToOptions son inversas", rt.ToOptions().SpecificPks.SequenceEqual(o.SpecificPks) && rt.ShortInterval == 5 && rt.CurveSide == 1);
            Check("la sección Axis/Dimension existe en los ajustes", AppSettings.Current.Axis.Dimension != null);
        }

        void Forms()
        {
            var o = new AxisDimOptions { Intersections = true };
            using (var f = new AxisDimForm(o, new[] { "STANDARD" }, true)) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_acotar_eje");
            using (var f = new AxisDimMarkForm(o.Singular, DimCurveSide.Interior, true)) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_marcas_singulares");
            using (var f = new AxisDimMarkForm(o.Short, DimCurveSide.Interior, false)) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_marcas_cortas");
            using (var f = new AxisPkListForm(new[] { 55.0, 275.25 })) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_pks_del_eje");
            using (var f = new AxisTableStyleForm()) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_rotular_alineaciones");
            using (var f = new AxisCurvatureForm(0, 762.797, 1000, 3)) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_diagrama_curvatura");
            using (var f = new TraceAxisForm("Eje1", 0, 100, 80, "Generica", false, "Dibujar Eje", true)) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_dibujar_eje_acotar");
        }

        /// <summary>Guarda la captura y exige que no esté en blanco: un cuadro sin pintar sale de un solo color.</summary>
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
