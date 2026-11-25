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

[assembly: CommandClass(typeof(IMTerra.Cad.TerrainMapProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba sin diálogos de los mapas del terreno (spec 023): ejecuta los ocho mapas con las opciones por defecto sobre la superficie de
    /// <c>ITCP_PRUEBA_SUPERFICIE</c> y escribe en <c>ITCP_PRUEBA_SALIDA</c> (o en la carpeta temporal) un informe con las entidades de cada capa.
    /// </summary>
    public class TerrainMapProbe
    {
        [CommandMethod("ITCP", "ITPRUEBAMAPAS", CommandFlags.Modal)]
        public void Run()
        {
            string sup = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SUPERFICIE");
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            TerrainMapCommands.NoPrompts = true;
            try
            {
                if (string.IsNullOrEmpty(sup) || !File.Exists(sup)) { sb.AppendLine("FALLO: falta ITCP_PRUEBA_SUPERFICIE (" + sup + ")"); return; }
                var s = SurfaceIO.Load(sup);
                SurfaceManager.SetInMemory(db, s);
                var b = s.Bounds;
                sb.AppendLine("Superficie: " + s.Describe());
                TerrainMapCommands.ProbeLegend = new Point3d(b.MaxX + 5, b.MaxY, 0);
                // observadores: dos puntos dentro de la superficie
                var obs = new List<ViewshedObserver>();
                foreach (double[] f in new[] { new[] { 0.35, 0.55 }, new[] { 0.6, 0.35 }, new[] { 0.5, 0.5 }, new[] { 0.4, 0.4 } })
                {
                    double x = b.MinX + f[0] * (b.MaxX - b.MinX), y = b.MinY + f[1] * (b.MaxY - b.MinY);
                    if (s.TryGetZ(x, y, out _)) obs.Add(new ViewshedObserver(x, y, 2));
                    if (obs.Count == 2) break;
                }
                TerrainMapCommands.ProbeObservers = obs;
                sb.AppendLine("Observadores: " + string.Join("; ", obs.Select(o => o.X.ToString("F2") + "," + o.Y.ToString("F2"))));

                Step(sb, db, "Alturas (caras 3D)", () => { var o = new MapHeightOptions { PixelSize = 1 }; TerrainMapCommands.RunHeight(db, s, o); }, "MAPA-ALTURAS");
                Step(sb, db, "Alturas (imagen)", () => { var o = new MapHeightOptions { PixelSize = 1, Output = SalidaMapa.Imagen, Layer = "MAPA-ALTURAS-IMG" }; TerrainMapCommands.RunHeight(db, s, o); }, "MAPA-ALTURAS-IMG");
                Step(sb, db, "Pendientes (máxima, caras 3D)", () => { TerrainMapCommands.RunSlope(db, s, new MapSlopeOptions()); }, "MAPA-PENDIENTES");
                Step(sb, db, "Pendientes (Norte-Sur, contornos de zonas)", () => { TerrainMapCommands.RunSlope(db, s, new MapSlopeOptions { Direction = DireccionPendiente.NorteSur, Layer = "MAPA-PEND-NS", ZoneContours = true }); }, "MAPA-PEND-NS");
                Step(sb, db, "Contornos de zonas de Norte-Sur (capas con el rango)", () => { }, "MAPA-PEND-NS-", true);
                Step(sb, db, "Pendientes (imagen)", () => { TerrainMapCommands.RunSlope(db, s, new MapSlopeOptions { Output = SalidaMapa.Imagen, Layer = "MAPA-PEND-IMG" }); }, "MAPA-PEND-IMG");
                Step(sb, db, "Direcciones", () => { TerrainMapCommands.RunAspect(db, s, new MapAspectOptions()); }, "MAPA-PENDIENTES-DIR");
                Step(sb, db, "Flechas", () => { TerrainMapCommands.RunArrows(db, s, new MapArrowOptions()); }, "MAPA-FLECHAS");
                Step(sb, db, "Rugosidad", () => { TerrainMapCommands.RunRoughness(db, s, new MapRoughnessOptions { PixelSize = 1, SaveMde = true }); }, "MAPA-RUGOSIDAD");
                Step(sb, db, "Visibilidad", () => { TerrainMapCommands.RunViewshed(db, s, new MapViewshedOptions { PixelSize = 1 }); }, "MAPA-VISIBILIDAD");
                Step(sb, db, "Sombras", () => { TerrainMapCommands.RunHillshade(db, s, new MapHillshadeOptions { PixelSize = 1 }); }, "MAPA-SOMBRAS");
                if (obs.Count >= 2)
                    Step(sb, db, "Línea de visibilidad", () =>
                    {
                        var o = new MapSightLineOptions();
                        var runs = SightLine.Compute(s, obs[0].X, obs[0].Y, o.EyeHeight, obs[1].X, obs[1].Y, o.Interval, o.TargetHeight);
                        sb.AppendLine("   tramos: " + runs.Count + " (" + runs.Count(r => r.Visible) + " visibles)");
                        TerrainMapService.DrawSightLine(db, runs, o);
                    }, "MAPA-LINEA-VISIBILIDAD");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); }
            finally
            {
                TerrainMapCommands.NoPrompts = false; TerrainMapCommands.ProbeLegend = null; TerrainMapCommands.ProbeObservers = null;
                try { File.WriteAllText(Path.Combine(outDir, "mapas_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }

        static void Step(StringBuilder sb, Database db, string name, Action a, string layer, bool prefix = false)
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                a();
                var types = new Dictionary<string, int>();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e == null || !(prefix ? e.Layer.StartsWith(layer, StringComparison.OrdinalIgnoreCase) : string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase))) continue;
                        string k = e.GetType().Name;
                        types[k] = types.ContainsKey(k) ? types[k] + 1 : 1;
                    }
                    tr.Commit();
                }
                sb.AppendLine("OK    " + name + " (" + sw.ElapsedMilliseconds + " ms): capa " + layer + " → " + (types.Count == 0 ? "sin entidades" : string.Join(", ", types.Select(q => q.Value + " " + q.Key))));
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO " + name + ": " + ex.Message); }
        }
    }
}
