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

[assembly: CommandClass(typeof(IMTerra.Cad.SurfaceToolsProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 046 (<c>ITPRUEBASUP046</c>): con los datos de <c>ITCP_PRUEBAS25\superficies_046</c> ejerce las rutinas de las
    /// cinco órdenes sin cuadros ni clics. Borra el dibujo abierto: se lanza en uno de pruebas. El informe va a <c>ITCP_PRUEBA_SALIDA</c>
    /// (<c>sup046_probe.txt</c>), con la superficie creada desde una malla para abrirla en el programa de referencia y las vistas previas.
    /// </summary>
    public class SurfaceToolsProbe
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

        static List<T> Read<T>(Database db, Func<Transaction, Entity, T> select)
        {
            var res = new List<T>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null) res.Add(select(tr, e));
                }
                tr.Commit();
            }
            return res;
        }

        static Tin Load(Database db, string path)
        {
            var tin = (Tin)SurfaceIO.Load(path);
            using (var tr = db.TransactionManager.StartTransaction()) { SurfaceManager.Set(tr, db, tin); tr.Commit(); }
            return tin;
        }

        [CommandMethod("ITCP", "ITPRUEBASUP046", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "superficies_046");
            _sb = new StringBuilder();
            _bad = 0;
            var db = CadUtil.Doc.Database;
            var previous = db.Clayer;
            _report = null;
            try
            {
                Directory.CreateDirectory(outDir);
                _report = Path.Combine(outDir, "sup046_probe.txt");
                File.WriteAllText(_report, "", new UTF8Encoding(false));
                string[] need = { "m2_sindato.MDE", "hoyo.SUP", "valle.SUP", "huecos.SUP" };
                if (src == null || need.Any(f => !File.Exists(Path.Combine(src, f)))) { Line("OMITIDO Faltan los ficheros de ITCP_PRUEBAS25\\superficies_046."); return; }
                string tmp = Path.Combine(outDir, "trabajo");
                Directory.CreateDirectory(tmp);
                foreach (string f in need) File.Copy(Path.Combine(src, f), Path.Combine(tmp, f), true);
                EraseAll(db);

                Line("-- a partir de malla"); FromGrid(db, tmp, outDir);
                Line("-- representar como"); DrawAs(db, tmp);
                Line("-- borrar superficie"); Remove(db, tmp);
                Line("-- caida de gota"); Drops(db, tmp);
                Line("-- rellenar huecos"); Holes(db, tmp);
                Line("-- vistas previas"); Previews046(outDir, tmp);
            }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción: " + ex); }
            finally
            {
                try { db.Clayer = previous; } catch (System.Exception) { }
                Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
                CadUtil.Msg(_sb.ToString());
            }
        }

        void FromGrid(Database db, string tmp, string outDir)
        {
            var grid = GridDem.Load(Path.Combine(tmp, "m2_sindato.MDE"));
            var o = new GridSurfaceOptions();
            var mesh = GridTriangulation.Create(grid, SurfaceToolsCommands.Options(grid, o, null));
            string target = Path.Combine(outDir, "desde_malla_m2.SUP");
            string msg = SurfaceToolsCommands.RunFromGrid(db, mesh, target, true, "m2");
            var current = SurfaceManager.Get(db) as Tin;
            Check("A partir de malla: 22 triángulos guardados y superficie actual", File.Exists(target) && current != null && current.TriangleCount == 22 && current.SourcePath == target, msg);
            var again = (Tin)SurfaceIO.Load(target);
            var editable = SurfaceMeshCache.Get(again);
            Check("El .SUP con dos zonas unidas por un vértice se recarga como editable", editable.TriangleCount == 22 && editable.PinchCount == 1, "pinzas " + editable.PinchCount);
            Check("Factores de dimensión", new GridSurfaceOptions { Factor = FactorCelda.Entre2 }.EffectiveCell(5) == 2.5 && new GridSurfaceOptions { Factor = FactorCelda.Por2 }.EffectiveCell(5) == 10 &&
                new GridSurfaceOptions { Factor = FactorCelda.Entre64 }.EffectiveCell(64) == 1 && new GridSurfaceOptions { Factor = FactorCelda.Por64 }.EffectiveCell(1) == 64 &&
                new GridSurfaceOptions { Factor = FactorCelda.Por2, CellSize = 3 }.EffectiveCell(5) == 3 && new GridSurfaceOptions().EffectiveCell(5) == 0);
        }

        void DrawAs(Database db, string tmp)
        {
            var tin = Load(db, Path.Combine(tmp, "hoyo.SUP"));
            var mesh = SurfaceMeshCache.Get(tin);
            foreach (EntidadSuperficie kind in Enum.GetValues(typeof(EntidadSuperficie)))
            {
                EraseAll(db);
                var res = SurfaceToolsCommands.RunDrawAs(db, mesh, tin, new SurfaceAsOptions { Entity = kind });
                var found = Read(db, (tr, e) =>
                {
                    bool marked = CadUtil.XKind(e) == SurfaceMarks.Kind;
                    string detail = "";
                    var face = e as Face; var solid = e as Solid; var poly = e as Polyline3d; var pfm = e as PolyFaceMesh;
                    if (face != null) detail = "color " + face.Color.ColorIndex;
                    if (solid != null) detail = "color " + solid.Color.ColorIndex + " z " + Enumerable.Range(0, 3).Max(i => Math.Abs(solid.GetPointAt((short)i).Z)).ToString("0.###", Inv);
                    if (poly != null) detail = "cerrada " + poly.Closed;
                    if (pfm != null)
                    {
                        int vertices = 0, faces = 0;
                        foreach (object item in pfm)
                        {
                            var part = item is ObjectId ? tr.GetObject((ObjectId)item, OpenMode.ForRead) : item as DBObject;
                            if (part is FaceRecord) faces++; else if (part is PolyFaceMeshVertex) vertices++;
                        }
                        detail = vertices + " vértices " + faces + " caras";
                    }
                    return e.GetType().Name + " | " + e.Layer + " | " + detail + (marked ? " | marcada" : " | SIN MARCA");
                });
                var groups = found.GroupBy(x => x).Select(g => g.Count() + " × " + g.Key).ToList();
                string expected = kind == EntidadSuperficie.Caras3D ? "72 × Face | SUP-hoyo-3D | color 3 | marcada"
                    : kind == EntidadSuperficie.Solidos2D ? "72 × Solid | SUP-hoyo-3D | color 3 z 0 | marcada"
                    : kind == EntidadSuperficie.Polilineas ? "72 × Polyline3d | SUP-hoyo-3D | cerrada True | marcada"
                    : "1 × PolyFaceMesh | SUP-hoyo-3D | 49 vértices 72 caras | marcada";
                Check("Representar como " + kind + " igual que el programa de referencia", groups.Count == 1 && groups[0] == expected, string.Join(" ; ", groups));
                if (kind == EntidadSuperficie.Policara) Check("Mensaje de la policara", res.Vertices == 49 && res.Triangles == 72, res.Vertices + " / " + res.Triangles);
            }
            // limpiar capa no duplica; aislar deja solo esa capa encendida
            SurfaceToolsCommands.RunDrawAs(db, mesh, tin, new SurfaceAsOptions { Isolate = true });
            int on = 0; var names = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in lt)
                {
                    var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!l.IsOff) { on++; names.Add(l.Name); }
                }
                foreach (ObjectId id in lt) { var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForWrite); l.IsOff = false; }
                tr.Commit();
            }
            Check("Limpiar capa y aislar capa", Read(db, (tr, e) => e).Count == 72 && on == 1 && names[0] == "SUP-hoyo-3D", Read(db, (tr, e) => e).Count + " entidades; encendidas: " + string.Join(",", names));
        }

        void Remove(Database db, string tmp)
        {
            EraseAll(db);
            string path = Path.Combine(tmp, "hoyo.SUP");
            var before = File.ReadAllBytes(path);
            var tin = Load(db, path);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                SurfaceService.Draw(tr, db, tin, new SurfaceDrawOptions { Mode = DibujoSuperficie.Triangulos, Layer = "ITCP-SUPERFICIE" });
                tr.Commit();
            }
            SurfaceToolsCommands.RunDrawAs(db, SurfaceMeshCache.Get(tin), tin, new SurfaceAsOptions { Entity = EntidadSuperficie.Polilineas });
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                CadUtil.AddLine(tr, ms, "ITCP-SUPERFICIE", new Point3d(990, 1990, 0), new Point3d(995, 1995, 0));
                CadUtil.AddLine(tr, ms, "SUP-hoyo-3D", new Point3d(990, 1992, 0), new Point3d(995, 1997, 0));
                tr.Commit();
            }
            string msg = SurfaceToolsCommands.RunRemove(db, tin);
            var left = Read(db, (tr, e) => e.GetType().Name + " " + e.Layer);
            Check("Borrar: quita las 144 entidades dibujadas y deja las dos líneas ajenas de sus capas", left.Count == 2 && left.All(x => x.StartsWith("Line ")) && msg.Contains("144"), string.Join(", ", left) + " · " + msg);
            Check("Borrar: sin superficie actual ni ruta guardada", SurfaceManager.Get(db) == null && string.IsNullOrEmpty(SurfaceManager.GetStoredPath(db)));
            Check("Borrar: el fichero .SUP no cambia", File.ReadAllBytes(path).SequenceEqual(before));
        }

        void Drops(Database db, string tmp)
        {
            EraseAll(db);
            var tin = Load(db, Path.Combine(tmp, "valle.SUP"));
            var mesh = SurfaceMeshCache.Get(tin);
            var o = new DropOptions();
            string msg = SurfaceToolsCommands.RunDrop(db, mesh, 1062.5, 2064, o);
            var drawn = Read(db, (tr, e) =>
            {
                var poly = e as Polyline3d; var circle = e as Circle;
                if (poly != null)
                {
                    int n = 0;
                    foreach (object item in poly) n++;
                    return "Polyline3d " + e.Layer + " " + n;
                }
                if (circle != null) return "Circle " + e.Layer + " r " + circle.Radius.ToString("0.###", Inv) + " z " + circle.Center.Z.ToString("0.00", Inv);
                return e.GetType().Name;
            });
            Check("Gota: polilínea 3D de 14 vértices y círculo de radio 1 en el inicio, como el programa de referencia", drawn.Count == 2 && drawn.Contains("Polyline3d CAIDA_GOTA 14") && drawn.Contains("Circle CAIDA_GOTA r 1 z 113.97"), string.Join(", ", drawn));
            Check("Gota: distancias 88,023 y 86,638 m", msg.Contains("88.023") && msg.Contains("86.638"), msg.Replace("\n", " "));
            int members = 0; short color = -1;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var groups = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                if (groups.Contains("CAIDA_GOTA0")) members = ((Group)tr.GetObject(groups.GetAt("CAIDA_GOTA0"), OpenMode.ForRead)).GetAllEntityIds().Length;
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                color = ((LayerTableRecord)tr.GetObject(lt["CAIDA_GOTA"], OpenMode.ForRead)).Color.ColorIndex;
                tr.Commit();
            }
            Check("Gota: capa en color 4 y grupo CAIDA_GOTA0 con las dos entidades", members == 2 && color == 4, "grupo " + members + ", color " + color);
            SurfaceToolsCommands.RunDrop(db, mesh, 1047, 2025, new DropOptions { Polyline3D = false, Circle = false });
            Check("Gota: segunda sin círculo y en polilínea plana", Read(db, (tr, e) => e.GetType().Name).Count(x => x == "Polyline") == 1);
            Check("Gota fuera de la superficie", SurfaceToolsCommands.RunDrop(db, mesh, 1200, 2200, o) == "El punto no tiene cota en la superficie.");
            var pit = Load(db, Path.Combine(tmp, "hoyo.SUP"));
            Check("Gota en el fondo del hoyo", SurfaceToolsCommands.RunDrop(db, SurfaceMeshCache.Get(pit), 1030, 2030, o) == "La superficie es plana en el punto seleccionado.");
        }

        void Holes(Database db, string tmp)
        {
            EraseAll(db);
            var tin = Load(db, Path.Combine(tmp, "huecos.SUP"));
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, "ROT-ISLAS", 6);
                CadUtil.AddPolyline(tr, CadUtil.ModelSpace(tr, db), "ROT-ISLAS", new[] { new Point2d(1010, 2010), new Point2d(1030, 2010), new Point2d(1030, 2030), new Point2d(1010, 2030) }, true);
                tr.Commit();
            }
            var session = SurfaceToolsCommands.OpenHoles(db, tin);
            Check("Huecos: 2, uno reconocido como isla por su polilínea en ROT-ISLAS", session.Holes.Count == 2 && session.Holes.Count(h => h.IsIsland) == 1, session.Summary());
            string all = session.Fill(session.Holes.Where(h => !h.IsIsland).ToList());
            Check("«Todos» respeta la isla", session.Mesh.TriangleCount == 62 && session.Holes.Count == 1 && session.Holes[0].IsIsland, all + " " + session.Mesh.TriangleCount);
            string one = session.Fill(new[] { HoleFiller.Nearest(session.Mesh, session.Holes, 1020, 2020) });
            string closed = SurfaceToolsCommands.CloseHoles(db, session);
            var current = SurfaceManager.Get(db) as Tin;
            Check("Rellenar la isla señalada: 68 triángulos en la superficie actual", session.Holes.Count == 0 && current != null && current.TriangleCount == 68, one + " " + closed);
            string saved = Path.Combine(tmp, "huecos_imterra.SUP");
            SupWriter.Write(saved, SurfaceMeshCache.Get(current), new SupWriteOptions { Name = "huecos_imterra", Overwrite = true });
            Check("La superficie rellena se guarda", SupFile.ReadMesh(saved).Mesh.TriangleCount == 68);
        }

        void Previews046(string outDir, string tmp)
        {
            var grid = GridDem.Load(Path.Combine(tmp, "m2_sindato.MDE"));
            GridSurfaceContext.Current = new GridSurfaceContext { Grid = grid };
            try
            {
                var lines = GridSurfaceContext.Current.Lines(new GridSurfaceOptions { Method = TriangulosPorCelda.Cuatro });
                Check("El cuadro dice las celdas y triángulos reales", lines.Length == 3 && lines[0].Contains("celdas completas: 11") && lines[2].Contains("44"), string.Join(" · ", lines));
                foreach (var set in new[]
                {
                    Tuple.Create("previa_demalla", (object)new GridSurfaceOptions()),
                    Tuple.Create("previa_como", (object)new SurfaceAsOptions { Entity = EntidadSuperficie.Policara }),
                    Tuple.Create("previa_gota", (object)new DropOptions())
                })
                {
                    var draw = Previews.For(set.Item2.GetType());
                    using (var bmp = new Bitmap(520, 420))
                    {
                        using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 520, 420), set.Item2);
                        bmp.Save(Path.Combine(outDir, set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Check("Vista previa " + set.Item1, true);
                }
            }
            finally { GridSurfaceContext.Current = null; }
        }
    }
}
