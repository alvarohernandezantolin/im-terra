using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.TerrainMapCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Mapas del terreno (spec 023): alturas, pendientes, orientaciones, flechas de pendiente, rugosidad, visibilidad, línea de visibilidad y sombras.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>TerrainMaps</c>); aquí solo se pide la superficie y las opciones y se dibuja.
    /// </summary>
    public class TerrainMapCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string F(double v) => v.ToString("0.###", Inv);

        static ISurface Surface(Database db)
        {
            return VolumeCommands.PickSurface(db, "del mapa", null);
        }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        /// <summary>Para las pruebas sin interfaz (ITPRUEBAMAPAS): sin preguntas; la leyenda va en este punto y los observadores son los indicados.</summary>
        internal static bool NoPrompts;
        internal static Point3d? ProbeLegend;
        internal static List<ViewshedObserver> ProbeObservers;

        static Point3d? AskLegend(bool draw)
        {
            if (NoPrompts) return draw ? ProbeLegend : null;
            if (draw && Prompts.Point("Designe una posición para la leyenda (Esc: sin leyenda): ", out var lp)) return lp;
            return null;
        }

        static bool ConfirmFaces(long faces, double max)
        {
            return faces <= max || NoPrompts || Prompts.YesNo("Se dibujarán " + faces + " caras 3D. Esto puede ser demasiado para el CAD. ¿Continuar?", false);
        }

        // ------------------------------------------------------------------ alturas

        internal static void RunHeight(Database db, ISurface s, MapHeightOptions opt)
        {
            var g = TerrainMapService.NeedGrid(s, opt.PixelSize, out double used);
            var pal = TerrainMapService.LoadPalette(opt.PaletteFile) ?? HeightMap.AutoPalette(g, opt.Intervals, DefaultPalettes.Base(opt.PaletteName), opt.InvertColors);
            var hc = HeightMap.Compute(g, pal);
            CadUtil.Msg(hc.Drawn + " celdas con color de " + (hc.Cols * hc.Rows) + (hc.Uncolored > 0 ? "; ATENCIÓN: " + hc.Uncolored + " celdas sin color asignado" : "") + (hc.Incomplete > 0 ? "; " + hc.Incomplete + " con algún nodo sin dato" : "") + ".");
            if (opt.Output == SalidaMapa.Caras3D)
            {
                var faces = TerrainMapService.HeightFaces(g, hc, pal);
                if (!ConfirmFaces(faces.Count, opt.MaxFaces)) return;
                var at = AskLegend(opt.DrawLegend);
                int n = TerrainMapService.DrawFaces(db, faces, opt, pal, "Alturas", at);
                CadUtil.Msg(n + " caras 3D dibujadas en la capa " + opt.Layer + ".");
            }
            else
            {
                var colors = new int[hc.Cols * hc.Rows];
                for (int i = 0; i < colors.Length; i++) colors[i] = hc.Class[i] >= 0 ? pal.Intervals[hc.Class[i]].Color : -1;
                string path = TerrainMapService.OutputPath(db, s, "elevation");
                MapImage.WriteRgb(path, hc.Cols, hc.Rows, MapImage.RgbFromColors(colors), MapImage.CellWorldFile(g));
                TerrainMapService.InsertImage(db, path, MapImage.CellWorldFile(g), hc.Cols, hc.Rows, opt.Layer, opt.CleanLayer, opt.Transparency);
                CadUtil.Msg("Imagen " + path + " insertada en la capa " + opt.Layer + ".");
            }
        }

        [CommandMethod("ITCP", "ITMAPALT", CommandFlags.Modal)]
        public void HeightMapCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Surface(db); if (s == null) return;
                var opt = AppSettings.Current.TerrainMaps.Height;
                if (!OptionsForm.Edit("Mapa de alturas", ref opt, "Colorea una malla por la cota máxima de los cuatro nodos de cada celda, como el mapa de alturas de el programa de referencia. Una triangulación se convierte antes en malla con el tamaño de píxel indicado.")) return;
                AppSettings.Current.TerrainMaps.Height = opt; AppSettings.Save();
                RunHeight(db, s, opt);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ pendientes

        static DireccionPendiente Dir(DireccionPendiente d) => d;

        internal static void RunSlope(Database db, ISurface s, MapSlopeOptions opt)
        {
            var t = TerrainTriangles.From(s);
            var so = new SlopeMapOptions
            {
                Direction = (SlopeDirection)Enum.Parse(typeof(SlopeDirection), new[] { "Max", "NorthSouth", "SouthNorth", "EastWest", "WestEast", "Custom" }[(int)opt.Direction]),
                IgnoreSign = opt.IgnoreSign, ApplyRange = opt.ApplyRange, RangeMin = opt.RangeMin, RangeMax = opt.RangeMax,
                Positive = TerrainMapService.LoadPalette(opt.PositiveFile) ?? DefaultPalettes.Slope(false)
            };
            if (so.Direction != SlopeDirection.Max) so.Negative = TerrainMapService.LoadPalette(opt.NegativeFile) ?? DefaultPalettes.Slope(true);
            if (so.Direction == SlopeDirection.Custom)
            {
                if (!Prompts.Point("Primer punto de la dirección: ", out var p1) || !Prompts.Point("Segundo punto (sentido): ", out var p2, p1)) return;
                so.DirX = p2.X - p1.X; so.DirY = p2.Y - p1.Y;
                if (so.DirX == 0 && so.DirY == 0) { CadUtil.Msg("** Los dos puntos coinciden: no hay dirección."); return; }
            }
            var r = SlopeMap.Compute(t, so);
            int[] colors = Enumerable.Range(0, t.Count).Select(i => SlopeMap.ColorOf(r, so, i)).ToArray();
            if (r.Uncolored > 0) CadUtil.Msg("ATENCIÓN: " + r.Uncolored + " triángulos sin color asignado.");
            // leyenda: positivas y, si hay dirección, negativas
            var legend = new Palette();
            foreach (var iv in so.Positive.Intervals) legend.Intervals.Add(iv);
            if (so.Negative != null) foreach (var iv in so.Negative.Intervals) legend.Intervals.Add(iv);
            if (opt.Output == SalidaMapa.Caras3D)
            {
                var faces = TerrainMapService.TriangleFaces(t, colors);
                if (!ConfirmFaces(faces.Count, opt.MaxFaces)) return;
                var at = AskLegend(opt.DrawLegend);
                int n = TerrainMapService.DrawFaces(db, faces, opt, legend, "Pendientes (%)", at);
                CadUtil.Msg(n + " caras 3D dibujadas en la capa " + opt.Layer + ".");
            }
            else
            {
                var img = TriangleRaster.Render(t, colors, opt.PixelSize, TinRaster.DefaultMaxPixels, out int cols, out int rows, out var wf, out double used);
                if (used > opt.PixelSize + 1e-12) CadUtil.Msg("Aviso: se usa un píxel de " + F(used) + " m (tope de 4 millones de píxeles).");
                string path = TerrainMapService.OutputPath(db, s, so.Direction == SlopeDirection.Max ? "slope" : "slope_direction");
                MapImage.WriteRgb(path, cols, rows, MapImage.RgbFromColors(img), wf);
                TerrainMapService.InsertImage(db, path, wf, cols, rows, opt.Layer, opt.CleanLayer, opt.Transparency);
                CadUtil.Msg("Imagen " + path + " insertada en la capa " + opt.Layer + ".");
            }
            if (opt.ZoneContours)
            {
                var zc = new int[t.Count];
                for (int i = 0; i < zc.Length; i++) zc[i] = r.Class[i] < 0 ? -1 : (r.IsNegative[i] ? 1000 : 0) + r.Class[i];
                var zones = ZoneContours.Build(t, zc);
                Func<int, PaletteInterval> of = c => c >= 1000 ? so.Negative.Intervals[c - 1000] : so.Positive.Intervals[c];
                int nz = TerrainMapService.DrawZones(db, zones, of, opt.Layer, opt.CleanLayer);
                CadUtil.Msg(zones.Count + " zona(s) y " + nz + " contorno(s) dibujados.");
            }
        }

        [CommandMethod("ITCP", "ITMAPPEND", CommandFlags.Modal)]
        public void SlopeMapCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Surface(db); if (s == null) return;
                var opt = AppSettings.Current.TerrainMaps.Slope;
                if (!OptionsForm.Edit("Mapa de pendientes", ref opt, "Pendiente de cada triángulo (100·|∇z|), máxima o medida en una dirección: con signo, positiva si el terreno sube en esa dirección. Una malla se divide en triángulos por celda. Los triángulos fuera de la paleta (por ejemplo, de 100 % o más) quedan sin color.")) return;
                AppSettings.Current.TerrainMaps.Slope = opt; AppSettings.Save();
                RunSlope(db, s, opt);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ orientaciones

        internal static void RunAspect(Database db, ISurface s, MapAspectOptions opt)
        {
            var t = TerrainTriangles.From(s);
            var pal = TerrainMapService.LoadPalette(opt.PaletteFile) ?? DefaultPalettes.Aspect();
            var cls = AspectMap.Compute(t, pal, out int unc);
            var colors = cls.Select(c => c < 0 ? -1 : pal.Intervals[c].Color).ToArray();
            if (unc > 0) CadUtil.Msg("ATENCIÓN: " + unc + " triángulos sin color asignado.");
            var legend = new Palette();
            for (int i = 0; i < Math.Min(8, pal.Count); i++) legend.Intervals.Add(pal.Intervals[i]);
            if (opt.Output == SalidaMapa.Caras3D)
            {
                var faces = TerrainMapService.TriangleFaces(t, colors);
                if (!ConfirmFaces(faces.Count, opt.MaxFaces)) return;
                var at = AskLegend(opt.DrawLegend);
                int n = TerrainMapService.DrawFaces(db, faces, opt, legend, "Orientaciones", at);
                CadUtil.Msg(n + " caras 3D dibujadas en la capa " + opt.Layer + ".");
            }
            else
            {
                var img = TriangleRaster.Render(t, colors, opt.PixelSize, TinRaster.DefaultMaxPixels, out int cols, out int rows, out var wf, out double used);
                string path = TerrainMapService.OutputPath(db, s, "slope_dir");
                MapImage.WriteRgb(path, cols, rows, MapImage.RgbFromColors(img), wf);
                TerrainMapService.InsertImage(db, path, wf, cols, rows, opt.Layer, opt.CleanLayer, opt.Transparency);
                CadUtil.Msg("Imagen " + path + " insertada en la capa " + opt.Layer + ".");
            }
        }

        [CommandMethod("ITCP", "ITMAPDIR", CommandFlags.Modal)]
        public void AspectMapCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Surface(db); if (s == null) return;
                var opt = AppSettings.Current.TerrainMaps.Aspect;
                if (!OptionsForm.Edit("Mapa de direcciones de pendientes", ref opt, "Color de cada triángulo según su orientación: el acimut del descenso máximo en 8 sectores de 50 gon (N, NE, E, SE, S, SW, W, NW). Un triángulo horizontal no tiene orientación y queda sin color.")) return;
                AppSettings.Current.TerrainMaps.Aspect = opt; AppSettings.Save();
                RunAspect(db, s, opt);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ flechas

        internal static void RunArrows(Database db, ISurface s, MapArrowOptions opt)
        {
            var t = TerrainTriangles.From(s);
            var arrows = ArrowMap.Compute(t, opt.ScaleFactor, opt.Decimals);
            if (arrows.Count > 200000 && !Prompts.YesNo("Se dibujarán " + arrows.Count + " flechas. ¿Continuar?", false)) return;
            int n = TerrainMapService.DrawArrows(db, arrows, opt);
            CadUtil.Msg(n + " flechas dibujadas en la capa " + opt.Layer + " (" + (t.Count - n) + " triángulos horizontales o verticales sin flecha).");
        }

        [CommandMethod("ITCP", "ITMAPFLE", CommandFlags.Modal)]
        public void ArrowMapCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Surface(db); if (s == null) return;
                var opt = AppSettings.Current.TerrainMaps.Arrows;
                if (!OptionsForm.Edit("Mapa de flechas de pendientes", ref opt, "Una flecha por triángulo que apunta hacia el descenso máximo, con la pendiente en %. El texto y el giro son los de el programa de referencia; la posición y el tamaño de la flecha son de diseño propio de IM-Terra.")) return;
                AppSettings.Current.TerrainMaps.Arrows = opt; AppSettings.Save();
                RunArrows(db, s, opt);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ rugosidad

        internal static void RunRoughness(Database db, ISurface s, MapRoughnessOptions opt)
        {
            var g = TerrainMapService.NeedGrid(s, opt.PixelSize, out double used);
            var rough = Roughness.Compute(g);
            double min = double.MaxValue, max = double.MinValue; int valid = 0;
            foreach (float v in rough) if (!float.IsNaN(v)) { valid++; if (v < min) min = v; if (v > max) max = v; }
            if (valid == 0) { CadUtil.Msg("** La malla no tiene ninguna ventana 3×3 completa."); return; }
            var pal = TerrainMapService.LoadPalette(opt.PaletteFile) ?? Palette.Auto(min, max, opt.Intervals, DefaultPalettes.Base(opt.PaletteName), false);
            var colors = new int[rough.Length];
            int unc = 0;
            for (int i = 0; i < colors.Length; i++)
            {
                if (float.IsNaN(rough[i])) { colors[i] = -1; continue; }
                int k = pal.Classify(rough[i]);
                colors[i] = k >= 0 ? pal.Intervals[k].Color : -1;
                if (k < 0) unc++;
            }
            CadUtil.Msg("Rugosidad de " + F(min) + " a " + F(max) + " m en " + valid + " nodos" + (unc > 0 ? "; ATENCIÓN: " + unc + " nodos sin color asignado" : "") + ".");
            if (opt.Output == SalidaMapa.Caras3D) CadUtil.Msg("El mapa de rugosidad solo se dibuja como imagen.");
            string path = TerrainMapService.OutputPath(db, s, "roughness");
            var wf = MapImage.NodeWorldFile(g);
            MapImage.WriteRgb(path, g.Cols, g.Rows, MapImage.RgbFromColors(colors), wf);
            TerrainMapService.InsertImage(db, path, wf, g.Cols, g.Rows, opt.Layer, opt.CleanLayer, opt.Transparency);
            CadUtil.Msg("Imagen " + path + " insertada en la capa " + opt.Layer + ".");
            if (opt.SaveMde)
            {
                string mde = Path.ChangeExtension(path, ".MDE");
                MdeWriter.Write(mde, Roughness.ToGrid(g));
                CadUtil.Msg("Malla de rugosidad guardada en " + mde + ".");
            }
            var lp = AskLegend(opt.DrawLegend);
            if (lp.HasValue)
            {
                var o = new MapOptionsBase { Layer = opt.Layer, CleanLayer = false, LegendHeight = opt.LegendHeight, DrawLegend = true };
                TerrainMapService.DrawFaces(db, new List<MapFace>(), o, pal, "Rugosidad (m)", lp);
            }
        }

        [CommandMethod("ITCP", "ITMAPRUG", CommandFlags.Modal)]
        public void RoughnessMapCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Surface(db); if (s == null) return;
                var opt = AppSettings.Current.TerrainMaps.Roughness;
                if (!OptionsForm.Edit("Mapa de rugosidad", ref opt, "Rugosidad de cada nodo: máximo menos mínimo de las nueve cotas de su ventana 3×3 (como el mapa de rugosidad de el programa de referencia). Se dibuja como imagen georreferenciada; los bordes y los nodos junto a un hueco quedan sin dato.")) return;
                AppSettings.Current.TerrainMaps.Roughness = opt; AppSettings.Save();
                RunRoughness(db, s, opt);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ visibilidad

        static List<ViewshedObserver> PickObservers(Database db, MapViewshedOptions o)
        {
            var res = new List<ViewshedObserver>();
            ObjectId[] ids;
            if (o.ObserverSource == OrigenObservadores.Capa)
                ids = CadUtil.SelectAll(new TypedValue((int)DxfCode.Start, "INSERT"), new TypedValue((int)DxfCode.LayerName, o.ObserverLayer));
            else ids = Prompts.Select("Designe los puntos de observación (Intro: indicar coordenadas): ", "INSERT");
            if (ids != null && ids.Length > 0)
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var id in ids)
                    {
                        var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                        if (br == null || !PointService.IsPoint(tr, br)) continue;
                        var p = PointService.Read(tr, br);
                        res.Add(new ViewshedObserver(p.X, p.Y, o.ObserverHeight));
                    }
                    tr.Commit();
                }
                if (res.Count == 0) CadUtil.Msg("** Ninguno de los objetos es un punto de IM-Terra.");
                return res;
            }
            if (o.ObserverSource == OrigenObservadores.Capa) { CadUtil.Msg("** No hay puntos en la capa " + o.ObserverLayer + "."); return res; }
            while (Prompts.Point("Punto de observación " + (res.Count + 1) + " (Intro: terminar): ", out var p))
                res.Add(new ViewshedObserver(p.X, p.Y, o.ObserverHeight));
            return res;
        }

        internal static void RunViewshed(Database db, ISurface s, MapViewshedOptions opt)
        {
            var obs = NoPrompts ? ProbeObservers : PickObservers(db, opt);
            if (obs == null || obs.Count == 0) { CadUtil.Msg("** No hay puntos de observación: no se dibuja nada."); return; }
            var vo = new ViewshedOptions { MaxDistance = opt.MaxDistance, TargetHeight = opt.TargetHeight };
            vo.Observers.AddRange(obs);
            CadUtil.Msg("Calculando la visibilidad desde " + obs.Count + " punto(s)...");
            var res = Viewshed.Compute(s, vo, opt.PixelSize, out GridDem grid);
            int vis = TerrainMapService.AciToColor(opt.VisibleColor), hid = TerrainMapService.AciToColor(opt.HiddenColor);
            var colors = new int[res.Visible.Length];
            for (int i = 0; i < colors.Length; i++) colors[i] = res.Visible[i] ? vis : hid;
            string path = TerrainMapService.OutputPath(db, s, "viewshed");
            var wf = MapImage.NodeWorldFile(grid);
            MapImage.WriteRgb(path, grid.Cols, grid.Rows, MapImage.RgbFromColors(colors), wf);
            TerrainMapService.InsertImage(db, path, wf, grid.Cols, grid.Rows, opt.Layer, opt.CleanLayer, opt.Transparency);
            CadUtil.Msg("Área visible: " + res.VisibleArea.ToString("F0", Inv) + " m² (" + res.VisiblePercent.ToString("F2", Inv) + " %)");
            CadUtil.Msg("Área oculta: " + res.HiddenArea.ToString("F0", Inv) + " m² (" + (100 - res.VisiblePercent).ToString("F2", Inv) + " %)");
            CadUtil.Msg("Imagen " + path + " insertada en la capa " + opt.Layer + ".");
        }

        [CommandMethod("ITCP", "ITMAPVIS", CommandFlags.Modal)]
        public void ViewshedMapCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Surface(db); if (s == null) return;
                var opt = AppSettings.Current.TerrainMaps.Viewshed;
                if (!OptionsForm.Edit("Mapa de visibilidad", ref opt, "Zonas visibles desde uno o varios puntos (unión de todos), con el algoritmo de GDAL que usa el programa de referencia. Una triangulación se convierte antes en un ráster de 1 m. Verde: visible; rojo: oculto o sin dato.")) return;
                AppSettings.Current.TerrainMaps.Viewshed = opt; AppSettings.Save();
                RunViewshed(db, s, opt);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITLINVIS", CommandFlags.Modal)]
        public void SightLineCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Surface(db); if (s == null) return;
                var opt = AppSettings.Current.TerrainMaps.SightLine;
                if (!OptionsForm.Edit("Línea de visibilidad", ref opt, "Línea entre el observador y cada destino, dibujada en dos colores según se vea o no el terreno. Método de diseño propio de IM-Terra (el programa de referencia no se observó).")) return;
                AppSettings.Current.TerrainMaps.SightLine = opt; AppSettings.Save();
                if (!Prompts.Point("Punto del observador: ", out var o)) return;
                if (!s.TryGetZ(o.X, o.Y, out _)) { CadUtil.Msg("** El observador queda fuera de la superficie."); return; }
                int total = 0;
                while (Prompts.Point("Punto hacia el que calcular (Intro: terminar): ", out var d, o))
                {
                    var runs = SightLine.Compute(s, o.X, o.Y, opt.EyeHeight, d.X, d.Y, opt.Interval, opt.TargetHeight);
                    if (runs.Count == 0) { CadUtil.Msg("** Sin tramos sobre la superficie."); continue; }
                    int n = TerrainMapService.DrawSightLine(db, runs, opt);
                    total += n;
                    double vis = runs.Where(r => r.Visible).Sum(r => Length(r)), all = runs.Sum(r => Length(r));
                    CadUtil.Msg(n + " tramo(s): " + (all > 0 ? (100 * vis / all).ToString("F1", Inv) : "0") + " % visible.");
                    opt.CleanLayer = false;
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        static double Length(SightRun r)
        {
            double l = 0;
            for (int i = 1; i < r.Points.Count; i++)
                l += Math.Sqrt((r.Points[i].X - r.Points[i - 1].X) * (r.Points[i].X - r.Points[i - 1].X) + (r.Points[i].Y - r.Points[i - 1].Y) * (r.Points[i].Y - r.Points[i - 1].Y));
            return l;
        }

        // ------------------------------------------------------------------ sombras

        internal static void RunHillshade(Database db, ISurface s, MapHillshadeOptions opt)
        {
            var g = TerrainMapService.NeedGrid(s, opt.PixelSize, out double used);
            var hs = Hillshade.Compute(g, opt.Azimuth, opt.Altitude, opt.ZFactor);
            string path = TerrainMapService.OutputPath(db, s, "hillshade");
            var wf = MapImage.NodeWorldFile(g);
            MapImage.WriteGray(path, g.Cols, g.Rows, hs, wf);
            TerrainMapService.InsertImage(db, path, wf, g.Cols, g.Rows, opt.Layer, opt.CleanLayer, opt.Transparency);
            CadUtil.Msg("Imagen " + path + " insertada en la capa " + opt.Layer + " (azimut " + F(opt.Azimuth) + "°, altitud " + F(opt.Altitude) + "°).");
        }

        [CommandMethod("ITCP", "ITMAPSOMB", CommandFlags.Modal)]
        public void HillshadeMapCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Surface(db); if (s == null) return;
                var opt = AppSettings.Current.TerrainMaps.Hillshade;
                if (!OptionsForm.Edit("Mapa de sombras", ref opt, "Sombreado del relieve con una luz de azimut y altitud dados (la opción «Manual» de el programa de referencia). Imagen de 8 bits: 1 = sin luz, 255 = luz directa, 0 = sin dato. La luz por fecha y hora no está disponible.")) return;
                AppSettings.Current.TerrainMaps.Hillshade = opt; AppSettings.Save();
                RunHillshade(db, s, opt);
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
