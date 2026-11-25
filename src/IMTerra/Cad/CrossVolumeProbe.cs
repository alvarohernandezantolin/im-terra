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

[assembly: CommandClass(typeof(IMTerra.Cad.CrossVolumeProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la cubicación por perfiles (spec 036, <c>ITPRUEBATRAVOL</c>): con los <c>.TRA</c> de Ejemplo03 (<c>ITCP_VOL036</c>, por defecto
    /// <c>_pruebas\ejemplos_copia\Ejemplo03</c> bajo <c>ITCP_PRUEBAS25</c>) ejecuta las mismas rutinas que el comando (áreas medias, prismatoides, tierra vegetal y factores,
    /// curvatura con el eje, fronteras leídas de una capa del dibujo, listado en CSV y texto y dibujo de los perfiles), comprueba los totales de el programa de referencia, borra lo creado y
    /// escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>cubicacion_probe.txt</c>).
    /// </summary>
    public class CrossVolumeProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static int CountLayer(Database db, string prefix)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && !e.IsErased && e.Layer.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) n++;
                }
                tr.Commit();
            }
            return n;
        }

        static void Erase(Database db, params string[] prefixes)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && !e.IsErased && prefixes.Any(p => e.Layer.StartsWith(p, StringComparison.OrdinalIgnoreCase))) { e.UpgradeOpen(); e.Erase(); }
                }
                tr.Commit();
            }
        }

        [CommandMethod("ITCP", "ITPRUEBATRAVOL", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string dir = Environment.GetEnvironmentVariable("ITCP_VOL036");
            if (string.IsNullOrEmpty(dir))
            {
                string p25 = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
                dir = string.IsNullOrEmpty(p25) ? @"C:\REF25_Ejemplos\Ejemplo03" : Path.Combine(p25, "ejemplos_copia", "Ejemplo03");
            }
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            bool omitted = false;
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_vol_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            try
            {
                Directory.CreateDirectory(tmp);
                string t1 = Path.Combine(dir, "Resultados", "topograficoInicial.TRA"), t2 = Path.Combine(dir, "Resultados", "topograficoFinal.TRA"), eje = Path.Combine(dir, "Eje1.EJE");
                if (!File.Exists(t1) || !File.Exists(t2)) { sb.AppendLine("OMITIDA  no están los .TRA de Ejemplo03 en " + dir + " (ITCP_VOL036 o ITCP_PRUEBAS25 indican dónde buscarlos)"); omitted = true; return; }
                Erase(db, "PRB-VOL", "PRBCUB");

                TraDocument a, b; CrossVolumeOptions core;
                var o = new CrossVolumeCadOptions { FirstFile = t1, SecondFile = t2 };
                var r = CrossVolumeCommands.Compute(o, null, out a, out b, out core);
                Check(sb, ref bad, "Áreas medias: 98 P.K., desmonte 1133,335 y terraplén 18514,840 (el programa de referencia)", r.Rows.Count == 98 && Math.Abs(r.TotalCut - 1133.335) < 0.01 && Math.Abs(r.TotalFill - 18514.840) < 0.01, CrossVolumeCommands.Summary(r).Split('\n')[0]);
                o.Method = MetodoCubPerfiles.Prismatoides;
                r = CrossVolumeCommands.Compute(o, null, out a, out b, out core);
                Check(sb, ref bad, "Prismatoides: desmonte 1104,156 y terraplén 18380,852 (el programa de referencia)", Math.Abs(r.TotalCut - 1104.156) < 0.01 && Math.Abs(r.TotalFill - 18380.852) < 0.01, CrossVolumeCommands.Summary(r).Split('\n')[0]);
                var o2 = new CrossVolumeCadOptions { FirstFile = t1, SecondFile = t2, VegThickness = 0.3, CutFactor = 1.1, FillFactor = 0.9 };
                var d = CrossVolumeCommands.Compute(o2, null, out a, out b, out core);
                Check(sb, ref bad, "Tierra vegetal 0,3 y factores 1,1 y 0,9: terraplén 27179,617 y tierra vegetal 12053,858 (el programa de referencia)", Math.Abs(d.TotalFill - 27179.617) < 0.02 && Math.Abs(d.TotalVeg - 12053.858) < 0.02, CrossVolumeCommands.Summary(d).Split('\n')[0]);

                // Curvatura con el eje: cambia el volumen
                if (File.Exists(eje))
                {
                    var oc = new CrossVolumeCadOptions { FirstFile = t1, SecondFile = t2, Method = MetodoCubPerfiles.Prismatoides, Curvature = true, AxisFile = eje };
                    var c = CrossVolumeCommands.Compute(oc, null, out a, out b, out core);
                    Check(sb, ref bad, "Curvatura (Pappus aproximado) con Eje1.EJE: el volumen cambia", Math.Abs(c.TotalFill - r.TotalFill) > 1, "terraplén " + c.TotalFill.ToString("0.0") + " frente a " + r.TotalFill.ToString("0.0") + " sin ella (el programa de referencia)");
                    bool noAxis = false; try { CrossVolumeCommands.Compute(new CrossVolumeCadOptions { FirstFile = t1, SecondFile = t2, Curvature = true }, null, out a, out b, out core); } catch (FormatException) { noAxis = true; }
                    Check(sb, ref bad, "Curvatura sin eje: error con indicación", noAxis, "");

                    // Fronteras leídas de una capa del dibujo: un rectángulo muy grande no limita nada
                    var ax = CrossCommands.LoadAxisFile(eje);
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        CadUtil.EnsureLayer(tr, db, "PRB-VOL-FRONTERA", 3);
                        var pl = new Autodesk.AutoCAD.DatabaseServices.Polyline { Layer = "PRB-VOL-FRONTERA", Closed = true };
                        double x0 = 334000, x1 = 337000, y0 = 4083000, y1 = 4086000;
                        pl.AddVertexAt(0, new Point2d(x0, y0), 0, 0, 0); pl.AddVertexAt(1, new Point2d(x1, y0), 0, 0, 0); pl.AddVertexAt(2, new Point2d(x1, y1), 0, 0, 0); pl.AddVertexAt(3, new Point2d(x0, y1), 0, 0, 0);
                        CadUtil.Add(tr, CadUtil.ModelSpace(tr, db, OpenMode.ForWrite), pl);
                        tr.Commit();
                    }
                    List<IList<double[]>> bounds;
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { bounds = CrossVolumeCommands.ReadBoundaries(tr, db, "PRB-VOL-FRONTERA"); tr.Commit(); }
                    var ob = new CrossVolumeCadOptions { FirstFile = t1, SecondFile = t2, AxisFile = eje, BoundaryLayers = "PRB-VOL-FRONTERA" };
                    var fr = CrossVolumeCommands.Compute(ob, bounds, out a, out b, out core);
                    Check(sb, ref bad, "Frontera leída de una capa (rectángulo que lo contiene todo): mismo resultado que sin frontera", bounds.Count == 1 && Math.Abs(fr.TotalFill - 18514.840) < 0.01, "polígonos " + bounds.Count + ", terraplén " + fr.TotalFill.ToString("0.000"));
                    // Una frontera estrecha (franja de 10 m de ancho sobre el eje) reduce el terraplén
                    var narrow = new List<IList<double[]>>();
                    var pts = new List<double[]>();
                    for (double pk = ax.StartPk; pk <= ax.EndPk + 1e-9; pk += 2) { var p = AxisQuery.PointAt(ax, pk); double az = AxisMath.GonToRad(p.Azimuth); pts.Add(new[] { p.X + 5 * Math.Cos(az), p.Y - 5 * Math.Sin(az) }); }
                    for (double pk = ax.EndPk; pk >= ax.StartPk - 1e-9; pk -= 2) { var p = AxisQuery.PointAt(ax, pk); double az = AxisMath.GonToRad(p.Azimuth); pts.Add(new[] { p.X - 5 * Math.Cos(az), p.Y + 5 * Math.Sin(az) }); }
                    narrow.Add(pts);
                    var fn = CrossVolumeCommands.Compute(ob, narrow, out a, out b, out core);
                    Check(sb, ref bad, "Frontera estrecha (±5 m del eje): menos terraplén que sin frontera", fn.TotalFill > 0 && fn.TotalFill < 0.5 * 18514.840, "terraplén " + fn.TotalFill.ToString("0.000"));
                }
                else sb.AppendLine("OMITIDA  curvatura y fronteras: no está Eje1.EJE");

                // Salidas: CSV y texto
                var oo = new CrossVolumeCadOptions { FirstFile = t1, SecondFile = t2, OutputFile = Path.Combine(tmp, "cubicacion.csv"), Decimals = 3 };
                var ro = CrossVolumeCommands.Compute(oo, null, out a, out b, out core);
                CrossVolumeCommands.WriteOutput(ro, oo);
                string csv = File.Exists(oo.OutputFile) ? File.ReadAllText(oo.OutputFile, Encoding.UTF8) : "";
                Check(sb, ref bad, "CSV del listado y de los totales", csv.StartsWith("P.K.;Sup.Des.") && csv.Split('\n').Length >= 99 && File.Exists(Path.Combine(tmp, "cubicacion_totales.csv")), "líneas " + csv.Split('\n').Length);
                oo.OutputFile = Path.Combine(tmp, "cubicacion.txt");
                CrossVolumeCommands.WriteOutput(ro, oo);
                Check(sb, ref bad, "Listado de texto con totales", File.ReadAllText(oo.OutputFile, Encoding.GetEncoding(1252)).Contains("Volumen Neto"), "");

                // Dibujo
                int before = CountLayer(db, "PRBCUB");
                var plan = CrossVolumeDraw.Build(a, b, ro, core, new XYZ(0, 0, 0), "PRBCUB", 1.5);
                List<string> warn;
                using (var tr = db.TransactionManager.StartTransaction()) { CrossDrawService.Write(tr, db, plan, "", new Dictionary<int, double>(), out warn); tr.Commit(); }
                int after = CountLayer(db, "PRBCUB");
                Check(sb, ref bad, "Dibujo: perfiles, superficies y rótulos de los 98 P.K.", after - before == plan.Count && plan.OnLayer("PRBCUB-INICIAL").Count() == 98 && plan.OnLayer("PRBCUB-TERRAPLEN").Count() > 90, plan.Count + " entidades; terraplén " + plan.OnLayer("PRBCUB-TERRAPLEN").Count());

                // Errores
                bool noFile = false; try { CrossVolumeCommands.Compute(new CrossVolumeCadOptions { FirstFile = "", SecondFile = t2 }, null, out a, out b, out core); } catch (FormatException) { noFile = true; }
                Check(sb, ref bad, "Sin primer fichero: error con indicación", noFile, "");
                bool badPk = false; try { new CrossVolumeCadOptions { ExcludedPks = "a;5" }.ExcludedSet(); } catch (FormatException) { badPk = true; }
                Check(sb, ref bad, "P.K. excluido no numérico: error", badPk, "");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Erase(db, "PRB-VOL", "PRBCUB"); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(omitted ? "RESULTADO: omitida (faltan los datos de Ejemplo03)" : bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "cubicacion_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
