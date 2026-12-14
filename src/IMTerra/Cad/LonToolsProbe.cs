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

[assembly: CommandClass(typeof(IMTerra.Cad.LonToolsProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 064a (<c>ITPRUEBA064A</c>): inserta los puntos de <c>puntos_regresion2.txt</c> y ejecuta la rutina de <c>ITPERREGRESION</c>
    /// (r03, r04); dibuja <c>n01_entrada.LON</c> con la rutina de <c>ITPERLON</c> y la polilínea de <c>paso0_064a.dxf</c> y los convierte con la de
    /// <c>ITPERDEDIBUJO</c> (d01, d02); pasa las rutinas de ficheros sobre copias; comprueba ajustes, vistas previas, menú y cinta. Oráculos en
    /// <c>ITCP_PRUEBAS25\longitudinales_064a</c>; informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr064a_probe.txt</c>).
    /// </summary>
    public class LonToolsProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out;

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

        [CommandMethod("ITCP", "ITPRUEBA064A", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "longitudinales_064a");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr064a_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            if (ProbeData.Omit("ITPRUEBA064A", Line, _src, "Solera.EJE", "Solera.LON", "SoleraB.LON", "Solera8.TRA", "puntos_regresion2.txt", "r03_regresion.LON", "r04_regresion.LON",
                "n01_entrada.LON", "d02_polilinea.LON", "e01_despk.LON", "m01_mezclar.LON", "x01_mezclatra.LON", "t02_tra_d2_5.LON", "p01_pk5.LON")) return;
            Section("Obtener Perfil por Regresión con puntos del dibujo (r03, r04)", Regression);
            Section("Convertir Perfil de Dibujo: perfil de IM-Terra (d01)", FromProfile);
            Section("Convertir Perfil de Dibujo: polilínea suelta (d02)", FromPolyline);
            Section("Órdenes de ficheros sobre copias", Files);
            Section("Ajustes y vistas previas", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA064A: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        static string Fmt(IList<LonPoint> pts) { return string.Join(" | ", pts.Select(p => p.Pk.ToString("0.000", Inv) + " " + p.Elevation.ToString("0.000", Inv) + " " + p.Comment)); }

        static bool Same(IList<LonPoint> got, IList<LonPoint> want, bool codes)
        {
            if (got.Count != want.Count) return false;
            for (int i = 0; i < got.Count; i++)
                if (Math.Abs(got[i].Pk - want[i].Pk) > 0.0011 || Math.Abs(got[i].Elevation - want[i].Elevation) > 0.0011 || (codes && (got[i].Comment ?? "") != (want[i].Comment ?? "").TrimEnd())) return false;
            return true;
        }

        void Regression()
        {
            var db = CadUtil.Doc.Database;
            var recs = File.ReadAllLines(Path.Combine(_src, "puntos_regresion2.txt")).Where(l => l.Trim().Length > 0).Select(l => l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                .Select(t => new PointRecord { Name = t[0], Code = t[1], X = double.Parse(t[2], Inv), Y = double.Parse(t[3], Inv), Z = double.Parse(t[4], Inv) }).ToList();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                PointService.Insert(tr, db, recs, AppSettings.Current.Points);
                tr.Commit();
            }
            List<PointRecord> pts;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var names = new HashSet<string>(recs.Select(r => r.Name));
                pts = CrossConvertService.ReadPoints(tr, db, null).Where(p => p.Name != null && names.Contains(p.Name)).ToList();
                tr.Commit();
            }
            Check("los 14 puntos insertados se leen del dibujo con número y código", pts.Count == 14 && pts.Any(p => p.Name == "107" && p.Code == "CERO" && Math.Abs(p.Z) < 1e-9), pts.Count + " puntos");
            string eje = Path.Combine(_src, "Solera.EJE");
            var axis = AxisEje.Read(eje);
            // r03: PK 5-150, franja 2,5, sin extremos ni cota nula, número del punto (D-7: el vértice de cota 0 se quita)
            string f03 = Path.Combine(_out, "pr064a_r03.LON");
            string msg = LonToolsCommands.RunRegression(axis, eje, pts, new LonRegressionCadOptions { Start = 5, End = 150, Band = 2.5, Extremes = false, InterpolateZero = false, Code = CodigoRegresion.NumeroDelPunto }, f03);
            var got = LonFile.Read(f03);
            var want = LonFile.Read(Path.Combine(_src, "r03_regresion.LON")).Points.Where(p => Math.Abs(p.Elevation) > 1e-9).ToList();
            Check("r03 sin el vértice de cota 0, con la cabecera del eje", Same(got.Points, want, true) && got.EjePath != null && got.EjePath.EndsWith("Solera.EJE"), msg + " → " + Fmt(got.Points));
            // r04: PK 20-85, extremos y cota nula, código del punto; extremo final en el PK 85 con los dos últimos vértices
            string f04 = Path.Combine(_out, "pr064a_r04.LON");
            msg = LonToolsCommands.RunRegression(axis, eje, pts, new LonRegressionCadOptions { Start = 20, End = 85, Band = 2.5 }, f04);
            var w04 = LonFile.Read(Path.Combine(_src, "r04_regresion.LON")).Points.Take(8).ToList();
            w04.Add(new LonPoint { Pk = 85, Elevation = 1231.40 + (1231.40 - 1231.61) / 8 * 5 });
            got = LonFile.Read(f04);
            Check("r04 hasta el PK 80 y el extremo del PK 85 (D-7)", Same(got.Points, w04, true), msg + " → " + Fmt(got.Points));
        }

        static List<ProfilePoint> LonProfile(string path, out double length)
        {
            var d = LonFile.Read(path);
            var pts = new List<ProfilePoint>();
            foreach (var p in d.Points) if (pts.Count == 0 || p.Pk > pts[pts.Count - 1].Dist + 1e-9) pts.Add(new ProfilePoint { Dist = p.Pk, Z = p.Elevation });
            length = pts[pts.Count - 1].Dist;
            return pts;
        }

        void FromProfile()
        {
            var db = CadUtil.Doc.Database;
            double len;
            var terr = LonProfile(Path.Combine(_src, "n01_entrada.LON"), out len);
            var o = new LongProfileOptions { StartPk = 0, Exaggeration = 10, LayerPrefix = "PR064A-PERLONG" };
            var al = new Alignment(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(len, 0, 0) });
            var profs = new List<List<ProfilePoint>> { terr };
            var lay = ProfileDrawer.ComputeLayout(profs, o);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ProfileDrawer.DrawLongitudinal(tr, db, "n01_entrada", al, new List<string> { "Terreno" }, profs, o, new Point3d(70000, 70000, 0), lay);
                tr.Commit();
            }
            ObjectId terrain = ObjectId.Null;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Polyline;
                    if (e != null && e.Layer == "PR064A-PERLONG-TERRENO") { terrain = id; break; }
                }
                tr.Commit();
            }
            ProfileFrame frame;
            var verts = LonToolsCommands.ReadDrawn(db, terrain, out frame);
            Check("el terreno dibujado se reconoce como perfil de IM-Terra", frame != null, verts.Count + " vértices");
            string f = Path.Combine(_out, "pr064a_d01.LON");
            string msg = LonToolsCommands.RunFromDrawing(verts, frame, new LonFromDrawingOptions { Start = 10, End = 40 }, f);
            Check("intervalo 10-40: solo el vértice 20; 101,7 (como d01)", Same(LonFile.Read(f).Points, new List<LonPoint> { new LonPoint { Pk = 20, Elevation = 101.7 } }, false), msg);
            f = Path.Combine(_out, "pr064a_d01_todo.LON");
            LonToolsCommands.RunFromDrawing(verts, frame, new LonFromDrawingOptions(), f);
            Check("sin intervalo: el perfil entero de n01", Same(LonFile.Read(f).Points, LonFile.Read(Path.Combine(_src, "n01_entrada.LON")).Points, false), Fmt(LonFile.Read(f).Points));
        }

        void FromPolyline()
        {
            var db = CadUtil.Doc.Database;
            ObjectId id;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var pl = new Polyline();
                pl.AddVertexAt(0, new Point2d(468362.7800127275, 4169332.394209091), 0, 0, 0);
                pl.AddVertexAt(1, new Point2d(468373.024107273, 4169338.041594546), 0, 0, 0);
                pl.AddVertexAt(2, new Point2d(468383.0055327275, 4169333.707554546), 0, 0, 0);
                id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db), pl);
                tr.Commit();
            }
            ProfileFrame frame;
            var verts = LonToolsCommands.ReadDrawn(db, id, out frame);
            Check("una polilínea suelta no tiene marco", frame == null && verts.Count == 3);
            string f = Path.Combine(_out, "pr064a_d02.LON");
            string msg = LonToolsCommands.RunFromDrawing(verts, null, new LonFromDrawingOptions { Pk0 = 100, Z0 = 500, ScaleH = 1000, ScaleV = 100 }, f);
            Check("PK 100, cota 500, H 1000 y V 100: d02", Same(LonFile.Read(f).Points, LonFile.Read(Path.Combine(_src, "d02_polilinea.LON")).Points, false), msg);
        }

        string Copy(string name, string as_)
        {
            string p = Path.Combine(_out, as_);
            File.Copy(Path.Combine(_src, name), p, true);
            return p;
        }

        void Files()
        {
            string e = Copy("Solera.LON", "pr064a_edit.LON");
            string msg = LonToolsCommands.RunEdit(new LonEditOptions { SourceFile = e, Operation = OperacionLon.DesplazarPk, Value = 1000 });
            Check("Desplazar P.K. sobre el mismo fichero: e01 y copia .BAK", Same(LonFile.Read(e).Points, LonFile.Read(Path.Combine(_src, "e01_despk.LON")).Points, true)
                && File.Exists(Path.ChangeExtension(e, ".BAK")) && LonFile.Read(e).HeaderLines.Count == 2, msg);
            string m = Path.Combine(_out, "pr064a_m01.LON");
            msg = LonToolsCommands.RunMerge(new LonMergeOptions { File1 = Path.Combine(_src, "Solera.LON"), File2 = Path.Combine(_src, "SoleraB.LON"), Output = m });
            Check("Mezclar: m01", Same(LonFile.Read(m).Points, LonFile.Read(Path.Combine(_src, "m01_mezclar.LON")).Points, true), msg);
            string x = Copy("SoleraB.LON", "pr064a_x01.LON");
            msg = LonToolsCommands.RunMergeTra(new LonMergeTraOptions { LonFile = x, TraFile = Path.Combine(_src, "Solera8.TRA") });
            Check("Mezclar con Transversales: x01", Same(LonFile.Read(x).Points, LonFile.Read(Path.Combine(_src, "x01_mezclatra.LON")).Points, true), msg);
            string t = Path.Combine(_out, "pr064a_t02.LON");
            msg = LonToolsCommands.RunFromTra(new LonFromTraOptions { TraFile = Path.Combine(_src, "Solera8.TRA"), Offset = 2.5, Output = t });
            Check("Convertir de Transversales a 2,5 m: t02", Same(LonFile.Read(t).Points, LonFile.Read(Path.Combine(_src, "t02_tra_d2_5.LON")).Points, false), msg);
            string p = Path.Combine(_out, "pr064a_p01.LON");
            msg = LonToolsCommands.RunPkTra(new LonPkTraOptions { TraFile = Path.Combine(_src, "Solera8.TRA"), Pk = 5, Output = p });
            Check("Convertir un PK de Transversales (5): p01", Same(LonFile.Read(p).Points, LonFile.Read(Path.Combine(_src, "p01_pk5.LON")).Points, true), msg);
            var a = LonFile.Read(Path.Combine(_src, "Solera.LON")); var b = LonFile.Read(Path.Combine(_src, "SoleraB.LON"));
            var rows = LonToolsCommands.RunCompare(a, b, new LonCompareCadOptions());
            Check("Comparación con los valores por defecto: las 131 filas de c01", rows.Count == 131, rows.Count + " filas");
        }

        void Forms()
        {
            var s = new LonToolsSettings();
            s.Edit.Operation = OperacionLon.Invertir; s.Regression.Band = 2.5; s.Regression.Code = CodigoRegresion.NumeroDelPunto; s.FromDrawing.ScaleV = 200;
            var ser = new XmlSerializer(typeof(LonToolsSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            LonToolsSettings back; using (var r = new StringReader(xml)) back = (LonToolsSettings)ser.Deserialize(r);
            Check("los ajustes se guardan y se leen en XML", back.Edit.Operation == OperacionLon.Invertir && back.Regression.Band == 2.5 && back.Regression.Code == CodigoRegresion.NumeroDelPunto && back.FromDrawing.ScaleV == 200);
            Check("AppSettings tiene la sección Longitudinales", AppSettings.Current.Longitudinales != null);
            foreach (var ty in new[] { typeof(LonEditOptions), typeof(LonMergeOptions), typeof(LonMergeTraOptions), typeof(LonCompareCadOptions), typeof(LonFromTraOptions), typeof(LonPkTraOptions), typeof(LonRegressionCadOptions), typeof(LonFromDrawingOptions) })
            {
                var pv = Previews.For(ty);
                if (pv == null) { Check("vista previa de " + ty.Name, false, "sin vista previa"); continue; }
                string path = Path.Combine(_out, "preview_" + ty.Name + ".png");
                using (var bmp = new Bitmap(560, 420)) using (var g = Graphics.FromImage(bmp))
                {
                    pv(g, new Rectangle(0, 0, 560, 420), Activator.CreateInstance(ty));
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    var colors = new HashSet<int>();
                    for (int x = 0; x < bmp.Width; x += 3) for (int y = 0; y < bmp.Height; y += 3) colors.Add(bmp.GetPixel(x, y).ToArgb());
                    Check("vista previa de " + ty.Name + " (" + colors.Count + " colores)", colors.Count > 8, path);
                }
            }
        }

        void Wiring()
        {
            var cmds = new[] { "ITPEREDITAR", "ITPERMEZCLAR", "ITPERMEZCLATRA", "ITPERCOMPARAR", "ITPERDETRA", "ITPERPKTRA", "ITPERENTRADA", "ITPERREGRESION", "ITPERDEDIBUJO" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = MdtMenu.Tree(CommandTable.Panels).All().ToList();
            var missing = cmds.Where(c => !help.Contains(c) || !ribbon.Contains(c) || !menu.Any(n => n.Cmd == c)).ToList();
            Check("las nueve órdenes en ITAYUDA, en la cinta y en el menú", missing.Count == 0, string.Join(", ", missing));
            var edit = menu.Where(n => n.Cmd == "ITPEREDITAR").ToList();
            Check("las tres entradas de Editar (Desplazar P.K., Desplazar Cotas, Invertir Perfil) llaman a ITPEREDITAR", edit.Count == 3 && edit.All(n => n.Kind == MenuKind.Command)
                && edit.Any(n => n.Text.StartsWith("Invertir Perfil")), string.Join(", ", edit.Select(n => n.Text)));
            var glyphs = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", glyphs != null && glyphs.Count == 0, glyphs == null ? "sin fuente" : string.Join(", ", glyphs));
        }
    }
}
