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

[assembly: CommandClass(typeof(IMTerra.Cad.AxisProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba sin diálogos del eje en planta (spec 006a): dibuja una polilínea de muestra, ejecuta las rutinas de los comandos (convertir con y sin curvas,
    /// conservar o sustituir la original, .EJE, información, listado, importación, aviso de inconsistencia y de tangencia), comprueba el resultado leyendo el dibujo,
    /// borra lo creado y escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>eje_probe.txt</c>).
    /// </summary>
    public class AxisProbe
    {
        const string Layer = "PRB-EJE", Orig = "PRB-EJE-ORIG";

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

        static int CountOnLayer(Database db, string layer)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && !e.IsErased && e.Layer == layer) n++;
                }
                tr.Commit();
            }
            return n;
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

        [CommandMethod("ITCP", "ITPRUEBAEJE", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_eje_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Clear(db);
                double[] x = { 0, 100, 200, 300 }, y = { 0, 0, 50, 50 };

                // ---- convertir con curvas, conservando la original y exportando
                var src = DrawPoly(db, x, y, Orig);
                string eje = Path.Combine(tmp, "Eje1.EJE");
                ObjectId ax;
                string m1 = AxisCommands.RunConvert(db, src, new AxisConvertOptions { Name = "Eje1", StartPk = 0, Speed = 80, InsertCurves = true, Radius = 200, KeepOriginal = true, Layer = Layer, Export = true, File = eje }, out ax);
                Check(sb, ref bad, "Convertir con curvas: «Insertadas 2 curvas de radio 200» y longitud 308,408", m1.Contains("Insertadas 2 curvas de radio 200") && m1.Contains("308.408"), m1.Split('\n')[0]);
                Check(sb, ref bad, "La polilínea original se conserva", !Erased(db, src), "");
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Polyline)tr.GetObject(ax, OpenMode.ForRead);
                    Check(sb, ref bad, "El eje es una polilínea de 6 vértices (un vértice por recta o curva + el final) en la capa del eje", pl.NumberOfVertices == 6 && pl.Layer == Layer, pl.NumberOfVertices + " vértices");
                    Check(sb, ref bad, "El primer arco tiene bulge positivo (izquierda): " + pl.GetBulgeAt(1).ToString("0.######"), pl.GetBulgeAt(1) > 0 && pl.GetBulgeAt(3) < 0, "");
                    Check(sb, ref bad, "Datos extendidos de eje (INGEMISUR_TCP/EJE)", AxisService.IsAxis(tr, ax), "");
                    string warn; var axis = AxisService.Load(tr, ax, out warn);
                    Check(sb, ref bad, "Reconstruir el eje desde el dibujo: 5 elementos, PK 0–308,408, sin aviso", warn == null && axis.Elements.Count == 5 && Near(axis.Length, 308.40806048, 1e-6) && axis.Name == "Eje1" && axis.Speed == 80, warn ?? "");
                    Check(sb, ref bad, "Ruta del .EJE guardada en los datos", AxisService.EjePath(tr, ax) == eje, AxisService.EjePath(tr, ax));
                    tr.Commit();
                }
                var doc = EjeFile.Read(eje);
                Check(sb, ref bad, ".EJE exportado: 6 nodos como el de el programa de referencia (nodo 3 en 142,2291 / 21,1146)", doc.Elements.Count == 6 && Near(doc.Elements[2].X, 142.2291236, 1e-5) && Near(doc.Elements[2].Y, 21.1145618, 1e-5) && Near(doc.Elements[1].Radius, -200, 1e-6) && doc.Norm == "Generica", doc.Elements.Count + " nodos");

                // ---- aviso de inconsistencia al deformar un vértice
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Polyline)tr.GetObject(ax, OpenMode.ForWrite);
                    var p = pl.GetPoint2dAt(2); pl.SetPointAt(2, new Point2d(p.X + 1, p.Y));
                    string warn; AxisService.Load(tr, ax, out warn);
                    Check(sb, ref bad, "Vértice movido: aviso «Inconsistencia entre los vértices»", warn != null && warn.Contains("Inconsistencia"), warn ?? "(sin aviso)");
                    tr.Commit();
                }

                // ---- información y listado
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Polyline)tr.GetObject(ax, OpenMode.ForWrite); pl.SetPointAt(2, new Point2d(pl.GetPoint2dAt(2).X - 1, pl.GetPoint2dAt(2).Y)); // se deshace el cambio
                    string warn; var axis = AxisService.Load(tr, ax, out warn);
                    Check(sb, ref bad, "Al deshacer el cambio se recupera la coherencia", warn == null, warn ?? "");
                    string info = AxisCommands.DescribePoint(axis, 20, -5);
                    Check(sb, ref bad, "Información de (20,-5): PK 20 y desplazamiento 5 a la derecha", info.Contains("PK 20 ") && info.Contains("desplazamiento 5 (derecha)"), info);
                    string pk = AxisCommands.DescribePk(axis, 100);
                    Check(sb, ref bad, "Información del PK 100: dentro del primer arco, radio -200", pk.Contains("-200") && pk.Contains("izquierda"), pk);
                    string list = AxisCommands.RunList(axis, new AxisListOptions { Elements = true, Points = true, WholeAxis = true, Step = 50 });
                    Check(sb, ref bad, "Listado de elementos y puntos", list.Contains("Arco") && list.Contains("Recta") && list.Split('\n').Length > 12, list.Split('\n').Length + " líneas");
                    tr.Commit();
                }

                // ---- exportar e importar
                string eje2 = Path.Combine(tmp, "Eje2.EJE");
                PlanAxis ax2;
                using (var tr = db.TransactionManager.StartTransaction()) { string w; ax2 = AxisService.Load(tr, ax, out w); tr.Commit(); }
                string me = AxisCommands.RunExport(ax2, new AxisExportOptions { File = eje2, Overwrite = true });
                bool blocked = false; try { AxisCommands.RunExport(ax2, new AxisExportOptions { File = eje2, Overwrite = false }); } catch (IOException) { blocked = true; } catch (System.Exception) { blocked = true; }
                Check(sb, ref bad, "Exportar a .EJE y no sobrescribir si se pide", File.Exists(eje2) && blocked, me);
                ObjectId imp;
                string mi = AxisCommands.RunImport(db, new AxisImportOptions { File = eje2, Layer = Layer }, out imp);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Polyline)tr.GetObject(imp, OpenMode.ForRead);
                    Check(sb, ref bad, "Importar el .EJE: polilínea de 6 vértices con datos de eje", pl.NumberOfVertices == 6 && AxisService.IsAxis(tr, imp), mi.Split('\n')[0]);
                    tr.Commit();
                }

                // ---- sustituir la original, sin curvas
                ObjectId ax3;
                string m3 = AxisCommands.RunConvert(db, src, new AxisConvertOptions { Name = "Eje3", StartPk = 1000, InsertCurves = false, KeepOriginal = false, Layer = Layer }, out ax3);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string w; var a3 = AxisService.Load(tr, ax3, out w);
                    Check(sb, ref bad, "Sin curvas y sustituyendo la original: 3 elementos, PK inicial 1000, la original borrada",
                        a3.Elements.Count == 3 && Near(a3.StartPk, 1000) && Erased(db, src) && a3.Issues.Count == 2, a3.Elements.Count + " elementos, " + a3.Issues.Count + " avisos de tangencia");
                    tr.Commit();
                }
                Check(sb, ref bad, "Los quiebros se marcan en la capa ERROR_EJE", CountOnLayer(db, AxisService.ErrorLayer) >= 2, CountOnLayer(db, AxisService.ErrorLayer) + " marcas");

                // ---- errores
                bool err = false;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ln = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db, OpenMode.ForWrite), new Line(new Point3d(0, 0, 0), new Point3d(5, 5, 0)) { Layer = Layer });
                    tr.Commit();
                    try { using (var t2 = db.TransactionManager.StartTransaction()) AxisService.ReadVertices(t2, ln); } catch (InvalidOperationException) { err = true; }
                }
                Check(sb, ref bad, "Una línea no es un eje: error «Designe una polilínea»", err, "");
                bool noName = false; try { ObjectId q; AxisCommands.RunConvert(db, imp, new AxisConvertOptions { Name = "" }, out q); } catch (FormatException) { noName = true; }
                Check(sb, ref bad, "Sin nombre: error", noName, "");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Clear(db); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "eje_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
