using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    public class TinBuildOptions
    {
        /// <summary>Longitud máxima de lado de triángulo (0 = sin límite). Evita triángulos alargados en el borde.</summary>
        public double MaxEdgeLength = 0;
        /// <summary>Tolerancia para considerar dos puntos coincidentes en planta.</summary>
        public double DuplicateTolerance = 0.001;
        /// <summary>Elimina triángulos con los tres vértices a la misma cota (típico al triangular curvas de nivel).</summary>
        public bool RemoveFlatTriangles = false;
    }

    public static class TinBuilder
    {
        public static Tin Build(IList<XYZ> points, TinBuildOptions opt, out int duplicates)
        {
            opt = opt ?? new TinBuildOptions();
            // Eliminar duplicados en planta
            var uniq = new List<XYZ>(points.Count);
            var seen = new HashSet<CellKey>();
            double tol = Math.Max(opt.DuplicateTolerance, 1e-6);
            duplicates = 0;
            foreach (var p in points)
            {
                if (double.IsNaN(p.Z) || double.IsNaN(p.X) || double.IsNaN(p.Y)) continue;
                var key = new CellKey((long)Math.Round(p.X / tol), (long)Math.Round(p.Y / tol));
                if (!seen.Add(key)) { duplicates++; continue; }
                uniq.Add(p);
            }
            if (uniq.Count < 3) throw new InvalidOperationException("Se necesitan al menos 3 puntos distintos para crear la superficie.");

            // Trasladar al centro para mejorar la precisión numérica (coordenadas UTM grandes)
            double ox = 0, oy = 0;
            foreach (var p in uniq) { ox += p.X; oy += p.Y; }
            ox /= uniq.Count; oy /= uniq.Count;
            var coords = new double[uniq.Count * 2];
            for (int i = 0; i < uniq.Count; i++)
            {
                coords[2 * i] = uniq[i].X - ox;
                coords[2 * i + 1] = uniq[i].Y - oy;
            }
            var d = new Delaunator(coords);

            var x = new double[uniq.Count];
            var y = new double[uniq.Count];
            var z = new double[uniq.Count];
            for (int i = 0; i < uniq.Count; i++) { x[i] = uniq[i].X; y[i] = uniq[i].Y; z[i] = uniq[i].Z; }

            double max2 = opt.MaxEdgeLength > 0 ? opt.MaxEdgeLength * opt.MaxEdgeLength : double.MaxValue;
            var tris = new List<int>(d.Triangles.Length);
            for (int t = 0; t < d.Triangles.Length; t += 3)
            {
                int a = d.Triangles[t], b = d.Triangles[t + 1], c = d.Triangles[t + 2];
                if (opt.MaxEdgeLength > 0 &&
                    (D2(x, y, a, b) > max2 || D2(x, y, b, c) > max2 || D2(x, y, c, a) > max2)) continue;
                if (opt.RemoveFlatTriangles && z[a] == z[b] && z[b] == z[c]) continue;
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            return new Tin(x, y, z, tris.ToArray());
        }

        struct CellKey : IEquatable<CellKey>
        {
            readonly long _x, _y;
            public CellKey(long x, long y) { _x = x; _y = y; }
            public bool Equals(CellKey o) => _x == o._x && _y == o._y;
            public override bool Equals(object o) => o is CellKey k && Equals(k);
            public override int GetHashCode() => unchecked((int)(_x * 73856093L ^ _y * 19349663L));
        }

        static double D2(double[] x, double[] y, int a, int b)
        {
            double dx = x[a] - x[b], dy = y[a] - y[b];
            return dx * dx + dy * dy;
        }
    }
}
