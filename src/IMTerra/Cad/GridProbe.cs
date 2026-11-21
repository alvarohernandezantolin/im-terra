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

[assembly: CommandClass(typeof(IMTerra.Cad.GridProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba sin diálogos de la edición de mallas (spec 022a): ejecuta las operaciones con las mallas de la carpeta <c>ITCP_PRUEBA_MALLAS</c> (la de
    /// <c>_pruebas\mallas022a</c>) y escribe los resultados y un informe en <c>ITCP_PRUEBA_SALIDA</c>.
    /// </summary>
    public class GridProbe
    {
        [CommandMethod("ITCP", "ITPRUEBAMALLAS", CommandFlags.Modal)]
        public void Run()
        {
            string dir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_MALLAS");
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { sb.AppendLine("FALLO: falta ITCP_PRUEBA_MALLAS (" + dir + ")"); return; }
                Func<string, GridDem> load = f => GridService.LoadGrid(Path.Combine(dir, f));
                Func<string, string> o = f => Path.Combine(outDir, f);
                Step(sb, "Suavizar (radio 1, 1 iteración)", () => GridCommands.RunSmooth(db, load("in_impulso.MDE"), new GridSmoothOptions { Radius = 1, Iterations = 1 }, o("sonda_suavizada.MDE"), null), o("sonda_suavizada.MDE"), "in_impulso.MDE", "out_suav_r1_i1b.MDE", dir, 1e-5);
                Step(sb, "Eliminar picos (radio 1, tolerancia 5)", () => GridCommands.RunDespike(db, load("in_picos.MDE"), new GridDespikeOptions { RadiusCells = 1, Iterations = 1, Tolerance = 5 }, o("sonda_picos.MDE")), o("sonda_picos.MDE"), "in_picos.MDE", "out_picos_r1_i1_t5.MDE", dir, 1e-3);
                Step(sb, "Rellenar huecos", () => GridCommands.RunFill(db, load("in_huecos.MDE"), new GridOutputOptions(), o("sonda_huecos.MDE")), o("sonda_huecos.MDE"), "in_huecos.MDE", "out_huecos.MDE", dir, 0.15);
                Step(sb, "Fusionar", () => GridCommands.RunMerge(db, new List<GridDem> { load("in_fusA.MDE"), load("in_fusB.MDE") }, new GridMergeOptions(), o("sonda_fusion.MDE")), o("sonda_fusion.MDE"), null, "out_fus_AB.MDE", dir, 1e-6);
                Step(sb, "Filtrar (cotas 95-105)", () => GridCommands.RunFilter(db, load("in_filtrar.MDE"), new GridFilterOptions { UseRange = true, ZMin = 95, ZMax = 105 }, o("sonda_filtrada.MDE")), o("sonda_filtrada.MDE"), null, null, dir, 0);
                Step(sb, "Remuestrear (celda 2)", () => GridCommands.RunResample(db, load("in_variada.MDE"), new GridResampleOptions { NewCell = 2 }, o("sonda_remuestreada.MDE")), o("sonda_remuestreada.MDE"), null, null, dir, 0);
                Step(sb, "Desplazar (10, 5, 1)", () => GridCommands.RunShift(db, load("in_variada.MDE"), new GridShiftOptions { DX = 10, DY = 5, DZ = 1 }, o("sonda_desplazada.MDE")), o("sonda_desplazada.MDE"), null, null, dir, 0);
                var g = load("in_variada.MDE");
                var ring = new List<IList<XYZ>> { new List<XYZ> { new XYZ(g.CellX(3), g.CellY(3), 0), new XYZ(g.CellX(8), g.CellY(3), 0), new XYZ(g.CellX(8), g.CellY(8), 0), new XYZ(g.CellX(3), g.CellY(8), 0) } };
                Step(sb, "Vaciar", () => GridCommands.RunCutOut(db, g, new GridOutputOptions(), o("sonda_vaciada.MDE"), ring), o("sonda_vaciada.MDE"), null, null, dir, 0);
                // crear desde una superficie dada y desde puntos
                string sup = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SUPERFICIE");
                if (!string.IsNullOrEmpty(sup) && File.Exists(sup))
                {
                    var s = SurfaceIO.Load(sup);
                    Step(sb, "Crear desde superficie (celda 5)", () => GridCommands.RunCreate(db, s, null, new GridCreateOptions { CellSize = 5 }, o("sonda_creada.MDE"), null), o("sonda_creada.MDE"), null, null, dir, 0);
                    var pts = new List<XYZ>();
                    var tin = s as Tin;
                    if (tin != null) for (int i = 0; i < tin.VertexCount; i++) pts.Add(new XYZ(tin.X[i], tin.Y[i], tin.Z[i]));
                    if (pts.Count > 3)
                        Step(sb, "Crear desde puntos (celda 5)", () => GridCommands.RunCreate(db, null, pts, new GridCreateOptions { Source = OrigenMalla.Puntos, CellSize = 5 }, o("sonda_desde_puntos.MDE"), null), o("sonda_desde_puntos.MDE"), null, null, dir, 0);
                }
                sb.AppendLine(GridCommands.InfoText(g, 10));
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); }
            finally
            {
                try { File.WriteAllText(Path.Combine(outDir, "mallas_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }

        static void Step(StringBuilder sb, string name, Action a, string outPath, string inFile, string oracleFile, string dir, double tol)
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                a();
                var res = GridDem.ReadMde(outPath);
                string cmp = "";
                if (!string.IsNullOrEmpty(oracleFile) && File.Exists(Path.Combine(dir, oracleFile)))
                {
                    var or = GridDem.ReadMde(Path.Combine(dir, oracleFile));
                    double max = 0; int pat = 0;
                    if (or.Data.Length == res.Data.Length)
                        for (int i = 0; i < res.Data.Length; i++)
                        {
                            bool na = float.IsNaN(res.Data[i]), nb = float.IsNaN(or.Data[i]);
                            if (na != nb) pat++; else if (!na) max = Math.Max(max, Math.Abs(res.Data[i] - or.Data[i]));
                        }
                    else pat = -1;
                    cmp = " | el programa de referencia: " + (pat == 0 && max <= tol ? "IGUAL" : "DISTINTO") + " (sin dato distinto " + pat + ", dif. máx " + max.ToString("G3") + ")";
                }
                sb.AppendLine("OK    " + name + " (" + sw.ElapsedMilliseconds + " ms): " + res.Cols + "×" + res.Rows + ", " + res.ValidCount + " nodos con cota" + cmp);
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO " + name + ": " + ex.Message); }
        }
    }
}
