using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Los puntos del dibujo en una rejilla para emparejarlos con vértices y tramos <b>en planta</b> (la cota no cuenta) sin comparar todos con todos
    /// (spec 051, T-2 y T-3). Con tolerancias de milímetros la celda es de 1 m.
    /// </summary>
    public sealed class RotPointMatch
    {
        readonly Dictionary<long, List<PointRecord>> _cells = new Dictionary<long, List<PointRecord>>();
        readonly double _cell;
        readonly List<PointRecord> _all = new List<PointRecord>();
        readonly Dictionary<PointRecord, int> _order = new Dictionary<PointRecord, int>();

        public double Tolerance { get; private set; }
        public int Count { get { return _all.Count; } }

        public RotPointMatch(IEnumerable<PointRecord> points, double tolerance)
        {
            Tolerance = Math.Max(0, tolerance);
            _cell = Math.Max(1.0, 4 * Tolerance);
            foreach (var p in points)
            {
                if (!_order.ContainsKey(p)) _order[p] = _all.Count;
                _all.Add(p);
                long key = Key(Cell(p.X), Cell(p.Y));
                List<PointRecord> list;
                if (!_cells.TryGetValue(key, out list)) _cells[key] = list = new List<PointRecord>();
                list.Add(p);
            }
        }

        long Cell(double v) { return (long)Math.Floor(v / _cell); }

        static long Key(long i, long j) { return (i << 32) ^ (j & 0xFFFFFFFFL); }

        IEnumerable<PointRecord> Around(long i, long j)
        {
            for (long a = i - 1; a <= i + 1; a++)
                for (long b = j - 1; b <= j + 1; b++)
                {
                    List<PointRecord> list;
                    if (_cells.TryGetValue(Key(a, b), out list))
                        foreach (var p in list) yield return p;
                }
        }

        /// <summary>El punto más cercano en planta a esa posición si está a la tolerancia o menos (el primero del dibujo si hay empate); <paramref name="others"/> cuenta los demás que también coinciden.</summary>
        public PointRecord Find(double x, double y, out int others)
        {
            others = 0;
            PointRecord best = null;
            double bd = double.MaxValue;
            double t2 = Tolerance * Tolerance;
            int index = int.MaxValue;
            int found = 0;
            foreach (var p in Around(Cell(x), Cell(y)))
            {
                double dx = p.X - x, dy = p.Y - y, d = dx * dx + dy * dy;
                if (d > t2) continue;
                found++;
                int order = _order[p];
                if (d < bd - 1e-18 || (Math.Abs(d - bd) <= 1e-18 && order < index)) { bd = d; best = p; index = order; }
            }
            if (found > 1) others = found - 1;
            return best;
        }

        public PointRecord Find(double x, double y) { int o; return Find(x, y, out o); }

        /// <summary>Si hay algún punto a la tolerancia o menos de esa posición.</summary>
        public bool Any(double x, double y)
        {
            double t2 = Tolerance * Tolerance;
            foreach (var p in Around(Cell(x), Cell(y)))
            {
                double dx = p.X - x, dy = p.Y - y;
                if (dx * dx + dy * dy <= t2) return true;
            }
            return false;
        }

        /// <summary>El punto cercano al tramo: cuánto avanza a lo largo (0 a 1) y a qué distancia en planta está.</summary>
        public sealed class Hit
        {
            public PointRecord Point;
            public double T, Distance;
        }

        /// <summary>Los puntos a la tolerancia o menos del tramo a–b en planta (incluidos los de los extremos), ordenados a lo largo del tramo.</summary>
        public List<Hit> AlongSegment(double ax, double ay, double bx, double by)
        {
            var res = new List<Hit>();
            double dx = bx - ax, dy = by - ay, len2 = dx * dx + dy * dy, len = Math.Sqrt(len2);
            var seen = new HashSet<PointRecord>();
            int steps = Math.Max(1, (int)Math.Ceiling(len / (_cell / 2)));
            long lastI = long.MinValue, lastJ = long.MinValue;
            for (int k = 0; k <= steps; k++)
            {
                double t = (double)k / steps;
                long ci = Cell(ax + dx * t), cj = Cell(ay + dy * t);
                if (ci == lastI && cj == lastJ) continue;
                lastI = ci; lastJ = cj;
                foreach (var p in Around(ci, cj))
                {
                    if (!seen.Add(p)) continue;
                    double u = len2 < 1e-24 ? 0 : ((p.X - ax) * dx + (p.Y - ay) * dy) / len2;
                    u = Math.Max(0, Math.Min(1, u));
                    double qx = ax + dx * u - p.X, qy = ay + dy * u - p.Y, d = Math.Sqrt(qx * qx + qy * qy);
                    if (d <= Tolerance) res.Add(new Hit { Point = p, T = u, Distance = d });
                }
            }
            res.Sort((m, n) => m.T.CompareTo(n.T));
            return res;
        }

        /// <summary>Los puntos que caen <b>dentro</b> del tramo (no en sus extremos), en orden y uno por posición.</summary>
        public List<PointRecord> OnSegment(XYZ a, XYZ b)
        {
            var res = new List<PointRecord>();
            PointRecord last = null;
            double t2 = Tolerance * Tolerance;
            foreach (var h in AlongSegment(a.X, a.Y, b.X, b.Y))
            {
                var p = h.Point;
                if (Near(p, a.X, a.Y, t2) || Near(p, b.X, b.Y, t2)) continue;
                if (last != null && Near(p, last.X, last.Y, t2)) continue;
                res.Add(p);
                last = p;
            }
            return res;
        }

        static bool Near(PointRecord p, double x, double y, double t2)
        {
            double dx = p.X - x, dy = p.Y - y;
            return dx * dx + dy * dy <= t2;
        }
    }
}
