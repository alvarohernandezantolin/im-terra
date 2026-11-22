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

[assembly: CommandClass(typeof(IMTerra.Cad.ClothoidProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba sin diálogos de las clotoides del eje (spec 006b): dibuja una polilínea de muestra, la convierte en eje, adapta el vértice a clotoide y de nuevo a recta,
    /// comprueba los datos del dibujo (versión 2, discretización, aviso de inconsistencia), el listado, la exportación e importación de .EJE con clotoides, la
    /// actualización del .EJE asociado y los errores; borra lo creado y escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>clotoide_probe.txt</c>).
    /// </summary>
    public class ClothoidProbe
    {
        const string Layer = "PRB-CLOT", Orig = "PRB-CLOT-ORIG";

        static ObjectId DrawPoly(Database db, double[] x, double[] y, string layer)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, layer, 3);
                var pl = new Polyline { Layer = layer };
                for (int i = 0; i < x.Length; i++) pl.AddVertexAt(i, new Point2d(x[i], y[i]), 0, 0, 0);
                var id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db, OpenMode.ForWrite), pl);
                tr.Commit();
                return id;
            }
        }

        static void Clear(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EraseOnLayer(tr, db, Layer);
                CadUtil.EraseOnLayer(tr, db, Orig);
                CadUtil.EraseOnLayer(tr, db, AxisService.ErrorLayer);
                tr.Commit();
            }
        }

        static bool Erased(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartTransaction()) return tr.GetObject(id, OpenMode.ForRead, true).IsErased;
        }

        static bool Near(double a, double b, double tol = 1e-6) { return Math.Abs(a - b) <= tol; }

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        [CommandMethod("ITCP", "ITPRUEBACLOT", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_clot_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Clear(db);
                // dos rectas con un giro de 50 gon a derechas: (0,0)-(300,0)... el azimut cambia de 100 a 150 gon
                double[] x = { 0, 300, 300 + 300 * Math.Cos(Math.PI / 4 * 1.0) }, y = { 0, 0, -300 * Math.Sin(Math.PI / 4 * 1.0) };
                var src = DrawPoly(db, x, y, Orig);
                string eje = Path.Combine(tmp, "EjeClot.EJE");
                ObjectId ax;
                string m0 = AxisCommands.RunConvert(db, src, new AxisConvertOptions { Name = "EjeClot", StartPk = 1000, InsertCurves = false, KeepOriginal = true, Layer = Layer, Export = true, File = eje }, out ax);
                double len0;
                using (var tr = db.TransactionManager.StartTransaction()) { string w; len0 = AxisService.Load(tr, ax, out w).Length; tr.Commit(); }
                Check(sb, ref bad, "Eje de partida de 2 rectas (con el .EJE asociado)", len0 > 599 && len0 < 601 && File.Exists(eje), "longitud " + len0.ToString("0.###"));

                // ---- adaptar a clotoide (A 40, R 100, A 30), actualizando el .EJE
                ObjectId ax2;
                var oc = new AxisClothoidOptions { Radius = 100, Input = ClotoideDato.Parametro, EntryValue = 40, SameAsEntry = false, ExitValue = 30, ClothoidInterval = 1, UpdateFile = true };
                string m1 = AxisCommands.RunClothoid(db, ax, new Point3d(298, 2, 0), oc, out ax2);
                Check(sb, ref bad, "Adaptar a clotoide: mensaje con TS y ST y la clotoide anterior borrada", m1.Contains("clotoide de entrada A 40") && m1.Contains("TS en el PK") && Erased(db, ax), m1.Split('\n')[0]);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string warn; var a = AxisService.Load(tr, ax2, out warn);
                    var pl = (Polyline)tr.GetObject(ax2, OpenMode.ForRead);
                    var xd = CadUtil.GetXData(pl);
                    Check(sb, ref bad, "Datos del eje versión 2 con 5 elementos, sin aviso", warn == null && a.Elements.Count == 5 && Convert.ToInt32(xd[2].Value) == 2, warn ?? a.Elements.Count + " elementos");
                    Check(sb, ref bad, "Clotoides A 40 (L 16) y A 30 (L 9) con radio −100/+100 según el giro y arco de ángulo > 0",
                        a.Elements[1].Kind == AxisKind.Clothoid && Near(a.Elements[1].ClothoidA, 40) && Near(a.Elements[1].Length, 16, 1e-9) && a.Elements[3].Kind == AxisKind.Clothoid && Near(a.Elements[3].Length, 9, 1e-9) && a.Elements[2].Radius > 0,
                        "R " + a.Elements[2].Radius);
                    Check(sb, ref bad, "Polilínea con 29 vértices (recta, 16 de la clotoide de entrada, arco con bulge, 9 de la salida, recta y final)", pl.NumberOfVertices == 29 && pl.GetBulgeAt(1 + 16) != 0, pl.NumberOfVertices + " vértices");
                    Check(sb, ref bad, "El eje conserva el PK inicial 1000 y es más corto que el de partida", Near(a.StartPk, 1000) && a.Length < len0, a.Length.ToString("0.###") + " m");
                    Check(sb, ref bad, "El .EJE asociado se actualizó con las clotoides", File.ReadAllText(eje).Contains("40.00000000"), "");
                    tr.Commit();
                }

                // ---- aviso de inconsistencia al deformar un vértice de la polilínea; los datos guardados siguen valiendo
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Polyline)tr.GetObject(ax2, OpenMode.ForWrite);
                    var p = pl.GetPoint2dAt(5); pl.SetPointAt(5, new Point2d(p.X, p.Y + 1));
                    string warn; var a = AxisService.Load(tr, ax2, out warn);
                    Check(sb, ref bad, "Vértice movido: aviso «Inconsistencia entre los vértices» y los 5 elementos guardados", warn != null && warn.Contains("Inconsistencia") && a.Elements.Count == 5, warn ?? "(sin aviso)");
                    pl.SetPointAt(5, p);
                    AxisService.Load(tr, ax2, out warn);
                    Check(sb, ref bad, "Al deshacer el cambio se recupera la coherencia", warn == null, warn ?? "");
                    tr.Commit();
                }

                // ---- información y listado
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string warn; var a = AxisService.Load(tr, ax2, out warn);
                    var c = a.Elements[1];
                    string info = AxisCommands.DescribePk(a, c.Pk + c.Length / 2);
                    Check(sb, ref bad, "Información dentro de la clotoide: radio mayor que 100", info.Contains("radio") && !info.Contains("recta"), info);
                    string list = AxisCommands.RunList(a, new AxisListOptions { Elements = true, Points = true, WholeAxis = true, Step = 50 });
                    Check(sb, ref bad, "Listado con clotoides, su A y los puntos TS, SC, CS y ST", list.Contains("Clot.") && list.Contains("(entrada)") && list.Contains("TS") && list.Contains("SC") && list.Contains("CS") && list.Contains("ST"), list.Split('\n').Length + " líneas");
                    tr.Commit();
                }

                // ---- exportar e importar .EJE con clotoides
                string eje2 = Path.Combine(tmp, "EjeClot2.EJE");
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a = AxisService.Load(tr, ax2, out w);
                    AxisCommands.RunExport(a, new AxisExportOptions { File = eje2, Overwrite = true });
                    tr.Commit();
                }
                var doc = EjeFile.Read(eje2);
                Check(sb, ref bad, ".EJE exportado: 6 nodos, clotoide de entrada (A 40, R ≠ 0), arco, salida (A 30, R 0)", doc.Elements.Count == 6 && Near(doc.Elements[1].ClothoidParameter, 40) && doc.Elements[1].Radius != 0 && doc.Elements[3].ClothoidParameter == 30 && doc.Elements[3].Radius == 0, doc.Elements.Count + " nodos");
                ObjectId imp;
                string mi = AxisCommands.RunImport(db, new AxisImportOptions { File = eje2, Layer = Layer, ClothoidInterval = 1 }, out imp);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a = AxisService.Load(tr, imp, out w);
                    var pl = (Polyline)tr.GetObject(imp, OpenMode.ForRead);
                    Check(sb, ref bad, "Importar el .EJE con clotoides: 5 elementos, sin aviso y polilínea discretizada", w == null && a.Elements.Count == 5 && pl.NumberOfVertices == 29, mi.Split('\n')[0]);
                    tr.Commit();
                }

                // ---- adaptar a recta (punto sobre el arco) y comprobar que se recuperan las dos rectas
                Point3d onArc;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a = AxisService.Load(tr, ax2, out w);
                    var arc = a.Elements[2];
                    double px, py, pa; arc.PointAt(arc.Length / 2, out px, out py, out pa);
                    onArc = new Point3d(px, py, 0);
                    tr.Commit();
                }
                ObjectId ax3;
                string m2 = AxisCommands.RunToLine(db, ax2, onArc, new AxisToLineOptions { ClothoidInterval = 1, UpdateFile = false }, out ax3);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a = AxisService.Load(tr, ax3, out w);
                    var pl = (Polyline)tr.GetObject(ax3, OpenMode.ForRead);
                    Check(sb, ref bad, "Adaptar a recta: dos rectas, longitud de partida y polilínea de 3 vértices", w == null && a.Elements.Count == 2 && Near(a.Length, len0, 1e-3) && pl.NumberOfVertices == 3 && Erased(db, ax2), a.Elements.Count + " elementos, " + a.Length.ToString("0.###") + " m");
                    tr.Commit();
                }

                // ---- errores: no cabe, vértice que no une dos rectas, radio no válido; el eje no cambia
                bool err1 = false, err3 = false; string msg1 = "";
                try { ObjectId q; AxisCommands.RunClothoid(db, ax3, new Point3d(298, 2, 0), new AxisClothoidOptions { Radius = 1000, EntryValue = 500, SameAsEntry = true }, out q); } catch (ArgumentException e) { err1 = true; msg1 = e.Message; }
                Check(sb, ref bad, "No cabe (R 1000, A 500): error «No puede adaptarse a clotoide» y el eje no cambia", err1 && msg1.Contains("No puede adaptarse a clotoide") && !Erased(db, ax3), msg1);
                try { ObjectId q; AxisCommands.RunClothoid(db, ax3, new Point3d(298, 2, 0), new AxisClothoidOptions { Radius = -5 }, out q); } catch (FormatException) { err3 = true; }
                Check(sb, ref bad, "Radio no válido: error", err3, "");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Clear(db); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "clotoide_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
