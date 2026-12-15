using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.ContourEditProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 049 (<c>ITPRUEBA049</c>): con los datos de <c>ITCP_PRUEBAS25\curvado_049</c> ejerce las rutinas de las cinco órdenes de
    /// edición de curvado sin cuadros ni clics, compara las entidades con los volcados de el programa de referencia y comprueba arcos, polilíneas 3D y antiguas, normal
    /// invertida, capas bloqueadas y no visibles, datos extendidos y rótulos. Borra el dibujo abierto: se lanza en uno de pruebas. El informe va a
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>pr049_probe.txt</c>), con las vistas previas y los cuadros.
    /// </summary>
    public class ContourEditProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        StringBuilder _sb;
        int _bad;
        string _report, _src;

        /// <summary>El informe se guarda línea a línea: si el CAD se cae, queda hasta dónde llegó.</summary>
        void Line(string text)
        {
            _sb.AppendLine(text);
            if (_report != null) File.AppendAllText(_report, text + Environment.NewLine, new UTF8Encoding(false));
        }

        void Check(string name, bool ok, string detail = "")
        {
            Line((ok ? "OK    " : "FALLO ") + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
            if (!ok) _bad++;
        }

        void Section(string name, Action action)
        {
            Line("-- " + name);
            try { action(); }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción en «" + name + "»: " + ex); }
        }

        static string ErrorOf(Action action)
        {
            try { action(); return ""; }
            catch (InvalidOperationException ex) { return ex.Message; }
        }

        // ------------------------------------------------------------------ utilidades

        static void EraseAll(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db))
                {
                    var layerOf = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    var layer = (LayerTableRecord)tr.GetObject(layerOf.LayerId, OpenMode.ForRead);
                    if (layer.IsLocked) { layer.UpgradeOpen(); layer.IsLocked = false; }
                    layerOf.UpgradeOpen();
                    layerOf.Erase();
                }
                tr.Commit();
            }
        }

        static ObjectId AddEntity(Database db, Entity e, string layer, short color = 7)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, layer, color);
                e.Layer = layer;
                var id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db), e);
                tr.Commit();
                return id;
            }
        }

        static Polyline Light(CurveLine line)
        {
            var pl = new Polyline(line.Count);
            for (int i = 0; i < line.Count; i++) pl.AddVertexAt(i, new Point2d(line.Pts[i].X, line.Pts[i].Y), 0, 0, 0);
            pl.Closed = line.Closed;
            pl.Elevation = line.Pts[0].Z;
            return pl;
        }

        static void SetLayer(Database db, string name, Action<LayerTableRecord> change)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, name, 7);
                var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                change((LayerTableRecord)tr.GetObject(table[name], OpenMode.ForWrite));
                tr.Commit();
            }
        }

        /// <summary>Las entidades de un tipo en una capa. Devuelve identificadores: fuera de la transacción BricsCAD no deja leer la entidad.</summary>
        static List<ObjectId> OfLayer<T>(Database db, string layer, Func<T, bool> where = null) where T : Entity
        {
            var res = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as T;
                    if (e != null && string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase) && (where == null || where(e))) res.Add(id);
                }
                tr.Commit();
            }
            return res;
        }

        static T Open<T>(Database db, ObjectId id, Func<Transaction, Entity, T> read)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var res = read(tr, (Entity)tr.GetObject(id, OpenMode.ForRead));
                tr.Commit();
                return res;
            }
        }

        static CurveLine Read(Database db, ObjectId id)
        {
            return Open(db, id, (tr, e) => new CurveLine(ContourEditService.RealVertices(tr, (Curve)e), ((Curve)e).Closed, e.Layer));
        }

        static string Text(CurveLine l)
        {
            return string.Join(" ", l.Pts.Select(p => string.Format(Inv, "{0:0.###},{1:0.###},{2:0.###}", p.X, p.Y, p.Z))) + (l.Closed ? " (cerrada)" : "");
        }

        /// <summary>Mismos vértices (≤ 1 mm, en planta y en cota); en las abiertas vale el orden inverso y en las cerradas, además, otro principio.</summary>
        static bool Same(CurveLine a, CurveLine b)
        {
            if (a.Count != b.Count || a.Closed != b.Closed) return false;
            int n = a.Count;
            for (int shift = 0; shift < (a.Closed ? n : 1); shift++)
                foreach (int dir in new[] { 1, -1 })
                {
                    int from = a.Closed ? shift : (dir > 0 ? 0 : n - 1);
                    if (Enumerable.Range(0, n).All(i =>
                    {
                        var q = b.Pts[((from + dir * i) % n + n) % n];
                        return CurveGeom.Dist(a.Pts[i], q) <= 0.001 && Math.Abs(a.Pts[i].Z - q.Z) <= 0.001;
                    })) return true;
                }
            return false;
        }

        sealed class Dumped { public string Handle, Layer, Color; public CurveLine Line; }

        List<Dumped> Dump(string file)
        {
            var res = new List<Dumped>();
            foreach (string raw in File.ReadAllLines(Path.Combine(_src, file)))
            {
                var f = raw.Split('|');
                if (f.Length < 7 || f[0] != "LWPOLYLINE") continue;
                double z = double.Parse(f[4].Substring(1), Inv);
                var pts = f[6].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(v => v[0] != 'b')
                    .Select(v => v.Split(',')).Select(c => new XYZ(double.Parse(c[0], Inv), double.Parse(c[1], Inv), z)).ToList();
                res.Add(new Dumped { Handle = f[1], Layer = f[2], Color = f[3].Substring(1), Line = new CurveLine(pts, f[5] == "f1", f[2]) });
            }
            return res;
        }

        CurveLine Dumped049(string file, string handle) { return Dump(file).First(d => d.Handle == handle).Line; }

        static CurveLine Zig(double x0, double z)
        {
            return new CurveLine(Enumerable.Range(0, 7).Select(i => new XYZ(x0 + 4 * i, i % 2 == 0 ? 2030 : 2034, z)));
        }

        static Point3d P(double x, double y, double z = 0) { return new Point3d(x, y, z); }

        // ------------------------------------------------------------------ la sonda

        [CommandMethod("ITCP", "ITPRUEBA049", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            _src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "curvado_049");
            _sb = new StringBuilder();
            _bad = 0;
            var db = CadUtil.Doc.Database;
            var previous = db.Clayer;
            _report = null;
            try
            {
                Directory.CreateDirectory(outDir);
                _report = Path.Combine(outDir, "pr049_probe.txt");
                File.WriteAllText(_report, "", new UTF8Encoding(false));
                string[] need = { "hoyo.SUP", "v1_curvado.txt", "v2_errores.txt", "v3_errores_inv.txt", "v4_errores_serie.txt", "v5_modif_ref.txt", "v6_modif_ref2.txt", "v8_modif_puntos2.txt", "v10_anadir.txt" };
                if (_src == null || need.Any(f => !File.Exists(Path.Combine(_src, f)))) { Line("OMITIDO Faltan los ficheros de ITCP_PRUEBAS25\\curvado_049."); return; }
                Section("curvar (la orden de siempre, tras separar la creación de la curva)", () => Contours(db));
                Section("cotas especiales", () => Special(db));
                Section("detectar errores", () => Check049(db));
                Section("modificar curvas", () => Modify(db));
                Section("polilíneas con arcos, anchos, 3D, antiguas, reflejadas y ajustadas", () => Kinds(db));
                Section("añadir vértices", () => AddVertex(db));
                Section("borrar curvado", () => Erase(db));
                Section("vistas previas, cuadros, ayuda y menú", () => Interface(outDir));
            }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción: " + ex); }
            finally
            {
                try { db.Clayer = previous; } catch (System.Exception) { }
                Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
                CadUtil.Msg(_sb.ToString());
            }
        }

        static ContourOptions CurveOptions()
        {
            return new ContourOptions { LayerNormal = "CV-NORMALES", LayerMaster = "CV-MAESTRAS", Interval = 1, MasterInterval = 5, AutoRange = true, MinLength = 0, CleanLayers = false, Entity = EntidadCurva.Polilinea };
        }

        static ISurface Hole;

        void Contours(Database db)
        {
            EraseAll(db);
            Hole = SurfaceIO.Load(Path.Combine(_src, "hoyo.SUP"));
            int masters;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ContourService.Draw(tr, db, Hole, CurveOptions(), out masters);
                tr.Commit();
            }
            var refData = Dump("v1_curvado.txt");
            foreach (string layer in new[] { "CV-NORMALES", "CV-MAESTRAS" })
            {
                var mine = OfLayer<Polyline>(db, layer).Select(i => Read(db, i)).ToList();
                var theirs = refData.Where(d => d.Layer == layer).Select(d => d.Line).ToList();
                int matched = 0;
                foreach (var m in mine) { var t = theirs.FirstOrDefault(x => Same(m, x)); if (t != null) { theirs.Remove(t); matched++; } }
                Check("Curvar en " + layer + " como el programa de referencia", mine.Count == matched && theirs.Count == 0 && mine.Count == (layer == "CV-NORMALES" ? 16 : 4), mine.Count + " curvas, " + matched + " iguales");
            }
        }

        void Special(Database db)
        {
            var refData = Dump("v1_curvado.txt").Where(d => d.Layer == "CV-ESPECIAL").Select(d => d.Line).ToList();
            foreach (var k in new[] { Tuple.Create(102.5, 1), Tuple.Create(106.25, 4) })
            {
                int n;
                string msg = ContourEditCommands.RunSpecial(db, Hole, new SpecialContourOptions { Level = k.Item1, Layer = "CV-ESPECIAL" }, out n);
                var mine = OfLayer<Polyline>(db, "CV-ESPECIAL", p => Math.Abs(p.Elevation - k.Item1) < 1e-6).Select(i => Read(db, i)).ToList();
                var theirs = refData.Where(c => Math.Abs(c.Pts[0].Z - k.Item1) < 1e-6).ToList();
                Check("Cota " + k.Item1.ToString(Inv) + ": las curvas de el programa de referencia", n == k.Item2 && mine.Count == k.Item2 && mine.All(m => theirs.Any(t => Same(m, t))), msg);
            }
            var color = Open(db, OfLayer<Polyline>(db, "CV-ESPECIAL")[0], (tr, e) => ((LayerTableRecord)tr.GetObject(e.LayerId, OpenMode.ForRead)).Color.ColorIndex);
            Check("La capa de cotas especiales se crea en amarillo", color == 2, "color " + color);
            int before = OfLayer<Curve>(db, "CV-ESPECIAL").Count, drawn = 0;
            string error = ErrorOf(() => ContourEditCommands.RunSpecial(db, Hole, new SpecialContourOptions { Level = 115 }, out drawn));
            Check("Cota 115: no definida y no dibuja", error.Contains("Cota no definida en modelo digital") && OfLayer<Curve>(db, "CV-ESPECIAL").Count == before, error);
            ContourEditCommands.RunSpecial(db, Hole, new SpecialContourOptions { Level = 103.5, Layer = "CV-3D", Entity = EntidadCurva.Polilinea3D }, out drawn);
            var solid = OfLayer<Polyline3d>(db, "CV-3D");
            Check("Como polilínea 3D, con la cota en los vértices", drawn == 1 && solid.Count == 1 && Read(db, solid[0]).Pts.All(p => Math.Abs(p.Z - 103.5) < 1e-6), drawn + " curva(s)");
        }

        // ------------------------------------------------------------------ detectar errores

        Dictionary<string, ObjectId> Series(Database db, IEnumerable<CurveLine> lines, string layer)
        {
            var res = new Dictionary<string, ObjectId>();
            foreach (var l in lines) res[string.Format(Inv, "{0:0.###}", l.Pts[0].X)] = AddEntity(db, Light(l), layer);
            return res;
        }

        static string Reds(Database db, Dictionary<string, ObjectId> ids)
        {
            return string.Join(" ", ids.Where(k => Open(db, k.Value, (tr, e) => e.ColorIndex == 1)).Select(k => k.Key).OrderBy(s => s));
        }

        static void ByLayer(Database db, IEnumerable<ObjectId> ids)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids) ((Entity)tr.GetObject(id, OpenMode.ForWrite)).ColorIndex = 256;
                tr.Commit();
            }
        }

        void Check049(Database db)
        {
            EraseAll(db);
            var first = Dump("v2_errores.txt").Where(d => d.Layer == "CV-TEST" && Math.Abs(d.Line.Pts[0].Y - 2000) < 1).ToList();
            var ids = Series(db, first.Select(d => d.Line), "CV-TEST");
            ContourCheckResult result;
            List<ObjectId> marked;
            foreach (var k in new[] { Tuple.Create("v2_errores.txt", false), Tuple.Create("v3_errores_inv.txt", true) })
            {
                ByLayer(db, ids.Values);
                var a = P(1068, 2010); var b = P(1088, 2010);
                string msg = ContourEditCommands.RunCheck(db, k.Item2 ? b : a, k.Item2 ? a : b, 1, out result, out marked);
                string refData = string.Join(" ", Dump(k.Item1).Where(d => d.Layer == "CV-TEST" && d.Color == "1" && Math.Abs(d.Line.Pts[0].Y - 2000) < 1).Select(d => string.Format(Inv, "{0:0.###}", d.Line.Pts[0].X)).OrderBy(s => s));
                Check(k.Item1 + ": las mismas en rojo que el programa de referencia", Reds(db, ids) == refData && marked.Count == 4 && result.CurvesCut == 9, Reds(db, ids) + " | " + msg);
            }
            var third = Series(db, new double[] { 101, 100, 101, 102, 103 }.Select((z, i) => new CurveLine(new[] { new XYZ(1070 + 2 * i, 2064, z), new XYZ(1070 + 2 * i, 2076, z) })), "CV-TEST");
            ContourEditCommands.RunCheck(db, P(1068, 2070), P(1080, 2070), 1, out result, out marked);
            Check("Tercera serie: solo la de 100 (D-2)", Reds(db, third) == "1072", Reds(db, third));

            // capas no visibles, entidades de varios tipos, capa bloqueada y curva sin cota constante
            EraseAll(db);
            var mix = new Dictionary<string, ObjectId>();
            mix["10"] = AddEntity(db, Light(new CurveLine(new[] { new XYZ(10, 0, 1), new XYZ(10, 10, 1) })), "MEZCLA");
            mix["12"] = AddEntity(db, new Line(P(12, 0, 2), P(12, 10, 2)), "MEZCLA");
            mix["14"] = AddEntity(db, new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(new[] { P(14, 0, 3), P(14, 10, 3) }), false), "OTRA");
            mix["16"] = AddEntity(db, new Spline(new Point3dCollection(new[] { P(16, 0, 4), P(16.3, 5, 4), P(16, 10, 4) }), 3, 1e-6), "OTRA");
            mix["18"] = AddEntity(db, Light(new CurveLine(new[] { new XYZ(18, 0, 99), new XYZ(18, 10, 99) })), "APAGADA");
            mix["19"] = AddEntity(db, Light(new CurveLine(new[] { new XYZ(19, 0, 98), new XYZ(19, 10, 98) })), "INUTILIZADA");
            AddEntity(db, new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(new[] { P(20, 0, 3), P(20, 10, 8) }), false), "OTRA");
            var arc = new Polyline();
            arc.AddVertexAt(0, new Point2d(22, 0), 0.4, 0, 0); arc.AddVertexAt(1, new Point2d(22, 10), 0, 0, 0); arc.Elevation = 5;
            mix["22"] = AddEntity(db, arc, "OTRA");
            mix["24"] = AddEntity(db, Light(new CurveLine(new[] { new XYZ(26, 0, 50), new XYZ(26, 10, 50) })), "BLOQUEADA");
            SetLayer(db, "APAGADA", l => l.IsOff = true);
            SetLayer(db, "INUTILIZADA", l => l.IsFrozen = true);
            SetLayer(db, "BLOQUEADA", l => l.IsLocked = true);
            string text = ContourEditCommands.RunCheck(db, P(9, 5), P(28, 5), 1, out result, out marked);
            Check("Polilínea, línea, 3D, spline y arco cuentan; las apagadas e inutilizadas, no; sin cota constante se avisa",
                result.CurvesCut == 6 && result.NotFlat == 1, "cortadas " + result.CurvesCut + ", sin cota " + result.NotFlat + " | " + text.Replace("\n", " "));
            Check("La de la capa bloqueada no se marca y se dice", marked.Count == 0 && text.Contains("capas bloqueadas") && Reds(db, mix) == "", Reds(db, mix) + " | " + text.Replace("\n", " "));
            SetLayer(db, "BLOQUEADA", l => l.IsLocked = false);
        }

        // ------------------------------------------------------------------ modificar

        void Modify(Database db)
        {
            EraseAll(db);
            // con referencia: los dos ensayos de el programa de referencia, conservando la entidad, su color y sus datos extendidos
            var id = AddEntity(db, Light(Dumped049("v2_errores.txt", "19A")), "CV-TEST");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureRegApp(tr, db);
                var e = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                e.ColorIndex = 3;
                CadUtil.SetXData(e, "PRUEBA049", new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)7));
                tr.Commit();
            }
            var reference = AddEntity(db, Light(Dumped049("v2_errores.txt", "19B")), "CV-REF");
            string handle = Open(db, id, (tr, e) => e.Handle.ToString());
            string msg = ContourEditCommands.RunModifyByReference(db, id, reference);
            var got = Read(db, id);
            Check("Referencia, ensayo 1: los vértices de el programa de referencia", Same(got, Dumped049("v5_modif_ref.txt", "1AE")), Text(got));
            Check("Misma entidad, con capa, cota, color y datos extendidos; la referencia, borrada",
                Open(db, id, (tr, e) => e.Handle.ToString() == handle && e.Layer == "CV-TEST" && e.ColorIndex == 3 && CadUtil.XKind(e) == "PRUEBA049" && Math.Abs(((Polyline)e).Elevation - 50) < 1e-9) && reference.IsErased, msg);
            var second = AddEntity(db, Light(Zig(1100, 65)), "CV-TEST");
            var ref2 = AddEntity(db, Light(new CurveLine(new[] { new XYZ(1105.5, 2033, 0), new XYZ(1110, 2038, 0), new XYZ(1118.5, 2033, 0) })), "CV-REF");
            ContourEditCommands.RunModifyByReference(db, second, ref2);
            Check("Referencia, ensayo 2: los vértices de el programa de referencia", Same(Read(db, second), Dumped049("v6_modif_ref2.txt", "1B1")), Text(Read(db, second)));
            Check("La referencia no puede ser la propia curva", ErrorOf(() => ContourEditCommands.RunModifyByReference(db, second, second)).Contains("propia curva"));
            var asLine = AddEntity(db, new Line(P(1110, 2040), P(1112, 2041)), "CV-REF");
            ContourEditCommands.RunModifyByReference(db, second, asLine);
            Check("Una línea vale como referencia", Read(db, second).Count == 6 && asLine.IsErased, Text(Read(db, second)));

            // por dos puntos
            var third = AddEntity(db, Light(Zig(1130, 66)), "CV-TEST");
            msg = ContourEditCommands.RunModifyByPoints(db, third, P(1138, 2030), P(1146, 2030), 0.05);
            Check("Dos puntos, vértices 3 y 5: como el programa de referencia", Same(Read(db, third), Dumped049("v8_modif_puntos2.txt", "1B4")), Text(Read(db, third)));
            var fourth = AddEntity(db, Light(Zig(1160, 67)), "CV-TEST");
            ContourEditCommands.RunModifyByPoints(db, fourth, P(1164, 2034), P(1176, 2030), 0.05);
            Check("Dos puntos, vértices 2 y 5: quedan 1, 2, 5, 6 y 7 (D-1)", Same(Read(db, fourth), new CurveLine(new[] { 0, 1, 4, 5, 6 }.Select(i => Zig(1160, 67).Pts[i]))), Text(Read(db, fourth)));
            string off = ErrorOf(() => ContourEditCommands.RunModifyByPoints(db, third, P(1138, 2030), P(1146, 2033), 0.05));
            Check("Un punto fuera de la curva: aviso y no cambia", off.Contains("Algún punto no pertenece a la polilínea") && Read(db, third).Count == 6, off);
            // los puntos señalados cerca de los vértices, a mitad de tramo, toman el vértice más cercano
            var fifth = AddEntity(db, Light(Zig(1190, 68)), "CV-TEST");
            ContourEditCommands.RunModifyByPoints(db, fifth, P(1194.4, 2033.6), P(1205.6, 2030.4), 0.05);
            Check("Con puntos a mitad de tramo vale el vértice más cercano", Read(db, fifth).Count == 5, Text(Read(db, fifth)));
            var adjacent = ErrorOf(() => ContourEditCommands.RunModifyByPoints(db, fifth, P(1190, 2030), P(1194, 2034), 0.05));
            Check("Vértices contiguos: no hay nada que quitar", adjacent.Contains("nada que quitar"), adjacent);
            SetLayer(db, "CV-TEST", l => l.IsLocked = true);
            string locked = ErrorOf(() => ContourEditCommands.RunModifyByPoints(db, fifth, P(1190, 2030), P(1206, 2034), 0.05));
            Check("En capa bloqueada no se edita y se dice", locked.Contains("bloqueada"), locked);
            SetLayer(db, "CV-TEST", l => l.IsLocked = false);
            Line("      distancia de designación del CAD: " + ContourEditService.PickDistance().ToString("0.####", Inv));
        }

        // ------------------------------------------------------------------ tipos de polilínea

        static string Bulges(Database db, ObjectId id)
        {
            return Open(db, id, (tr, e) => { var p = (Polyline)e; return string.Join(" ", Enumerable.Range(0, p.NumberOfVertices).Select(i => p.GetBulgeAt(i).ToString("0.##", Inv))); });
        }

        /// <summary>Anchos inicial y final de cada vértice, para ver que se conservan.</summary>
        static string Widths(Database db, ObjectId id)
        {
            return Open(db, id, (tr, e) => { var p = (Polyline)e; return string.Join(" ", Enumerable.Range(0, p.NumberOfVertices).Select(i => p.GetStartWidthAt(i).ToString("0.##", Inv) + "/" + p.GetEndWidthAt(i).ToString("0.##", Inv))); });
        }

        static bool AllWidths(string widths, string each) { return widths.Split(' ').All(w => w == each); }

        void Kinds(Database db)
        {
            EraseAll(db);
            // arcos y anchos: solo pasa a recto el tramo tocado
            var pl = new Polyline();
            double[] bulges = { 0.5, 0, 0, 0, -0.3, 0 };
            for (int i = 0; i < 6; i++) pl.AddVertexAt(i, new Point2d(10 * i, i % 2), bulges[i], 0.2, 0.2);
            pl.Elevation = 12;
            var id = AddEntity(db, pl, "TIPOS");
            ContourEditCommands.RunModifyByPoints(db, id, P(10, 1), P(30, 1), 0.05);
            Check("Quitar un vértice: los arcos de los demás tramos siguen", Bulges(db, id) == "0.5 0 0 -0.3 0", Bulges(db, id));
            Check("El ancho de los tramos se conserva", AllWidths(Widths(db, id), "0.2/0.2"), Widths(db, id));
            int segment = Open(db, id, (tr, e) => ContourEditService.SegmentAt(tr, ContourEditService.ReadEditable(tr, e.ObjectId), Mid((Curve)e, 3)));
            Check("El tramo señalado sobre un arco es el del arco", segment == 3, "tramo " + segment);
            ContourEditCommands.RunAddVertex(db, id, 3, P(35, 6));
            Check("Insertar en un arco: sus dos mitades quedan rectas, con el mismo ancho", Bulges(db, id) == "0.5 0 0 0 0 0" && AllWidths(Widths(db, id), "0.2/0.2"), Bulges(db, id) + " | " + Widths(db, id));
            // anchos distintos en cada tramo: los de los vértices que quedan no cambian y el nuevo no inventa ancho
            var uneven = new Polyline();
            for (int i = 0; i < 4; i++) uneven.AddVertexAt(i, new Point2d(10 * i, 10), 0, 0.1 * (i + 1), 0.1 * (i + 1));
            var uid = AddEntity(db, uneven, "TIPOS");
            ContourEditCommands.RunAddVertex(db, uid, 1, P(15, 12));
            Check("Anchos distintos: se conservan y el vértice nuevo va sin ancho", Widths(db, uid) == "0.1/0.1 0.2/0.2 0/0 0.3/0.3 0.4/0.4", Widths(db, uid));

            // normal invertida (polilínea reflejada): los puntos se dan en universales
            var mirrored = new Polyline();
            for (int i = 0; i < 3; i++) mirrored.AddVertexAt(i, new Point2d(10 * i, 20), 0, 0, 0);
            mirrored.Normal = new Vector3d(0, 0, -1);
            var mid = AddEntity(db, mirrored, "TIPOS");
            var world = Read(db, mid);
            var q = new XYZ((world.Pts[1].X + world.Pts[2].X) / 2, 26, 0);
            ContourEditCommands.RunAddVertex(db, mid, 1, P(q.X, q.Y, q.Z));
            var after = Read(db, mid);
            Check("Polilínea reflejada: el vértice cae donde se señala", after.Count == 4 && CurveGeom.Dist(after.Pts[2], q) < 1e-6, Text(world) + " → " + Text(after));

            // 3D: en su sitio y con la cota interpolada
            var solid = AddEntity(db, new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(new[] { P(0, 40, 100), P(10, 40, 110), P(20, 40, 130), P(30, 40, 140), P(40, 40, 150) }), false), "TIPOS");
            string handle = Open(db, solid, (tr, e) => e.Handle.ToString());
            ContourEditCommands.RunAddVertex(db, solid, 1, P(15, 43, 0));
            var s = Read(db, solid);
            Check("3D: vértice añadido con la cota interpolada, en la misma entidad", s.Count == 6 && Math.Abs(s.Pts[2].Z - 120) < 1e-6 && Open(db, solid, (tr, e) => e is Polyline3d && e.Handle.ToString() == handle), Text(s));
            ContourEditCommands.RunModifyByPoints(db, solid, P(10, 40), P(30, 40), 0.05);
            s = Read(db, solid);
            Check("3D: quitar entre dos puntos", s.Count == 4 && s.Pts.Select(v => v.Z).SequenceEqual(new double[] { 100, 110, 140, 150 }), Text(s));
            var ref3 = AddEntity(db, Light(new CurveLine(new[] { new XYZ(10, 41, 0), new XYZ(25, 45, 0), new XYZ(30, 41, 0) })), "TIPOS");
            ContourEditCommands.RunModifyByReference(db, solid, ref3);
            s = Read(db, solid);
            Check("3D: referencia con cotas entre los vecinos", s.Count == 5 && s.Pts[1].Z > 100 && s.Pts[1].Z < s.Pts[2].Z && s.Pts[3].Z < 150, Text(s));

            // polilínea 2D antigua (POLYLINE)
            var heavy = Heavy(db, new[] { P(0, 60), P(10, 60), P(20, 60), P(30, 60) }, 8);
            ContourEditCommands.RunAddVertex(db, heavy, 1, P(15, 63));
            var h = Read(db, heavy);
            Check("POLYLINE 2D antigua: añadir vértice", h.Count == 5 && CurveGeom.Dist(h.Pts[2], new XYZ(15, 63, 0)) < 1e-6 && h.Pts.All(v => Math.Abs(v.Z - 8) < 1e-6), Text(h));
            ContourEditCommands.RunModifyByPoints(db, heavy, P(0, 60), P(20, 60), 0.05);
            h = Read(db, heavy);
            Check("POLYLINE 2D antigua: quitar entre dos puntos", h.Count == 3, Text(h));

            // cerrada con referencia: se quita el lado corto (D-4)
            var ring = new CurveLine(new[] { new XYZ(110, 0, 3), new XYZ(120, 0, 3), new XYZ(130, 10, 3), new XYZ(130, 20, 3), new XYZ(120, 30, 3), new XYZ(110, 30, 3), new XYZ(100, 20, 3), new XYZ(100, 10, 3) }, true);
            var closed = AddEntity(db, Light(ring), "TIPOS");
            var ref4 = AddEntity(db, Light(new CurveLine(new[] { new XYZ(120, -1, 0), new XYZ(125, -5, 0), new XYZ(131, 10, 0) })), "TIPOS");
            ContourEditCommands.RunModifyByReference(db, closed, ref4);
            var c = Read(db, closed);
            Check("Cerrada con referencia: se quita el lado corto y sigue cerrada", c.Closed && c.Count == 9 && c.Pts.Any(v => CurveGeom.Dist(v, new XYZ(125, -5, 0)) < 1e-6) && c.Pts.Any(v => CurveGeom.Dist(v, new XYZ(100, 10, 0)) < 1e-6), Text(c));

            // ajustada con PEDIT: no se edita
            var fitted = Heavy(db, new[] { P(0, 80), P(10, 85), P(20, 80), P(30, 85) }, 0);
            string how;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var two = (Polyline2d)tr.GetObject(fitted, OpenMode.ForWrite);
                two.CurveFit();
                how = two.PolyType.ToString();
                tr.Commit();
            }
            string error = ErrorOf(() => ContourEditCommands.RunAddVertex(db, fitted, 0, P(5, 90)));
            Check("Ajustada con PEDIT: no se edita y se dice", error.Contains("ajustada"), how + ": " + error);
        }

        static Point3d Mid(Curve c, int segment) { return c.GetPointAtParameter(segment + 0.5); }

        static ObjectId Heavy(Database db, Point3d[] pts, double elevation)
        {
            var two = new Polyline2d(Poly2dType.SimplePoly, new Point3dCollection(pts.Select(p => new Point3d(p.X, p.Y, elevation)).ToArray()), elevation, false, 0, 0, new DoubleCollection(new double[pts.Length]));
            return AddEntity(db, two, "TIPOS");
        }

        // ------------------------------------------------------------------ añadir

        void AddVertex(Database db)
        {
            EraseAll(db);
            var id = AddEntity(db, Light(Dumped049("v2_errores.txt", "19D")), "CV-TEST");
            int segment = Open(db, id, (tr, e) => ContourEditService.SegmentAt(tr, ContourEditService.ReadEditable(tr, id), P(1085, 2056)));
            string msg = ContourEditCommands.RunAddVertex(db, id, segment, P(1085, 2060));
            Check("Añadir vértice: los vértices de el programa de referencia", segment == 1 && Same(Read(db, id), Dumped049("v10_anadir.txt", "1C3")), Text(Read(db, id)) + " | " + msg);
            var path = Open(db, id, (tr, e) => ContourEditService.SegmentPath(tr, ContourEditService.ReadEditable(tr, id), 1));
            double width = ContourEditService.HighlightWidth(), drawn;
            using (var marks = new TempGraphics()) drawn = marks.AddPolyline(path, 6, false, path[0].Z, width).ConstantWidth;
            Check("El tramo se puede resaltar a la cota de la curva y con grueso", path.Count == 17 && path.All(v => Math.Abs(v.Z - 70) < 1e-9) && width > 0 && Math.Abs(drawn - width) < 1e-9,
                path.Count + " puntos, grueso " + width.ToString("0.###", Inv));
        }

        // ------------------------------------------------------------------ borrar

        void Erase(Database db)
        {
            EraseAll(db);
            int masters;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ContourService.Draw(tr, db, Hole, CurveOptions(), out masters);
                tr.Commit();
            }
            int drawn;
            foreach (double z in new[] { 102.5, 106.25 }) ContourEditCommands.RunSpecial(db, Hole, new SpecialContourOptions { Level = z, Layer = "CV-ESPECIAL" }, out drawn);
            var labels = new LabelOptions { Layer = "CV-COTAS", Mode = ModoEtiquetado.Automatico, AutoPosition = PosicionAutomatica.Extremos, MinCurveLength = 5, BreakCurve = false, OnlyMultiplesOf = 0 };
            int own;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lab = new ContourLabeler(tr, db, labels, Hole);
                foreach (var cid in ContourLabeler.CurvesOnLayers(tr, db, new[] { "CV-MAESTRAS" }))
                    lab.LabelAt(cid, lab.AutoDistances((Curve)tr.GetObject(cid, OpenMode.ForRead)));
                own = lab.Count;
                SpotService.Place(tr, db, P(1030.3, 2030.7), 100.42, new SpotOptions { Layer = "CV-COTAS" });
                tr.Commit();
            }
            // un texto «de el programa de referencia» sobre una curva de su cota, y cosas que no son curvado
            var on = Open(db, OfLayer<Polyline>(db, "CV-MAESTRAS")[0], (tr, e) => ((Curve)e).GetPointAtParameter(0.5));
            AddEntity(db, new DBText { Position = new Point3d(on.X, on.Y, 0), Height = 1.2, TextString = "105" }, "CV-COTAS");
            var other = AddEntity(db, Light(Zig(1100, 33)), "OTRA-CAPA");
            AddEntity(db, new DBPoint(P(1001, 2001)), "CV-NORMALES");
            var keepLocked = AddEntity(db, Light(Zig(1130, 34)), "CV-ESPECIAL-BLOQ");
            SetLayer(db, "CV-ESPECIAL-BLOQ", l => l.IsLocked = true);

            var defaults = ContourEditCommands.DefaultEraseLayers();
            var settings = AppSettings.Current;
            Check("Capas propuestas: las de Curvar y la de cotas especiales",
                new[] { settings.Contours.LayerNormal, settings.Contours.LayerMaster, settings.EdicionCurvado.Special.Layer }.All(l => defaults.Contains(CadUtil.CleanSymbolName(l), StringComparer.OrdinalIgnoreCase)), string.Join(", ", defaults));
            var o = new ContourEraseOptions { Layers = "CV-NORMALES,CV-MAESTRAS,CV-ESPECIAL,CV-ESPECIAL-BLOQ", Labels = true };
            int total = OfLayer<Entity>(db, "CV-NORMALES").Count + OfLayer<Entity>(db, "CV-MAESTRAS").Count + OfLayer<Entity>(db, "CV-ESPECIAL").Count + OfLayer<Entity>(db, "CV-COTAS").Count;
            string summary = "";
            int asked = 0;
            string msg = ContourEditCommands.RunErase(db, o, n => { asked = n; return false; }, what => { summary = ContourEditCommands.EraseSummary(what); return false; });
            int unchanged = OfLayer<Entity>(db, "CV-NORMALES").Count + OfLayer<Entity>(db, "CV-MAESTRAS").Count + OfLayer<Entity>(db, "CV-ESPECIAL").Count + OfLayer<Entity>(db, "CV-COTAS").Count;
            Check("Sin confirmar no se borra nada", msg.StartsWith("No se ha borrado nada") && unchanged == total, msg);
            Check("Resumen con las curvas de cada capa y los rótulos", summary == "CV-NORMALES: 16 curvas; CV-MAESTRAS: 4 curvas; CV-ESPECIAL: 5 curvas; rótulos: " + own, summary);
            Check("Pregunta por el texto de otro programa", asked == 1, asked + " texto(s)");
            msg = ContourEditCommands.RunErase(db, o, n => false, what => true);
            var kinds = OfLayer<Entity>(db, "CV-COTAS", e => e is MText || e is DBText).Select(i => Open(db, i, (tr, e) => CadUtil.XKind(e) ?? "")).ToList();
            Check("Borra las curvas y los rótulos propios", OfLayer<Curve>(db, "CV-NORMALES").Count + OfLayer<Curve>(db, "CV-MAESTRAS").Count + OfLayer<Curve>(db, "CV-ESPECIAL").Count == 0
                && !kinds.Contains(ContourLabeler.Kind), msg.Replace("\n", " "));
            Check("Se quedan la cota situada, el texto ajeno no aceptado, el punto en la capa de curvas y la polilínea de otra capa",
                kinds.Count == 2 && kinds.Contains(SpotService.Kind) && OfLayer<DBPoint>(db, "CV-NORMALES").Count == 1 && !other.IsErased, kinds.Count + " textos");
            Check("La de la capa bloqueada se queda y se dice", !keepLocked.IsErased && msg.Contains("capas bloqueadas"), msg.Replace("\n", " "));
            SetLayer(db, "CV-ESPECIAL-BLOQ", l => l.IsLocked = false);
            msg = ContourEditCommands.RunErase(db, new ContourEraseOptions { Layers = "CV-NORMALES,CV-MAESTRAS,CV-ESPECIAL", Labels = true }, n => false, what => true);
            Check("Sin curvado: «No hay curvado»", msg == "No hay curvado.", msg);
            // si se aceptan los textos ajenos, el que está sobre una curva de su cota se borra con el curvado
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ContourService.Draw(tr, db, Hole, CurveOptions(), out masters);
                tr.Commit();
            }
            msg = ContourEditCommands.RunErase(db, new ContourEraseOptions { Layers = "CV-NORMALES,CV-MAESTRAS", Labels = true }, n => true, what => true);
            Check("Aceptados, los textos ajenos sobre su curva se borran", OfLayer<DBText>(db, "CV-COTAS").Count == 0 && msg.EndsWith("1 rótulo."), msg);

            // «Borrar etiquetas» (ITBORRAETIQ) usa ahora la misma búsqueda: sigue borrando etiquetas y cotas, con sus marcadores
            EraseAll(db);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ContourService.Draw(tr, db, Hole, CurveOptions(), out masters);
                var lab = new ContourLabeler(tr, db, labels, Hole);
                foreach (var cid in ContourLabeler.CurvesOnLayers(tr, db, new[] { "CV-MAESTRAS" }))
                    lab.LabelAt(cid, lab.AutoDistances((Curve)tr.GetObject(cid, OpenMode.ForRead)));
                own = lab.Count;
                SpotService.Place(tr, db, P(1030.3, 2030.7), 100.42, new SpotOptions { Layer = "CV-COTAS" });
                tr.Commit();
            }
            int placed = OfLayer<Entity>(db, "CV-COTAS").Count, removed, spots, others;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                removed = ContourLabeler.DeleteLabels(tr, db, "", null, true, false, false, out spots, out others);
                tr.Commit();
            }
            int afterLabels = OfLayer<Entity>(db, "CV-COTAS").Count;
            Check("Borrar etiquetas: solo los rótulos; la cota y su marcador siguen", removed == own && spots == 0 && afterLabels == placed - own && afterLabels > 1,
                removed + " de " + own + " rótulos; quedan " + afterLabels + " de " + placed + " entidades");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                removed = ContourLabeler.DeleteLabels(tr, db, "", null, false, true, false, out spots, out others);
                tr.Commit();
            }
            Check("Borrar cotas: la cota y sus marcadores", removed == 1 && spots == 1 && OfLayer<Entity>(db, "CV-COTAS").Count == 0 && OfLayer<Polyline>(db, "CV-MAESTRAS").Count == 4,
                removed + " cota; quedan " + OfLayer<Entity>(db, "CV-COTAS").Count + " entidades en CV-COTAS");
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

        void Interface(string outDir)
        {
            SpecialContourOptions.PreviewMinZ = Hole.MinZ;
            SpecialContourOptions.PreviewMaxZ = Hole.MaxZ;
            foreach (var set in new[]
            {
                Tuple.Create("previa_cota_especial", (object)new SpecialContourOptions { Level = 102.5 }),
                Tuple.Create("previa_cota_fuera", (object)new SpecialContourOptions { Level = 115, Entity = EntidadCurva.Polilinea3D }),
                Tuple.Create("previa_borrar_curvado", (object)new ContourEraseOptions { Layers = "CV-NORMALES,CV-MAESTRAS,CV-ESPECIAL" }),
                Tuple.Create("previa_borrar_sin_rotulos", (object)new ContourEraseOptions { Layers = "CV-NORMALES", Labels = false })
            })
            {
                var draw = Previews.For(set.Item2.GetType());
                using (var bmp = new Bitmap(314, 455))
                {
                    using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), set.Item2);
                    bmp.Save(Path.Combine(outDir, set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                Check("Vista previa " + set.Item1, true);
            }
            foreach (var set in new[]
            {
                Tuple.Create("dlg_cota_especial", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Curvar cotas especiales", new SpecialContourOptions { Level = 102.5 }, string.Format(Inv, "Superficie: hoyo   Cota mínima {0:0.000}, máxima {1:0.000}. Tras dibujar, el cuadro vuelve a salir; Cancelar termina.", Hole.MinZ, Hole.MaxZ)))),
                Tuple.Create("dlg_cota_negativa", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Curvar cotas especiales", new SpecialContourOptions { Level = -12.125 }, "Cota por debajo del nivel del mar y con milímetros."))),
                Tuple.Create("dlg_borrar_curvado", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Borrar curvado", new ContourEraseOptions { Layers = "CV-NORMALES,CV-MAESTRAS,CV-ESPECIAL" }, "Se borran las curvas de las capas indicadas y, si se quiere, los rótulos de curvas.")))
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
                            bmp.Save(Path.Combine(outDir, set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        Check("Cuadro " + set.Item1, true, f.Width + " × " + f.Height);
                        if (set.Item1 == "dlg_cota_negativa")
                        {
                            var number = Descendants(f).OfType<System.Windows.Forms.NumericUpDown>().FirstOrDefault();
                            Check("La cota admite valores negativos y milímetros", number != null && number.Value == -12.125m && number.Minimum < -1000 && number.DecimalPlaces == 3,
                                number == null ? "sin campo" : number.Value.ToString(Inv) + ", mínimo " + number.Minimum.ToString(Inv) + ", " + number.DecimalPlaces + " decimales");
                        }
                        f.Close();
                    }
                });
            var commands = new[] { "ITCURVAESP", "ITCVERRORES", "ITCVMODIFICAR", "ITCVVERTICE", "ITCVBORRAR" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = IMTerra.Core.BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.EndsWith("Curvado/Cartografía")).Select(n => n.Cmd).ToList();
            Check("Las cinco órdenes en ITAYUDA, en la cinta y en el menú", commands.All(c => help.Contains(c) && ribbon.Contains(c) && menu.Contains(c)));
        }
    }
}
