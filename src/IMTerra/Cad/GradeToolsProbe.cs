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

[assembly: CommandClass(typeof(IMTerra.Cad.GradeToolsProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 063 (<c>ITPRUEBA063</c>): dibuja el perfil de Solera (<c>Solera.LON</c>) y el de A1 con <see cref="ProfileDrawer"/>, importa
    /// <c>Solera.RAS</c> y ejecuta las rutinas de <c>ITRASANALIZAR</c>, <c>ITRASCOMPARAR</c>, <c>ITRASALON</c>, <c>ITRASADAPTAR</c>, <c>ITRASAUTO</c> e
    /// <c>ITRASREVISAR</c> frente a los oráculos de <c>ITCP_PRUEBAS25\rasantes_063</c>; captura cuadros y vistas previas y comprueba menú y cinta.
    /// Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr063_probe.txt</c>).
    /// </summary>
    public class GradeToolsProbe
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

        ObjectId _terrain, _grade, _terrainA1;

        [CommandMethod("ITCP", "ITPRUEBA063", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "rasantes_063");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr063_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            if (ProbeData.Omit("ITPRUEBA063", Line, _src, "A1.LON", "Solera.LON", "Solera.RAS", "Solera2.RAS", "a01_A1_def.RAS", "o01_analizar_solera.txt", "o02_comparar_solera.txt",
                "o05_rasterr_fich_i10.LON", "o06_adaptar_Solera.RAS")) return;
            Section("Perfiles de Solera y A1 y rasante importada", Build);
            Section("Analizar Puntos en Perfil (o01)", Analyze);
            Section("Comparar Rasantes (o02)", Compare);
            Section("Copiar Rasante a Terreno (o05)", ToLon);
            Section("Adaptar a Longitudinal (o06)", Adapt);
            Section("Rasante Automática (A1 = a01)", Auto);
            Section("Revisar Rasante", Review);
            Section("Ajustes, cuadros y vistas previas", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA063: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        static List<ProfilePoint> Lon(string path, out double length)
        {
            var d = LonFile.Read(path);
            var pts = new List<ProfilePoint>();
            foreach (var p in d.Points) if (pts.Count == 0 || p.Pk > pts[pts.Count - 1].Dist + 1e-9) pts.Add(new ProfilePoint { Dist = p.Pk, Z = p.Elevation });
            length = pts[pts.Count - 1].Dist;
            return pts;
        }

        ObjectId DrawProfile(Database db, string lon, string prefix, Point3d origin, double exaggeration)
        {
            double len;
            var terr = Lon(Path.Combine(_src, lon), out len);
            var o = new LongProfileOptions { StartPk = 0, Exaggeration = exaggeration, LayerPrefix = prefix };
            var al = new Alignment(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(len, 0, 0) });
            var profs = new List<List<ProfilePoint>> { terr };
            var lay = ProfileDrawer.ComputeLayout(profs, o);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ProfileDrawer.DrawLongitudinal(tr, db, Path.GetFileNameWithoutExtension(lon), al, new List<string> { "Terreno" }, profs, o, origin, lay);
                tr.Commit();
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Polyline;
                    if (e != null && e.Layer == prefix + "-TERRENO") return id;
                }
            }
            return ObjectId.Null;
        }

        void Build()
        {
            var db = CadUtil.Doc.Database;
            _terrain = DrawProfile(db, "Solera.LON", "PR063-PERLONG", new Point3d(10000, 10000, 0), 10);
            _terrainA1 = DrawProfile(db, "A1.LON", "PR063A-PERLONG", new Point3d(10000, 13000, 0), 10);
            Check("perfiles dibujados", !_terrain.IsNull && !_terrainA1.IsNull);
            string msg = GradeCommands.RunImport(db, _terrain, new GradeImportOptions { File = Path.Combine(_src, "Solera.RAS"), Layer = "PR063-RASANTE", Labels = true, Guitar = false }, out _grade);
            Check("Solera.RAS importada sobre el perfil", !_grade.IsNull, msg);
        }

        static List<string[]> Txt(string path)
        {
            return File.ReadAllLines(path, Encoding.UTF8).Select(l => l.Trim()).Where(l => l.Length > 0 && (char.IsDigit(l[0]) || (l[0] == '-' && l.Length > 1 && char.IsDigit(l[1]))))
                .Select(l => l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).ToList();
        }

        void Analyze()
        {
            var db = CadUtil.Doc.Database;
            var o = Txt(Path.Combine(_src, "o01_analizar_solera.txt"));
            var pks = o.Select(r => double.Parse(r[0], Inv)).ToList();
            foreach (var viaFile in new[] { false, true })
            {
                ProfileFrame frame; Func<double, double> ground;
                var g = GradeToolsCommands.LoadForProfile(db, viaFile ? _terrain : _grade, viaFile ? Path.Combine(_src, "Solera.RAS") : null, out frame, out ground);
                List<GradeAnalysisRow> rows;
                string msg = GradeToolsCommands.RunAnalyze(g, ground, pks, out rows);
                var cells = GradeAnalysis.ToTable(rows).Format(false);
                int bad = 0;
                for (int i = 0; i < Math.Min(o.Count, cells.Length); i++)
                {
                    if (cells[i][0] != o[i][0] || cells[i][1] != o[i][1] || Math.Abs(rows[i].Slope - double.Parse(o[i][4], Inv)) > 1e-6) bad++;
                    else if (i > 0 && (cells[i][2] != o[i][2] || Math.Abs(double.Parse(cells[i][3], Inv) - double.Parse(o[i][3], Inv)) > 0.0011)) bad++;
                }
                Check((viaFile ? "terreno del perfil + .RAS" : "rasante dibujada") + ": " + rows.Count + " filas como el programa de referencia (salvo la rasante del PK 0, P-1)", rows.Count == o.Count && bad == 0, bad + " distintas; " + msg);
            }
        }

        void Compare()
        {
            var a = GradeToolsCommands.ReadRas(Path.Combine(_src, "Solera.RAS"));
            var b = GradeToolsCommands.ReadRas(Path.Combine(_src, "Solera2.RAS"));
            var rows = GradeToolsCommands.RunCompare(a, b, new GradeCompareCadOptions());
            var o = Txt(Path.Combine(_src, "o02_comparar_solera.txt"));
            var cells = GradeCompare.ToTable(rows, a.Name, b.Name).Format(false);
            int bad = Enumerable.Range(0, Math.Min(o.Count, cells.Length)).Count(i => !cells[i].SequenceEqual(o[i]));
            Check("valores por defecto (vértices e intervalo 10): " + rows.Count + " cortes como el programa de referencia", rows.Count == o.Count && bad == 0, bad + " distintos");
            var r2 = GradeToolsCommands.RunCompare(a, b, new GradeCompareCadOptions { Start = 100, End = 200, UseInterval = false, Distances = "150; 160" });
            Check("tramo 100-200 con vértices y distancias", r2.Count == 6, string.Join(", ", r2.Select(r => r.Pk.ToString("0.###", Inv))));
        }

        void ToLon()
        {
            string path = Path.Combine(_out, "pr063_rasterr_i10.LON");
            ProfileFrame frame; string warn; GradeLine g;
            using (var tr = CadUtil.Doc.Database.TransactionManager.StartTransaction()) { g = GradeService.Load(tr, _grade, out frame, out warn); tr.Commit(); }
            string msg = GradeToolsCommands.RunToLon(g, new GradeToLonOptions { File = path, Overwrite = true, Interval = 10 });
            Check("la rasante dibujada da o05 byte a byte", File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(Path.Combine(_src, "o05_rasterr_fich_i10.LON"))), msg);
            bool threw = false;
            try { GradeToolsCommands.RunToLon(g, new GradeToLonOptions { File = path, Overwrite = false, Interval = 10 }); } catch (IOException) { threw = true; }
            Check("no sobrescribe sin permiso", threw);
        }

        void Adapt()
        {
            var db = CadUtil.Doc.Database;
            var want = GradeToolsCommands.ReadRas(Path.Combine(_src, "o06_adaptar_Solera.RAS"));
            string ras = Path.Combine(_out, "pr063_adaptada.RAS");
            ObjectId created;
            string msg = GradeToolsCommands.RunAdapt(db, _grade, want.Vertices[2].Pk, want.Vertices[7].Pk, ras, out created);
            GradeLine got; ProfileFrame frame; string warn;
            using (var tr = db.TransactionManager.StartTransaction()) { got = GradeService.Load(tr, created, out frame, out warn); tr.Commit(); }
            var expect = want.Vertices.Where((v, i) => i != 4).ToList();
            int bad = 0;
            for (int i = 0; i < Math.Min(expect.Count, got.Vertices.Count); i++)
                if (Math.Abs(got.Vertices[i].Pk - expect[i].Pk) > 2e-3 || Math.Abs(got.Vertices[i].Elevation - expect[i].Elevation) > 2e-3 || Math.Abs(got.Vertices[i].Parameter - expect[i].Parameter) > 1e-6) bad++;
            Check("rasante redibujada con los vértices de o06 (sin el duplicado, D-6)", got.Vertices.Count == expect.Count && bad == 0, got.Vertices.Count + " vértices, " + bad + " distintos; " + msg);
            Check("guardada también en .RAS", File.Exists(ras) && GradeToolsCommands.ReadRas(ras).Vertices.Count == expect.Count);
            _grade = created;
            // Vuelve a la rasante original para lo que sigue
            _grade = GradeToolsCommands.Redraw(db, _grade, GradeToolsCommands.ReadRas(Path.Combine(_src, "Solera.RAS")));
        }

        void Auto()
        {
            var db = CadUtil.Doc.Database;
            var o = new GradeAutoOptions();
            List<double> pks, zs;
            GradeToolsCommands.AutoDefaults(db, _terrainA1, o, out pks, out zs);
            Check("extremos propuestos con el terreno", Math.Abs(o.PkStart) < 1e-6 && Math.Abs(o.PkEnd - 400) < 1e-6 && Math.Abs(o.ElevationStart - 100) < 1e-3 && Math.Abs(o.ElevationEnd - 100) < 1e-3,
                o.PkStart + " " + o.PkEnd + " " + o.ElevationStart + " " + o.ElevationEnd);
            var rep = GradeToolsCommands.RunAuto(pks, zs, o);
            var want = GradeToolsCommands.ReadRas(Path.Combine(_src, "a01_A1_def.RAS"));
            bool same = rep.Line.Vertices.Count == 3 && Enumerable.Range(0, 3).All(i => Math.Abs(rep.Line.Vertices[i].Pk - want.Vertices[i].Pk) < 1e-3 && Math.Abs(rep.Line.Vertices[i].Elevation - want.Vertices[i].Elevation) < 1e-3 && Math.Abs(rep.Line.Vertices[i].Parameter - want.Vertices[i].Parameter) < 0.5);
            Check("A1 da la rasante de el programa de referencia (Kv 2500 en el PK 200)", same, rep.Summary());
            var id = GradeToolsCommands.PlaceAuto(db, _terrainA1, rep, o);
            GradeLine back; ProfileFrame frame; string warn;
            using (var tr = db.TransactionManager.StartTransaction()) { back = GradeService.Load(tr, id, out frame, out warn); tr.Commit(); }
            Check("rasante automática dibujada sobre el perfil de A1", back.Vertices.Count == 3 && back.Name == "Automática");
        }

        void Review()
        {
            var db = CadUtil.Doc.Database;
            GradeLine g; ProfileFrame frame; string warn;
            using (var tr = db.TransactionManager.StartTransaction()) { g = GradeService.Load(tr, _grade, out frame, out warn); tr.Commit(); }
            using (var f = new GradeEntryForm(g, g.Name)) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_revisar_rasante");
            var id = GradeToolsCommands.Redraw(db, _grade, GradeEdit.ShiftElevation(g, 1));
            GradeLine back;
            using (var tr = db.TransactionManager.StartTransaction()) { back = GradeService.Load(tr, id, out frame, out warn); tr.Commit(); }
            Check("Aceptar sustituye la rasante en el mismo perfil", Math.Abs(back.Vertices[3].Elevation - g.Vertices[3].Elevation - 1) < 1e-9 && back.Vertices.Count == g.Vertices.Count);
            _grade = id;
        }

        void Forms()
        {
            var s = new GradeSettings();
            s.Auto.MaxSlope = 7; s.ToLon.Interval = 2; s.Compare.Distances = "150"; s.Analyze.Interval = 25; s.Adapt.Designate = false;
            var ser = new XmlSerializer(typeof(GradeSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            GradeSettings back; using (var r = new StringReader(xml)) back = (GradeSettings)ser.Deserialize(r);
            Check("los cuadros se guardan y se leen en XML", back.Auto.MaxSlope == 7 && back.ToLon.Interval == 2 && back.Compare.Distances == "150" && back.Analyze.Interval == 25 && !back.Adapt.Designate);
            using (var f = new GradeAnalyzeForm(new[] { 50.5, 130 }, 0, 358.333, new GradeAnalyzeOptions())) using (var bmp = f.Snapshot()) Shot(bmp, "dlg_analizar_puntos");
            foreach (var ty in new[] { typeof(GradeAnalyzeOptions), typeof(GradeCompareCadOptions), typeof(GradeToLonOptions), typeof(GradeAdaptOptions), typeof(GradeAutoOptions) })
            {
                var pv = Previews.For(ty);
                using (var bmp = new Bitmap(560, 420)) using (var g = Graphics.FromImage(bmp)) { pv(g, new Rectangle(0, 0, 560, 420), Activator.CreateInstance(ty)); Shot(bmp, "preview_" + ty.Name); }
            }
        }

        void Wiring()
        {
            var cmds = new[] { "ITRASAUTO", "ITRASREVISAR", "ITRASANALIZAR", "ITRASCOMPARAR", "ITRASALON", "ITRASADAPTAR" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().Select(n => n.Cmd).ToList();
            var missing = cmds.Where(c => !help.Contains(c) || !ribbon.Contains(c) || !menu.Contains(c)).ToList();
            Check("las seis órdenes en ITAYUDA, en la cinta y en el menú", missing.Count == 0, string.Join(", ", missing));
            var glyphs = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", glyphs != null && glyphs.Count == 0, glyphs == null ? "sin fuente" : string.Join(", ", glyphs));
        }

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
