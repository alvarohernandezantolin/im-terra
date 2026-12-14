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

[assembly: CommandClass(typeof(IMTerra.Cad.LonSheetProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 064d (<c>ITPRUEBA064D</c>): <c>ITPERHOJAS</c> con <c>Solera.EJE</c> frente a los 4 marcos de el programa de referencia
    /// (<c>paso0_064d_hojas.dxf</c>), <c>ITSEGPERFILES</c> de un segmento de Solera (componentes de Ejemplo08 y la sección tipo «Solera» de IM-Terra) con su
    /// vínculo, <c>ITPERSECCION</c> en dos PK frente al Listado de Áreas y <c>ITPERBORRAR</c>. Oráculos en <c>ITCP_PRUEBAS25\longitudinales_064d</c>; informe en
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>pr064d_probe.txt</c>).
    /// </summary>
    public class LonSheetProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out, _segPath, _key;
        ProfileLink _link;

        // Esquinas de los 4 marcos de paso0_064d_hojas.dxf (DIN-A3, 1:500, solapes 5 y 5, ocupación 148,5)
        static readonly double[][] Want =
        {
            new[] { 468448.365, 4169219.212, 468492.622, 4169330.752, 468423.606, 4169358.136, 468379.349, 4169246.596 },
            new[] { 468484.72, 4169314.128, 468545.637, 4169417.516, 468481.665, 4169455.208, 468420.748, 4169351.82 },
            new[] { 468536.717, 4169403.124, 468603.895, 4169502.557, 468542.371, 4169544.124, 468475.192, 4169444.69 },
            new[] { 468589.373, 4169484.75, 468677.122, 4169566.604, 468626.474, 4169620.899, 468538.726, 4169539.044 }
        };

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

        [CommandMethod("ITCP", "ITPRUEBA064D", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "longitudinales_064d");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr064d_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            if (ProbeData.Omit("ITPRUEBA064D", Line, _src, "Solera.EJE", "Solera.RAS", "Solera.TRA", "Solera.LON", "solera.PER", "Solera.SOB")) return;
            Section("Dibujar Hojas de Cartografía frente a el programa de referencia", Sheets);
            Section("ITSEGPERFILES con vínculo y segmento", SegmentProfile);
            Section("Dibujar Sección en Perfil", Sections);
            Section("Borrar Perfil quita las secciones", Erase);
            Section("Ajustes y vistas previas", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA064D: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        Database Db { get { return CadUtil.Doc.Database; } }

        List<R> Of<T, R>(Func<T, bool> where, Func<T, R> map) where T : Entity
        {
            var res = new List<R>();
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, Db, OpenMode.ForRead)) { var e = tr.GetObject(id, OpenMode.ForRead) as T; if (e != null && where(e)) res.Add(map(e)); }
                tr.Commit();
            }
            return res;
        }

        void Sheets()
        {
            var axis = AxisEje.Read(Path.Combine(_src, "Solera.EJE"));
            var o = new LonSheetsOptions { Paper = "DIN-A3", HorizontalScale = 500, VerticalScale = 100, Layer = "PR064D-HOJAS" };
            var formats = File.Exists(Path.Combine(_src, "HOJAS.DAT")) ? PaperFormats.Read(Path.Combine(_src, "HOJAS.DAT")) : LonSheetCommands.Formats();
            List<CartoSheet> sheets;
            Line("   " + LonSheetCommands.RunSheets(Db, axis, o, formats, out sheets));
            var frames = Of<Polyline, double[]>(p => p.Layer == "PR064D-HOJAS" && CadUtil.XKind(p) == LonSheetCommands.SheetKind,
                p => Enumerable.Range(0, 4).SelectMany(k => new[] { p.GetPoint2dAt(k).X, p.GetPoint2dAt(k).Y }).ToArray());
            double worst = 0;
            if (frames.Count == 4)
                for (int i = 0; i < 4; i++) for (int k = 0; k < 8; k++) worst = Math.Max(worst, Math.Abs(frames[i][k] - Want[i][k]));
            Check("4 marcos como los de el programa de referencia (peor diferencia " + worst.ToString("0.0000", Inv) + " m)", frames.Count == 4 && worst < 0.01, frames.Count + " marcos");
            var nums = Of<DBText, string>(t => t.Layer == "PR064D-HOJAS", t => t.TextString);
            Check("número de hoja en cada marco (1 a 4)", nums.OrderBy(s => s).SequenceEqual(new[] { "1", "2", "3", "4" }), string.Join(",", nums));
            var xd = Of<Polyline, TypedValue[]>(p => p.Layer == "PR064D-HOJAS", CadUtil.GetXData).FirstOrDefault();
            Check("datos extendidos: escalas, solapes, papel y número", xd != null && xd.Length == 8 && Convert.ToDouble(xd[2].Value) == 500 && Convert.ToDouble(xd[3].Value) == 100 && Convert.ToInt32(xd[6].Value) == 3,
                xd == null ? "sin datos" : string.Join(" ", xd.Skip(1).Select(v => Convert.ToString(v.Value, Inv))));
            o.CleanLayer = true;
            LonSheetCommands.RunSheets(Db, axis, o, formats, out sheets);
            Check("con Limpiar Capa se sustituyen (4 marcos y 4 números)", Of<Entity, int>(e => e.Layer == "PR064D-HOJAS", e => 1).Count == 8);
            bool threw = false;
            try { LonSheetCommands.RunSheets(Db, axis, new LonSheetsOptions { Paper = "DIN-A3", Occupation = 300, Layer = "PR064D-HOJAS" }, formats, out sheets); }
            catch (ArgumentException) { threw = true; }
            Check("ocupación mayor que la hoja: error como el programa de referencia", threw);
        }

        void SegmentProfile()
        {
            string dir = Path.Combine(_out, "seg064d");
            Directory.CreateDirectory(dir);
            foreach (string e in new[] { "Solera.EJE", "Solera.RAS", "Solera.TRA", "Solera.LON", "solera.PER", "Solera.SOB" }) File.Copy(Path.Combine(_src, e), Path.Combine(dir, e), true);
            SectionFile.Write(Path.Combine(dir, "Solera.ITSEC"), TypicalSection.Solera());
            var files = new Dictionary<SegmentComponentKind, string>
            {
                { SegmentComponentKind.Eje, Path.Combine(dir, "Solera.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(dir, "Solera.RAS") },
                { SegmentComponentKind.Transversales, Path.Combine(dir, "Solera.TRA") }, { SegmentComponentKind.Longitudinal, Path.Combine(dir, "Solera.LON") },
                { SegmentComponentKind.Peraltes, Path.Combine(dir, "solera.PER") }, { SegmentComponentKind.Sobreanchos, Path.Combine(dir, "Solera.SOB") },
                { SegmentComponentKind.Seccion, Path.Combine(dir, "Solera.ITSEC") }
            };
            _segPath = Path.Combine(dir, "Solera.ITSEG");
            SegmentText.Write(_segPath, SegmentFiles.FromFiles("Solera", dir, files));
            var before = Keys();
            string msg = SegmentCommands.RunProfiles(CadUtil.Doc, new SegmentProfilesOptions { SegmentFile = _segPath, Longitudinal = true, Sections = false }, new Point3d(470000, 4170000, 0));
            Line("   " + msg);
            _key = Keys().FirstOrDefault(k => !before.Contains(k));
            Reload();
            Check("la longitudinal del segmento queda con vínculo y con la ruta del segmento", _link != null && string.Equals(_link.SegmentPath, Path.GetFullPath(_segPath), StringComparison.OrdinalIgnoreCase) && _link.Base.Count > 10,
                _key + ": " + (_link == null ? "sin vínculo" : _link.SegmentPath + "; " + _link.Base.Count + " entidades"));
        }

        List<string> Keys()
        {
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction()) { var k = ProfileLinkService.LoadAll(tr, Db).Keys.ToList(); tr.Commit(); return k; }
        }

        void Reload()
        {
            if (_key == null) { _link = null; return; }
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction()) { _link = ProfileLinkService.LoadAll(tr, Db)[_key]; tr.Commit(); }
        }

        LonDrawnCommands.Picked Picked()
        {
            Reload();
            return LonDrawnCommands.ProfileOf(Db, LonDrawnCommands.IdOf(Db, _link.Base[0]), false);
        }

        void Sections()
        {
            var p = Picked();
            var d = LonSheetCommands.SegmentOf(Db, p, _segPath);
            var o = new LonSectionOptions { Layer = "PR064D-SECCION" };
            foreach (double pk in new[] { 60.0, 200.0 })
            {
                double x, y;
                p.Frame.ToDrawing(pk, GradeQuery.ElevationAt(d.Grade, pk), out x, out y);
                var r = LonSheetCommands.RunSection(Db, p, d, x, y, o);
                var want = ProfileSection.At(d, pk, new AreaOptions());
                AreasProfiles info;
                var row = AreasSegment.Areas(d, new AreasSegmentOptions { PkStart = pk, PkEnd = pk + 5, Interval = 5, Singular = false }, out info).Rows.FirstOrDefault(q => Math.Abs(q.Pk - pk) < 1e-6);
                Check("PK " + pk.ToString("0", Inv) + ": «" + r.Text + "», como el Listado de Áreas", Math.Abs(r.UsedPk - pk) < 1e-3 && r.Text == want.Text && row != null
                    && Math.Abs(row.Earth + row.Transit + row.Rock - r.Cut) < 1e-6 && Math.Abs(row.Fill - r.Fill) < 1e-6);
            }
            var brs = Of<BlockReference, Point3d>(b => b.Layer == "PR064D-SECCION" && CadUtil.XKind(b) == LonSheetCommands.SectionKind, b => b.Position);
            Check("2 secciones como bloque en los puntos designados", brs.Count == 2, brs.Count.ToString(Inv));
            int inner = 0;
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, Db, OpenMode.ForRead))
                {
                    var b = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (b == null || b.Layer != "PR064D-SECCION") continue;
                    foreach (ObjectId e in (BlockTableRecord)tr.GetObject(b.BlockTableRecord, OpenMode.ForRead)) inner++;
                }
                tr.Commit();
            }
            Check("cada bloque lleva terreno, sección, marco y texto (8 entidades)", inner == 8, inner.ToString(Inv));
            Reload();
            Check("registradas en el vínculo (grupo SECCION)", _link.Extras.Count(e => e.Kind == LonSheetCommands.SectionKind) == 2);
            var o2 = new LonSectionOptions { Layer = "PR064D-SECCION2", AsBlock = false, Frame = false };
            double xa, ya;
            p = Picked();
            p.Frame.ToDrawing(100, GradeQuery.ElevationAt(d.Grade, 100), out xa, out ya);
            LonSheetCommands.RunSection(Db, p, d, xa, ya, o2);
            Check("sin bloque ni marco: terreno, sección y texto sueltos", Of<Entity, int>(e => e.Layer == "PR064D-SECCION2", e => 1).Count == 3);
        }

        void Erase()
        {
            Reload();
            int n = LonDrawnCommands.RunErase(Db, _key, _link);
            int left = Of<Entity, int>(e => e.Layer.StartsWith("PR064D-SECCION"), e => 1).Count;
            Check("Borrar Perfil quita el perfil del segmento y las secciones", left == 0 && n > 10, n + " borradas; quedan " + left);
        }

        void Forms()
        {
            var s = new LonToolsSettings();
            s.Sheets.Paper = "DIN-A1"; s.Sheets.CleanLayer = true; s.Section.AsBlock = false; s.Section.Margin = 3;
            var ser = new XmlSerializer(typeof(LonToolsSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            LonToolsSettings back; using (var r = new StringReader(xml)) back = (LonToolsSettings)ser.Deserialize(r);
            Check("los ajustes se guardan y se leen en XML", back.Sheets.Paper == "DIN-A1" && back.Sheets.CleanLayer && !back.Section.AsBlock && back.Section.Margin == 3);
            foreach (var ty in new[] { typeof(LonSheetsOptions), typeof(LonSectionOptions) })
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
            var cmds = new[] { "ITPERHOJAS", "ITPERSECCION" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().ToList();
            var missing = cmds.Where(c => !help.Contains(c) || !ribbon.Contains(c) || !menu.Any(n => n.Cmd == c)).ToList();
            Check("las 2 órdenes en ITAYUDA, en la cinta y en el menú", missing.Count == 0, string.Join(", ", missing));
            var glyphs = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", glyphs != null && glyphs.Count == 0, glyphs == null ? "sin fuente" : string.Join(", ", glyphs));
        }
    }
}
