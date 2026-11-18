using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Cruce de un recorrido con una curva de nivel.</summary>
    public struct Crossing
    {
        public int Curve;
        public double X, Y;
        /// <summary>Distancia a lo largo del recorrido.</summary>
        public double AlongPath;
        /// <summary>Distancia aproximada a lo largo de la curva (por sus vértices).</summary>
        public double AlongCurve;
        /// <summary>Seno del ángulo de cruce (1 = perpendicular, 0 = el recorrido va a lo largo de la curva).</summary>
        public double Sin;
    }

    /// <summary>
    /// Índice de los tramos de muchas curvas por celdas para calcular deprisa dónde las cortan unos recorridos
    /// (líneas de máxima pendiente, ejes de caminos). Sustituye miles de IntersectWith de AutoCAD.
    /// </summary>
    public sealed class CrossingIndex
    {
        readonly List<XYZ[]> _curves;
        readonly List<double[]> _cum;
        readonly double _cell;
        readonly Dictionary<long, List<long>> _grid = new Dictionary<long, List<long>>(); // (curva << 32) | tramo

        public CrossingIndex(IList<IList<XYZ>> curves, double cell = 25)
        {
            _cell = Math.Max(1, cell);
            _curves = curves.Select(c => c.ToArray()).ToList();
            _cum = new List<double[]>();
            for (int ci = 0; ci < _curves.Count; ci++)
            {
                var c = _curves[ci];
                var cum = new double[c.Length];
                for (int k = 1; k < c.Length; k++) cum[k] = cum[k - 1] + Math.Sqrt(Sq(c[k].X - c[k - 1].X) + Sq(c[k].Y - c[k - 1].Y));
                _cum.Add(cum);
                for (int k = 1; k < c.Length; k++)
                {
                    long code = ((long)ci << 32) | (uint)(k - 1);
                    foreach (long key in Cells(c[k - 1], c[k]))
                    {
                        if (!_grid.TryGetValue(key, out var l)) _grid[key] = l = new List<long>();
                        l.Add(code);
                    }
                }
            }
        }

        static double Sq(double v) => v * v;

        IEnumerable<long> Cells(XYZ a, XYZ b)
        {
            int i0 = (int)Math.Floor(Math.Min(a.X, b.X) / _cell), i1 = (int)Math.Floor(Math.Max(a.X, b.X) / _cell);
            int j0 = (int)Math.Floor(Math.Min(a.Y, b.Y) / _cell), j1 = (int)Math.Floor(Math.Max(a.Y, b.Y) / _cell);
            for (int i = i0; i <= i1; i++)
                for (int j = j0; j <= j1; j++)
                    yield return ((long)i << 32) ^ (uint)j;
        }

        /// <summary>Cruces del recorrido con las curvas, ordenados a lo largo del recorrido.</summary>
        public List<Crossing> Cross(IList<XYZ> path)
        {
            var res = new List<Crossing>();
            var seen = new HashSet<long>();
            double along = 0;
            for (int s = 1; s < path.Count; s++)
            {
                var a = path[s - 1]; var b = path[s];
                double segLen = Math.Sqrt(Sq(b.X - a.X) + Sq(b.Y - a.Y));
                seen.Clear();
                foreach (long key in Cells(a, b))
                {
                    if (!_grid.TryGetValue(key, out var l)) continue;
                    foreach (long code in l)
                    {
                        if (!seen.Add(code)) continue;
                        int ci = (int)(code >> 32), k = (int)(code & 0xffffffff);
                        var c = _curves[ci];
                        var p = c[k]; var q = c[k + 1];
                        double rx = b.X - a.X, ry = b.Y - a.Y, sx = q.X - p.X, sy = q.Y - p.Y;
                        double den = rx * sy - ry * sx;
                        if (Math.Abs(den) < 1e-12) continue;
                        double qx = p.X - a.X, qy = p.Y - a.Y;
                        double t = (qx * sy - qy * sx) / den, u = (qx * ry - qy * rx) / den;
                        // Intervalos semiabiertos: un cruce justo en un vértice cuenta una sola vez
                        if (t < 0 || t >= 1 || u < 0 || u >= 1) continue;
                        double segC = _cum[ci][k + 1] - _cum[ci][k];
                        res.Add(new Crossing
                        {
                            Curve = ci, X = a.X + t * rx, Y = a.Y + t * ry,
                            AlongPath = along + t * segLen, AlongCurve = _cum[ci][k] + u * segC,
                            Sin = Math.Abs(den) / Math.Max(1e-12, segLen * Math.Sqrt(sx * sx + sy * sy))
                        });
                    }
                }
                along += segLen;
            }
            res.Sort((x, y) => x.AlongPath.CompareTo(y.AlongPath));
            return res;
        }
    }

    /// <summary>Ejes de caminos a partir de sus dos bordes dibujados (polilíneas sueltas, sin emparejar).</summary>
    public static class RoadAxes
    {
        /// <summary>
        /// Para cada punto de cada borde busca, en el otro lado, el borde más próximo casi paralelo entre
        /// <paramref name="minWidth"/> y <paramref name="maxWidth"/> m; el eje pasa por los puntos medios.
        /// Lo que se obtiene desde los dos bordes del mismo camino se queda una sola vez.
        /// </summary>
        public static List<List<XYZ>> FromEdges(IList<IList<XYZ>> edges, double minWidth = 2.5, double maxWidth = 25, double step = 2, ISurface terrain = null)
        {
            // Entre los dos bordes de un camino el terreno es una plataforma: casi recta y con poca pendiente transversal.
            // Una cuneta o un talud entre un borde y otra línea no lo es.
            bool Platform(XYZ p, double qx, double qy)
            {
                if (terrain == null) return true;
                if (!terrain.TryGetZ(p.X, p.Y, out double z0) || !terrain.TryGetZ(qx, qy, out double z1)) return true;
                double w = Math.Sqrt(Sq(qx - p.X) + Sq(qy - p.Y));
                if (Math.Abs(z1 - z0) > 0.2 * w + 0.3) return false;
                for (int k = 1; k < 5; k++)
                {
                    double f = k / 5.0;
                    if (!terrain.TryGetZ(p.X + (qx - p.X) * f, p.Y + (qy - p.Y) * f, out double z)) continue;
                    if (Math.Abs(z - (z0 + (z1 - z0) * f)) > Math.Max(0.35, 0.05 * w)) return false;
                }
                return true;
            }
            var res = new List<List<XYZ>>();
            var lines = edges.Where(e => e.Count >= 2).Select(e => RasterOps.Resample(e, step)).ToList();
            // Índice de tramos de los bordes
            double cell = Math.Max(maxWidth, 5);
            var grid = new Dictionary<long, List<long>>();
            long Key(double x, double y) => ((long)Math.Floor(x / cell) << 32) ^ (uint)(int)Math.Floor(y / cell);
            for (int li = 0; li < lines.Count; li++)
                for (int k = 1; k < lines[li].Count; k++)
                {
                    var m = lines[li][k];
                    long key = Key(m.X, m.Y);
                    if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<long>();
                    l.Add(((long)li << 32) | (uint)(k - 1));
                }
            var accepted = new Dictionary<long, List<XYZ>>();
            bool Near(XYZ p, double d)
            {
                int ci = (int)Math.Floor(p.X / cell), cj = (int)Math.Floor(p.Y / cell);
                for (int a = -1; a <= 1; a++)
                    for (int b = -1; b <= 1; b++)
                        if (accepted.TryGetValue(((long)(ci + a) << 32) ^ (uint)(cj + b), out var l))
                            foreach (var q in l) if (Sq(q.X - p.X) + Sq(q.Y - p.Y) < d * d) return true;
                return false;
            }
            for (int li = 0; li < lines.Count; li++)
            {
                var l = lines[li];
                int first = res.Count;
                List<XYZ> cur = null;
                for (int k = 0; k < l.Count; k++)
                {
                    var p = l[k];
                    var t = Dir(l, k);
                    // Borde opuesto: el más cercano en perpendicular, casi paralelo, de otra polilínea o lejos en ésta
                    double best = double.MaxValue; XYZ? mate = null;
                    int ci = (int)Math.Floor(p.X / cell), cj = (int)Math.Floor(p.Y / cell);
                    for (int a = -1; a <= 1; a++)
                        for (int b = -1; b <= 1; b++)
                        {
                            if (!grid.TryGetValue(((long)(ci + a) << 32) ^ (uint)(cj + b), out var segs)) continue;
                            foreach (long code in segs)
                            {
                                int oli = (int)(code >> 32), ok = (int)(code & 0xffffffff);
                                if (oli == li && Math.Abs(ok - k) < maxWidth / step * 2) continue;
                                var s0 = lines[oli][ok]; var s1 = lines[oli][ok + 1];
                                double dx = s1.X - s0.X, dy = s1.Y - s0.Y, len = Math.Sqrt(dx * dx + dy * dy);
                                if (len < 1e-9) continue;
                                if (Math.Abs((dx * t.X + dy * t.Y) / len) < 0.8) continue; // no paralelo
                                double u = Math.Max(0, Math.Min(1, ((p.X - s0.X) * dx + (p.Y - s0.Y) * dy) / (len * len)));
                                double qx = s0.X + u * dx, qy = s0.Y + u * dy, d = Math.Sqrt(Sq(qx - p.X) + Sq(qy - p.Y));
                                if (d < minWidth || d > maxWidth || d >= best) continue;
                                // El otro borde debe quedar enfrente (en perpendicular), no por delante
                                if (Math.Abs(((qx - p.X) * t.X + (qy - p.Y) * t.Y) / d) > 0.5) continue;
                                if (!Platform(p, qx, qy)) continue;
                                best = d; mate = new XYZ(qx, qy, 0);
                            }
                        }
                    XYZ? mid = mate.HasValue ? new XYZ((p.X + mate.Value.X) / 2, (p.Y + mate.Value.Y) / 2, 0) : (XYZ?)null;
                    // Un eje ya trazado a menos de 4 m (el mismo camino visto desde otro borde, o una cuneta) no se repite
                    if (mid.HasValue && !Near(mid.Value, Math.Max(4, step * 1.5)))
                    {
                        if (cur == null) { cur = new List<XYZ>(); res.Add(cur); }
                        cur.Add(mid.Value);
                    }
                    else cur = null;
                }
                // Lo aceptado de este borde ya no se repite desde el borde de enfrente
                for (int ai = first; ai < res.Count; ai++)
                    foreach (var q in res[ai])
                    {
                        long key = ((long)Math.Floor(q.X / cell) << 32) ^ (uint)(int)Math.Floor(q.Y / cell);
                        if (!accepted.TryGetValue(key, out var al)) accepted[key] = al = new List<XYZ>();
                        al.Add(q);
                    }
            }
            return res.Where(a => a.Count >= 3).Select(a => RasterOps.SmoothLine(a, 2)).ToList();
        }

        static double Sq(double v) => v * v;

        static XYZ Dir(IList<XYZ> l, int k)
        {
            var a = l[Math.Max(0, k - 1)]; var b = l[Math.Min(l.Count - 1, k + 1)];
            double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
            return len < 1e-12 ? new XYZ(1, 0, 0) : new XYZ(dx / len, dy / len, 0);
        }
    }
}
