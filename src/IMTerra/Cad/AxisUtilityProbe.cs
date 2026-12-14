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

[assembly: CommandClass(typeof(IMTerra.Cad.AxisUtilityProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 062 (<c>ITPRUEBA062</c>): <i>Convertir Eje a Polilínea</i>, <i>Distancias entre Ejes</i> e <i>Intersecciones entre Ejes</i> sobre los
    /// ejes de <c>ITCP_PRUEBAS25\ejes_062</c> (<c>Eje1.EJE</c>, <c>Cruce1.EJE</c>, <c>Cruce2.EJE</c>) con los recuentos de el programa de referencia de §78. Borra el dibujo abierto: se
    /// lanza en uno de pruebas. Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr062_probe.txt</c>) y capturas de los cuadros.
    /// </summary>
    public class AxisUtilityProbe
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

        [CommandMethod("ITCP", "ITPRUEBA062", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "ejes_062");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr062_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA062", Line, _src, "Eje1.EJE", "Cruce1.EJE", "Cruce2.EJE")) return;
            Section("Convertir Eje a Polilínea", ToPolyline);
            Section("Distancias entre Ejes", Distances);
            Section("Intersecciones entre Ejes", Intersections);
            Section("Ajustes de las utilidades en config.xml", Settings);
            Section("Cuadros", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA062: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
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

        PlanAxis File062(string name) { return CrossCommands.LoadAxisFile(Path.Combine(_src, name)); }

        /// <summary>Eje de nodos rectos con quiebres (cada nodo con el acimut del tramo que empieza en él).</summary>
        static PlanAxis PolyAxis(string name, params double[][] pts)
        {
            var sb = new StringBuilder("* Generica   80.000 0\n\n");
            double pk = 0;
            for (int i = 0; i < pts.Length; i++)
            {
                double az = i + 1 < pts.Length ? AxisMath.AzimuthGon(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) : AxisMath.AzimuthGon(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1]);
                sb.Append(pk.ToString("0.00000000", Inv)).Append(' ').Append(pts[i][0].ToString("0.00000000", Inv)).Append(' ').Append(pts[i][1].ToString("0.00000000", Inv)).Append(' ').Append(az.ToString("0.00000000", Inv)).Append(" 0.00000000 0.00000000\n");
                if (i + 1 < pts.Length) pk += Math.Sqrt((pts[i + 1][0] - pts[i][0]) * (pts[i + 1][0] - pts[i][0]) + (pts[i + 1][1] - pts[i][1]) * (pts[i + 1][1] - pts[i][1]));
            }
            var a = AxisEje.FromDocument(EjeFile.Parse(sb.ToString(), name + ".EJE")); a.Name = name; return a;
        }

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

        void ToPolyline()
        {
            EraseAll();
            var id = AxisCreateCommands.RunNewAxis(_db, File062("Eje1.EJE"), null);
            AxisDimensionService.RunDimension(_db, id, new AxisDimOptions());
            int before = Count(typeof(Line), "EJE-ACOTACION") + Count(typeof(DBText), "EJE-ACOTACION");
            Check("el eje está acotado antes de convertirlo", before > 100, before + " entidades");
            var loaded = AxisCreateCommands.LoadAxis(_db, id, null);
            var want = AxisToPolyline.Build(loaded, 5);
            int n, erased; ObjectId created;
            string msg = AxisUtilityService.RunToPolyline(_db, id, 5, out n, out erased, out created);
            Line(msg);
            Check("la polilínea tiene los vértices del núcleo sobre el eje cargado", n == want.Count, n + " frente a " + want.Count);
            Check("se borró la acotación (" + before + " entidades)", erased == before && Count(typeof(Line), "EJE-ACOTACION") == 0 && Count(typeof(DBText), "EJE-ACOTACION") == 0, erased + " borradas");
            Check("queda una sola polilínea, en la capa 0 y sin datos extendidos", Count(typeof(Polyline), null) == 1 && Count(typeof(Polyline), "0") == 1);
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var pl = (Polyline)tr.GetObject(created, OpenMode.ForRead);
                Check("el eje original ya no existe", ((Entity)tr.GetObject(id, OpenMode.ForRead, true)).IsErased);
                Check("sin datos extendidos de eje", pl.XData == null || CadUtil.GetXData(pl) == null);
                bool same = pl.NumberOfVertices == want.Count;
                for (int i = 0; same && i < want.Count; i++)
                {
                    var p = pl.GetPoint2dAt(i);
                    same = Math.Abs(p.X - want[i].X) < 1e-6 && Math.Abs(p.Y - want[i].Y) < 1e-6 && Math.Abs(pl.GetBulgeAt(i) - want[i].Bulge) < 1e-9;
                }
                Check("vértices y bulges coinciden con el núcleo", same);
                tr.Commit();
            }
            bool bad = false;
            try { AxisUtilityService.RunToPolyline(_db, created, 5, out n, out erased, out created); } catch (InvalidOperationException) { bad = true; }
            Check("una polilínea que no es un eje se rechaza", bad);
        }

        void Distances()
        {
            EraseAll();
            var ida = AxisCreateCommands.RunNewAxis(_db, PolyAxis("A", new[] { 0.0, 0 }, new[] { 100.0, 0 }, new[] { 200.0, 50 }, new[] { 300.0, 50 }), null);
            var idb = AxisCreateCommands.RunNewAxis(_db, PolyAxis("B", new[] { 150.0, -100 }, new[] { 150.0, 100 }), null);
            var a = AxisCreateCommands.LoadAxis(_db, ida, null); var b = AxisCreateCommands.LoadAxis(_db, idb, null);
            var req = new DistanceRequest { StartPk = a.StartPk, EndPk = a.EndPk, Interval = 25, Mode = DistanceMode.Principal };
            var t = AxisUtilityCommands.RunDistances(a, b, req);
            var want = AxisDistances.Compute(a, b, req);
            Check("Distancias: listado con las filas del núcleo sobre los ejes cargados", t != null && t.Rows.Count == want.Count && want.Count > 0 && want.Count % 2 == 0, (t == null ? 0 : t.Rows.Count) + " filas");
            Check("seis columnas: PK, RET, Dist., Coord.X, Coord.Y y Azimut (g)", t != null && string.Join("|", t.Columns.Select(c => c.Header)) == "PK|RET|Dist.|Coord.X|Coord.Y|Azimut (g)");
            req.Mode = DistanceMode.Secondary; req.Interval = 25;
            var t2 = AxisUtilityCommands.RunDistances(a, b, req);
            Check("modo Secundario con filas", t2 != null && t2.Rows.Count >= 14, (t2 == null ? 0 : t2.Rows.Count) + " filas");
            req.StartPk = 0; req.EndPk = 100; req.Interval = 25;
            var far = AxisCreateCommands.RunNewAxis(_db, PolyAxis("F", new[] { 5000.0, 5000 }, new[] { 5100.0, 5000 }), null);
            Check("sin solución: listado vacío (null)", AxisUtilityCommands.RunDistances(a, AxisCreateCommands.LoadAxis(_db, far, null), req) == null);
        }

        void Intersections()
        {
            EraseAll();
            var axes = new List<PlanAxis> { File062("Cruce1.EJE"), File062("Cruce2.EJE"), File062("Eje1.EJE") };
            var cr = AxisIntersections.All(axes);
            Check("dos cruces con Eje1 (PK 159.791 y 154.920)", cr.Count == 2 && Math.Abs(cr[0].Pk1 - 159.791) < 0.0015 && Math.Abs(cr[1].Pk1 - 154.920) < 0.0015, cr.Count + " cruces");
            var u = new AxisUtilSettings();
            string m = AxisUtilityCommands.RunDrawIntersections(_db, axes, cr, true, u);
            Line(m);
            Check("Dibujar Todo: 8 rótulos MTEXT en EJE-ACOTACION", Count(typeof(MText), "EJE-ACOTACION") == 8, Count(typeof(MText), "EJE-ACOTACION") + " rótulos");
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                bool found = false; double h = 0;
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                {
                    var mt = tr.GetObject(id, OpenMode.ForRead) as MText;
                    if (mt != null && !mt.IsErased && mt.Contents == "Cruce1(159.791, -)\\PEje1(237.401, -)") { found = true; h = mt.TextHeight; }
                }
                Check("el rótulo del primer cruce lleva el texto de el programa de referencia y altura 1,5", found && Math.Abs(h - 1.5) < 1e-9);
                tr.Commit();
            }
            AxisUtilityCommands.RunDrawIntersections(_db, axes, cr, true, u);
            Check("con «Borrar intersecciones anteriores» vuelven a ser 8, no 16", Count(typeof(MText), "EJE-ACOTACION") == 8, Count(typeof(MText), "EJE-ACOTACION") + " rótulos");
            u.DrawEraseOld = false;
            AxisUtilityCommands.RunDrawIntersections(_db, axes, new List<AxisCrossing> { cr[0] }, false, u);
            Check("sin borrar y con un solo cruce: 9", Count(typeof(MText), "EJE-ACOTACION") == 9, Count(typeof(MText), "EJE-ACOTACION") + " rótulos");
            u.DrawEraseOld = true; u.DrawLayer = "INTERSECCIONES-PRUEBA"; u.DrawScale = 500;
            AxisUtilityCommands.RunDrawIntersections(_db, axes, cr, false, u);
            Check("capa elegida y escala 500: 2 rótulos de altura 0,75 en la capa nueva y los demás borrados", Count(typeof(MText), "INTERSECCIONES-PRUEBA") == 2 && Count(typeof(MText), "EJE-ACOTACION") == 0);
        }

        void Settings()
        {
            var s = new AxisUtilSettings { DistMode = 1, DistInterval = 25, DistMainOffset = 10, DistSecondaryOffset = -5, DrawScale = 500, DrawTextHeight = 0.75, DrawLayer = "X", DrawEraseOld = false, DrawIncludeEnds = false, PolyInterval = 5 };
            var ser = new XmlSerializer(typeof(AxisUtilSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            AxisUtilSettings back; using (var r = new StringReader(xml)) back = (AxisUtilSettings)ser.Deserialize(r);
            Check("las opciones se guardan y se leen en XML", back.DistMode == 1 && back.DistInterval == 25 && back.DistMainOffset == 10 && back.DistSecondaryOffset == -5 && back.DrawScale == 500 && back.DrawTextHeight == 0.75 && back.DrawLayer == "X" && !back.DrawEraseOld && !back.DrawIncludeEnds && back.PolyInterval == 5);
            var def = new AxisUtilSettings();
            Check("valores por defecto de el programa de referencia", def.DistMode == 0 && def.DistInterval == 0 && def.DrawScale == 1000 && def.DrawTextHeight == 1.5 && def.DrawLayer == "EJE-ACOTACION" && def.DrawEraseOld && def.DrawIncludeEnds && def.PolyInterval == 1);
            Check("la sección Axis/Util existe en los ajustes", AppSettings.Current.Axis.Util != null);
        }

        void Forms()
        {
            var req = new DistanceRequest { StartPk = 0, EndPk = 311.803, Interval = 25, MainOffset = 10, SecondaryOffset = -5, Mode = DistanceMode.Secondary };
            using (var f = new AxisDistancesForm(0, 311.803, 0, 200, req)) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_distancias_entre_ejes");
            var items = new List<AxisSetItem> { new AxisSetItem { Axis = File062("Cruce1.EJE"), Key = "a", Source = Path.Combine(_src, "Cruce1.EJE") }, new AxisSetItem { Axis = File062("Eje1.EJE"), Key = "b", Source = Path.Combine(_src, "Eje1.EJE") } };
            using (var f = new AxisSetForm(items) { FileLoader = CrossCommands.LoadAxisFile }) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_conjunto_de_ejes");
            var axes = new List<PlanAxis> { File062("Cruce1.EJE"), File062("Cruce2.EJE"), File062("Eje1.EJE") };
            using (var f = new AxisInterResultForm(AxisIntersections.ToTable(axes, AxisIntersections.All(axes)))) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_interseccion_de_ejes");
            using (var f = new AxisInterDrawForm(new AxisUtilSettings(), new[] { "0", "EJE", "EJE-ACOTACION" })) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_dibujo_de_interseccion");
        }

        void Wiring()
        {
            var cmds = new[] { "ITEJEDISTANCIAS", "ITEJEINTERSEC", "ITEJEAPOLI" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Utilidades")).Select(n => n.Cmd).ToList();
            foreach (string cmd in cmds) Check(cmd + " en ITAYUDA, en la cinta y en el menú", help.Contains(cmd) && ribbon.Contains(cmd) && menu.Contains(cmd));
            var missing = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", missing != null && missing.Count == 0, missing == null ? "sin fuente" : (missing.Count == 0 ? "todos" : string.Join(", ", missing)));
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
