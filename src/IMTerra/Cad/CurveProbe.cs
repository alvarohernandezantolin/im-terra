using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.CurveProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba sin diálogos de la edición de curvas (spec 022b): dibuja polilíneas de prueba en capas propias, ejecuta cada operación con las rutinas de los comandos,
    /// comprueba el resultado leyendo el dibujo, borra lo creado y escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>curvas_probe.txt</c>).
    /// </summary>
    public class CurveProbe
    {
        const string Layer = "PRB-CV", Normal = "PRB-NORMALES", Major = "PRB-DIRECTORAS";

        static ObjectId Add(Database db, bool closed, double z, params double[] xy)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, Layer, 3);
                var l = new CurveLine { Closed = closed, Layer = Layer };
                for (int i = 0; i + 1 < xy.Length; i += 2) l.Pts.Add(new XYZ(xy[i], xy[i + 1], z));
                var id = CurveService.Create(tr, CadUtil.ModelSpace(tr, db, OpenMode.ForWrite), l, null);
                tr.Commit();
                return id;
            }
        }

        static List<CurveLine> Lines(Database db, params string[] layers)
        {
            var res = new List<CurveLine>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = new List<ObjectId>();
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null || id.IsErased || !(e is Polyline || e is Polyline3d) || !layers.Contains(e.Layer)) continue;
                    ids.Add(id);
                }
                foreach (var c in CurveService.Read(tr, ids, out int sk)) res.Add(c.Line);
                tr.Commit();
            }
            return res;
        }

        static ObjectId[] AllIds(Database db, string layer)
        {
            var ids = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && (e is Polyline || e is Polyline3d) && e.Layer == layer) ids.Add(id);
                }
                tr.Commit();
            }
            return ids.ToArray();
        }

        static void Clear(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var l in new[] { Layer, Normal, Major }) CadUtil.EraseOnLayer(tr, db, l);
                CadUtil.EraseOnLayer(tr, db, "CV-ERRORES");
                tr.Commit();
            }
        }

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (detail.Length > 0 ? " — " + detail : ""));
            if (!ok) bad++;
        }

        [CommandMethod("ITCP", "ITPRUEBACURVAS", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Clear(db);
                // generalizar: una curva con ruido
                var xy = new List<double>(); var rnd = new Random(3);
                for (int i = 0; i <= 20; i++) { xy.Add(i * 5); xy.Add(10 * Math.Sin(i / 4.0) + 0.1 * (rnd.NextDouble() - 0.5)); }
                var g = Add(db, false, 100, xy.ToArray());
                string m = CurveCommands.RunGeneralize(db, new[] { g }, new CurveGeneralizeOptions { Tolerance = 0.5 });
                var l = Lines(db, Layer); Check(sb, ref bad, "Generalizar", l.Count == 1 && l[0].Count < 21 && l[0].Count >= 3, m);
                Clear(db);
                // suavizar
                var s = Add(db, false, 100, 0, 0, 5, 5, 10, 0);
                m = CurveCommands.RunSmooth(db, new[] { s }, new CurveSmoothOptions { Factor = 3 });
                l = Lines(db, Layer); Check(sb, ref bad, "Suavizar (3 vértices, factor 3 = 7)", l.Count == 1 && l[0].Count == 7 && Math.Abs(l[0].Pts[3].Y - 5) < 1e-9, m + " " + (l.Count > 0 ? l[0].Count + " vértices" : ""));
                Clear(db);
                // discretizar
                var d = Add(db, false, 100, 0, 0, 10, 0);
                m = CurveCommands.RunDiscretize(db, new[] { d }, new CurveDiscretizeOptions { Interval = 2 });
                l = Lines(db, Layer); Check(sb, ref bad, "Discretizar (10 m cada 2 m = 6 vértices)", l.Count == 1 && l[0].Count == 6, m);
                Clear(db);
                // filtrar (túnel: quitar)
                var f = Add(db, false, 100, 0, 0, 1, 0.01, 2, 0, 10, 0);
                m = CurveCommands.RunFilter(db, new[] { f }, new CurveFilterOptions { Method = MetodoFiltrarCurvas.Tunel, AddDistance = 0, RemoveDistance = 1.5, AngleDegrees = 5 });
                l = Lines(db, Layer); Check(sb, ref bad, "Filtrar Túnel (quita un vértice)", l.Count == 1 && l[0].Count == 3, m);
                Clear(db);
                // unir
                var a = Add(db, false, 100, 0, 0, 5, 0); var b = Add(db, false, 100, 5, 0.005, 10, 0); var c = Add(db, false, 100, 15, 0, 10, 0.004);
                m = CurveCommands.RunJoin(db, new[] { a, b, c }, new CurveJoinSettings { Tolerance = 0.01 });
                l = Lines(db, Layer); Check(sb, ref bad, "Unir (3 tramos en 1)", l.Count == 1 && l[0].Count == 6, m);
                Clear(db);
                // unir con cotas distintas: marca
                a = Add(db, false, 100, 0, 0, 5, 0); b = Add(db, false, 105, 5, 0, 10, 0);
                m = CurveCommands.RunJoin(db, new[] { a, b }, new CurveJoinSettings { Tolerance = 0.01 });
                l = Lines(db, Layer); Check(sb, ref bad, "Unir con cotas distintas (no une y marca)", l.Count == 2 && m.Contains("CV-ERRORES"), m);
                Clear(db);
                // partir
                a = Add(db, false, 100, 0, 0, 10, 0); b = Add(db, false, 100, 5, -1, 5, 1);
                m = CurveCommands.RunSplit(db, new[] { a, b }, b, new CurveSplitOptions());
                l = Lines(db, Layer); Check(sb, ref bad, "Partir (1 cruce = 2 tramos + referencia)", l.Count == 3, m);
                Clear(db);
                // recortar: borrar el exterior
                a = Add(db, false, 100, -5, 5, 15, 5); var sq = new List<IList<XYZ>> { new List<XYZ> { new XYZ(0, 0, 0), new XYZ(10, 0, 0), new XYZ(10, 10, 0), new XYZ(0, 10, 0) } };
                m = CurveCommands.RunClip(db, new[] { a }, sq, new CurveClipOptions { Zone = ZonaRecorte.Exterior });
                l = Lines(db, Layer); Check(sb, ref bad, "Recortar (queda el interior de 10 m)", l.Count == 1 && Math.Abs(l[0].Length2D() - 10) < 1e-9, m);
                Clear(db);
                // separar
                a = Add(db, false, 100, 0, 0, 10, 0); b = Add(db, false, 102, 0, 5, 10, 5);
                m = CurveCommands.RunSeparate(db, new[] { a, b }, new CurveSeparateOptions { Multiple = 5, NormalLayer = Normal, MajorLayer = Major });
                Check(sb, ref bad, "Separar (100 directora, 102 normal)", AllIds(db, Major).Length == 1 && AllIds(db, Normal).Length == 1, m);
                Clear(db);
                // cota: completa e interpolada
                a = Add(db, false, 100, 0, 0, 5, 0, 10, 0);
                m = CurveCommands.RunElevation(db, new[] { a }, new CurveElevationOptions { Mode = ModoCotaCurva.Completa, Z = 50 }, new Point3d[0]);
                l = Lines(db, Layer); Check(sb, ref bad, "Cota completa = 50", l.Count == 1 && l[0].Pts.All(p => Math.Abs(p.Z - 50) < 1e-9), m);
                m = CurveCommands.RunElevation(db, AllIds(db, Layer), new CurveElevationOptions { Mode = ModoCotaCurva.Vertice, Z = 60 }, new[] { new Point3d(5.2, 0.1, 0) });
                l = Lines(db, Layer); Check(sb, ref bad, "Cota de un vértice = 60 (polilínea 3D)", l.Count == 1 && Math.Abs(l[0].Pts[1].Z - 60) < 1e-9 && Math.Abs(l[0].Pts[0].Z - 50) < 1e-9, m);
                m = CurveCommands.RunElevation(db, AllIds(db, Layer), new CurveElevationOptions { Mode = ModoCotaCurva.Interpolado }, new[] { new Point3d(5, 0, 0) });
                l = Lines(db, Layer); Check(sb, ref bad, "Cota interpolada entre vecinos de 50 y 50 (el vértice pasa de 60 a 50)", l.Count == 1 && Math.Abs(l[0].Pts[1].Z - 50) < 1e-9, m);
                bool err = false; try { CurveCommands.RunElevation(db, AllIds(db, Layer), new CurveElevationOptions { Mode = ModoCotaCurva.Vertice, Z = 1 }, new[] { new Point3d(500, 500, 0) }); } catch (ArgumentException e) { err = e.Message == "Vértice no encontrado"; }
                Check(sb, ref bad, "Error «Vértice no encontrado»", err, "");
                Clear(db);
                // elevar a las curvas
                a = Add(db, false, 0, 0, 0, 20, 0); var c1 = Add(db, false, 105, 5, -3, 5, 3); var c2 = Add(db, false, 115, 15, -3, 15, 3);
                m = CurveCommands.RunElevate(db, new[] { a }, new[] { c1, c2 }, new CurveElevateOptions());
                l = Lines(db, Layer); var el = l.FirstOrDefault(x => x.Count == 4);
                Check(sb, ref bad, "Elevar a las curvas (4 vértices, cotas 105-115)", el != null && Math.Abs(el.Pts[1].Z - 105) < 1e-9 && Math.Abs(el.Pts[2].Z - 115) < 1e-9, m);
                Clear(db);
                // interpolar
                a = Add(db, false, 100, 0, 0, 10, 0); b = Add(db, false, 110, 0, 10, 10, 10);
                m = CurveCommands.RunInterpolate(db, a, b, new CurveInterpolateOptions { Count = 4 });
                l = Lines(db, Layer); Check(sb, ref bad, "Interpolar (2 + 4 curvas)", l.Count == 6, m);
                Clear(db);
                // arco: se discretiza y se generaliza
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CadUtil.EnsureLayer(tr, db, Layer, 3);
                    var pl = new Polyline(); pl.AddVertexAt(0, new Point2d(0, 0), 1, 0, 0); pl.AddVertexAt(1, new Point2d(20, 0), 0, 0, 0); pl.Layer = Layer;
                    CadUtil.Add(tr, CadUtil.ModelSpace(tr, db, OpenMode.ForWrite), pl); tr.Commit();
                }
                m = CurveCommands.RunSmooth(db, AllIds(db, Layer), new CurveSmoothOptions { Factor = 1 });
                l = Lines(db, Layer); Check(sb, ref bad, "Arco con bulge: se lee discretizado", l.Count == 1 && l[0].Count > 4, m + " " + (l.Count > 0 ? l[0].Count + " vértices" : ""));
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Clear(db); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "curvas_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
