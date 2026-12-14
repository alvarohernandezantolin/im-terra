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

[assembly: CommandClass(typeof(IMTerra.Cad.CatenaryProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 064c (<c>ITPRUEBA064C</c>): dibuja <c>Solera.LON</c> con la rutina de <c>ITPERLON</c> en el marco de el programa de referencia
    /// (origen 468962,697; 4169442,89; plano 1232,50; exageración 10), dibuja la catenaria de <c>Solera.CTN</c> y la compara con
    /// <c>paso0_064c.dxf</c>; luego la vuelve a dibujar, la borra con <c>ITPERCATBORRAR</c> y comprueba que <c>ITPERBORRAR</c> también la quita.
    /// Oráculos en <c>ITCP_PRUEBAS25\longitudinales_064c</c>; informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr064c_probe.txt</c>).
    /// </summary>
    public class CatenaryProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        // Origen x exacto de el programa de referencia (el apoyo del PK 0 en paso0_064c.dxf); y del marco
        const double X0 = 468962.6971566784, Y0 = 4169442.89, Datum = 1232.5, Ex = 10;
        int _bad;
        string _report, _src, _out, _key;
        ProfileLink _link;
        List<LonPoint> _terrain;
        CatenaryDoc _doc;
        readonly LonCatenaryOptions _opt = new LonCatenaryOptions { Layer = "PR064C-CATENARIA", SupportLayer = "PR064C-CATENARIA_APOYO" };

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

        [CommandMethod("ITCP", "ITPRUEBA064C", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "longitudinales_064c");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr064c_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            if (ProbeData.Omit("ITPRUEBA064C", Line, _src, "Solera.LON", "Solera.CTN")) return;
            Section("ITPERLON con Solera.LON y Solera.CTN", Draw);
            Section("Dibujar catenaria frente a el programa de referencia", Catenary1);
            Section("Volver a dibujar (sustituye) y verificar con K 50", Redraw);
            Section("Borrar Catenaria", EraseCat);
            Section("Borrar Perfil quita la catenaria", EraseProfile);
            Section("Fichero .CTN, cuadro, ajustes y vista previa", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA064C: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        Database Db { get { return CadUtil.Doc.Database; } }

        int Count(Func<Entity, bool> where)
        {
            int n = 0;
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, Db, OpenMode.ForRead)) { var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e != null && where(e)) n++; }
                tr.Commit();
            }
            return n;
        }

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

        LonDrawnCommands.Picked Picked()
        {
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction()) { _link = ProfileLinkService.LoadAll(tr, Db)[_key]; tr.Commit(); }
            return LonDrawnCommands.ProfileOf(Db, LonDrawnCommands.IdOf(Db, _link.Base[0]), false);
        }

        void Draw()
        {
            var o = new LongProfileOptions { Exaggeration = 10, AutoDatum = false, Datum = 1232.5, LayerPrefix = "PR064C-PERLONG", LabelInterval = 20 };
            _key = LonDrawnCommands.DrawLonAt(Db, Path.Combine(_src, "Solera.LON"), o, new Point3d(468962.697, 4169442.89, 0), "Solera", out _link);
            var p = Picked();
            _terrain = LonDrawnCommands.TerrainOf(Db, p);
            _doc = CatenaryFile.Read(Path.Combine(_src, "Solera.CTN"));
            Check("perfil con vínculo y Solera.CTN leído (K 2000; 3 apoyos)", _key != null && p.Link != null && _doc.K == 2000 && _doc.Supports.Count == 3 && _terrain.Count > 50,
                _key + "; " + _terrain.Count + " vértices del terreno");
        }

        static double Pk(double x) { return x - X0; }
        static double Z(double y) { return Datum + (y - Y0) / Ex; }

        void Catenary1()
        {
            CatenaryLine line;
            string msg = CatenaryCommands.RunDraw(Db, Picked(), _terrain, _doc, Path.Combine(_src, "Solera.CTN"), _opt, out line);
            Line("   " + msg);
            var posts = Of<Autodesk.AutoCAD.DatabaseServices.Line, double[]>(l => l.Layer == _opt.SupportLayer, l => new[] { Pk(l.StartPoint.X), Z(l.StartPoint.Y), Z(l.EndPoint.Y), l.ColorIndex });
            double[][] want = { new[] { 0.0, 1234.0470, 1254.0470 }, new[] { 150.0, 1233.9570, 1251.9570 }, new[] { 300.0, 1234.8991, 1256.8991 } };
            Check("3 apoyos como los de el programa de referencia (PK, base y cabeza; color 2)", posts.Count == 3 && posts.OrderBy(q => q[0]).Zip(want, (g, w) => Math.Abs(g[0] - w[0]) < 1e-3 && Math.Abs(g[1] - w[1]) < 2e-3 && Math.Abs(g[2] - w[2]) < 2e-3 && g[3] == 2).All(b => b),
                string.Join("; ", posts.Select(q => string.Join(" ", q.Select(v => v.ToString("0.0000", Inv))))));
            var pl = Of<Polyline, List<Point2d>>(q => q.Layer == _opt.Layer, q => Enumerable.Range(0, q.NumberOfVertices).Select(i => q.GetPoint2dAt(i)).ToList()).FirstOrDefault();
            Check("la catenaria tiene 601 vértices", pl != null && pl.Count == 601, pl == null ? "sin polilínea" : pl.Count.ToString(Inv));
            if (pl != null && pl.Count == 601)
            {
                // Cabezas de los apoyos en paso0_064c.dxf (PK 0, 150 y 300)
                var probe = new[] { new[] { 0.0, 1254.0470 }, new[] { 150.0, 1251.9570 }, new[] { 300.0, 1256.8991 } };
                bool ok = probe.All(w => pl.Any(v => Math.Abs(Pk(v.X) - w[0]) < 1e-3 && Math.Abs(Z(v.Y) - w[1]) < 2e-3));
                var low = pl.OrderBy(v => v.Y).First();
                Check("pasa por las cabezas de los apoyos; punto más bajo del primer vano en PK " + Pk(low.X).ToString("0.0", Inv) + ", cota " + Z(low.Y).ToString("0.0000", Inv),
                    ok && Math.Abs(Z(low.Y) - 1251.4014) < 2e-3, "");
            }
            var p = Picked();
            Check("registrada en el vínculo del perfil (grupo CATENARIA) y con datos extendidos", p.Link.Extras.Count(e => e.Kind == "CATENARIA") == 1 && p.Link.Extras.First(e => e.Kind == "CATENARIA").Handles.Count == 4
                && Count(e => CadUtil.XKind(e) == "CATENARIA") == 4, string.Join(", ", p.Link.Extras.Select(e => e.Kind + ":" + e.Handles.Count)));
        }

        void Redraw()
        {
            var d = CatenaryFile.Read(Path.Combine(_src, "Solera.CTN"));
            d.K = 50;
            CatenaryLine line;
            string msg = CatenaryCommands.RunDraw(Db, Picked(), _terrain, d, "", _opt, out line);
            Line("   " + msg);
            Check("volver a dibujar sustituye la anterior (3 apoyos y 1 curva)", Count(e => e.Layer == _opt.SupportLayer) == 3 && Count(e => e.Layer == _opt.Layer) == 1 && Picked().Link.Extras.Count(e => e.Kind == "CATENARIA") == 1);
            var err = Catenary.Verify(line, _terrain, d.MinClearance);
            var e8 = err.FirstOrDefault(e => Math.Abs(e.Pk - 8) < 1e-9);
            Check("con K 50 no cumple: PK 8,000 1238,276 1234,113 −0,837 (como el programa de referencia)", e8 != null && Math.Abs(e8.ZCatenary - 1238.276) < 2e-3 && Math.Abs(e8.ZGround - 1234.113) < 2e-3 && Math.Abs(e8.Difference + 0.837) < 2e-3,
                err.Count + " errores" + (e8 == null ? "" : "; " + e8.ZCatenary.ToString("0.000", Inv) + " " + e8.ZGround.ToString("0.000", Inv) + " " + e8.Difference.ToString("0.000", Inv)));
            Check("el mensaje avisa de los puntos que no cumplen", msg.Contains("por debajo de la distancia mínima"), msg);
        }

        void EraseCat()
        {
            var p = Picked();
            int n;
            using (var tr = Db.TransactionManager.StartTransaction()) { n = CatenaryCommands.EraseCatenary(tr, Db, p); tr.Commit(); }
            Check("Borrar Catenaria quita los apoyos y la curva (4 entidades) y el grupo del vínculo", n == 4 && Count(e => e.Layer.StartsWith("PR064C-CATENARIA")) == 0 && Picked().Link.Extras.All(e => e.Kind != "CATENARIA"), n + " borradas");
            Check("el perfil sigue en el dibujo", Count(e => e.Layer.StartsWith("PR064C-PERLONG")) > 20);
        }

        void EraseProfile()
        {
            CatenaryLine line;
            CatenaryCommands.RunDraw(Db, Picked(), _terrain, _doc, "", _opt, out line);
            int n = LonDrawnCommands.RunErase(Db, _key, Picked().Link);
            Check("Borrar Perfil también quita la catenaria", Count(e => e.Layer.StartsWith("PR064C")) == 0, n + " borradas");
        }

        void Forms()
        {
            string tmp = Path.Combine(_out, "pr064c_copia.CTN");
            CatenaryFile.Write(tmp, _doc);
            var back = CatenaryFile.Read(tmp);
            Check("el .CTN escrito se vuelve a leer igual", back.K == _doc.K && back.Supports.Count == 3 && back.Supports[1].Suspension && back.Supports[2].Height == 22);
            using (var f = new CatenaryForm(_doc, _terrain, _opt, tmp, null, null, null, null))
                Check("el cuadro carga el .CTN y lo devuelve igual", f.TryRead() && f.Result.Supports.Count == 3 && f.Result.K == 2000 && f.Result.Supports[1].Name == "2" && f.Result.Supports[1].Suspension);
            var s = new LonToolsSettings();
            s.Catenary.K = 1500; s.Catenary.Layer = "LINEA";
            var ser = new XmlSerializer(typeof(LonToolsSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            LonToolsSettings rd; using (var r = new StringReader(xml)) rd = (LonToolsSettings)ser.Deserialize(r);
            Check("los ajustes de la catenaria se guardan y se leen en XML", rd.Catenary.K == 1500 && rd.Catenary.Layer == "LINEA" && rd.Catenary.SupportColor == 2);
            var pv = Previews.For(typeof(LonCatenaryOptions));
            if (pv == null) { Check("vista previa de LonCatenaryOptions", false, "sin vista previa"); return; }
            string path = Path.Combine(_out, "preview_LonCatenaryOptions.png");
            using (var bmp = new Bitmap(560, 420)) using (var g = Graphics.FromImage(bmp))
            {
                pv(g, new Rectangle(0, 0, 560, 420), new LonCatenaryOptions());
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                var colors = new HashSet<int>();
                for (int x = 0; x < bmp.Width; x += 3) for (int y = 0; y < bmp.Height; y += 3) colors.Add(bmp.GetPixel(x, y).ToArgb());
                Check("vista previa de LonCatenaryOptions (" + colors.Count + " colores)", colors.Count > 8, path);
            }
        }

        void Wiring()
        {
            var cmds = new[] { "ITPERCATENARIA", "ITPERCATBORRAR", "ITPERCATLISTAR" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().ToList();
            var missing = cmds.Where(c => !help.Contains(c) || !ribbon.Contains(c) || !menu.Any(n => n.Cmd == c)).ToList();
            Check("las 3 órdenes en ITAYUDA, en la cinta y en el menú", missing.Count == 0, string.Join(", ", missing));
            var glyphs = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", glyphs != null && glyphs.Count == 0, glyphs == null ? "sin fuente" : string.Join(", ", glyphs));
        }
    }
}
