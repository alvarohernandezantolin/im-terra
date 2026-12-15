using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    public class FlatSpotOptions
    {
        /// <summary>Pendiente máxima (%) para considerar el terreno llano.</summary>
        public double MaxSlopePercent = 5;
        /// <summary>Separación mínima entre cotas (m).</summary>
        public double Spacing = 30;
        /// <summary>Radio alrededor de la cota que también debe ser llano (m). 0 = automático (Spacing / 6).</summary>
        public double FlatRadius = 0;
        /// <summary>Paso de la malla de análisis (m). 0 = automático.</summary>
        public double SampleStep = 0;
        /// <summary>Máximo de cotas a colocar.</summary>
        public int MaxCount = 500;

        /// <summary>Detectar también pistas, caminos y bermas: franjas estrechas casi planas en terreno más inclinado.</summary>
        public bool IncludeRoads = true;
        /// <summary>Pendiente máxima de la pista (%), longitudinal incluida.</summary>
        public double RoadMaxSlopePercent = 12;
        /// <summary>Ancho mínimo de pista (m).</summary>
        public double RoadWidth = 4;
        /// <summary>El entorno debe ser al menos estos puntos (%) más inclinado que la pista.</summary>
        public double RoadContrastPercent = 10;
        /// <summary>Separación entre cotas en pistas (m). 0 = la misma que en zonas llanas.</summary>
        public double RoadSpacing = 0;
    }

    public class FlatSpot
    {
        public double X, Y, Z;
        /// <summary>Pendiente del entorno (%).</summary>
        public double Slope;
        /// <summary>Cota situada en una pista o camino (no en una zona llana amplia).</summary>
        public bool OnRoad;
    }

    /// <summary>
    /// Busca posiciones para cotas en las zonas de menor pendiente de una superficie
    /// (plataformas, explanadas) y en pistas, caminos y bermas, con una separación mínima entre ellas.
    /// </summary>
    public static class SpotPlanner
    {
        /// <param name="zone">Polígono que limita la búsqueda (null = toda la superficie).</param>
        /// <param name="existing">Cotas ya colocadas que se respetan al aplicar la separación.</param>
        public static List<FlatSpot> Find(ISurface s, IList<XYZ> zone, FlatSpotOptions o, IList<XYZ> existing = null)
        {
            var res = new List<FlatSpot>();
            if (s == null || o.Spacing <= 0) return res;

            // Extensión de la búsqueda
            var b = Bounds2.Empty;
            if (zone != null && zone.Count >= 3) foreach (var p in zone) b.Add(p.X, p.Y);
            else b = s.Bounds;
            if (b.IsEmpty) return res;
            var sb = s.Bounds;
            b.MinX = Math.Max(b.MinX, sb.MinX); b.MaxX = Math.Min(b.MaxX, sb.MaxX);
            b.MinY = Math.Max(b.MinY, sb.MinY); b.MaxY = Math.Min(b.MaxY, sb.MaxY);
            if (b.MinX >= b.MaxX || b.MinY >= b.MaxY) return res;

            double radius = o.FlatRadius > 0 ? o.FlatRadius : o.Spacing / 6;
            double roadRadius = Math.Max(o.RoadWidth / 2, 0.5);
            double step = o.SampleStep > 0 ? o.SampleStep : Math.Max(radius / 2, 0.25);
            if (o.IncludeRoads && o.SampleStep <= 0) step = Math.Min(step, roadRadius / 2);
            if (s is GridDem g) step = Math.Max(step, Math.Min(g.Dx, g.Dy));
            // Limitar el tamaño de la malla de análisis
            while ((b.Width / step + 1) * (b.Height / step + 1) > 4e6) step *= 1.5;
            int nx = (int)(b.Width / step) + 1, ny = (int)(b.Height / step) + 1;

            // Cota en cada nodo (NaN fuera de la zona o de la superficie)
            var z = new double[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    double x = b.MinX + i * step, y = b.MinY + j * step;
                    bool inside = zone == null || zone.Count < 3 || PointInPolygon(zone, x, y);
                    z[j * nx + i] = inside && s.TryGetZ(x, y, out double zz) ? zz : double.NaN;
                }

            // Zonas llanas: pendiente del terreno suavizado en el radio llano
            var flat = SmoothedSlope(z, nx, ny, NodesFor(radius, step), step);

            var flatCand = new List<int>();
            for (int k = 0; k < flat.Length; k++)
                if (!double.IsNaN(flat[k]) && flat[k] <= o.MaxSlopePercent) flatCand.Add(k);
            flatCand.Sort((a, c) => flat[a].CompareTo(flat[c]));

            // Pistas: pendiente casi plana en el ancho de la pista y entorno claramente más inclinado
            var roadCand = new List<int>();
            double[] road = null;
            if (o.IncludeRoads)
            {
                road = SmoothedSlope(z, nx, ny, NodesFor(roadRadius, step), step);
                double contextRadius = Math.Max(3 * o.RoadWidth, 10);
                var context = SmoothedSlope(z, nx, ny, NodesFor(contextRadius, step), step);
                for (int k = 0; k < road.Length; k++)
                {
                    if (double.IsNaN(road[k]) || double.IsNaN(context[k])) continue;
                    if (!double.IsNaN(flat[k]) && flat[k] <= o.MaxSlopePercent) continue; // ya es zona llana
                    if (road[k] <= o.RoadMaxSlopePercent && context[k] - road[k] >= o.RoadContrastPercent) roadCand.Add(k);
                }
                // La pendiente mínima está en el centro de la franja: se eligen primero esos nodos
                roadCand.Sort((a, c) => road[a].CompareTo(road[c]));
            }

            // Selección con separación mínima: primero zonas llanas, después pistas
            double roadSpacing = o.RoadSpacing > 0 ? o.RoadSpacing : o.Spacing;
            double cell = Math.Max(o.Spacing, roadSpacing);
            var hash = new Dictionary<long, List<XYZ>>();
            if (existing != null) foreach (var p in existing) AddHash(hash, p, cell);

            void Pick(List<int> cand, double[] sl, double spacing, bool onRoad)
            {
                foreach (int k in cand)
                {
                    if (res.Count >= o.MaxCount) return;
                    int i = k % nx, j = k / nx;
                    var p = new XYZ(b.MinX + i * step, b.MinY + j * step, z[k]);
                    if (double.IsNaN(p.Z) || TooClose(hash, p, spacing, cell)) continue;
                    AddHash(hash, p, cell);
                    res.Add(new FlatSpot { X = p.X, Y = p.Y, Z = p.Z, Slope = sl[k], OnRoad = onRoad });
                }
            }
            Pick(flatCand, flat, o.Spacing, false);
            if (road != null) Pick(roadCand, road, roadSpacing, true);
            return res;
        }

        /// <summary>
        /// Cotas a lo largo de ejes de pistas o caminos: en el inicio y cada <paramref name="interval"/> metros
        /// (con la cota de la superficie), respetando una distancia mínima a las existentes.
        /// </summary>
        public static List<FlatSpot> AlongLines(ISurface s, IEnumerable<IList<XYZ>> lines, double interval, double minDistance, IList<XYZ> existing = null)
        {
            var res = new List<FlatSpot>();
            if (interval <= 0) return res;
            double cell = Math.Max(minDistance, 1e-3);
            var hash = new Dictionary<long, List<XYZ>>();
            if (existing != null) foreach (var p in existing) AddHash(hash, p, cell);
            foreach (var line in lines)
            {
                if (line == null || line.Count < 2) continue;
                Alignment al;
                try { al = new Alignment(line); } catch { continue; }
                var stations = new List<double>();
                for (double d = 0; d <= al.Length + 1e-6; d += interval) stations.Add(d);
                // Final de la pista si el último tramo es largo
                if (al.Length - stations[stations.Count - 1] > interval / 2) stations.Add(al.Length);
                foreach (double d in stations)
                {
                    al.PointAt(d, out double x, out double y, out _, out _);
                    if (!s.TryGetZ(x, y, out double zz)) continue;
                    var p = new XYZ(x, y, zz);
                    if (minDistance > 0 && TooClose(hash, p, minDistance, cell)) continue;
                    AddHash(hash, p, cell);
                    res.Add(new FlatSpot { X = x, Y = y, Z = zz, OnRoad = true });
                }
            }
            return res;
        }

        static int NodesFor(double radius, double step) => Math.Max(1, (int)Math.Ceiling(radius / step));

        /// <summary>
        /// Pendiente (%) del terreno suavizado con la media en ±r nodos y diferencias con base ±r
        /// (equivale a la pendiente del plano medio del entorno). Robusta frente a la rugosidad de los modelos del terreno de dron;
        /// cerca de un talud la media incluye parte del talud y la pendiente sube.
        /// </summary>
        static double[] SmoothedSlope(double[] z, int nx, int ny, int r, double step)
        {
            var zs = MeanFilter(MeanFilter(z, nx, ny, r, true), nx, ny, r, false);
            var slope = new double[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    if (i < r || j < r || i >= nx - r || j >= ny - r || double.IsNaN(zs[k])) { slope[k] = double.NaN; continue; }
                    double zl = zs[k - r], zr = zs[k + r], zd = zs[k - r * nx], zu = zs[k + r * nx];
                    if (double.IsNaN(zl) || double.IsNaN(zr) || double.IsNaN(zd) || double.IsNaN(zu)) { slope[k] = double.NaN; continue; }
                    double gx = (zr - zl) / (2 * r * step), gy = (zu - zd) / (2 * r * step);
                    slope[k] = 100 * Math.Sqrt(gx * gx + gy * gy);
                }
            return slope;
        }

        /// <summary>Media móvil separable (ventana 2r+1); NaN si algún valor de la ventana es NaN o sale de la malla.</summary>
        static double[] MeanFilter(double[] src, int nx, int ny, int r, bool horizontal)
        {
            var dst = new double[src.Length];
            int len = horizontal ? nx : ny, lines = horizontal ? ny : nx;
            for (int line = 0; line < lines; line++)
            {
                // Suma deslizante a lo largo de la línea, contando NaN
                double sum = 0; int nan = 0;
                Func<int, double> at = t => horizontal ? src[line * nx + t] : src[t * nx + line];
                for (int t = 0; t < len; t++)
                {
                    double vin = at(t);
                    if (double.IsNaN(vin)) nan++; else sum += vin;
                    if (t - 2 * r - 1 >= 0)
                    {
                        double vout = at(t - 2 * r - 1);
                        if (double.IsNaN(vout)) nan--; else sum -= vout;
                    }
                    int c = t - r; // centro de la ventana [t-2r, t]
                    if (c < 0) continue;
                    int idx = horizontal ? line * nx + c : c * nx + line;
                    dst[idx] = (t - 2 * r < 0 || nan > 0) ? double.NaN : sum / (2 * r + 1);
                }
                for (int c = Math.Max(0, len - r); c < len; c++)
                    dst[horizontal ? line * nx + c : c * nx + line] = double.NaN;
            }
            return dst;
        }

        static void AddHash(Dictionary<long, List<XYZ>> h, XYZ p, double cell)
        {
            long k = ((long)Math.Floor(p.X / cell) << 32) ^ (uint)(int)Math.Floor(p.Y / cell);
            if (!h.TryGetValue(k, out var l)) h[k] = l = new List<XYZ>();
            l.Add(p);
        }

        /// <summary>¿Hay algún punto a menos de <paramref name="d"/>? (requiere d ≤ tamaño de celda)</summary>
        static bool TooClose(Dictionary<long, List<XYZ>> h, XYZ p, double d, double cell)
        {
            int cx = (int)Math.Floor(p.X / cell), cy = (int)Math.Floor(p.Y / cell);
            double d2 = d * d;
            for (int a = -1; a <= 1; a++)
                for (int c = -1; c <= 1; c++)
                {
                    long k = ((long)(cx + a) << 32) ^ (uint)(cy + c);
                    if (!h.TryGetValue(k, out var l)) continue;
                    foreach (var q in l)
                        if ((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y) < d2) return true;
                }
            return false;
        }

        public static bool PointInPolygon(IList<XYZ> poly, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                double xi = poly[i].X, yi = poly[i].Y, xj = poly[j].X, yj = poly[j].Y;
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }
    }
}
