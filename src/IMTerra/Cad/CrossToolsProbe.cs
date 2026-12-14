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

[assembly: CommandClass(typeof(IMTerra.Cad.CrossToolsProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 063b (<c>ITPRUEBA063B</c>): dibuja <c>Solera8.TRA</c> con <c>ITTRADIBUJAR</c> y ejecuta las rutinas de <c>ITTRAANADIR</c>,
    /// <c>ITTRAPROPIEDADES</c>, <c>ITTRAPLANTAPUN</c>, <c>ITTRACORTES</c> e <c>ITTRACONVCORTES</c> frente a los oráculos de
    /// <c>ITCP_PRUEBAS25\transversales_063b</c>; comprueba ajustes, vistas previas, menú y cinta. Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr063b_probe.txt</c>).
    /// </summary>
    public class CrossToolsProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out;
        CrossLink _link; string _key;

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

        [CommandMethod("ITCP", "ITPRUEBA063B", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "transversales_063b");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr063b_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            if (ProbeData.Omit("ITPRUEBA063B", Line, _src, "Solera.EJE", "Solera8.TRA", "Solera8b.TRA", "puntos_cortes.txt", "t03_convertir_cortes.TRA")) return;
            Section("Matriz de Solera8.TRA", Build);
            Section("Añadir Perfiles al Dibujo (t01)", Add);
            Section("Propiedades", Properties);
            Section("Proyectar Puntos en Planta (t02)", PlanPoints);
            Section("Dibujar y Convertir Cortes (t03)", Cuts);
            Section("Ajustes y vistas previas", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA063B: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        void Build()
        {
            var o = new CrossDrawCadOptions { TraFile = Path.Combine(_src, "Solera8.TRA"), AxisFile = Path.Combine(_src, "Solera.EJE"), Title = "PR063B" };
            string msg = CrossDrawCommands.RunDraw(o, new XYZ(50000, 50000, 0));
            List<CrossLink> found;
            CrossDrawCommands.RunFind(new CrossFindOptions { Title = "PR063B", Zoom = false }, out found);
            _link = found.FirstOrDefault();
            using (var tr = CadUtil.Doc.Database.TransactionManager.StartTransaction())
            {
                _key = CrossDrawService.LoadLinks(tr, CadUtil.Doc.Database).Where(kv => kv.Value.Title == "PR063B").Select(kv => kv.Key).FirstOrDefault();
                tr.Commit();
            }
            Check("matriz dibujada y vinculada (7 perfiles)", _link != null && _link.Profiles.Count == 7 && _key != null, msg.Split('\n')[0]);
        }

        void Add()
        {
            var db = CadUtil.Doc.Database;
            int drawn;
            string msg = CrossToolsCommands.RunAdd(db, _key, _link, Path.Combine(_src, "Solera8b.TRA"), new CrossAddOptions(), out drawn);
            Check("7 perfiles añadidos", drawn == 7, msg);
            // Como en t01: mismos X que el terreno de cada perfil y la Y 0,5 más abajo (escala 1000/1000)
            var tra = TraFile.Read(Path.Combine(_src, "Solera8.TRA"));
            List<CrossLink> found;
            CrossDrawCommands.RunFind(new CrossFindOptions { Title = "PR063B", Zoom = false }, out found);
            var link = found.First();
            int bad = 0, checkedProfiles = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var p in link.ToDrawn())
                {
                    var prof = tra.Profiles.First(x => Math.Abs(x.Pk - p.Pk) < 1e-6);
                    var lp = link.Profiles.First(x => x.Number == p.Number);
                    var pl = lp.Handles.Select(h => { long v = long.Parse(h, NumberStyles.HexNumber); ObjectId id; return db.TryGetObjectId(new Handle(v), out id) ? tr.GetObject(id, OpenMode.ForRead) as Polyline : null; })
                        .FirstOrDefault(x => x != null && x.Layer == "PERTRAN-TRANS");
                    if (pl == null) { bad++; continue; }
                    checkedProfiles++;
                    for (int i = 0; i < pl.NumberOfVertices; i++)
                    {
                        var q = pl.GetPoint2dAt(i);
                        if (Math.Abs(q.X - (p.AxisX + prof.Points[i].Offset)) > 1e-6 || Math.Abs(q.Y - (p.YOf(prof.Points[i].Elevation) - 0.5 * p.Scale)) > 1e-6) { bad++; break; }
                    }
                }
                tr.Commit();
            }
            Check("cada polilínea con los X del terreno y la Y −0,5 (como t01), registrada en el vínculo", checkedProfiles == 7 && bad == 0, checkedProfiles + " perfiles, " + bad + " distintos");
        }

        void Properties()
        {
            var t = CrossToolsCommands.PropertiesTable(_link);
            var cells = t.Format(false).ToDictionary(r => r[0], r => r[1]);
            Check("PK 0 a 25, 7 cortes, cotas 1233,023 y 1234,372, media (mín + máx)/2",
                cells["P.K. inicial"] == "0.000" && cells["P.K. final"] == "25.000" && cells["Número de cortes"] == "7" && cells["Cota mínima"] == "1233.023" && cells["Cota máxima"] == "1234.372" && cells["Cota media"] == "1233.698",
                string.Join("; ", cells.Select(kv => kv.Key + "=" + kv.Value)));
        }

        void PlanPoints()
        {
            var db = CadUtil.Doc.Database;
            var axis = AxisEje.Read(Path.Combine(_src, "Solera.EJE"));
            var p5 = _link.ToDrawn().First(p => Math.Abs(p.Pk - 5) < 1e-6);
            // Los dos puntos de t02 designados a −2,617 y 4,2645 del eje (el clic exacto del DXF; el listado lo redondea a 4,264), con las cotas 1233,984 y 1233,731
            var pts = new[] { CrossProjectPlan.Point(axis, p5, p5.AxisX - 2.617, p5.YOf(1233.984)), CrossProjectPlan.Point(axis, p5, p5.AxisX + 4.2645, p5.YOf(1233.731)) };
            var want = new[] { new XYZ(468414.159, 4169242.980, 1233.984), new XYZ(468420.896, 4169241.576, 1233.731) };
            bool same = pts.Zip(want, (g, w) => Math.Abs(g.X - w.X) < 6e-4 && Math.Abs(g.Y - w.Y) < 6e-4 && Math.Abs(g.Z - w.Z) < 1e-6).All(b => b);
            Check("X, Y y Z en planta como t02", same, string.Join(" | ", pts.Select(p => p.X.ToString("0.000", Inv) + " " + p.Y.ToString("0.000", Inv) + " " + p.Z.ToString("0.000", Inv))));
            int before = Count(db, "TRANSVER_PTPROY_PLANTA") + Count(db, "TRANSVER_PTPROY_ALZADO");
            CrossToolsCommands.DrawPlanPoints(db, pts, new CrossPlanPointsOptions());
            Check("un círculo en alzado y otro en planta por punto", Count(db, "TRANSVER_PTPROY_PLANTA") + Count(db, "TRANSVER_PTPROY_ALZADO") == before + 4);
        }

        static int Count(Database db, string layer)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead)) { var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e != null && e.Layer == layer) n++; }
                tr.Commit();
            }
            return n;
        }

        void Cuts()
        {
            var db = CadUtil.Doc.Database;
            var pts = File.ReadAllLines(Path.Combine(_src, "puntos_cortes.txt")).Select(l => l.Split(' ')).ToDictionary(f => f[0], f => new XYZ(double.Parse(f[1], Inv), double.Parse(f[2], Inv), double.Parse(f[3], Inv)));
            var ids = new List<ObjectId>();
            foreach (var c in new[] { new { Pk = 60.0, Names = new[] { "6", "7", "8", "9", "10" } }, new { Pk = 80.0, Names = new[] { "11", "12", "13", "14", "15" } } })
                ids.Add(CrossToolsCommands.DrawCut(db, new CrossCut { Pk = c.Pk, AxisIndex = 2, Names = c.Names.ToList(), Vertices = c.Names.Select(n => pts[n]).ToList() }, "PERTRAN-TRANS"));
            string tra = Path.Combine(_out, "pr063b_cortes.TRA");
            string msg = CrossToolsCommands.RunConvertCuts(db, ids, AxisEje.Read(Path.Combine(_src, "Solera.EJE")), tra);
            Check("el .TRA de los cortes, igual a t03 byte a byte (con el eje para el sentido)", File.ReadAllBytes(tra).SequenceEqual(File.ReadAllBytes(Path.Combine(_src, "t03_convertir_cortes.TRA"))), msg);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var c = CrossToolsCommands.ReadCut(tr, ids[0]);
                tr.Commit();
                Check("los datos del corte se leen del dibujo", c != null && c.Pk == 60 && c.AxisIndex == 2 && c.Names[2] == "8" && c.Vertices.Count == 5);
            }
        }

        void Forms()
        {
            var s = new CrossSettings();
            s.Add.Color = 5; s.PlanPoints.Block = "Arbol"; s.Cuts.Interval = 15;
            var ser = new XmlSerializer(typeof(CrossSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            CrossSettings back; using (var r = new StringReader(xml)) back = (CrossSettings)ser.Deserialize(r);
            Check("los ajustes se guardan y se leen en XML", back.Add.Color == 5 && back.PlanPoints.Block == "Arbol" && back.Cuts.Interval == 15);
            foreach (var ty in new[] { typeof(CrossAddOptions), typeof(CrossPlanPointsOptions), typeof(CrossCutsOptions) })
            {
                var pv = Previews.For(ty);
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
            var cmds = new[] { "ITTRAANADIR", "ITTRAPROPIEDADES", "ITTRAPLANTAPUN", "ITTRACORTES", "ITTRACONVCORTES" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = MdtMenu.Tree(CommandTable.Panels).All().ToList();
            var missing = cmds.Where(c => !help.Contains(c) || !ribbon.Contains(c) || !menu.Any(n => n.Cmd == c)).ToList();
            Check("las cinco órdenes en ITAYUDA, en la cinta y en el menú", missing.Count == 0, string.Join(", ", missing));
            var refuerzo = menu.FirstOrDefault(n => n.Text.StartsWith("Eliminar Refuerzo"));
            var esv = menu.FirstOrDefault(n => n.Text.StartsWith("Dibujar Perfiles Esviados"));
            Check("Eliminar Refuerzo «no aplica» y Esviados «en parte» → ITTRADIBUJAR", refuerzo != null && refuerzo.Kind == MenuKind.NotApplicable && esv != null && esv.Kind == MenuKind.Partial && esv.Cmd == "ITTRADIBUJAR");
            var glyphs = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", glyphs != null && glyphs.Count == 0, glyphs == null ? "sin fuente" : string.Join(", ", glyphs));
        }
    }
}
