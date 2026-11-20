using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>
    /// Resuelve, antes de triangular, los cruces entre segmentos de rotura: en cada cruce propio se inserta un vértice (con la media de
    /// las cotas interpoladas de las dos roturas) y se dividen ambos segmentos; un extremo que cae sobre otro segmento (a menos de la
    /// tolerancia) lo divide en ese vértice; los tramos que quedan repetidos se unifican. Cada cruce se avisa con su posición.
    /// </summary>
    public static class BreaklineCrossings
    {
        public static void Resolve(BreaklineData d, double tolerance)
        {
            double tol = Math.Max(tolerance, 1e-6);
            int n = d.Segments.Count;
            if (n < 2) return;

            var minX = new double[n]; var maxX = new double[n]; var minY = new double[n]; var maxY = new double[n];
            for (int s = 0; s < n; s++)
            {
                var p = d.Vertices[d.Segments[s].A]; var q = d.Vertices[d.Segments[s].B];
                minX[s] = Math.Min(p.X, q.X) - tol; maxX[s] = Math.Max(p.X, q.X) + tol;
                minY[s] = Math.Min(p.Y, q.Y) - tol; maxY[s] = Math.Max(p.Y, q.Y) + tol;
            }
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (u, v) => minX[u].CompareTo(minX[v]));

            var splits = new List<double[]>[n]; // por segmento: pares (t, vértice)
            var crossAt = new Dictionary<CellKey, int>();
            int added = 0;
            for (int ii = 0; ii < n; ii++)
            {
                int s = order[ii];
                for (int jj = ii + 1; jj < n; jj++)
                {
                    int u = order[jj];
                    if (minX[u] > maxX[s]) break;
                    if (minY[u] > maxY[s] || maxY[u] < minY[s]) continue;
                    if (Intersect(d, s, u, tol, splits, crossAt)) added++;
                }
            }
            if (added == 0 && AllEmpty(splits)) return;

            // Reconstruir los segmentos con sus divisiones y quitar los tramos repetidos
            var newSegs = new List<BreakSegment>(n + added);
            var seen = new Dictionary<long, BreakSegment>();
            for (int s = 0; s < n; s++)
            {
                var seg = d.Segments[s];
                var chain = new List<int> { seg.A };
                if (splits[s] != null)
                {
                    splits[s].Sort((p, q) => p[0].CompareTo(q[0]));
                    foreach (var sp in splits[s])
                    {
                        int v = (int)sp[1];
                        if (chain[chain.Count - 1] != v && v != seg.B) chain.Add(v);
                    }
                }
                chain.Add(seg.B);
                for (int k = 0; k + 1 < chain.Count; k++)
                {
                    int a = chain[k], b = chain[k + 1];
                    if (a == b) continue;
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    BreakSegment prev;
                    if (seen.TryGetValue(key, out prev))
                    {
                        prev.Flags |= seg.Flags;
                        if (prev.Layer == null) { prev.Layer = seg.Layer; prev.Color = seg.Color; }
                        continue;
                    }
                    var ns = new BreakSegment { A = a, B = b, Layer = seg.Layer, Color = seg.Color, Flags = seg.Flags };
                    seen[key] = ns;
                    newSegs.Add(ns);
                }
            }
            d.Segments = newSegs;
        }

        static bool AllEmpty(List<double[]>[] splits)
        {
            foreach (var l in splits) if (l != null && l.Count > 0) return false;
            return true;
        }

        /// <summary>Estudia el par de segmentos y anota las divisiones. Devuelve verdadero si hubo un cruce propio.</summary>
        static bool Intersect(BreaklineData d, int s, int u, double tol, List<double[]>[] splits, Dictionary<CellKey, int> crossAt)
        {
            var S = d.Segments[s]; var U = d.Segments[u];
            var a = d.Vertices[S.A]; var b = d.Vertices[S.B]; var c = d.Vertices[U.A]; var e = d.Vertices[U.B];
            bool touched = false;

            // Extremos de un segmento que caen dentro del otro
            if (S.A != U.A && S.A != U.B) touched |= EndpointOn(d, u, S.A, a, c, e, tol, splits);
            if (S.B != U.A && S.B != U.B) touched |= EndpointOn(d, u, S.B, b, c, e, tol, splits);
            if (U.A != S.A && U.A != S.B) touched |= EndpointOn(d, s, U.A, c, a, b, tol, splits);
            if (U.B != S.A && U.B != S.B) touched |= EndpointOn(d, s, U.B, e, a, b, tol, splits);
            if (touched) return false;
            if (S.A == U.A || S.A == U.B || S.B == U.A || S.B == U.B) return false; // comparten un extremo: no hay cruce propio

            int o1 = GeomPredicates.Orient2D(c.X, c.Y, e.X, e.Y, a.X, a.Y);
            int o2 = GeomPredicates.Orient2D(c.X, c.Y, e.X, e.Y, b.X, b.Y);
            int o3 = GeomPredicates.Orient2D(a.X, a.Y, b.X, b.Y, c.X, c.Y);
            int o4 = GeomPredicates.Orient2D(a.X, a.Y, b.X, b.Y, e.X, e.Y);
            if (!(o1 * o2 < 0 && o3 * o4 < 0)) return false;

            // Punto de cruce (relativo a a, para conservar precisión)
            double rx = b.X - a.X, ry = b.Y - a.Y, sx = e.X - c.X, sy = e.Y - c.Y;
            double den = rx * sy - ry * sx;
            if (den == 0) return false;
            double t = ((c.X - a.X) * sy - (c.Y - a.Y) * sx) / den;     // posición en s
            double w = ((c.X - a.X) * ry - (c.Y - a.Y) * rx) / den;     // posición en u
            if (t <= 0 || t >= 1 || w <= 0 || w >= 1) return false;
            double x = a.X + t * rx, y = a.Y + t * ry;
            double zs = Interp(a, b, t), zu = Interp(c, e, w);
            double z;
            string note;
            if (double.IsNaN(zs)) { z = zu; note = ""; }
            else if (double.IsNaN(zu)) { z = zs; note = ""; }
            else if (Math.Abs(zs - zu) > 1e-6) { z = (zs + zu) / 2; note = "; las cotas de las dos roturas difieren (" + F(zs) + " y " + F(zu) + "): se ha tomado la media"; }
            else { z = zs; note = ""; }

            int vid;
            var key = new CellKey((long)Math.Round(x / tol), (long)Math.Round(y / tol));
            if (!crossAt.TryGetValue(key, out vid))
            {
                d.Vertices.Add(new BreakVertex { X = x, Y = y, Z = z, PointIndex = -1 });
                vid = d.Vertices.Count - 1;
                crossAt[key] = vid;
                d.Crossings.Add(new XYZ(x, y, double.IsNaN(z) ? 0 : z));
                d.Warnings.Add("Cruce de líneas de rotura en (" + F(x) + "; " + F(y) + ") con cota " + (double.IsNaN(z) ? "nula" : F(z)) +
                               ": se ha insertado un vértice" + note + ".");
            }
            Add(splits, s, t, vid);
            Add(splits, u, w, vid);
            return true;
        }

        /// <summary>Si el vértice p cae dentro del segmento target (entre sus extremos y a ≤ tol), lo divide en p.</summary>
        static bool EndpointOn(BreaklineData d, int target, int vertex, BreakVertex p, BreakVertex q0, BreakVertex q1, double tol, List<double[]>[] splits)
        {
            double dx = q1.X - q0.X, dy = q1.Y - q0.Y;
            double len2 = dx * dx + dy * dy;
            if (len2 == 0) return false;
            double t = ((p.X - q0.X) * dx + (p.Y - q0.Y) * dy) / len2;
            if (t <= 0 || t >= 1) return false;
            double px = q0.X + t * dx - p.X, py = q0.Y + t * dy - p.Y;
            if (px * px + py * py > tol * tol) return false;
            Add(splits, target, t, vertex);
            return true;
        }

        static void Add(List<double[]>[] splits, int s, double t, int v)
        {
            if (splits[s] == null) splits[s] = new List<double[]>();
            splits[s].Add(new[] { t, v });
        }

        static double Interp(BreakVertex p, BreakVertex q, double t)
        {
            if (p.HasZ && q.HasZ) return p.Z + t * (q.Z - p.Z);
            if (p.HasZ) return p.Z;
            if (q.HasZ) return q.Z;
            return double.NaN;
        }

        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        struct CellKey : IEquatable<CellKey>
        {
            readonly long _x, _y;
            public CellKey(long x, long y) { _x = x; _y = y; }
            public bool Equals(CellKey o) { return _x == o._x && _y == o._y; }
            public override bool Equals(object o) { return o is CellKey && Equals((CellKey)o); }
            public override int GetHashCode() { return unchecked((int)(_x * 73856093L ^ _y * 19349663L)); }
        }
    }
}
