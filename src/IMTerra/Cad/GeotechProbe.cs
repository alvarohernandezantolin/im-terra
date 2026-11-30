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

[assembly: CommandClass(typeof(IMTerra.Cad.GeotechProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 048 (<c>ITPRUEBA048</c>): con los datos de <c>ITCP_PRUEBAS25\geotecnia_048</c> ejerce las rutinas de las
    /// cuatro órdenes de geotecnia sin cuadros ni clics, comprueba que las prospecciones sobreviven a copiar, editar y guardar el dibujo, y
    /// compara las mallas con las de el programa de referencia. Borra el dibujo abierto: se lanza en uno de pruebas. El informe va a
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>pr048_probe.txt</c>), con las mallas creadas para abrirlas en el programa de referencia y las vistas previas.
    /// </summary>
    public class GeotechProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        StringBuilder _sb;
        int _bad;
        string _report;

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

        static void EraseAll(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db))
                {
                    var e = tr.GetObject(id, OpenMode.ForWrite) as Entity;
                    if (e != null && !e.IsErased) e.Erase();
                }
                tr.Commit();
            }
        }

        static string ErrorOf(Action action)
        {
            try { action(); return ""; }
            catch (SurfaceException ex) { return ex.Message; }
            catch (InvalidOperationException ex) { return ex.Message; }
            catch (IOException ex) { return ex.Message; }
        }

        /// <summary>Las prospecciones de los puntos de un dibujo, por nombre de punto: «capa=valor;…».</summary>
        static Dictionary<string, string> Data(Database db)
        {
            var res = new Dictionary<string, string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var p in GeotechService.All(tr, db))
                    res[p.Value.Name] = string.Join(";", p.Value.Layers.ToRecords().Select(r => r.Key + "=" + r.Value.ToString("0.000", Inv)));
                tr.Commit();
            }
            return res;
        }

        static List<ObjectId> Points(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var res = PointService.AllPointIds(tr, db);
                tr.Commit();
                return res;
            }
        }

        [CommandMethod("ITCP", "ITPRUEBA048", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "geotecnia_048");
            _sb = new StringBuilder();
            _bad = 0;
            var db = CadUtil.Doc.Database;
            var previous = db.Clayer;
            _report = null;
            try
            {
                Directory.CreateDirectory(outDir);
                _report = Path.Combine(outDir, "pr048_probe.txt");
                File.WriteAllText(_report, "", new UTF8Encoding(false));
                string[] need = { "terreno.SUP", "sondeos.pun", "terreno-UG1.MDE", "ug1_min3.MDE", "ug1_contorno.MDE", "ug1_isla0.MDE", "ug1_celda7.MDE" };
                if (src == null || need.Any(f => !File.Exists(Path.Combine(src, f)))) { Line("OMITIDO Faltan los ficheros de ITCP_PRUEBAS25\\geotecnia_048."); return; }
                string tmp = Path.Combine(outDir, "trabajo");
                if (Directory.Exists(tmp)) foreach (string old in Directory.GetFiles(tmp)) File.Delete(old);
                Directory.CreateDirectory(tmp);
                File.Copy(Path.Combine(src, "terreno.SUP"), Path.Combine(tmp, "terreno.SUP"), true);
                EraseAll(db);

                Line("-- crear prospecciones"); Create(db, tmp, src);
                Line("-- el dato viaja con el punto"); Persist(db, tmp);
                Line("-- listar y borrar"); ListAndDelete(db);
                Line("-- superficie geotecnica"); Surfaces(db, tmp, src);
                Line("-- vistas previas y ayuda"); Interface(outDir);
            }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción: " + ex); }
            finally
            {
                try { db.Clayer = previous; } catch (System.Exception) { }
                Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
                CadUtil.Msg(_sb.ToString());
            }
        }

        void Create(Database db, string tmp, string src)
        {
            var records = new List<PointRecord>();
            foreach (string line in File.ReadAllLines(Path.Combine(src, "sondeos.pun")))
            {
                var f = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 5) continue;
                records.Add(new PointRecord { Name = f[0], X = double.Parse(f[1], Inv), Y = double.Parse(f[2], Inv), Z = double.Parse(f[3], Inv), Code = f[4] });
            }
            using (var tr = db.TransactionManager.StartTransaction()) { PointService.Insert(tr, db, records, AppSettings.Current.Points); tr.Commit(); }
            var ids = Points(db);
            Check("7 puntos de IM-Terra de prueba", ids.Count == 7, ids.Count.ToString());
            int n;
            string msg = GeotechCommands.RunCreate(new BoreholeCreateOptions { Layer = "UG1", Mode = ModoProfundidad.Superficie, SurfaceFile = Path.Combine(tmp, "terreno.SUP") }, ids, out n);
            Line(msg);
            string[] want = { "1:UG1=2.000", "2:UG1=6.000", "3:UG1=3.000", "4:UG1=8.000", "5:UG1=5.000", "6:UG1=1.000", "7:UG1=4.000" };
            var got = Data(db);
            Check("Con superficie: las profundidades de el programa de referencia", n == 7 && string.Join(",", got.OrderBy(k => k.Key).Select(k => k.Key + ":" + k.Value)) == string.Join(",", want), string.Join(",", got.OrderBy(k => k.Key).Select(k => k.Key + ":" + k.Value)));
            GeotechCommands.RunCreate(new BoreholeCreateOptions { Layer = "UG2", Mode = ModoProfundidad.Codigo, CodePosition = 2 }, ids, out n);
            GeotechCommands.RunCreate(new BoreholeCreateOptions { Layer = "UG3", Mode = ModoProfundidad.CotaZ }, ids, out n);
            Check("Por código (posición 2) y por cota Z", Data(db)["1"] == "UG1=2.000;UG2=7.000;UG3=119.000" && Data(db)["7"] == "UG1=4.000;UG2=12.000;UG3=123.200", Data(db)["1"] + " | " + Data(db)["7"]);
            msg = GeotechCommands.RunCreate(new BoreholeCreateOptions { Layer = "ug3", Mode = ModoProfundidad.Manual, ManualDepth = 0.75 }, ids, out n);
            Check("La manual sustituye la capa sin duplicarla, aunque cambien las mayúsculas", n == 7 && Data(db)["1"] == "UG1=2.000;UG2=7.000;UG3=0.750" && msg.Contains("«UG3»"), Data(db)["1"] + " · " + msg);
            msg = GeotechCommands.RunCreate(new BoreholeCreateOptions { Layer = "UG4", Mode = ModoProfundidad.Codigo, CodePosition = 3 }, ids, out n);
            Check("Sin esa posición en el código no cambia nada y lo dice", n == 0 && msg.Contains("sin valor en esa posición") && Data(db)["1"] == "UG1=2.000;UG2=7.000;UG3=0.750", msg.Replace("\n", " "));
        }

        void Persist(Database db, string tmp)
        {
            var ids = Points(db);
            var before = Data(db);
            // copiar un punto (como la orden COPIA del CAD)
            ObjectId copy = ObjectId.Null;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var one = (BlockReference)tr.GetObject(ids[0], OpenMode.ForRead);
                var map = new IdMapping();
                db.DeepCloneObjects(new ObjectIdCollection(new[] { ids[0] }), one.OwnerId, map, false);
                copy = map[ids[0]].Value;
                tr.Commit();
            }
            string name;
            bool same;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var br = (BlockReference)tr.GetObject(copy, OpenMode.ForRead);
                name = PointService.Read(tr, br).Name;
                same = string.Join(";", GeotechService.Read(tr, br).ToRecords().Select(r => r.Key + "=" + r.Value.ToString("0.000", Inv))) == before[name];
                tr.Commit();
            }
            Check("Al copiar un punto se copian sus prospecciones", Points(db).Count == 8 && same, "punto " + name);
            // la copia es independiente
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var br = (BlockReference)tr.GetObject(copy, OpenMode.ForWrite);
                var data = GeotechService.Read(tr, br);
                data.Set("UG1", 99);
                GeotechService.Write(tr, br, data);
                tr.Commit();
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                double d;
                GeotechService.Read(tr, (BlockReference)tr.GetObject(ids[0], OpenMode.ForRead)).TryGet("UG1", out d);
                Check("Cambiar la copia no cambia el original", Math.Abs(d - 99) > 1, d.ToString(Inv));
                ((Entity)tr.GetObject(copy, OpenMode.ForWrite)).Erase();
                tr.Commit();
            }
            // editar con las órdenes de puntos: mover, renombrar y cambiar cota y código
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var original = PointService.ReadEdit(tr, (BlockReference)tr.GetObject(ids[0], OpenMode.ForRead));
                var moved = original.Clone();
                moved.X += 3; moved.Name = original.Name + "bis"; moved.Z = original.Z + 1; moved.Code = "OTRO"; moved.Level = 2;
                var edit = new EditResult();
                edit.Modified.Add(moved);
                PointEditService.Apply(tr, db, edit, AppSettings.Current.Points);
                var after = GeotechService.Read(tr, (BlockReference)tr.GetObject(ids[0], OpenMode.ForRead));
                Check("Editar el punto con IM-Terra conserva sus prospecciones", string.Join(";", after.ToRecords().Select(r => r.Key + "=" + r.Value.ToString("0.000", Inv))) == before[original.Name], original.Name + " → " + moved.Name);
                var back = new EditResult();
                back.Modified.Add(original);
                PointEditService.Apply(tr, db, back, AppSettings.Current.Points);
                tr.Commit();
            }
            // guardar el dibujo y leerlo de disco
            string file = Path.Combine(tmp, "guardado048.dwg");
            using (var clone = db.Wblock()) { clone.SaveAs(file, DwgVersion.Current); }
            Dictionary<string, string> saved;
            using (var side = new Database(false, true))
            {
                side.ReadDwgFile(file, FileShare.ReadWrite, true, "");
                side.CloseInput(true);
                saved = Data(side);
            }
            Check("Tras guardar y volver a leer el dibujo siguen las prospecciones", saved.Count == before.Count && before.All(k => saved.ContainsKey(k.Key) && saved[k.Key] == k.Value), saved.Count + " puntos");
        }

        void ListAndDelete(Database db)
        {
            var table = GeotechCommands.RunList(new[] { "UG1", "UG2", "UG3" });
            var rows = table.Format(false).Select(r => string.Join("|", r)).ToList();
            Check("Listado como el de el programa de referencia", rows.Count == 7 && rows[0] == "1|1010.000|2010.000|119.000|2.000|7.000|0.750" && rows[6] == "7|1075.000|2060.000|123.200|4.000|12.000|0.750", string.Join(" / ", rows));
            Check("Orden de columnas elegido", string.Join(",", GeotechCommands.RunList(new[] { "UG2", "UG1" }).Columns.Select(c => c.Header)) == "Nombre,X,Y,Z,UG2,UG1");
            int count = GeotechCommands.CountLayer("UG3"), removed = GeotechCommands.RunDelete("UG3");
            Check("Borrar una capa: solo esa, sin tocar los puntos", count == 7 && removed == 7 && Points(db).Count == 7 && Data(db)["1"] == "UG1=2.000;UG2=7.000" && string.Join(",", GeotechService.Layers(db)) == "UG1,UG2", Data(db)["1"]);
        }

        /// <summary>Mayor diferencia entre dos mallas y nodos con dato en una sola.</summary>
        static double Diff(string a, string b, out int holes, Func<double, double, bool> where = null)
        {
            var x = GridDem.Load(a); var y = GridDem.Load(b);
            holes = x.Cols == y.Cols && x.Rows == y.Rows && Math.Abs(x.X0 - y.X0) < 1e-9 && Math.Abs(x.Y0 - y.Y0) < 1e-9 ? 0 : -1;
            if (holes < 0) return double.NaN;
            double max = 0;
            for (int r = 0; r < x.Rows; r++)
                for (int c = 0; c < x.Cols; c++)
                {
                    if (where != null && !where(x.CellX(c), x.CellY(r))) continue;
                    float p = x.Get(c, r), q = y.Get(c, r);
                    if (float.IsNaN(p) != float.IsNaN(q)) holes++;
                    else if (!float.IsNaN(p)) max = Math.Max(max, Math.Abs((double)p - q));
                }
            return max;
        }

        void Surfaces(Database db, string tmp, string src)
        {
            string terrain = Path.Combine(tmp, "terreno.SUP");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, "GEO-CONTORNO", 4);
                CadUtil.EnsureLayer(tr, db, "GEO-ISLA", 1);
                var ms = CadUtil.ModelSpace(tr, db);
                CadUtil.AddPolyline(tr, ms, "GEO-CONTORNO", new[] { new Point2d(1005, 2005), new Point2d(1095, 2005), new Point2d(1095, 2080), new Point2d(1005, 2080) }, true);
                CadUtil.AddPolyline(tr, ms, "GEO-ISLA", new[] { new Point2d(1040, 2040), new Point2d(1060, 2040), new Point2d(1060, 2060), new Point2d(1040, 2060) }, true);
                CadUtil.AddLine(tr, ms, "GEO-CONTORNO", new Point3d(990, 1990, 0), new Point3d(995, 1995, 0));
                tr.Commit();
            }
            var cases = new[]
            {
                Tuple.Create("terreno-UG1", new GeotechSurfaceCadOptions { CellSize = 1 }),
                Tuple.Create("ug1_min3", new GeotechSurfaceCadOptions { CellSize = 5, MinDepth = 3 }),
                Tuple.Create("ug1_contorno", new GeotechSurfaceCadOptions { CellSize = 5, MinDepth = 3, UseContour = true, ContourLayer = "GEO-CONTORNO" }),
                Tuple.Create("ug1_celda7", new GeotechSurfaceCadOptions { CellSize = 7 })
            };
            foreach (var c in cases)
            {
                var o = c.Item2;
                o.Layer = "UG1"; o.ReferenceFile = terrain;
                string path = Path.Combine(tmp, "imterra_" + c.Item1 + ".MDE");
                GeotechSurfaceResult r;
                string msg = GeotechCommands.RunSurface(o, null, path, false, out r);
                Line(msg);
                int holes;
                double d = Diff(path, Path.Combine(src, c.Item1 + ".MDE"), out holes);
                Check("Malla " + c.Item1 + " como la de el programa de referencia (≤ 1 mm)", holes == 0 && d <= 0.001, r.Nodes + " nodos, diferencia máxima " + d.ToString("0.000000", Inv) + " m, " + holes + " distintos");
            }
            var isle = new GeotechSurfaceCadOptions { Layer = "UG1", CellSize = 5, UseIslands = true, IslandLayer = "GEO-ISLA" };
            // sin fichero ni nombre: la superficie actual como referencia; además, al conjunto y como actual
            using (var tr = db.TransactionManager.StartTransaction()) { SurfaceManager.Set(tr, db, SurfaceIO.Load(terrain)); tr.Commit(); }
            isle.AddToSet = true; isle.MakeCurrent = true;
            string islePath = Path.Combine(tmp, "imterra_isla.MDE");
            GeotechSurfaceResult ri;
            Line(GeotechCommands.RunSurface(isle, null, islePath, false, out ri));
            int gaps;
            double inner = Diff(islePath, Path.Combine(src, "ug1_isla0.MDE"), out gaps, (x, y) => x >= 1040 && x <= 1060 && y >= 2040 && y <= 2060);
            Check("Con isla, dentro de ella como el programa de referencia", gaps == 0 && inner <= 0.001 && ri.IslandPoints == 16, "diferencia " + inner.ToString("0.000000", Inv) + " m, " + ri.IslandPoints + " puntos en el contorno de la isla");
            var set = SurfaceSetService.Load(db, new List<string>());
            var current = SurfaceManager.Get(db);
            Check("Al conjunto y superficie actual", set.Find("imterra_isla") != null && current is GridDem && string.Equals(current.SourcePath, islePath, StringComparison.OrdinalIgnoreCase), current == null ? "sin actual" : current.SourcePath);
            var window = new GeotechSurfaceCadOptions { Layer = "UG1", ReferenceFile = terrain, CellSize = 5, UseWindow = true };
            GeotechSurfaceResult rw;
            GeotechCommands.RunSurface(window, new Bounds2 { MinX = 1005, MinY = 2005, MaxX = 1095, MaxY = 2080 }, Path.Combine(tmp, "imterra_ventana.MDE"), false, out rw);
            Check("Ventana de actuación: los mismos nodos que ese contorno", rw.Nodes == 304, rw.Nodes + " nodos");
            int files = Directory.GetFiles(tmp, "*.MDE").Length;
            var plain = new GeotechSurfaceCadOptions { Layer = "UG1", ReferenceFile = terrain, CellSize = 5 };
            string again = ErrorOf(() => { GeotechSurfaceResult x; GeotechCommands.RunSurface(plain, null, islePath, false, out x); });
            Check("No sobrescribe sin permiso", again.Contains("ya existe"), again);
            string nolayer = ErrorOf(() => { GeotechSurfaceResult x; GeotechCommands.RunSurface(new GeotechSurfaceCadOptions { Layer = "UG9", ReferenceFile = terrain }, null, Path.Combine(tmp, "no.MDE"), false, out x); });
            string nolines = ErrorOf(() => { GeotechSurfaceResult x; GeotechCommands.RunSurface(new GeotechSurfaceCadOptions { Layer = "UG1", ReferenceFile = terrain, UseIslands = true, IslandLayer = "0" }, null, Path.Combine(tmp, "no.MDE"), false, out x); });
            Check("Capa sin prospecciones y capa sin polilíneas: avisan y no crean nada", nolayer.Contains("UG9") && nolines.Contains("no tiene polilíneas cerradas") && Directory.GetFiles(tmp, "*.MDE").Length == files, nolayer + " | " + nolines);
        }

        void Interface(string outDir)
        {
            foreach (var set in new[]
            {
                Tuple.Create("previa_prospeccion", (object)new BoreholeCreateOptions { Mode = ModoProfundidad.Codigo, CodePosition = 2 }),
                Tuple.Create("previa_geotecnia", (object)new GeotechSurfaceCadOptions { Layer = "UG1", UseContour = true, UseIslands = true, MinDepth = 1 }),
                Tuple.Create("previa_geotecnia_ventana", (object)new GeotechSurfaceCadOptions { UseWindow = true })
            })
            {
                var draw = Previews.For(set.Item2.GetType());
                // el tamaño que tiene la vista previa en el cuadro: así se ve si algún texto se corta
                using (var bmp = new Bitmap(314, 455))
                {
                    using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), set.Item2);
                    bmp.Save(Path.Combine(outDir, set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                Check("Vista previa " + set.Item1, true);
            }
            // los cuadros de verdad, dibujados fuera de la pantalla: así se ve si algo se corta
            foreach (var set in new[]
            {
                Tuple.Create("dlg_prospeccion", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Crear prospecciones", new BoreholeCreateOptions { Layer = "UG3" }, "Guarda en cada punto la profundidad a la que aparece una capa de geotecnia."))),
                Tuple.Create("dlg_geotecnia", (Func<System.Windows.Forms.Form>)(() => new OptionsForm("Crear superficie geotécnica", new GeotechSurfaceCadOptions { Layer = "UG1" }, "La superficie del techo de una capa."))),
                Tuple.Create("dlg_capas", (Func<System.Windows.Forms.Form>)(() => new LayerPickForm("Listar prospecciones", new[] { "UG1", "UG2", "UG3" })))
            })
            {
                using (var f = set.Item2())
                {
                    f.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                    f.Location = new System.Drawing.Point(-4000, -4000);
                    f.ShowInTaskbar = false;
                    f.Show();
                    System.Windows.Forms.Application.DoEvents();
                    using (var bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(Path.Combine(outDir, set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Check("Cuadro " + set.Item1, true, f.Width + " × " + f.Height);
                    f.Close();
                }
            }
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            Check("Las cuatro órdenes en ITAYUDA y en la cinta", new[] { "ITPROSPCREAR", "ITPROSPLISTAR", "ITPROSPBORRAR", "ITSUPGEOTEC" }.All(c => help.Contains(c) && ribbon.Contains(c)));
        }
    }
}
