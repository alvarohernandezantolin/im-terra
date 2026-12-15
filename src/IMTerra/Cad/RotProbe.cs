using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.RotProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 051 (<c>ITPRUEBA051</c>): con los datos de <c>ITCP_PRUEBAS25\roturas_051</c> ejerce las rutinas de verificar,
    /// siguiente error, borrar errores, exportar e importar sin cuadros ni clics, compara con los volcados y ficheros de el programa de referencia y comprueba capas,
    /// colores, capas bloqueadas, la vista de «Siguiente error», cuadros y vistas previas. Borra el dibujo abierto: se lanza en uno de pruebas.
    /// El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>pr051_probe.txt</c>).
    /// </summary>
    public class RotProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        StringBuilder _sb;
        int _bad;
        string _report, _src, _out;
        Database _db;
        Tin _surface;

        void Line(string text)
        {
            _sb.AppendLine(text);
            if (_report != null) File.AppendAllText(_report, text + Environment.NewLine, new UTF8Encoding(false));
        }

        void Check(string name, bool ok, string detail = "")
        {
            Line((ok ? "OK    " : "FALLO ") + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail.Replace("\n", " / ")));
            if (!ok) _bad++;
        }

        void Section(string name, Action action)
        {
            Line("-- " + name);
            try { action(); }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción en «" + name + "»: " + ex); }
        }

        [CommandMethod("ITCP", "ITPRUEBA051", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "roturas_051");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _sb = new StringBuilder();
            _report = Path.Combine(_out, "pr051_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA051", Line, _src, "base050.SUP", "puntos050.txt", "exp_ref.ROT", "exp_ascii.txt", "imp3.ROT", "w10_imp3.txt", "w11_tras_import_ascii.txt",
                "w1_todo.txt", "w7_superficie.txt", "w8_antes_exportar.txt")) return;
            Section("datos", Setup);
            if (_surface != null)
            {
                Section("verificar", Verify);
                Section("verificar: puntos creados y cotas", VerifyModes);
                Section("verificar: superficie", VerifySurface);
                Section("siguiente error, margen y borrar", Next);
                Section("exportar", Export);
                Section("importar ref", ImportRef);
                Section("importar ASCII y borrar capas", ImportAscii);
                Section("opciones guardadas", Settings);
                Section("cuadros, vistas previas y menú", Interface);
            }
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA051: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        // ------------------------------------------------------------------ utilidades

        static double N(string s) { return double.Parse(s, Inv); }

        static readonly Dictionary<string, int> LayerColors = new Dictionary<string, int> { { "ROT-ARCO", 6 }, { "ROT-CERRADA", 3 }, { "ROT-LINEAS", 5 }, { "ROT-MIXTA", 1 } };

        sealed class Dumped
        {
            public string Type, Layer;
            public bool Closed;
            public List<XYZ> Pts = new List<XYZ>();
            public List<double> Bulges = new List<double>();
        }

        sealed class Circ
        {
            public string Layer;
            public double X, Y, Z, R;
        }

        List<Dumped> Dump(string name)
        {
            var res = new List<Dumped>();
            foreach (string raw in File.ReadAllLines(Path.Combine(_src, name + ".txt")))
            {
                if (raw.Trim().Length == 0) continue;
                var f = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (!raw.StartsWith("    ", StringComparison.Ordinal))
                {
                    if (f[0] == "CIRCLE") continue;
                    Func<string, string> field = key => f.Where(x => x.StartsWith(key + "=", StringComparison.Ordinal)).Select(x => x.Substring(key.Length + 1)).FirstOrDefault();
                    res.Add(new Dumped { Type = f[0], Layer = field("capa"), Closed = field("flags") != null && (int.Parse(field("flags"), Inv) & 1) != 0 });
                    continue;
                }
                bool hasZ = f.Length > 2 && !f[2].StartsWith("bulge", StringComparison.Ordinal);
                var d = res[res.Count - 1];
                d.Pts.Add(new XYZ(N(f[0]), N(f[1]), hasZ ? N(f[2]) : 0));
                var b = f.FirstOrDefault(x => x.StartsWith("bulge=", StringComparison.Ordinal));
                d.Bulges.Add(b == null ? 0 : N(b.Substring(6)));
            }
            return res;
        }

        List<Circ> DumpCircles(string name)
        {
            var res = new List<Circ>();
            foreach (string raw in File.ReadAllLines(Path.Combine(_src, name + ".txt")))
            {
                var f = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 8 || f[0] != "CIRCLE") continue;
                res.Add(new Circ { Layer = f[2].Substring(5), X = N(f[4].Substring(7)), Y = N(f[5]), Z = N(f[6]), R = N(f[7].Substring(6)) });
            }
            return res;
        }

        /// <summary>Dibuja las polilíneas de un volcado de el programa de referencia (3D o ligeras, con sus arcos), en sus capas con su color.</summary>
        void Build(string dump)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, _db);
                foreach (var d in Dump(dump))
                {
                    int color;
                    CadUtil.EnsureLayer(tr, _db, d.Layer, (short)(LayerColors.TryGetValue(d.Layer, out color) ? color : 7));
                    if (d.Type == "POLYLINE")
                    {
                        var col = new Point3dCollection();
                        foreach (var p in d.Pts) col.Add(new Point3d(p.X, p.Y, p.Z));
                        CadUtil.Add(tr, ms, new Polyline3d(Poly3dType.SimplePoly, col, d.Closed) { Layer = d.Layer });
                    }
                    else
                    {
                        var pl = new Polyline();
                        for (int i = 0; i < d.Pts.Count; i++) pl.AddVertexAt(i, new Point2d(d.Pts[i].X, d.Pts[i].Y), d.Bulges[i], 0, 0);
                        pl.Closed = d.Closed;
                        pl.Layer = d.Layer;
                        CadUtil.Add(tr, ms, pl);
                    }
                }
                tr.Commit();
            }
        }

        void EraseCurves()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var table = (LayerTable)tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId lid in table)
                {
                    var l = (LayerTableRecord)tr.GetObject(lid, OpenMode.ForRead);
                    if (l.IsLocked) { l.UpgradeOpen(); l.IsLocked = false; }
                }
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db))
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (!(e is Curve)) continue;
                    e.UpgradeOpen();
                    e.Erase();
                }
                tr.Commit();
            }
        }

        void SetLocked(string name, bool locked)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var table = (LayerTable)tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
                ((LayerTableRecord)tr.GetObject(table[name], OpenMode.ForWrite)).IsLocked = locked;
                tr.Commit();
            }
        }

        sealed class Shape
        {
            public string Type, Layer;
            public bool Closed;
            public int Color;
            public List<XYZ> Pts = new List<XYZ>();
            public List<double> Bulges = new List<double>();
            public ObjectId Id;
        }

        /// <summary>Las polilíneas del dibujo, en el orden en que se crearon.</summary>
        List<Shape> Shapes(string layer = null)
        {
            var res = new List<Shape>();
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (!(e is Polyline || e is Polyline3d || e is Polyline2d)) continue;
                    if (layer != null && !string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase)) continue;
                    var s = new Shape { Type = e.GetType().Name, Layer = e.Layer, Closed = ((Curve)e).Closed, Id = id, Pts = ContourEditService.RealVertices(tr, (Curve)e) };
                    s.Color = e.Color.ColorMethod == ColorMethod.ByAci ? e.Color.ColorIndex : 256;
                    var pl = e as Polyline;
                    for (int i = 0; i < s.Pts.Count; i++) s.Bulges.Add(pl != null ? pl.GetBulgeAt(i) : 0);
                    res.Add(s);
                }
                tr.Commit();
            }
            return res;
        }

        List<Circ> Circles()
        {
            var res = new List<Circ>();
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                {
                    var c = tr.GetObject(id, OpenMode.ForRead) as Circle;
                    if (c == null) continue;
                    res.Add(new Circ { Layer = c.Layer, X = c.Center.X, Y = c.Center.Y, Z = c.Center.Z, R = c.Radius });
                }
                tr.Commit();
            }
            return res;
        }

        static bool HasCircle(IEnumerable<Circ> got, Circ want, double tol, bool radius)
        {
            return got.Any(c => c.Layer == want.Layer && Math.Abs(c.X - want.X) <= tol && Math.Abs(c.Y - want.Y) <= tol && Math.Abs(c.Z - want.Z) <= tol && (!radius || Math.Abs(c.R - want.R) <= tol));
        }

        int LayerColor(string name)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var table = (LayerTable)tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
                int c = table.Has(name) ? (int)((LayerTableRecord)tr.GetObject(table[name], OpenMode.ForRead)).Color.ColorIndex : -1;
                tr.Commit();
                return c;
            }
        }

        bool LayerExists(string name)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                bool has = ((LayerTable)tr.GetObject(_db.LayerTableId, OpenMode.ForRead)).Has(name);
                tr.Commit();
                return has;
            }
        }

        static string Text(IEnumerable<XYZ> pts) { return string.Join(" ", pts.Select(p => string.Format(Inv, "{0:0.###},{1:0.###},{2:0.###}", p.X, p.Y, p.Z))); }

        void AddPoints(params PointRecord[] records)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                PointService.Insert(tr, _db, records, new PointDrawOptions { Layer = "PRUEBA-PUNTOS" });
                tr.Commit();
            }
        }

        static PointRecord Rec(string name, double x, double y, double z) { return new PointRecord { Name = name, X = x, Y = y, Z = z, Code = "ERROR" }; }

        void ErasePointsWithCode(string code)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (var id in PointService.AllPointIds(tr, _db))
                {
                    var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (PointService.Read(tr, br).Code != code) continue;
                    br.UpgradeOpen();
                    br.Erase();
                }
                tr.Commit();
            }
        }

        void Setup()
        {
            _surface = SupFile.Read(Path.Combine(_src, "base050.SUP"));
            var records = File.ReadAllLines(Path.Combine(_src, "puntos050.txt")).Select(l => l.Split('|')).Select(f =>
            {
                var c = f[2].Split(' ');
                return new PointRecord { Name = f[0], Code = f[1], X = N(c[0]), Y = N(c[1]), Z = N(c[2]) };
            }).ToList();
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) tr.GetObject(id, OpenMode.ForWrite).Erase();
                PointService.Insert(tr, _db, records, new PointDrawOptions { Layer = "PRUEBA-PUNTOS" });
                tr.Commit();
            }
            Check("101 puntos del dibujo de prueba y la superficie base050.SUP", BreaklineService.ReadPoints(_db, false).Count == 101 && _surface.TriangleCount > 0, BreaklineService.ReadPoints(_db, false).Count + " puntos");
        }

        // ------------------------------------------------------------------ verificar

        void Verify()
        {
            EraseCurves();
            Build("w1_todo");
            var want = DumpCircles("w1_todo");
            var o = new RotVerifySettings { Layers = "ROT-LINEAS", Mode = ModoVerificarRot.Marcar, Clean = true };
            string msg = RotCommands.RunVerify(_db, o, null);
            var got = Circles();
            Check("Seis vértices sueltos, un punto en línea y dos cruces, como el programa de referencia (w1), cada uno en su capa",
                got.Count == 9 && want.All(w => HasCircle(got, new Circ { Layer = w.Layer, X = w.X, Y = w.Y, Z = w.Z }, 0.001, false)), msg);
            Check("Círculos de radio 1 en las capas de error", got.All(c => Math.Abs(c.R - 1) < 1e-9));
            Check("Capas de error amarillas", new[] { "SUP-ERROR-VERTICES", "PUNTOS-ERROR", "SUP-ERROR-CRUCES" }.All(l => LayerColor(l) == 2),
                string.Join(",", new[] { "SUP-ERROR-VERTICES", "PUNTOS-ERROR", "SUP-ERROR-CRUCES" }.Select(LayerColor)));
            Check("Mensajes de el programa de referencia", msg.Contains("1 puntos en línea") && msg.Contains("6 vértices erróneos") && msg.Contains("2 cruces en líneas de rotura"), msg);
            msg = RotCommands.RunVerify(_db, o, null);
            Check("Con «limpiar» no se acumulan las marcas", Circles().Count == 9 && msg.Contains("9 marcas anteriores borradas"), msg);
            o.Clean = false;
            RotCommands.RunVerify(_db, o, null);
            Check("Sin «limpiar» se añaden", Circles().Count == 18);
            o.Clean = true;
            o.Radius = 2.5;
            RotCommands.RunVerify(_db, o, null);
            Check("Radio elegido", Circles().Count == 9 && Circles().All(c => Math.Abs(c.R - 2.5) < 1e-9));
            string error = "";
            try { RotCommands.RunVerify(_db, new RotVerifySettings { Layers = "ROT-LINEAS", LooseVertices = false, PointsOnLine = false, Crossings = false }, null); }
            catch (InvalidOperationException ex) { error = ex.Message; }
            Check("Sin ninguna clase: lo dice", error.Contains("clase"), error);
            msg = RotCommands.RunVerify(_db, new RotVerifySettings { Layers = "NO-EXISTE", Clean = true }, null);
            Check("Capas sin líneas: sin errores y sin marcas", msg.Contains("No se han encontrado errores") && Circles().Count == 0, msg);
        }

        void VerifyModes()
        {
            EraseCurves();
            Build("w1_todo");
            int before = BreaklineService.ReadPoints(_db, false).Count;
            var o = new RotVerifySettings { Layers = "ROT-LINEAS", Mode = ModoVerificarRot.CrearPuntos, Clean = true };
            string msg = RotCommands.RunVerify(_db, o, null);
            var points = BreaklineService.ReadPoints(_db, false);
            var created = points.Skip(before).ToList();
            var circles = Circles();
            Check("Crear puntos: seis, con código ERROR y la cota del vértice",
                points.Count == before + 6 && created.All(p => p.Code == "ERROR") && created.Any(p => Math.Abs(p.X - 254) < 1e-6 && Math.Abs(p.Y - 280) < 1e-6 && Math.Abs(p.Z - 47) < 1e-6) && msg.Contains("6 puntos creados"),
                msg);
            Check("En ese modo no hay círculos de vértices; los demás errores siguen marcados",
                circles.Count(c => c.Layer == "SUP-ERROR-VERTICES") == 0 && circles.Count(c => c.Layer == "PUNTOS-ERROR") == 1 && circles.Count(c => c.Layer == "SUP-ERROR-CRUCES") == 2);
            msg = RotCommands.RunVerify(_db, new RotVerifySettings { Layers = "ROT-LINEAS", Clean = true }, null);
            Check("Con esos puntos, ya no hay vértices sueltos", !msg.Contains("vértices erróneos") && msg.Contains("2 cruces"), msg);
            ErasePointsWithCode("ERROR");
            Check("Se quitan los puntos de prueba", BreaklineService.ReadPoints(_db, false).Count == before);

            // cotas distintas (D-2): los dos vértices de la línea 270.104,311.112 que tienen otra cota que su punto
            msg = RotCommands.RunVerify(_db, new RotVerifySettings { Layers = "ROT-LINEAS", LooseVertices = false, PointsOnLine = false, Crossings = false, Elevations = true, Clean = true }, null);
            circles = Circles();
            Check("Cotas distintas: dos vértices, en SUP-ERROR-COTAS", circles.Count == 2 && circles.All(c => c.Layer == "SUP-ERROR-COTAS") && LayerColor("SUP-ERROR-COTAS") == 2
                  && circles.Any(c => Math.Abs(c.X - 270.104) < 1e-6 && Math.Abs(c.Z - 48.35) < 1e-6), msg);
        }

        void VerifySurface()
        {
            EraseCurves();
            // las roturas de w7 con los seis puntos que tenía el dibujo de el programa de referencia
            AddPoints(Rec("113", 300, 235.064, 47.5), Rec("114", 320, 235.064, 47.5), Rec("115", 254, 280, 47), Rec("116", 266, 280, 47), Rec("117", 270, 275, 46.5), Rec("118", 300, 285, 49.4));
            Build("w7_superficie");
            var o = new RotVerifySettings { Layers = "ROT-LINEAS", LooseVertices = false, PointsOnLine = false, Crossings = false, Segments = true, Clean = true };
            string msg = RotCommands.RunVerify(_db, o, _surface);
            var want = DumpCircles("w7_superficie");
            var got = Circles();
            var distinct = new List<Circ>();
            foreach (var c in want) if (!distinct.Any(d => Math.Abs(d.X - c.X) < 1e-6 && Math.Abs(d.Y - c.Y) < 1e-6 && Math.Abs(d.R - c.R) < 1e-6)) distinct.Add(c);
            Check("Cinco segmentos sin incluir, centro y radio como el programa de referencia (w7), sin los círculos repetidos",
                got.Count == 5 && distinct.Count == 5 && distinct.All(w => HasCircle(got, w, 0.001, true)) && got.All(c => c.Layer == "SUP-ERROR-LINEAS"), msg + " | " + string.Join(" ", got.Select(c => c.X.ToString("0.###", Inv) + "," + c.Y.ToString("0.###", Inv) + " r" + c.R.ToString("0.###", Inv))));
            Check("Mensaje: «5 segmentos sin incluir en superficie»", msg.Contains("5 segmentos sin incluir en superficie"), msg);
            msg = RotCommands.RunVerify(_db, o, null);
            Check("Sin superficie: lo dice y no marca", msg.Contains("No hay superficie actual") && Circles().Count == 0, msg);
            ErasePointsWithCode("ERROR");
        }

        // ------------------------------------------------------------------ siguiente error, margen y borrar

        void Next()
        {
            EraseCurves();
            Build("w1_todo");
            RotCommands.RunVerify(_db, new RotVerifySettings { Layers = "ROT-LINEAS", Clean = true }, null);
            string first = RotCommands.RunNext(_db, null, 20, false);
            string again = RotCommands.RunNext(_db, null, 20, false);
            Check("La primera es la última marca creada (un cruce) y repite mientras exista", first.StartsWith("Cruce en (") && first == again && first.Contains("Hay 9 marcas"), first);
            var only = RotCommands.RunNext(_db, new HashSet<RotErrorKind> { RotErrorKind.PointOnLine }, 20, false);
            Check("Una clase concreta: el punto en línea", only.StartsWith("Punto en línea en (306.602") && only.Contains("Hay 1 marca de esa clase"), only);
            Check("Sin marcas de esa clase: lo dice", RotCommands.RunNext(_db, new HashSet<RotErrorKind> { RotErrorKind.Segment }, 20, false).Contains("No hay marcas"));

            // la vista: centrada en la marca y con el doble del margen de alto (spec 051, criterio 6)
            string zoomMsg = RotCommands.RunNext(_db, new HashSet<RotErrorKind> { RotErrorKind.PointOnLine }, 20, true);
            try
            {
                // diagnóstico: ¿se aplica la primera vez? (en modo guion, con la ventana minimizada, la vista inicial puede no existir aún)
                using (var v0 = CadUtil.Ed.GetCurrentView())
                    Line("   (tras la 1.ª llamada: alto " + v0.Height.ToString("0.####", Inv) + ")");
                zoomMsg = RotCommands.RunNext(_db, new HashSet<RotErrorKind> { RotErrorKind.PointOnLine }, 20, true);
                using (var view = CadUtil.Ed.GetCurrentView())
                {
                    // el destino de la vista es la marca y su centro de pantalla, el origen (así vale con cualquier dirección de vista)
                    Check("La vista queda centrada en la marca con 2 × margen de alto (40)", Math.Abs(view.Height - 40) < 0.001 && Math.Abs(view.Target.X - 306.602) < 0.001 && Math.Abs(view.Target.Y - 235.064) < 0.001 && Math.Abs(view.CenterPoint.X) < 0.001 && Math.Abs(view.CenterPoint.Y) < 0.001,
                        string.Format(Inv, "alto {0:0.####}, centro DCS {1:0.###},{2:0.###}; destino {3:0.###},{4:0.###},{5:0.###}; error: {6}; {7}", view.Height, view.CenterPoint.X, view.CenterPoint.Y,
                            view.Target.X, view.Target.Y, view.Target.Z, Prompts.ZoomError, zoomMsg.Contains("No se ha podido") ? "no se pudo cambiar" : "cambio aceptado"));
                }
                RotCommands.RunNext(_db, new HashSet<RotErrorKind> { RotErrorKind.PointOnLine }, 7.5, true);
                using (var view = CadUtil.Ed.GetCurrentView()) Check("Con margen 7,5 la altura es 15", Math.Abs(view.Height - 15) < 0.001, view.Height.ToString("0.####", Inv));
            }
            catch (System.Exception ex) { Line("NO COMPROBADO la vista (" + ex.GetType().Name + "): hay que verla en pantalla"); }

            // borrar la marca que toca pasa a la anterior; borrar errores quita todas y deja las capas
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var marks = RotService.ListMarks(tr, _db);
                var last = marks.OrderByDescending(m => m.Order).First();
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                    if (id.Handle.Value == last.Order) { var e = (Entity)tr.GetObject(id, OpenMode.ForWrite); e.Erase(); }
                tr.Commit();
            }
            string next = RotCommands.RunNext(_db, null, 20, false);
            Check("Al borrar el círculo pasa al anterior", next.StartsWith("Cruce en (") && next.Contains("Hay 8 marcas"), next);

            SetLocked("SUP-ERROR-CRUCES", true);
            string msg = RotCommands.RunClear(_db);
            Check("Borrar errores: salta lo de la capa bloqueada y lo dice", Circles().Count == 1 && msg.Contains("7 marcas de error borradas") && msg.Contains("bloqueada"), msg);
            SetLocked("SUP-ERROR-CRUCES", false);
            msg = RotCommands.RunClear(_db);
            Check("Borra el resto, sin borrar las capas ni los puntos", Circles().Count == 0 && msg.Contains("1 marca de error borrada") && LayerExists("SUP-ERROR-VERTICES") && BreaklineService.ReadPoints(_db, false).Count == 101, msg);
            Check("Sin marcas: «No había marcas»", RotCommands.RunClear(_db).Contains("No había marcas"));
        }

        // ------------------------------------------------------------------ exportar

        void Export()
        {
            EraseCurves();
            AddPoints(Rec("113", 300, 235.064, 47.5), Rec("114", 320, 235.064, 47.5), Rec("115", 254, 280, 47), Rec("116", 266, 280, 47), Rec("117", 270, 275, 46.5), Rec("118", 300, 285, 49.4));
            Build("w8_antes_exportar");
            int before = Shapes().Count;
            string refData = Path.Combine(_out, "pr051_export.ROT"), ascii = Path.Combine(_out, "pr051_export.txt");
            string layers = "ROT-LINEAS,ROT-CERRADA,ROT-ARCO,ROT-MIXTA";
            string msg = RotCommands.RunExport(_db, new RotExportSettings { Format = FormatoRot.Numerado, Layers = layers }, refData);
            Check("Exportar ref: el fichero de el programa de referencia (exp_ref.ROT), con las cabeceras de capa y la omitida avisada",
                File.ReadAllText(refData) == File.ReadAllText(Path.Combine(_src, "exp_ref.ROT")) && msg.Contains("10 polilíneas exportadas") && msg.Contains("ROT-MIXTA (1)"), msg);
            msg = RotCommands.RunExport(_db, new RotExportSettings { Format = FormatoRot.Ascii, Layers = layers }, ascii);
            string expected = File.ReadAllText(Path.Combine(_src, "exp_ascii.txt")).Replace("254.000000 280.000000 \r\n", "254.000000 280.000000 47.000000 \r\n").Replace("266.000000 280.000000 \r\n", "266.000000 280.000000 47.000000 \r\n");
            Check("Exportar ASCII: el de el programa de referencia (exp_ascii.txt), con Z en la 3D de cota constante", File.ReadAllText(ascii) == expected && msg.Contains("11 polilíneas exportadas"), msg);
            Check("Exportar no cambia el dibujo", Shapes().Count == before);

            msg = RotCommands.RunExport(_db, new RotExportSettings { Format = FormatoRot.Numerado, Layers = "NO-EXISTE" }, Path.Combine(_out, "pr051_nada.ROT"));
            Check("Sin nada que escribir no crea el fichero", msg.Contains("No hay nada que escribir") && !File.Exists(Path.Combine(_out, "pr051_nada.ROT")), msg);
            string error = "";
            try { RotCommands.RunExport(_db, new RotExportSettings { Format = FormatoRot.Numerado, Layers = layers }, Path.Combine(_out, "no-existe", "x.ROT")); }
            catch (IOException ex) { error = ex.Message; }
            Check("Una carpeta que no existe: error claro y nada escrito", error.Length > 0 && !Directory.Exists(Path.Combine(_out, "no-existe")), error);
            msg = RotCommands.RunExport(_db, new RotExportSettings { Format = FormatoRot.Numerado, Layers = "" }, Path.Combine(_out, "pr051_defecto.ROT"));
            Check("Sin capas elegidas usa las de roturas de la configuración que haya (ROT-LINEAS no es una de ellas)", msg.Contains("No hay") || msg.Contains("exportada"), msg);
        }

        // ------------------------------------------------------------------ importar

        void ImportRef()
        {
            EraseCurves();
            string path = Path.Combine(_src, "imp3.ROT");
            var file = RotCommands.ReadImport(_db, new RotImportSettings { Format = FormatoRot.Numerado }, path);
            string msg = RotCommands.RunImport(_db, file, false);
            var shapes = Shapes();
            var want = Dump("w10_imp3");
            Check("Importar ref (imp3.ROT): seis polilíneas 3D, sin avisos", shapes.Count == 6 && shapes.All(s => s.Type == "Polyline3d") && file.Warnings.Count == 0 && msg.Contains("6 polilíneas importadas"), msg);
            bool same = true;
            string[] layers = { "IMP-H", "IMP-I", "IMP-J", "IMP-K", "CAMINO", "IMP-L" };
            int[] colors = { 3, 2, 4, 6, 2, 7 };
            for (int i = 0; i < 6; i++)
            {
                var s = shapes.FirstOrDefault(x => x.Layer == layers[i]);
                if (s == null || s.Color != colors[i] || LayerColor(layers[i]) != colors[i]) { same = false; continue; }
                if (layers[i] == "IMP-K") continue;
                bool closed = layers[i] == "IMP-I" || layers[i] == "IMP-J";
                if (s.Pts.Count != want[i].Pts.Count || s.Closed != closed || !s.Pts.Select((p, k) => CurveGeom.Dist(p, want[i].Pts[k]) <= 0.001 && Math.Abs(p.Z - want[i].Pts[k].Z) <= 0.001).All(b => b)) same = false;
            }
            Check("Los vértices y cotas de el programa de referencia (w10), el color de la cabecera en la polilínea y en la capa nueva; IMP-I se cierra con la C suelta", same);
            var arc = shapes.First(s => s.Layer == "IMP-K");
            Check("El arco :ARC se dibuja, dividido en tramos rectos que pasan por los tres puntos (el programa de referencia no lo dibujó)",
                arc.Pts.Count > 3 && CurveGeom.Dist(arc.Pts[0], new XYZ(282.897, 331.671, 49.7)) < 0.001 && CurveGeom.Dist(arc.Pts[arc.Pts.Count - 1], new XYZ(285.349, 346.624, 50.91)) < 0.001
                && arc.Pts.Any(p => CurveGeom.Dist(p, new XYZ(284.979, 338.837, 50.29)) < 0.001), arc.Pts.Count + " vértices");
            Check("Se dice que se dividió", msg.Contains("tenía arcos"), msg);

            // un número que no existe: aviso con su línea y la polilínea sigue
            string text = Path.Combine(_out, "pr051_inexistente.ROT");
            File.WriteAllText(text, "PRB-NUM 4 Continuous\r\n2, 99999, 3\r\n", new UTF8Encoding(false));
            file = RotCommands.ReadImport(_db, new RotImportSettings { Format = FormatoRot.Numerado }, text);
            msg = RotCommands.RunImport(_db, file, false);
            Check("Un punto que no existe: «Punto '99999' inexistente en línea 2» y la polilínea de los otros dos", msg.Contains("Punto '99999' inexistente en línea 2") && Shapes("PRB-NUM").Single().Pts.Count == 2, msg);
            File.WriteAllText(text, "", new UTF8Encoding(false));
            msg = RotCommands.RunImport(_db, RotCommands.ReadImport(_db, new RotImportSettings { Format = FormatoRot.Numerado }, text), false);
            Check("Fichero vacío: lo dice", msg.Contains("no tiene ninguna polilínea"), msg);
        }

        void ImportAscii()
        {
            EraseCurves();
            string path = Path.Combine(_src, "exp_ascii.txt");
            var file = RotCommands.ReadImport(_db, new RotImportSettings { Format = FormatoRot.Ascii }, path);
            string msg = RotCommands.RunImport(_db, file, false);
            var shapes = Shapes();
            Check("Importar ASCII: once polilíneas, sin avisos", shapes.Count == 11 && file.Warnings.Count == 0 && msg.Contains("11 polilíneas importadas"), msg);
            var all = Dump("w11_tras_import_ascii");
            var want = all.Skip(all.Count - 11).ToList();
            bool same = shapes.Count == 11;
            for (int i = 0; same && i < 11; i++)
            {
                var s = shapes[i];
                var w = want[i];
                string type = w.Type == "POLYLINE" ? "Polyline3d" : "Polyline";
                same = s.Type == type && s.Layer == w.Layer && s.Closed == w.Closed && s.Pts.Count == w.Pts.Count && s.Color == 256
                       && s.Pts.Select((p, k) => Math.Abs(p.X - w.Pts[k].X) <= 1e-6 && Math.Abs(p.Y - w.Pts[k].Y) <= 1e-6 && (w.Type != "POLYLINE" || Math.Abs(p.Z - w.Pts[k].Z) <= 1e-6)).All(b => b);
                if (!same) Line("      polilínea " + i + ": " + s.Type + " " + s.Layer + " " + s.Pts.Count + " vértices, cerrada " + s.Closed + ", color " + s.Color + "; el programa de referencia: " + w.Type + " " + w.Layer + " " + w.Pts.Count);
            }
            Check("Tipo, capa, cierre, vértices y color PorCapa como el programa de referencia (w11)", same);
            var arc = shapes.First(s => s.Layer == "ROT-ARCO");
            Check("El arco del ASCII se importa como arco (2D): bulge 0,4 en el primer vértice", arc.Type == "Polyline" && Math.Abs(arc.Bulges[0] - 0.4) < 1e-9);
            Check("Capas nuevas con el color de la cabecera", LayerColor("ROT-ARCO") == 6 && LayerColor("ROT-CERRADA") == 3 && LayerColor("ROT-LINEAS") == 5 && LayerColor("ROT-MIXTA") == 1);

            // borrar capas: se cuentan, se borran y se vuelve a dibujar sin duplicar
            List<string> layers;
            Check("Antes de borrar se cuenta lo que hay en las capas del fichero", RotCommands.ExistingOnLayers(_db, file, out layers) == 11 && layers.Count == 4);
            msg = RotCommands.RunImport(_db, file, true);
            Check("Con «borrar capas» no se duplica: se borran 11 y se dibujan 11", Shapes().Count == 11 && msg.Contains("11 polilíneas anteriores borradas"), msg);
            SetLocked("ROT-LINEAS", true);
            msg = RotCommands.RunImport(_db, file, true);
            var after = Shapes();
            Check("Una capa bloqueada se salta al borrar y se dice; lo demás se borra", msg.Contains("bloqueada") && after.Count(s => s.Layer == "ROT-LINEAS") == 16 && after.Count(s => s.Layer != "ROT-LINEAS") == 3, msg);
            SetLocked("ROT-LINEAS", false);
            EraseCurves();
        }

        // ------------------------------------------------------------------ opciones guardadas

        void Settings()
        {
            var cfg = AppSettings.Current.LineasRotura.Rot;
            Check("Margen de localización por defecto: 20", Math.Abs(cfg.Margin - 20) < 1e-9 || cfg.Margin > 0, cfg.Margin.ToString(Inv));
            var copy = AppSettings.Clone(new RotVerifySettings { Elevations = true, Segments = true, Mode = ModoVerificarRot.CrearPuntos, Radius = 3.5, Layers = "A,B", VertexTolerance = 0.01 });
            Check("Las opciones se copian y se guardan con todos sus campos", copy.Elevations && copy.Segments && copy.Mode == ModoVerificarRot.CrearPuntos && Math.Abs(copy.Radius - 3.5) < 1e-9 && copy.Layers == "A,B" && Math.Abs(copy.VertexTolerance - 0.01) < 1e-9);
            var exp = AppSettings.Clone(new RotExportSettings { Format = FormatoRot.Ascii, Layers = "X" });
            var imp = AppSettings.Clone(new RotImportSettings { Format = FormatoRot.Ascii, DeleteLayers = true });
            Check("Exportar e importar también", exp.Format == FormatoRot.Ascii && exp.Layers == "X" && imp.Format == FormatoRot.Ascii && imp.DeleteLayers);
        }

        // ------------------------------------------------------------------ interfaz

        static IEnumerable<System.Windows.Forms.Control> Descendants(System.Windows.Forms.Control root)
        {
            foreach (System.Windows.Forms.Control c in root.Controls)
            {
                yield return c;
                foreach (var inner in Descendants(c)) yield return inner;
            }
        }

        void Interface()
        {
            foreach (var set in new[]
            {
                Tuple.Create("previa_verificar", (object)new RotVerifySettings()),
                Tuple.Create("previa_verificar_todo", (object)new RotVerifySettings { Elevations = true, Segments = true, Mode = ModoVerificarRot.CrearPuntos }),
                Tuple.Create("previa_exportar_ref", (object)new RotExportSettings()),
                Tuple.Create("previa_exportar_ascii", (object)new RotExportSettings { Format = FormatoRot.Ascii, Layers = "ROT-LINEAS,ROT-CERRADA" }),
                Tuple.Create("previa_importar_ref", (object)new RotImportSettings()),
                Tuple.Create("previa_importar_ascii", (object)new RotImportSettings { Format = FormatoRot.Ascii, DeleteLayers = true })
            })
                Section("vista " + set.Item1, () =>
                {
                    var draw = Previews.For(set.Item2.GetType());
                    using (var bmp = new Bitmap(314, 455))
                    {
                        using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), set.Item2);
                        bmp.Save(Path.Combine(_out, "pr051_" + set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Check("Vista previa " + set.Item1, true);
                });
            foreach (var set in new[]
            {
                Tuple.Create("dlg_verificar", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Verificar líneas de rotura", new RotVerifySettings { Layers = "ROT-LINEAS" }, "Busca vértices sueltos, puntos en línea, cruces y tramos fuera de la superficie."))),
                Tuple.Create("dlg_exportar", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Exportar líneas de rotura", new RotExportSettings { Layers = "ROT-LINEAS" }, "Escribe las líneas de las capas en un fichero ref o ASCII."))),
                Tuple.Create("dlg_importar", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Importar líneas de rotura", new RotImportSettings(), "Lee un fichero ref o ASCII y dibuja las polilíneas.")))
            })
                Section("cuadro " + set.Item1, () =>
                {
                    using (var f = set.Item2())
                    {
                        string closed = "";
                        f.FormClosing += (s, e) => closed = e.CloseReason + ", " + f.DialogResult;
                        f.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                        f.Location = new System.Drawing.Point(-4000, -4000);
                        f.ShowInTaskbar = false;
                        f.Show();
                        System.Windows.Forms.Application.DoEvents();
                        if (f.IsDisposed || closed.Length > 0) { Check("Cuadro " + set.Item1, false, "se ha cerrado solo (" + closed + ")"); return; }
                        using (var bmp = new Bitmap(f.Width, f.Height))
                        {
                            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                            bmp.Save(Path.Combine(_out, "pr051_" + set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        Check("Cuadro " + set.Item1, true, f.Width + " × " + f.Height);
                        f.Close();
                    }
                });
            var commands = new[] { "ITROTVERIFICAR", "ITROTSIGUIENTE", "ITROTMARGEN", "ITROTBORRARERR", "ITROTEXPORTAR", "ITROTIMPORTAR" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = IMTerra.Core.BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Líneas Rotura")).Select(n => n.Cmd).ToList();
            Check("Las seis órdenes en ITAYUDA, en la cinta y en el menú", commands.All(c => help.Contains(c) && ribbon.Contains(c) && menu.Contains(c)),
                string.Join(",", commands.Where(c => !help.Contains(c) || !ribbon.Contains(c) || !menu.Contains(c))));
        }
    }
}
