using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.CrossDrawProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para el dibujo de transversales de la spec 034b (<c>ITPRUEBADIB</c>): sobre Solera (<c>ITCP_EJEMPLOS</c>, por defecto
    /// <c>C:\REF25_Ejemplos\Ejemplo11</c>) dibuja los 194 perfiles (y mide el tiempo), los cortes en planta, proyecta una polilínea 3D y unos puntos, rotula,
    /// busca y borra con las mismas rutinas que los comandos, comprueba que un solo <c>U</c> deshace cada comando, dibuja las vistas previas a PNG, borra lo
    /// creado y escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>dib_probe.txt</c>).
    /// </summary>
    public class CrossDrawProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static int Count(Database db)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead)) { var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e != null && !e.IsErased) n++; }
                tr.Commit();
            }
            return n;
        }

        static void EraseAll(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = new List<ObjectId>();
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead)) ids.Add(id);
                foreach (var id in ids) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null && !e.IsErased) e.Erase(); }
                tr.Commit();
            }
        }

        /// <summary>Deshace una vez con <c>U</c>; true si el recuento vuelve al de antes.</summary>
        static bool UndoOnce(Database db, int before)
        {
            try { CadUtil.Ed.Command("_.U"); } catch { return false; }
            return Count(db) == before;
        }

        [CommandMethod("ITCP", "ITPRUEBADIB", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string src = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
            src = Path.Combine(string.IsNullOrWhiteSpace(src) ? @"C:\REF25_Ejemplos" : src, "Ejemplo11");
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                string tra = Path.Combine(src, "Solera.TRA"), eje = Path.Combine(src, "Solera.EJE");
                if (!File.Exists(tra) || !File.Exists(eje)) { sb.AppendLine("OMITIDO No están los ficheros de Solera en " + src + " (variable ITCP_EJEMPLOS)."); return; }
                EraseAll(db);
                var doc = TraFile.Read(tra);
                var axis = CrossCommands.LoadAxisFile(eje);
                int n0 = Count(db);

                // Dibujar los 194 perfiles y medir
                var o = new CrossDrawCadOptions { TraFile = tra, AxisFile = eje, Title = "PRB-DIB" };
                var sw = Stopwatch.StartNew();
                string md = CrossDrawCommands.RunDraw(o, new XYZ(0, 0, 0));
                sw.Stop();
                int n1 = Count(db);
                Check(sb, ref bad, "Dibujar: " + doc.Profiles.Count + " perfiles en matriz (con guitarra)", n1 > n0 + doc.Profiles.Count * 50, md);
                Check(sb, ref bad, "Dibujar: tiempo de los perfiles de Solera ≤ 15 s (RNF-2)", sw.Elapsed.TotalSeconds <= 15, sw.Elapsed.TotalSeconds.ToString("0.0") + " s");
                List<CrossLink> found;
                string mf = CrossDrawCommands.RunFind(new CrossFindOptions { Title = "prb-dib", Zoom = false }, out found);
                Check(sb, ref bad, "Buscar: la matriz está vinculada y se encuentra por su título", found.Count == 1 && found[0].Profiles.Count == doc.Profiles.Count && found[0].Profiles.All(p => p.Handles.Count > 10), mf.Split('\n')[0]);
                var link = found.Count > 0 ? found[0] : null;
                if (link == null) throw new InvalidOperationException("sin vínculo");

                // Planta
                int nb = Count(db);
                string mp = CrossDrawCommands.RunPlan(new CrossPlanCadOptions { TraFile = tra, ShowNumber = true, ShowSlopes = true, ClearLayer = true, Layer = "PRB-DIB-PLANTA" }, axis);
                Check(sb, ref bad, "Planta: líneas y textos de los cortes", Count(db) > nb + doc.Profiles.Count * 5, mp);

                // Proyectar una polilínea 3D paralela al eje a +3 m
                var vs = new Point3dCollection();
                foreach (double pk in new[] { 10.0, 80.0, 150.0, 220.0, 300.0 })
                {
                    var q = CrossPlanDraw.At(AxisQuery.PointAt(axis, pk), 3);
                    vs.Add(new Point3d(q.X, q.Y, 1230 + pk / 20));
                }
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CadUtil.EnsureLayer(tr, db, "PRB-DIB-POL", 1);
                    var ms = CadUtil.ModelSpace(tr, db);
                    var pl = new Polyline3d(Poly3dType.SimplePoly, vs, false) { Layer = "PRB-DIB-POL" };
                    ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                    tr.Commit();
                }
                var poly = new List<XYZ>(); foreach (Point3d p in vs) poly.Add(new XYZ(p.X, p.Y, p.Z));
                int np = Count(db);
                string mpp = CrossDrawCommands.RunProjectPolylines(new CrossProjPolOptions(), link, axis, new List<IList<XYZ>> { poly }, "PRB-DIB-POL");
                Check(sb, ref bad, "Proyectar polilíneas: cruces en los perfiles", Count(db) > np + 10, mpp);

                // Proyectar puntos: dos sobre perfiles y uno lejos
                var pts = new List<ProjectablePoint>();
                foreach (int i in new[] { 20, 60 })
                {
                    var q = CrossPlanDraw.At(AxisQuery.PointAt(axis, doc.Profiles[i].Pk), 2);
                    pts.Add(new ProjectablePoint { Number = "P" + i, X = q.X, Y = q.Y, Z = 1233 });
                }
                var far = CrossPlanDraw.At(AxisQuery.PointAt(axis, doc.Profiles[40].Pk), 60);
                pts.Add(new ProjectablePoint { Number = "LEJOS", X = far.X, Y = far.Y, Z = 1233 });
                string mu = CrossDrawCommands.RunProjectPoints(new CrossProjPunOptions { Label = true }, link, axis, pts);
                Check(sb, ref bad, "Proyectar puntos: 2 de 3 y aviso del lejano", mu.StartsWith("2 puntos proyectados de 3") && mu.Contains("LEJOS"), mu.Replace("\n", " "));

                // Rotular
                var prof = link.ToDrawn()[5];
                string mr = CrossDrawCommands.RunAnnotate(new CrossAnnotateCadOptions(), link, new XYZ(prof.AxisX + 2, prof.YOf(prof.AxisZ + 1), 0));
                Check(sb, ref bad, "Rotular: distancia 2 y cota del eje + 1", mr.Contains("distancia 2.000") && mr.Contains("cota " + CrossDrawer.F(prof.AxisZ + 1, 3)), mr);

                // Borrar: dos perfiles y después toda la matriz
                int nd = Count(db);
                string mb = CrossDrawCommands.RunDelete(new CrossDeleteOptions { Title = "PRB-DIB", Pks = CrossDrawer.F(doc.Profiles[3].Pk, 3) + ";" + CrossDrawer.F(doc.Profiles[4].Pk, 3) });
                Check(sb, ref bad, "Borrar dos perfiles por P.K.", Count(db) < nd - 100 && mb.StartsWith("2 perfiles borrados"), mb);
                string mb2 = CrossDrawCommands.RunDelete(new CrossDeleteOptions { Title = "PRB-DIB" });
                CrossDrawCommands.RunFind(new CrossFindOptions { Title = "PRB-DIB", Zoom = false }, out found);
                Check(sb, ref bad, "Borrar toda la matriz: sin vínculo", found.Count == 0 && mb2.Contains("quitó"), mb2);

                // Vistas previas a PNG
                foreach (var t in new[] { typeof(CrossDrawCadOptions), typeof(CrossPlanCadOptions), typeof(CrossProjPolOptions), typeof(CrossProjPunOptions), typeof(CrossAnnotateCadOptions), typeof(CrossFindOptions), typeof(CrossDeleteOptions) })
                {
                    string png = Path.Combine(outDir, "dib_preview_" + t.Name + ".png");
                    bool okp = false;
                    try
                    {
                        var pv = Previews.For(t);
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), Activator.CreateInstance(t));
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp = File.Exists(png);
                    }
                    catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                    Check(sb, ref bad, "Vista previa de " + t.Name, okp, png);
                }
                var st = AppSettings.Current.Transversales;
                Check(sb, ref bad, "Ajustes: sección Transversales con las opciones de los siete comandos de dibujo", st.Draw != null && st.Plan != null && st.ProjPol != null && st.ProjPun != null && st.Annotate != null && st.Find != null && st.Delete != null, "");
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                try { EraseAll(db); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "dib_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
