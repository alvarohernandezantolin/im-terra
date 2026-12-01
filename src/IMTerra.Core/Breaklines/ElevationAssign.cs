using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Busca puntos topográficos que coincidan en planta con un vértice.</summary>
    public sealed class PointIndex
    {
        readonly Dictionary<Tuple<long, long>, List<PointRecord>> _cells = new Dictionary<Tuple<long, long>, List<PointRecord>>();
        readonly double _tolerance;

        public PointIndex(IEnumerable<PointRecord> points, double tolerance)
        {
            _tolerance = tolerance;
            foreach (var p in points)
            {
                var key = Tuple.Create(Cell(p.X), Cell(p.Y));
                List<PointRecord> list;
                if (!_cells.TryGetValue(key, out list)) _cells[key] = list = new List<PointRecord>();
                list.Add(p);
            }
        }

        // celdas de 1 m: con tolerancias menores basta mirar la propia y las vecinas
        static long Cell(double v) { return (long)Math.Floor(v); }

        IEnumerable<PointRecord> At(double x, double y)
        {
            for (long i = Cell(x - _tolerance); i <= Cell(x + _tolerance); i++)
                for (long j = Cell(y - _tolerance); j <= Cell(y + _tolerance); j++)
                {
                    List<PointRecord> list;
                    if (!_cells.TryGetValue(Tuple.Create(i, j), out list)) continue;
                    foreach (var p in list)
                    {
                        double dx = p.X - x, dy = p.Y - y;
                        if (dx * dx + dy * dy <= _tolerance * _tolerance) yield return p;
                    }
                }
        }

        /// <summary>La cota del primer punto con cota que coincide.</summary>
        public bool TryZ(double x, double y, out double z)
        {
            foreach (var p in At(x, y))
                if (p.HasZ) { z = p.Z; return true; }
            z = 0;
            return false;
        }

        /// <summary>Si cada vértice cae sobre algún punto.</summary>
        public bool AllOn(IEnumerable<XYZ> vertices) { return vertices.All(v => At(v.X, v.Y).Any()); }
    }

    public sealed class ElevationResult
    {
        /// <summary>Una cota por vértice; <c>NaN</c> si se queda sin ella.</summary>
        public double[] Z;
        public int FromPoints, FromSurface, Interpolated, Missing;
    }

    /// <summary>Cotas de los vértices al «Convertir a 3D» (spec 050, RF-14 y RF-15): punto coincidente, superficie e interpolación, por este orden.</summary>
    public static class ElevationAssign
    {
        public static ElevationResult Assign(IList<XYZ> vertices, bool closed, PointIndex points, SurfaceZ surface, bool interpolate)
        {
            int n = vertices.Count;
            var res = new ElevationResult { Z = new double[n] };
            for (int i = 0; i < n; i++)
            {
                double z;
                if (points != null && points.TryZ(vertices[i].X, vertices[i].Y, out z)) { res.Z[i] = z; res.FromPoints++; }
                else if (surface != null && surface(vertices[i].X, vertices[i].Y, out z)) { res.Z[i] = z; res.FromSurface++; }
                else res.Z[i] = double.NaN;
            }
            if (interpolate) Interpolate(vertices, closed, res);
            res.Missing = res.Z.Count(double.IsNaN);
            return res;
        }

        /// <summary>
        /// Reparte por longitud en planta entre los vértices con cota; en una abierta, antes del primero y después del último se prolonga la pendiente
        /// del tramo contiguo ([APP] §66). Hacen falta dos cotas conocidas.
        /// </summary>
        static void Interpolate(IList<XYZ> v, bool closed, ElevationResult res)
        {
            int n = v.Count;
            var known = Enumerable.Range(0, n).Where(i => !double.IsNaN(res.Z[i])).ToList();
            if (known.Count < 2 || known.Count == n) return;
            var z = (double[])res.Z.Clone();
            var along = new double[n + 1];
            for (int i = 1; i <= n; i++) along[i] = along[i - 1] + CurveGeom.Dist(v[i - 1], v[i % n]);
            double total = along[n];

            for (int i = 0; i < n; i++)
            {
                if (!double.IsNaN(z[i])) continue;
                int next = known.FindIndex(k => k > i);
                int a, b;
                double at = along[i], from, to;
                if (closed)
                {
                    a = next <= 0 ? known[known.Count - 1] : known[next - 1];
                    b = next < 0 ? known[0] : known[next];
                    from = along[a]; to = along[b];
                    if (to <= from) to += total;
                    if (at < from) at += total;
                }
                else
                {
                    // fuera de los conocidos se usa la pareja del extremo
                    int j = next < 0 ? known.Count - 1 : Math.Max(1, next);
                    a = known[j - 1]; b = known[j];
                    from = along[a]; to = along[b];
                }
                double slope = to - from < 1e-12 ? 0 : (z[b] - z[a]) / (to - from);
                res.Z[i] = z[a] + slope * (at - from);
                res.Interpolated++;
            }
        }
    }
}
