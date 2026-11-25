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

[assembly: CommandClass(typeof(IMTerra.Cad.TransformProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba sin diálogos de las transformaciones (spec 024): dibuja entidades de cada clase en la capa <c>PRB-TR</c>, ejecuta cada operación con las rutinas de los
    /// comandos, comprueba el resultado leyendo el dibujo, borra lo creado y escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>transformaciones_probe.txt</c>).
    /// </summary>
    public class TransformProbe
    {
        const string Layer = "PRB-TR", Moved = "_SIN_CONVERTIR_PRB-TR";

        sealed class Ents { public ObjectId Line, Square, Bulge, Circle, Text, Poly3d, Point, Face; public ObjectId[] All; }

        static Ents Draw(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, Layer, 3);
                var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
                var e = new Ents();
                e.Line = CadUtil.Add(tr, ms, new Line(new Point3d(0, 0, 0), new Point3d(10, 0, 0)) { Layer = Layer });
                var sq = new Polyline(); sq.Elevation = 5;
                sq.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0); sq.AddVertexAt(1, new Point2d(10, 0), 0, 0, 0); sq.AddVertexAt(2, new Point2d(10, 10), 0, 0, 0); sq.AddVertexAt(3, new Point2d(0, 10), 0, 0, 0);
                sq.Closed = true; sq.Layer = Layer; e.Square = CadUtil.Add(tr, ms, sq);
                var bu = new Polyline(); bu.AddVertexAt(0, new Point2d(20, 0), 1, 0, 0); bu.AddVertexAt(1, new Point2d(30, 0), 0, 0, 0); bu.Layer = Layer; e.Bulge = CadUtil.Add(tr, ms, bu);
                e.Circle = CadUtil.Add(tr, ms, new Circle(new Point3d(5, 5, 0), Vector3d.ZAxis, 2) { Layer = Layer });
                var tx = new DBText { Position = new Point3d(1, 1, 0), Height = 1, TextString = "T", Layer = Layer };
                e.Text = CadUtil.Add(tr, ms, tx);
                var p3 = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(new[] { new Point3d(0, 0, 7), new Point3d(10, 0, 9) }), false) { Layer = Layer };
                e.Poly3d = CadUtil.Add(tr, ms, p3);
                e.Point = CadUtil.Add(tr, ms, new DBPoint(new Point3d(3, 4, 6)) { Layer = Layer });
                e.Face = CadUtil.Add(tr, ms, new Face(new Point3d(0, 0, 1), new Point3d(10, 0, 2), new Point3d(10, 10, 3), new Point3d(0, 10, 4), true, true, true, true) { Layer = Layer });
                e.All = new[] { e.Line, e.Square, e.Bulge, e.Circle, e.Text, e.Poly3d, e.Point, e.Face };
                tr.Commit();
                return e;
            }
        }

        static void Clear(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EraseOnLayer(tr, db, Layer);
                CadUtil.EraseOnLayer(tr, db, Moved);
                tr.Commit();
            }
        }

        static R Get<T, R>(Database db, ObjectId id, Func<T, R> read) where T : DBObject
        {
            using (var tr = db.TransactionManager.StartTransaction())
                return read((T)tr.GetObject(id, OpenMode.ForRead));
        }

        static string LayerOf(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartTransaction()) return ((Entity)tr.GetObject(id, OpenMode.ForRead)).Layer;
        }

        static bool Near(double a, double b, double tol = 1e-6) { return Math.Abs(a - b) <= tol; }
        static bool Near(Point3d p, double x, double y, double z, double tol = 1e-6) { return Near(p.X, x, tol) && Near(p.Y, y, tol) && Near(p.Z, z, tol); }

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (detail != null && detail.Length > 0 ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static LocalTransform Helmert(double tx, double ty, double s, double rot) { var t = new LocalTransform(TransformMethod.Helmert2D); t.P[0] = tx; t.P[1] = ty; t.P[2] = s; t.P[3] = rot; return t; }

        [CommandMethod("ITCP", "ITPRUEBATRANS", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_tr_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Clear(db);
                // ---- sistemas locales por ficheros, .NTR e informe
                string a = Path.Combine(tmp, "origen.txt"), b = Path.Combine(tmp, "destino.txt"), ntr = Path.Combine(tmp, "t.ntr"), rep = Path.Combine(tmp, "t.htm");
                var truth = Helmert(400100, 4200200, 1.0003, 0.5);
                var src = new[] { new XYZ(1000, 2000, 5), new XYZ(1500, 2100, 6), new XYZ(1200, 2600, 5.5), new XYZ(900, 2400, 4.5) };
                File.WriteAllLines(a, src.Select((p, i) => (i + 1) + " " + p.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " " + p.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " " + p.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
                File.WriteAllLines(b, src.Select((p, i) => { var q = truth.Apply(p); return (i + 1) + " " + q.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " " + q.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " " + q.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture); }));
                var msgs = new List<string>();
                var t = TransformCommands.RunDefine(new TransformDefineOptions { Method = MetodoTransformacion.Helmert2D, Source = OrigenTransformacion.Ficheros, SourceFile = a, TargetFile = b, SaveFile = ntr, ReportFile = rep }, null, msgs);
                Check(sb, ref bad, "Sistemas locales por ficheros (Helmert 2D)", Math.Abs(t.P[3] - 0.5) < 1e-9 && Math.Abs(t.P[2] - 1.0003) < 1e-9 && t.MseH < 1e-6 && File.Exists(ntr) && File.Exists(rep), string.Join(" | ", msgs.Take(3)));
                var back = NtrFile.Read(ntr);
                Check(sb, ref bad, ".NTR guardado y leído", back.Method == TransformMethod.Helmert2D && Math.Abs(back.P[0] - t.P[0]) < 1e-6 && back.Pairs.Count == 4, "");
                Check(sb, ref bad, "Informe HTML", File.ReadAllText(rep).Contains("<table>"), "");
                var byPar = TransformCommands.RunDefine(new TransformDefineOptions { Method = MetodoTransformacion.Helmert2D, Source = OrigenTransformacion.Parametros, Tx = 1, Ty = 2, Scale = 1.1, Rotation = "30" }, null, new List<string>());
                Check(sb, ref bad, "Sistemas locales por parámetros (giro «30»)", Math.Abs(byPar.P[3] - 30 * Math.PI / 180) < 1e-12 && Math.Abs(byPar.P[2] - 1.1) < 1e-12, "");
                bool err = false; try { TransformCommands.RunDefine(new TransformDefineOptions { Method = MetodoTransformacion.Helmert2D, Source = OrigenTransformacion.Parametros, Rotation = "abc" }, null, new List<string>()); } catch (FormatException) { err = true; }
                Check(sb, ref bad, "Error con un giro no válido", err, "");

                // ---- fichero
                string outFile = Path.Combine(tmp, "salida.txt");
                string fm = TransformCommands.RunFile(new TransformFileOptions { SourceFile = a, TargetFile = outFile, Decimals = 3 }, t);
                var first = File.ReadAllLines(outFile)[0].Split(' ');
                Check(sb, ref bad, "Transformar fichero", File.ReadAllLines(outFile).Length == 4 && Math.Abs(double.Parse(first[1], System.Globalization.CultureInfo.InvariantCulture) - truth.Apply(src[0]).X) < 1e-3, fm);

                // ---- dibujo con una semejanza (giro de 90° y traslación): todo se convierte
                var e = Draw(db);
                var rot = Helmert(100, 200, 1, Math.PI / 2);
                var r1 = TransformCommands.RunDrawing(db, rot, ElementosTransformar.Capas, Layer, null, true, "_SIN_CONVERTIR_");
                Check(sb, ref bad, "Semejanza (giro 90°): 8 entidades convertidas y ninguna sin convertir", r1.Converted == 8 && r1.Unconverted == 0, r1.Converted + " / " + r1.Unconverted);
                Check(sb, ref bad, "Línea (0,0)-(10,0) → (100,200)-(100,210)", Get<Line, Point3d[]>(db, e.Line, l => new[] { l.StartPoint, l.EndPoint }) is Point3d[] ps && Near(ps[0], 100, 200, 0) && Near(ps[1], 100, 210, 0), "");
                Check(sb, ref bad, "Círculo (5,5) → (95,205)", Get<Circle, Point3d>(db, e.Circle, c => c.Center) is Point3d cc && Near(cc, 95, 205, 0), "");
                Check(sb, ref bad, "Polilínea con arco: el bulge se conserva", Get<Polyline, double>(db, e.Bulge, p => p.GetBulgeAt(0)) is double bu && Near(bu, 1), "");
                Check(sb, ref bad, "Texto: giro de 90° y posición", Get<DBText, Point3d>(db, e.Text, x => new Point3d(x.Position.X, x.Position.Y, x.Rotation)) is Point3d tp && Near(tp.X, 99, 1e-6) && Near(tp.Y, 201, 1e-6) && Near(tp.Z, Math.PI / 2, 1e-6), "");
                Check(sb, ref bad, "Polilínea 3D: la cota no cambia", Get<Polyline3d, Point3d>(db, e.Poly3d, p => p.EndPoint) is Point3d pe && Near(pe.Z, 9), "");
                Clear(db);

                // ---- dibujo con un afín: vértices sí, círculo, texto y arco no
                e = Draw(db);
                var aff = new LocalTransform(TransformMethod.Affine2D); aff.P[0] = 1; aff.P[1] = 0.1; aff.P[2] = 100; aff.P[3] = 0; aff.P[4] = 1; aff.P[5] = 50;
                var r2 = TransformCommands.RunDrawing(db, aff, ElementosTransformar.Capas, Layer, null, true, "_SIN_CONVERTIR_");
                Check(sb, ref bad, "Afín: 5 convertidas (línea, cuadrado, polilínea 3D, punto, cara) y 3 sin convertir (círculo, texto, arco)", r2.Converted == 5 && r2.Unconverted == 3 && r2.MovedToLayer == 3, r2.Converted + " / " + r2.Unconverted + " / movidas " + r2.MovedToLayer);
                Check(sb, ref bad, "Afín: línea (0,0) → (100,50) y (10,0) → (110,50)", Get<Line, Point3d[]>(db, e.Line, l => new[] { l.StartPoint, l.EndPoint }) is Point3d[] q && Near(q[0], 100, 50, 0) && Near(q[1], 110, 50, 0), "");
                Check(sb, ref bad, "Afín: cuadrado a cota 5 (la cota no cambia)", Get<Polyline, Point3d>(db, e.Square, p => p.GetPoint3dAt(2)) is Point3d s2 && Near(s2, 111, 60, 5), "");
                Check(sb, ref bad, "Afín: punto (3,4,6) → (103.4,54,6)", Get<DBPoint, Point3d>(db, e.Point, p => p.Position) is Point3d pp && Near(pp, 103.4, 54, 6), "");
                Check(sb, ref bad, "Las no convertidas pasan a la capa con prefijo", LayerOf(db, e.Circle) == Moved && LayerOf(db, e.Text) == Moved && LayerOf(db, e.Bulge) == Moved && LayerOf(db, e.Line) == Layer, LayerOf(db, e.Circle));
                Clear(db);

                // ---- planas a proyectadas con el centroide, y la inversa
                e = Draw(db);
                var so = new ScaleConvertOptions { Factor = 0.9996, Origin = OrigenHomotecia.Coordenadas, OriginX = 0, OriginY = 0, Scope = ElementosTransformar.Capas, Layers = Layer };
                string m1 = TransformCommands.RunScale(db, so, true, null, null);
                Check(sb, ref bad, "Planas a proyectadas desde (0,0): (10,10,5) → (9.996,9.996,5)", Get<Polyline, Point3d>(db, e.Square, p => p.GetPoint3dAt(2)) is Point3d sc && Near(sc, 9.996, 9.996, 5, 1e-9), m1);
                string m2 = TransformCommands.RunScale(db, so, false, null, null);
                Check(sb, ref bad, "Proyectadas a planas: la inversa devuelve el cuadrado", Get<Polyline, Point3d>(db, e.Square, p => p.GetPoint3dAt(2)) is Point3d sd && Near(sd, 10, 10, 5, 1e-9), m2);
                var cen = new ScaleConvertOptions { Factor = 1.01, Origin = OrigenHomotecia.Centroide, Scope = ElementosTransformar.Capas, Layers = Layer };
                TransformCommands.RunScale(db, cen, true, null, null);
                Check(sb, ref bad, "Con el centroide como origen, la línea cambia de longitud (10 → 10.1)", Get<Line, Point3d[]>(db, e.Line, l => new[] { l.StartPoint, l.EndPoint }) is Point3d[] ln && Near(ln[0].DistanceTo(ln[1]), 10.1, 1e-9), "");
                bool noCenter = false; Clear(db);
                try { TransformCommands.RunScale(db, cen, true, null, null); } catch (InvalidOperationException) { noCenter = true; }
                Check(sb, ref bad, "Sin entidades: error «No hay entidades que convertir»", noCenter, "");

                // ---- puntos de IM-Terra
                var pd = AppSettings.Clone(AppSettings.Current.Points); pd.Layer = Layer;
                List<ObjectId> pids;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CadUtil.EnsureLayer(tr, db, Layer, 3);
                    pids = PointService.Insert(tr, db, new List<PointRecord> { new PointRecord { Name = "1", X = 100, Y = 200, Z = 10, Code = "ALB" }, new PointRecord { Name = "2", X = 150, Y = 250, Z = 12, Code = "" } }, pd);
                    tr.Commit();
                }
                List<EditPoint> pts;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { pts = PointEditService.ReadIds(tr, pids.ToArray()); tr.Commit(); }
                var tp1 = Helmert(1000, 2000, 1, 0);
                string pm = TransformCommands.RunPoints(db, pts, tp1, new TransformPointsOptions { KeepOriginals = false });
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { pts = PointEditService.ReadIds(tr, pids.ToArray()); tr.Commit(); }
                Check(sb, ref bad, "Transformar puntos en su sitio: (100,200) → (1100,2200) con la cota", pts.Count == 2 && pts.Any(p => p.Name == "1" && Near(p.X, 1100) && Near(p.Y, 2200) && Near(p.Z, 10)), pm);
                string pm2 = TransformCommands.RunPoints(db, pts, tp1, new TransformPointsOptions { KeepOriginals = true, Prefix = "T.", Code = "TR" });
                List<EditPoint> all;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { all = PointService.AllEditPoints(tr, db).Where(p => p.Layer == Layer || true).ToList(); tr.Commit(); }
                Check(sb, ref bad, "Transformar puntos con originales: aparecen T.1 y T.2 con el código TR", all.Any(p => p.Name == "T.1" && p.Code == "TR") && all.Any(p => p.Name == "T.2") && all.Any(p => p.Name == "1"), pm2);
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Clear(db); } catch { }
                try
                {
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                        {
                            var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                            if (br != null && !br.IsErased && br.Layer == Layer) { br.UpgradeOpen(); br.Erase(); }
                        }
                        tr.Commit();
                    }
                }
                catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "transformaciones_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
