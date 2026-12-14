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

[assembly: CommandClass(typeof(IMTerra.Cad.BreaklineProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 050 (<c>ITPRUEBA050</c>): con los datos de <c>ITCP_PRUEBAS25\roturas_050</c> ejerce las rutinas de las órdenes de
    /// líneas de rotura sin cuadros ni clics, compara las entidades con los volcados de el programa de referencia y comprueba capas, arcos, polilíneas antiguas y
    /// reflejadas, capas bloqueadas y apagadas, propiedades, puntos creados, cuadros y vistas previas. Borra el dibujo abierto: se lanza en uno de
    /// pruebas. El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>pr050_probe.txt</c>).
    /// </summary>
    public class BreaklineProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        StringBuilder _sb;
        int _bad;
        string _report, _src;
        Database _db;
        Tin _surface;
        List<PointRecord> _points;

        /// <summary>El informe se guarda línea a línea: si el CAD se cae, queda hasta dónde llegó.</summary>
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

        static string ErrorOf(Action action)
        {
            try { action(); return ""; }
            catch (InvalidOperationException ex) { return ex.Message; }
        }

        [CommandMethod("ITCP", "ITPRUEBA050", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "roturas_050");
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(outDir);
            _sb = new StringBuilder();
            _report = Path.Combine(outDir, "pr050_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA050", Line, _src, "base050.SUP", "puntos050.txt", "v12_paralela_repetir.txt", "v13_paralela_desplazar.txt", "v17_antes_cotas.txt",
                "v18_cotas_superficie.txt", "v19_antes_2d.txt", "v20_despues_2d.txt", "v21_antes_3d.txt", "v22_despues_3d.txt",
                "v23_antes_3d_interp.txt", "v24_despues_3d_interp.txt", "v26_despues_mod.txt", "v27_despues_borrar.txt", "v29_despues_unir.txt",
                "v2_numeros.txt", "v3_intervalo.txt", "v8_cercano_recto.txt")) return;
            Section("datos", Setup);
            if (_points != null && _surface != null)
            {
                Section("crear por números e intervalo", Typed);
                Section("crear por código", ByCode);
                Section("punto más cercano y arcos", Nearest);
                Section("desplazada paralela", Offset);
                Section("modificar líneas", Modify);
                Section("modificar: arcos, reflejadas y bloqueadas", ModifyArcs);
                Section("convertir a 2D", To2D);
                Section("convertir a 3D", To3D);
                Section("cotas de superficie", Drape);
                Section("cuadros, vistas previas y menú", () => Interface(outDir));
            }
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA050: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        // ------------------------------------------------------------------ utilidades

        static double N(string s) { return double.Parse(s, Inv); }

        sealed class Dumped
        {
            public string Layer;
            public bool Closed;
            public List<XYZ> Pts = new List<XYZ>();
        }

        /// <summary>Los volcados de <c>util050.lsp</c>.</summary>
        List<Dumped> Dump(string name)
        {
            var res = new List<Dumped>();
            double elevation = 0;
            foreach (string raw in File.ReadAllLines(Path.Combine(_src, name + ".txt")))
            {
                if (raw.Trim().Length == 0) continue;
                var f = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (!raw.StartsWith("    ", StringComparison.Ordinal))
                {
                    Func<string, string> field = key => f.Where(x => x.StartsWith(key + "=", StringComparison.Ordinal)).Select(x => x.Substring(key.Length + 1)).FirstOrDefault();
                    elevation = field("elev") == null ? 0 : N(field("elev"));
                    res.Add(new Dumped { Layer = field("capa"), Closed = field("flags") != null && (int.Parse(field("flags"), Inv) & 1) != 0 });
                    continue;
                }
                double z = f.Length > 2 && f[2] != "-" && !f[2].StartsWith("bulge", StringComparison.Ordinal) ? N(f[2]) : elevation;
                res[res.Count - 1].Pts.Add(new XYZ(N(f[0]), N(f[1]), z));
            }
            return res;
        }

        static bool Same(IList<XYZ> a, IList<XYZ> b, bool z = true)
        {
            return a.Count == b.Count && Enumerable.Range(0, a.Count).All(i => CurveGeom.Dist(a[i], b[i]) <= 0.001 && (!z || Math.Abs(a[i].Z - b[i].Z) <= 0.001));
        }

        static string Text(IEnumerable<XYZ> pts) { return string.Join(" ", pts.Select(p => string.Format(Inv, "{0:0.###},{1:0.###},{2:0.###}", p.X, p.Y, p.Z))); }

        void EraseCurves()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db))
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (!(e is Curve)) continue;
                    var layer = (LayerTableRecord)tr.GetObject(e.LayerId, OpenMode.ForRead);
                    if (layer.IsLocked) { layer.UpgradeOpen(); layer.IsLocked = false; }
                    e.UpgradeOpen();
                    e.Erase();
                }
                tr.Commit();
            }
        }

        ObjectId Add(Entity e, string layer)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, _db, layer, 7);
                e.Layer = layer;
                var id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, _db), e);
                tr.Commit();
                return id;
            }
        }

        ObjectId Add3d(IList<XYZ> pts, string layer, bool closed = false)
        {
            var col = new Point3dCollection();
            foreach (var p in pts) col.Add(new Point3d(p.X, p.Y, p.Z));
            return Add(new Polyline3d(Poly3dType.SimplePoly, col, closed), layer);
        }

        static Polyline Light(double[] xy, double elevation = 0, double[] bulges = null, bool closed = false)
        {
            var pl = new Polyline();
            for (int i = 0; i < xy.Length / 2; i++) pl.AddVertexAt(i, new Point2d(xy[2 * i], xy[2 * i + 1]), bulges == null ? 0 : bulges[i], 0, 0);
            pl.Closed = closed;
            pl.Elevation = elevation;
            return pl;
        }

        static Polyline Light(IList<XYZ> pts) { return Light(pts.SelectMany(p => new[] { p.X, p.Y }).ToArray()); }

        void SetLayer(string name, Action<LayerTableRecord> change)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, _db, name, 7);
                var table = (LayerTable)tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
                change((LayerTableRecord)tr.GetObject(table[name], OpenMode.ForWrite));
                tr.Commit();
            }
        }

        /// <summary>Las entidades de una capa. Devuelve identificadores: fuera de la transacción BricsCAD no deja leer la entidad.</summary>
        List<ObjectId> OnLayer(string layer)
        {
            var res = new List<ObjectId>();
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (e is Curve && string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase)) res.Add(id);
                }
                tr.Commit();
            }
            return res;
        }

        T Open<T>(ObjectId id, Func<Transaction, Entity, T> read)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var res = read(tr, (Entity)tr.GetObject(id, OpenMode.ForRead));
                tr.Commit();
                return res;
            }
        }

        List<XYZ> Vertices(ObjectId id) { return Open(id, (tr, e) => ContourEditService.RealVertices(tr, (Curve)e)); }
        bool IsClosed(ObjectId id) { return Open(id, (tr, e) => ((Curve)e).Closed); }
        string TypeOf(ObjectId id) { return Open(id, (tr, e) => e.GetType().Name); }
        string HandleOf(ObjectId id) { return Open(id, (tr, e) => e.Handle.ToString()); }

        List<double> BulgesOf(ObjectId id)
        {
            return Open(id, (tr, e) => Enumerable.Range(0, ((Polyline)e).NumberOfVertices).Select(i => ((Polyline)e).GetBulgeAt(i)).ToList());
        }

        PointRecord Point(string name) { return PointSequence.ByName(_points, name, out int repeated); }
        XYZ At(string name) { return PointSequence.Vertex(Point(name)); }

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
            _points = BreaklineService.ReadPoints(_db, true);
            Check("101 puntos con nombre, código y cota", _points.Count == 101 && Point("42").Code == "PTE,LTE" && Math.Abs(Point("2").Z - 46.57) < 1e-6, _points.Count + " puntos");
            SetLayer("PRUEBA-PUNTOS", l => l.IsOff = true);
            Check("Con la capa apagada no cuentan para el más cercano; por nombre sí", BreaklineService.ReadPoints(_db, true).Count == 0 && BreaklineService.ReadPoints(_db, false).Count == 101);
            SetLayer("PRUEBA-PUNTOS", l => l.IsOff = false);
        }

        // ------------------------------------------------------------------ crear

        void Typed()
        {
            var line = new BreaklineCommands.TypedLine();
            var messages = new List<string>();
            bool done = false;
            foreach (string text in new[] { "2", "3", "999", "80", "80", "6", "D", "10", "c" })
            {
                done = line.Enter(_points, text, out string message);
                if (message != null) messages.Add(message);
            }
            Check("Teclear números: avisa del que no existe y del repetido, D deshace y c cierra", done && line.Closed && messages.Count == 2 && messages[0].Contains("999"), string.Join(" / ", messages));
            var o = new BreakLineOptions { Layer = "ROT-PRUEBA", Color = 5, Linetype = "NO-EXISTE-050" };
            string msg = BreaklineCommands.RunDraw(_db, line.Points.Select(PointSequence.Vertex).ToList(), line.Closed, o.Layer, o.Color, o.Linetype);
            var id = OnLayer("ROT-PRUEBA").Single();
            Check("Los vértices de el programa de referencia (v2), cerrada y 3D", Same(Vertices(id), Dump("v2_numeros")[0].Pts) && IsClosed(id) && TypeOf(id) == "Polyline3d", Text(Vertices(id)));
            int color = Open(id, (tr, e) => (int)((LayerTableRecord)tr.GetObject(e.LayerId, OpenMode.ForRead)).Color.ColorIndex);
            Check("Capa creada en azul; el tipo de línea que no existe se avisa", color == 5 && msg.Contains("NO-EXISTE-050"), "color " + color + "; " + msg);

            EraseCurves();
            msg = BreaklineCommands.RunInterval(_db, "12", "8", -2, new BreakLineOptions { Layer = "ROT-PRUEBA" });
            Check("Intervalo (12, 8, −2) como el programa de referencia (v3)", Same(Vertices(OnLayer("ROT-PRUEBA").Single()), Dump("v3_intervalo")[2].Pts), msg);
            string error = ErrorOf(() => BreaklineCommands.RunInterval(_db, "2", "9", -1, new BreakLineOptions { Layer = "ROT-PRUEBA" }));
            Check("Signo al revés: lo dice y no dibuja", error.Contains("signo") && OnLayer("ROT-PRUEBA").Count == 1, error);
        }

        void ByCode()
        {
            EraseCurves();
            string msg = BreaklineCommands.RunCode(_db, new CodeBreakOptions { Code = "LTE" });
            var lte = OnLayer("LTE");
            Check("LTE: una línea con 40, 42, 46 y 47 en la capa LTE", lte.Count == 1 && Same(Vertices(lte[0]), new[] { "40", "42", "46", "47" }.Select(At).ToList()), msg);
            msg = BreaklineCommands.RunCode(_db, new CodeBreakOptions { Code = "bt" });
            var bt = OnLayer("bt");
            Check("BT: tres líneas que empiezan en 29, 48 y 93", bt.Count == 3 && new[] { "29", "48", "93" }.All(n => bt.Any(i => CurveGeom.Dist(Vertices(i)[0], At(n)) < 0.001)), msg);
            msg = BreaklineCommands.RunCode(_db, new CodeBreakOptions { Code = "BT", Consecutive = true, Layer = "ROT-BT-SEGUIDOS" });
            Check("BT solo consecutivos: tres líneas en la capa elegida y los sueltos se cuentan", OnLayer("ROT-BT-SEGUIDOS").Count == 3 && msg.Contains("sueltos"), msg);
            string error = ErrorOf(() => BreaklineCommands.RunCode(_db, new CodeBreakOptions { Code = "XXX" }));
            Check("Código que no existe: lo dice", error.Contains("XXX"), error);
        }

        void Nearest()
        {
            EraseCurves();
            var line = new BreaklineCommands.DrawnLine();
            line.Add(PointSequence.Nearest(_points, 266, 301));
            line.Add(PointSequence.Nearest(_points, 270, 311));
            Check("Punto más cercano como el programa de referencia (v8), sin repetir el último", !line.Add(PointSequence.Nearest(_points, 270.1, 311)) && Same(line.Pts, Dump("v8_cercano_recto")[1].Pts), Text(line.Pts));
            int before = line.Pts.Count;
            line.AddArc(Point("10"), Point("11"), 0.05);
            int withArc = line.Pts.Count;
            Check("El arco se añade en tramos rectos hasta el punto final", withArc > before + 1 && CurveGeom.Dist(line.Pts[withArc - 1], At("11")) < 0.001, (withArc - before) + " vértices");
            line.Undo();
            Check("Deshacer quita el arco entero", line.Pts.Count == before);
        }

        // ------------------------------------------------------------------ paralela

        List<XYZ> Base { get { return new List<XYZ> { new XYZ(280, 270, 46), new XYZ(280, 300, 48), new XYZ(300, 320, 50), new XYZ(330, 320, 50) }; } }

        void Offset()
        {
            EraseCurves();
            var source = Add3d(Base, "BASE-050");
            SetLayer("BASE-050", l => l.IsLocked = true);
            var baseLine = BreaklineCommands.ReadBase(_db, source, 0.05);
            var o = new BreakParallelOptions { CreatePoints = true, Level = NivelPunto.Rotura, PointCode = "MURO" };
            int countBefore = BreaklineService.ReadPoints(_db, false).Count;
            string msg = BreaklineCommands.RunParallel(_db, baseLine, new XYZ(290, 285, 0), 5, 5, o, null);
            var made = OnLayer("ROT-PARALELA");
            Check("Repetir, 5 a la derecha, como el programa de referencia (v12); la base en capa bloqueada vale", made.Count == 1 && Same(Vertices(made[0]), Dump("v12_paralela_repetir")[1].Pts), msg);
            var created = Open(made[0], (tr, e) => BreaklineService.ReadPoints(tr, _db, false).Skip(countBefore).ToList());
            Check("Cuatro puntos del 113 al 116 con código MURO", created.Count == 4 && created.Select(p => p.Name).SequenceEqual(new[] { "113", "114", "115", "116" }) && created.All(p => p.Code == "MURO"), string.Join(",", created.Select(p => p.Name)));
            int level;
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                level = PointService.ReadLevel((BlockReference)tr.GetObject(PointService.AllPointIds(tr, _db).Last(), OpenMode.ForRead));
                foreach (var id in PointService.AllPointIds(tr, _db).Skip(countBefore).ToList()) tr.GetObject(id, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
            Check("Con el nivel elegido", level == (int)NivelPunto.Rotura, "nivel " + level);

            SetLayer("BASE-050", l => l.IsLocked = false);
            EraseCurves();
            source = Add3d(Base, "BASE-050");
            o = new BreakParallelOptions { Heights = CotasParalela.Desplazar, Increment = 0.5 };
            BreaklineCommands.RunParallel(_db, BreaklineCommands.ReadBase(_db, source, 0.05), new XYZ(260, 285, 0), 3, 3, o, null);
            Check("Desplazar 0,5, 3 a la izquierda, como el programa de referencia (v13)", Same(Vertices(OnLayer("ROT-PARALELA").Single()), Dump("v13_paralela_desplazar")[1].Pts));

            EraseCurves();
            // una base 2D con un arco: se divide antes de desplazar
            var arc = Add(Light(new[] { 280.0, 270, 300, 270 }, 47, new[] { 1.0, 0 }), "BASE-050");
            var flat = BreaklineCommands.ReadBase(_db, arc, 0.05);
            BreaklineCommands.RunParallel(_db, flat, new XYZ(290, 250, 0), 1, 1, new BreakParallelOptions { Heights = CotasParalela.Constante, Elevation = 45, Layer = "ROT-ARCO" }, null);
            var offsetArc = Vertices(OnLayer("ROT-ARCO").Single());
            Check("Base 2D con arco: la paralela sigue el arco por fuera, a cota constante", flat.Pts.Count > 5 && offsetArc.Count == flat.Pts.Count && offsetArc.All(p => p.Z == 45) && offsetArc.Min(p => p.Y) < 259.1, offsetArc.Count + " vértices, y mínima " + offsetArc.Min(p => p.Y).ToString("0.###", Inv));

            // por códigos: la base sobre puntos cuyos códigos no son números
            var onPoints = Add3d(new[] { At("29"), At("30") }, "BASE-050");
            msg = BreaklineCommands.RunParallel(_db, BreaklineCommands.ReadBase(_db, onPoints, 0.05), new XYZ(0, 0, 0), 1, 1, new BreakParallelOptions { Heights = CotasParalela.Codigos, Layer = "ROT-COD" }, null);
            Check("Por códigos sin número: conserva la cota y lo cuenta", msg.Contains("2 vértices sin número") && Math.Abs(Vertices(OnLayer("ROT-COD").Single())[0].Z - At("29").Z) < 0.001, msg);
        }

        // ------------------------------------------------------------------ modificar

        void Modify()
        {
            EraseCurves();
            var id = Add3d(new[] { "2", "3", "5", "6" }.Select(At).ToList(), "ROT-LINEAS");
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureRegApp(tr, _db);
                var e = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                e.ColorIndex = 30;
                CadUtil.SetXData(e, "PRUEBA050", new TypedValue((int)DxfCode.ExtendedDataAsciiString, "marca"));
                tr.Commit();
            }
            string handle = HandleOf(id);
            BreaklineCommands.RunMove(_db, id, 3, Point("8"));
            BreaklineCommands.RunInsert(_db, id, 2, Point("6"));
            Check("Mover e insertar como el programa de referencia (v26)", Same(Vertices(id), Dump("v26_despues_mod")[0].Pts), Text(Vertices(id)));
            BreaklineCommands.RunRemove(_db, id, 1);
            Check("Borrar como el programa de referencia (v27)", Same(Vertices(id), Dump("v27_despues_borrar")[0].Pts), Text(Vertices(id)));
            var second = Add3d(new[] { At("8"), At("9") }, "ROT-LINEAS");
            var apart = Add3d(new[] { At("10"), At("11") }, "BASE-050");
            string error = ErrorOf(() => BreaklineCommands.RunJoin(_db, id, apart));
            Check("Sin tocarse: «No se han unido las polilíneas» y no cambia nada", error.StartsWith("No se han unido las polilíneas") && Vertices(id).Count == 4 && !apart.IsErased, error);
            string msg = BreaklineCommands.RunJoin(_db, id, second);
            Check("Unir como el programa de referencia (v29) y borrar la segunda", Same(Vertices(id), Dump("v29_despues_unir").First(d => d.Layer == "ROT-LINEAS").Pts) && second.IsErased, msg);
            Check("Misma entidad, con su color y sus datos extendidos", HandleOf(id) == handle && Open(id, (tr, e) => e.ColorIndex == 30 && (CadUtil.XKind(e) ?? "") == "PRUEBA050"));
        }

        void ModifyArcs()
        {
            EraseCurves();
            var id = Add(Light(new[] { 0.0, 0, 10, 0, 20, 0, 30, 0 }, 5, new[] { 0.5, 0, 0.25, 0 }), "ROT-ARCOS");
            BreaklineCommands.RunMove(_db, id, 3, new PointRecord { Name = "m", X = 30, Y = 5, Z = 99 });
            var b = BulgesOf(id);
            Check("2D: mover cambia X e Y, queda recto el tramo tocado y se conservan los demás arcos", Math.Abs(b[0] - 0.5) < 1e-9 && Math.Abs(b[2]) < 1e-9 && Math.Abs(Vertices(id)[3].Y - 5) < 1e-9 && Math.Abs(Vertices(id)[3].Z - 5) < 1e-9, string.Join(" ", b.Select(v => v.ToString("0.##", Inv))));
            var other = Add(Light(new[] { 50.0, 5, 40, 5, 30, 5 }, 5, new[] { 0.3, -0.2, 0 }), "ROT-ARCOS");
            BreaklineCommands.RunJoin(_db, id, other);
            b = BulgesOf(id);
            Check("Unir una 2D al revés conserva sus arcos con el sentido cambiado", b.Count == 6 && Math.Abs(b[3] - 0.2) < 1e-9 && Math.Abs(b[4] + 0.3) < 1e-9, string.Join(" ", b.Select(v => v.ToString("0.##", Inv))));

            // reflejada: normal hacia abajo, los «bulges» van al revés que vistos desde arriba
            EraseCurves();
            var plain = Add(Light(new[] { 0.0, 0, 10, 0 }), "ROT-ARCOS");
            var mirrored = Light(new[] { -10.0, 0, -20, 0 }, 0, new[] { 0.4, 0 });
            mirrored.Normal = new Vector3d(0, 0, -1);
            var mid = mirrored.GetPointAtParameter(0.5);
            var flipped = Add(mirrored, "ROT-ARCOS");
            BreaklineCommands.RunJoin(_db, plain, flipped);
            var joinedMid = Open(plain, (tr, e) => ((Curve)e).GetPointAtParameter(1.5));
            Check("Unir una reflejada: el arco queda en su sitio", Vertices(plain).Count == 3 && joinedMid.DistanceTo(mid) < 0.001, joinedMid + " y " + mid);

            // 3D más 2D con arco: el arco se divide
            EraseCurves();
            var solid = Add3d(new[] { new XYZ(0, 0, 1), new XYZ(10, 0, 2) }, "ROT-ARCOS");
            var curved = Add(Light(new[] { 10.0, 0, 20, 0 }, 2, new[] { 1.0, 0 }), "ROT-ARCOS");
            BreaklineCommands.RunJoin(_db, solid, curved);
            Check("A una 3D, el arco de la otra entra en tramos rectos", Vertices(solid).Count > 5 && Vertices(solid).Min(p => p.Y) < -4.9, Vertices(solid).Count + " vértices");

            var locked = Add3d(new[] { new XYZ(0, 20, 0), new XYZ(10, 20, 0) }, "ROT-BLOQ");
            SetLayer("ROT-BLOQ", l => l.IsLocked = true);
            string error = ErrorOf(() => BreaklineCommands.RunRemove(_db, locked, 0));
            Check("En capa bloqueada no se edita y se dice", error.Contains("bloqueada"), error);
            int count = Vertices(solid).Count;
            BreaklineCommands.RunRemove(_db, solid, 0);
            Check("Borrar un vértice de una 3D", Vertices(solid).Count == count - 1, Vertices(solid).Count + " de " + count);
        }

        // ------------------------------------------------------------------ convertir

        void To2D()
        {
            EraseCurves();
            var before = Dump("v19_antes_2d");
            var onPoints = Add3d(before[0].Pts, "ROT-LINEAS");
            var offPoints = Add3d(before[1].Pts, "ROT-LINEAS");
            var single = Add(new Line(new Point3d(0, 0, 1), new Point3d(1, 1, 2)), "ROT-LINEAS");
            var locked = Add3d(before[0].Pts, "ROT-BLOQ");
            SetLayer("ROT-BLOQ", l => l.IsLocked = true);
            using (var tr = _db.TransactionManager.StartTransaction()) { ((Entity)tr.GetObject(onPoints, OpenMode.ForWrite)).ColorIndex = 40; tr.Commit(); }
            string msg = BreaklineCommands.RunTo2D(_db, new[] { onPoints, offPoints, single, locked }, new BreakTo2DOptions());
            var flat = OnLayer("ROT-LINEAS").Where(i => TypeOf(i) == "Polyline").ToList();
            Check("Solo la que pasa por puntos, a 2D en cota 0 con su capa y color (v20)",
                flat.Count == 1 && Same(Vertices(flat[0]), Dump("v20_despues_2d").Last().Pts) && Open(flat[0], (tr, e) => e.ColorIndex == 40) && !offPoints.IsErased && onPoints.IsErased, msg);
            Check("Cuenta la línea, la bloqueada y la que no pasa por puntos", msg.StartsWith("1 polilínea convertida") && msg.Contains("no son polilíneas") && msg.Contains("capas bloqueadas") && msg.Contains("sin punto"), msg);
            msg = BreaklineCommands.RunTo2D(_db, new[] { flat[0] }, new BreakTo2DOptions());
            Check("Repetida: ya estaba en 2D", msg.Contains("ya estaban"), msg);
            var high = Add(Light(new[] { 0.0, 0, 5, 0 }, 12, new[] { 0.5, 0 }), "ROT-LINEAS");
            string handle = HandleOf(high);
            BreaklineCommands.RunTo2D(_db, new[] { high }, new BreakTo2DOptions { OnlyOnPoints = false });
            Check("Una 2D a otra cota baja a 0 en su sitio, con sus arcos", HandleOf(high) == handle && Math.Abs(Vertices(high)[0].Z) < 1e-9 && Math.Abs(BulgesOf(high)[0] - 0.5) < 1e-9);
            SetLayer("ROT-BLOQ", l => l.IsLocked = false);
            var found = BreaklineService.PolylinesOnLayers(_db, new[] { "rot-bloq" });
            Check("Por capas: las polilíneas de las capas elegidas", found.Count == 1, found.Count + " en ROT-BLOQ");
        }

        void To3D()
        {
            EraseCurves();
            var all = new BreakTo3DOptions { UsePoints = true, UseSurface = true, Interpolate = true };
            var before = Dump("v21_antes_3d");
            var ids = before.Select(d => Add(Light(d.Pts), "ROT-LINEAS")).ToList();
            string msg = BreaklineCommands.RunTo3D(_db, ids, all, _surface);
            var made = OnLayer("ROT-LINEAS");
            var want = Dump("v22_despues_3d");
            Check("Puntos, superficie e interpolación como el programa de referencia (v22)", made.Count == 2 && want.All(w => made.Any(i => Same(Vertices(i), w.Pts))), msg);
            Check("Las que ya son 3D no se tocan", BreaklineCommands.RunTo3D(_db, made, all, _surface).Contains("ya eran 3D"));

            EraseCurves();
            var id = Add(Light(Dump("v23_antes_3d_interp")[0].Pts), "ROT-LINEAS");
            msg = BreaklineCommands.RunTo3D(_db, new[] { id }, new BreakTo3DOptions { UsePoints = true }, null);
            Check("Con un vértice sin cota no se convierte, y se dice", !id.IsErased && TypeOf(id) == "Polyline" && msg.Contains("sin cota"), msg);
            msg = BreaklineCommands.RunTo3D(_db, new[] { id }, new BreakTo3DOptions { UsePoints = true, Interpolate = true }, null);
            Check("Puntos e interpolar como el programa de referencia (v24)", Same(Vertices(OnLayer("ROT-LINEAS").Single()), Dump("v24_despues_3d_interp")[0].Pts), msg);
            Check("Sin métodos: «Elija algún método para asignar la cota»", ErrorOf(() => BreaklineCommands.RunTo3D(_db, new ObjectId[0], new BreakTo3DOptions { UsePoints = false }, null)) == "Elija algún método para asignar la cota.");
            Check("Sin superficie: «No hay superficie»", ErrorOf(() => BreaklineCommands.RunTo3D(_db, new ObjectId[0], new BreakTo3DOptions { UseSurface = true }, null)) == "No hay superficie.");

            EraseCurves();
            var arc = Add(Light(new[] { 270.0, 280, 290, 280 }, 0, new[] { 0.3, 0 }), "ROT-LINEAS");
            msg = BreaklineCommands.RunTo3D(_db, new[] { arc }, new BreakTo3DOptions { UsePoints = false, UseSurface = true }, _surface);
            Check("Una 2D con arco pasa a 3D en tramos rectos", Vertices(OnLayer("ROT-LINEAS").Single()).Count > 3 && msg.Contains("arcos"), msg);
        }

        void Drape()
        {
            EraseCurves();
            var before = Dump("v17_antes_cotas");
            var solid = Add3d(before.First(d => Math.Abs(d.Pts[0].X - 270) < 0.001).Pts, "ROT-LINEAS");
            var light = Add(Light(before.First(d => Math.Abs(d.Pts[0].X - 280) < 0.001).Pts), "ROT-LINEAS");
            var outside = Add3d(new[] { new XYZ(0, 0, 7), new XYZ(10, 10, 7) }, "ROT-FUERA");
            string handle = HandleOf(solid);
            string msg = BreaklineCommands.RunDrape(_db, new[] { solid, light, outside }, _surface);
            var want = Dump("v18_cotas_superficie");
            var made = OnLayer("ROT-LINEAS");
            Check("Los mismos vértices que el programa de referencia en las dos (v18)", made.Count == 2 && want.All(w => made.Any(i => Same(Vertices(i), w.Pts))), msg);
            Check("La 3D es la misma entidad; la 2D pasa a 3D", HandleOf(solid) == handle && light.IsErased && made.All(i => TypeOf(i) == "Polyline3d"));
            Check("La que queda fuera no se toca y se avisa", Vertices(outside).Count == 2 && Math.Abs(Vertices(outside)[0].Z - 7) < 1e-9 && msg.Contains("fuera de la superficie"), msg);
            Check("Sin superficie: «No hay superficie»", ErrorOf(() => BreaklineCommands.RunDrape(_db, new ObjectId[0], null)) == "No hay superficie.");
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
            CodeBreakOptions.DrawingCodes = CodeBreaklines.CodesIn(_points);
            foreach (var set in new[]
            {
                Tuple.Create("previa_lineas", (object)new BreakNearestOptions()),
                Tuple.Create("previa_lineas_numeros", (object)new BreakLineOptions()),
                Tuple.Create("previa_codigo", (object)new CodeBreakOptions { Code = "BT" }),
                Tuple.Create("previa_codigo_seguidos", (object)new CodeBreakOptions { Code = "BT", Consecutive = true }),
                Tuple.Create("previa_paralela_repetir", (object)new BreakParallelOptions()),
                Tuple.Create("previa_paralela_pendiente", (object)new BreakParallelOptions { Heights = CotasParalela.Pendiente, Slope = 10, CreatePoints = true, PointCode = "MURO" }),
                Tuple.Create("previa_a2d", (object)new BreakTo2DOptions()),
                Tuple.Create("previa_a3d_puntos", (object)new BreakTo3DOptions()),
                Tuple.Create("previa_a3d_todo", (object)new BreakTo3DOptions { UseSurface = true, Interpolate = true, Layers = "ROT-LINEAS,ROT-ISLAS" })
            })
                Section("vista " + set.Item1, () =>
                {
                    var draw = Previews.For(set.Item2.GetType());
                    using (var bmp = new Bitmap(314, 455))
                    {
                        using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), set.Item2);
                        bmp.Save(Path.Combine(outDir, set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Check("Vista previa " + set.Item1, true);
                });
            foreach (var set in new[]
            {
                Tuple.Create("dlg_lineas", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Línea de rotura por punto más cercano", new BreakNearestOptions(), "Cada punto que indique toma el punto topográfico más cercano."))),
                Tuple.Create("dlg_codigo", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Líneas de rotura por código", new CodeBreakOptions { Code = "BT" }, "Une en orden de número los puntos del código."))),
                Tuple.Create("dlg_paralela", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Desplazada paralela", new BreakParallelOptions { Heights = CotasParalela.Desplazar, Increment = -0.15 }, "Crea una línea paralela a otra."))),
                Tuple.Create("dlg_a2d", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Convertir líneas de rotura a 2D", new BreakTo2DOptions(), "Deja las polilíneas en 2D a cota 0."))),
                Tuple.Create("dlg_a3d", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Convertir líneas de rotura a 3D", new BreakTo3DOptions(), "Pasa a 3D las polilíneas 2D.")))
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
                        if (set.Item1 == "dlg_codigo")
                        {
                            var combo = Descendants(f).OfType<System.Windows.Forms.ComboBox>().FirstOrDefault(c => c.Items.Cast<object>().Any(i => Equals(i, "LTE")));
                            Check("El código se elige de la lista de los del dibujo o se escribe",
                                combo != null && combo.Items.Count == 13 && combo.Text == "BT" && combo.DropDownStyle == System.Windows.Forms.ComboBoxStyle.DropDown,
                                combo == null ? "sin lista" : combo.Items.Count + " códigos, «" + combo.Text + "»");
                        }
                        f.Close();
                    }
                });
            var commands = new[] { "ITROTPUNTO", "ITROTNUM", "ITROTINT", "ITROTCOD", "ITROTCONTORNO", "ITROTISLAS", "ITROTPARALELA", "ITROTMODIFICAR", "ITROTDOSD", "ITROTTRESD", "ITROTCOTAS" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = IMTerra.Core.BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Líneas Rotura")).Select(n => n.Cmd).ToList();
            Check("Las once órdenes en ITAYUDA, en la cinta y en el menú", commands.All(c => help.Contains(c) && ribbon.Contains(c) && menu.Contains(c)),
                string.Join(",", commands.Where(c => !help.Contains(c) || !ribbon.Contains(c) || !menu.Contains(c))));
        }
    }
}
