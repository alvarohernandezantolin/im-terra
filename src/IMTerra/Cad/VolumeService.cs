using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>
    /// Cubicación entre superficies en el CAD: traduce las opciones del diálogo al núcleo, calcula con progreso y Esc,
    /// y escribe los ficheros de resultados. El cálculo está en <c>IMTerra.Core</c> (VolumeEngine).
    /// </summary>
    public static class VolumeService
    {
        /// <summary>Opciones del diálogo → opciones del núcleo. Con la triangulación exacta se ignoran las que no admite.</summary>
        public static VolumeOptions ToCore(VolumeCadOptions c, List<List<XYZ>> contour)
        {
            bool grid = c.Method == MetodoCubicacion.Mallas;
            var o = new VolumeOptions
            {
                Method = grid ? VolumeMethod.Grid : VolumeMethod.ExactTin,
                CellSize = c.CellSize > 0 ? c.CellSize : double.NaN,
                MinDifference = c.MinDifference,
                UsePartialBorderCells = c.PartialBorderCells,
                CutFactor = c.CutFactor, FillFactor = c.FillFactor, InitialCut = c.InitialCut, InitialFill = c.InitialFill
            };
            if (!grid) return o;
            o.UseZFilter = c.UseZFilter; o.ZMin = c.ZMin; o.ZMax = c.ZMax;
            if (c.UseContour && contour != null && contour.Count > 0) { o.Contour = contour; o.TopsoilThickness = c.TopsoilThickness; }
            o.CutLayers = VolumeLayerText.Parse(c.CutLayers); o.FillLayers = VolumeLayerText.Parse(c.FillLayers);
            o.IdentifyZones = c.IdentifyZones; o.ZonePrefix = c.ZonePrefix; o.UseZoneMinArea = c.UseZoneMinArea; o.ZoneMinArea = c.ZoneMinArea; o.ZoneSeparate = c.ZoneSeparate;
            return o;
        }

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);

        /// <summary>Esc pulsado ahora mismo (el cálculo corre en el hilo de la interfaz: se mira la tecla, no el bucle de mensajes).</summary>
        static bool EscDown() => (GetAsyncKeyState(0x1B) & 0x8000) != 0;

        /// <summary>Función de progreso del núcleo: avisa cada 25 % si tarda y devuelve falso si se pulsa Esc.</summary>
        public static Func<double, bool> Progress()
        {
            var sw = Stopwatch.StartNew();
            long last = 0; int shown = 0;
            return p =>
            {
                long t = sw.ElapsedMilliseconds;
                if (t - last < 100) return true;
                last = t;
                if (EscDown()) return false;
                if (t > 2000 && p >= (shown + 1) * 0.25 && shown < 3)
                {
                    shown++;
                    CadUtil.Msg("Calculando... " + (int)(p * 100) + " % (Esc cancela)");
                }
                return true;
            };
        }

        /// <summary>Nombre para el informe: el de la superficie o el de su fichero.</summary>
        public static string Label(ISurface s)
        {
            if (s == null) return "";
            if (!string.IsNullOrEmpty(s.SourcePath)) return s.SourcePath;
            return string.IsNullOrEmpty(s.Name) ? "superficie del dibujo" : s.Name;
        }

        /// <summary>Informe en UTF-8 con marca de orden de bytes, junto con los resultados en CSV con el mismo nombre.</summary>
        public static void SaveReport(string txtPath, VolumeResult r, VolumeOptions o, string s1, string s2, DateTime when, bool overwriteCsv)
        {
            string text = VolumeReport.ToText(r, o, s1, s2, when);
            RoadText.WriteNewBytes(txtPath, WithBom(text), true);
            string csv = Path.ChangeExtension(txtPath, ".csv");
            VolumeReport.WriteResultsCsv(csv, r, o, s1, s2, when, overwriteCsv);
        }

        static byte[] WithBom(string text)
        {
            var enc = new UTF8Encoding(true);
            byte[] body = enc.GetBytes(text), bom = enc.GetPreamble(), all = new byte[bom.Length + body.Length];
            Buffer.BlockCopy(bom, 0, all, 0, bom.Length); Buffer.BlockCopy(body, 0, all, bom.Length, body.Length);
            return all;
        }

        // ------------------------------------------------------------------ mapa de volúmenes

        /// <summary>Número de caras que dibujaría el mapa (celdas con volumen y, si se pide, las sin volumen).</summary>
        public static long EstimateFaces(VolumeResult r, VolumeCadOptions o)
        {
            double cell = r.CellSize * (r.CellHeight > 0 ? r.CellHeight : r.CellSize);
            if (!(cell > 0)) return 0;
            return (long)Math.Ceiling((r.CutArea + r.FillArea + (o.DrawNoVolume ? r.NoVolumeArea : 0)) / cell);
        }

        /// <summary>
        /// Una cara 3D por celda (vértices en los nodos, cota de la segunda superficie), en la capa del desmonte o del terraplén y con el color
        /// de su clase de diferencia (cinco clases iguales entre 0 y el máximo de su tipo, como el programa de referencia). Vuelve a recorrer las celdas
        /// con el visitante, sin guardarlas en memoria. Devuelve el número de caras.
        /// </summary>
        public static int DrawMap(Database db, ISurface s1, ISurface s2, VolumeOptions core, VolumeResult res, VolumeCadOptions o, Point3d? legendAt, Func<double, bool> progress)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                string lc = CadUtil.CleanSymbolName(o.CutLayer), lf = CadUtil.CleanSymbolName(o.FillLayer);
                CadUtil.EnsureLayer(tr, db, lc, 7); CadUtil.EnsureLayer(tr, db, lf, 7);
                if (o.CleanMap) { CadUtil.EraseOnLayer(tr, db, lc); CadUtil.EraseOnLayer(tr, db, lf); }
                double hx = res.CellSize / 2, hy = (res.CellHeight > 0 ? res.CellHeight : res.CellSize) / 2;
                Action<VolumeCell> draw = c =>
                {
                    if (c.Class == VolumeClass.None && !o.DrawNoVolume) return;
                    string layer = c.Class == VolumeClass.Fill ? lf : lc;
                    short color = 8;
                    if (c.Class == VolumeClass.Cut) color = VolumePalette.DefaultCut[VolumePalette.ClassOf(c.Delta, res.MaxCutDelta)];
                    else if (c.Class == VolumeClass.Fill) color = VolumePalette.DefaultFill[VolumePalette.ClassOf(-c.Delta, res.MaxFillDelta)];
                    // Suroeste, noroeste, noreste, sureste; cota del nodo en la segunda superficie
                    var sw = Corner(s2, c.X - hx, c.Y - hy, c.Z2); var nw = Corner(s2, c.X - hx, c.Y + hy, c.Z2);
                    var ne = Corner(s2, c.X + hx, c.Y + hy, c.Z2); var se = Corner(s2, c.X + hx, c.Y - hy, c.Z2);
                    var face = new Face(sw, nw, ne, se, true, true, true, true) { Layer = layer, ColorIndex = color };
                    CadUtil.Add(tr, ms, face);
                    n++;
                };
                // Las zonas ya están calculadas: no se repiten en esta segunda pasada
                bool zones = core.IdentifyZones; core.IdentifyZones = false;
                try { VolumeEngine.Compute(s1, s2, core, draw, progress); }
                finally { core.IdentifyZones = zones; }
                if (legendAt.HasValue && o.DrawLegend) DrawLegend(tr, db, ms, legendAt.Value, res, o);
                tr.Commit();
            }
            return n;
        }

        static Point3d Corner(ISurface s, double x, double y, double fallback)
        {
            double z;
            return new Point3d(x, y, s.TryGetZ(x, y, out z) ? z : fallback);
        }

        /// <summary>
        /// Leyenda como la de el programa de referencia: marco, título «Diferencia de Cotas», «Desmonte» y «Terraplén» con cinco filas cada uno
        /// (cuadrado de color y rango «mín - máx» con dos decimales). Todo a escala de <see cref="VolumeCadOptions.LegendHeight"/> / 25.
        /// </summary>
        static void DrawLegend(Transaction tr, Database db, BlockTableRecord ms, Point3d at, VolumeResult res, VolumeCadOptions o)
        {
            string layer = CadUtil.CleanSymbolName(o.LegendLayer);
            CadUtil.EnsureLayer(tr, db, layer, 7);
            var style = CadUtil.EnsureTextStyle(tr, db, "Standard");
            double k = Math.Max(0.01, o.LegendHeight / 25.0), th = k;
            double x0 = at.X, y0 = at.Y;
            var frame = new Polyline();
            double fx0 = x0 - 1.2 * k, fx1 = x0 + 15 * k, fy0 = y0 - 23.6 * k, fy1 = y0 + 2.2 * k;
            frame.AddVertexAt(0, new Point2d(fx0, fy0), 0, 0, 0); frame.AddVertexAt(1, new Point2d(fx1, fy0), 0, 0, 0);
            frame.AddVertexAt(2, new Point2d(fx1, fy1), 0, 0, 0); frame.AddVertexAt(3, new Point2d(fx0, fy1), 0, 0, 0);
            frame.Closed = true; frame.Layer = layer;
            CadUtil.Add(tr, ms, frame);
            CadUtil.AddText(tr, db, ms, layer, style, "Diferencia de Cotas", new Point3d(x0, y0, 0), th, 0);
            Action<string, double, short[], double> block = (title, top, colors, max) =>
            {
                CadUtil.AddText(tr, db, ms, layer, style, title, new Point3d(x0 + 3 * k, top, 0), th, 0);
                var ranges = VolumePalette.Ranges(max);
                for (int i = 0; i < VolumePalette.Classes; i++)
                {
                    double y = top - (1.6 + 1.6 * i) * k;
                    var sq = new Face(new Point3d(x0, y, 0), new Point3d(x0, y + k, 0), new Point3d(x0 + k, y + k, 0), new Point3d(x0 + k, y, 0), true, true, true, true) { Layer = layer, ColorIndex = colors[i] };
                    CadUtil.Add(tr, ms, sq);
                    CadUtil.AddText(tr, db, ms, layer, style, ranges[i], new Point3d(x0 + 3 * k, y, 0), th, 0);
                }
            };
            block("Desmonte", y0 - 1.6 * k, VolumePalette.DefaultCut, res.MaxCutDelta);
            block("Terraplén", y0 - 12.8 * k, VolumePalette.DefaultFill, res.MaxFillDelta);
        }

        // ------------------------------------------------------------------ zonas

        /// <summary>
        /// Contorno (polilínea cerrada, solo los anillos exteriores, como el programa de referencia) y tabla de cada zona en la capa de zonas:
        /// identificador, «Volumen» y una fila por tipo (Desmonte, Terraplén y Neto; solo el tipo de la zona al separar).
        /// Devuelve el número de zonas dibujadas.
        /// </summary>
        public static int DrawZones(Database db, VolumeResult res, VolumeCadOptions o)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                string layer = CadUtil.CleanSymbolName(o.ZoneLayer);
                CadUtil.EnsureLayer(tr, db, layer, 2);
                var style = CadUtil.EnsureTextStyle(tr, db, "Standard");
                if (o.CleanZones) CadUtil.EraseOnLayer(tr, db, layer);
                foreach (var z in res.Zones)
                {
                    double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
                    foreach (var ring in z.Outline)
                    {
                        if (SignedArea(ring) <= 0) continue; // los huecos (islas sin volumen) no se dibujan
                        var pts = new List<Point2d>();
                        foreach (var p in ring) { pts.Add(new Point2d(p.X, p.Y)); minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y); }
                        var pl = CadUtil.AddPolyline(tr, ms, layer, pts, true);
                    }
                    if (minX > maxX) continue;
                    double h = Math.Max(1.0, Math.Min(2.0, Math.Round(Math.Sqrt(z.Area) / 20.0)));
                    double cx = (minX + maxX) / 2 - 6 * h, y = (minY + maxY) / 2 + 2 * h, step = 1.6 * h;
                    CadUtil.AddText(tr, db, ms, layer, style, z.Id, new Point3d(cx, y, 0), h, 0); y -= step;
                    CadUtil.AddText(tr, db, ms, layer, style, "Volumen", new Point3d(cx, y, 0), h, 0); y -= step;
                    // Sin separar, tres filas (como el programa de referencia, aunque una sea 0); al separar, solo la del tipo de la zona
                    bool all = !o.ZoneSeparate;
                    if (all || z.Kind == VolumeClass.Cut) { CadUtil.AddText(tr, db, ms, layer, style, "Desmonte  " + F3(z.Cut), new Point3d(cx, y, 0), h, 0); y -= step; }
                    if (all || z.Kind == VolumeClass.Fill) { CadUtil.AddText(tr, db, ms, layer, style, "Terraplén  " + F3(z.Fill), new Point3d(cx, y, 0), h, 0); y -= step; }
                    if (all) CadUtil.AddText(tr, db, ms, layer, style, "Neto  " + F3(z.Net), new Point3d(cx, y, 0), h, 0);
                    n++;
                }
                tr.Commit();
            }
            return n;
        }

        static string F3(double v) => (v == 0 ? 0.0 : v).ToString("F3", System.Globalization.CultureInfo.InvariantCulture);

        static double SignedArea(List<XYZ> ring)
        {
            double s = 0;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++) s += ring[j].X * ring[i].Y - ring[i].X * ring[j].Y;
            return s / 2;
        }
    }
}
