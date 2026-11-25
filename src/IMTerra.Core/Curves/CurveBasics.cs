using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Polilínea del núcleo (spec 022b): lista de vértices con cota y un indicador de cerrada. Los arcos se discretizan antes de entrar aquí.</summary>
    public sealed class CurveLine
    {
        public List<XYZ> Pts = new List<XYZ>();
        public bool Closed;
        public string Layer = "";

        public CurveLine() { }
        public CurveLine(IEnumerable<XYZ> pts, bool closed = false, string layer = "") { Pts.AddRange(pts); Closed = closed; Layer = layer; }
        public int Count => Pts.Count;

        public double Length2D()
        {
            double l = 0;
            for (int i = 1; i < Pts.Count; i++) l += CurveGeom.Dist(Pts[i - 1], Pts[i]);
            if (Closed && Pts.Count > 2) l += CurveGeom.Dist(Pts[Pts.Count - 1], Pts[0]);
            return l;
        }

        public CurveLine Copy() { return new CurveLine(Pts, Closed, Layer); }
    }

    /// <summary>Informe de una operación de edición de curvas.</summary>
    public sealed class CurveReport
    {
        public int Removed, Added, Joined, Cut, Unjoined;
        public List<XYZ> Marks = new List<XYZ>();
        public override string ToString() { return Removed + " vértices eliminados, " + Added + " añadidos, " + Joined + " uniones, " + Cut + " polilíneas cortadas"; }
    }

    /// <summary>Geometría común de las operaciones sobre curvas (distancias, cruces).</summary>
    public static class CurveGeom
    {
        public static double Dist(XYZ a, XYZ b) { double dx = a.X - b.X, dy = a.Y - b.Y; return Math.Sqrt(dx * dx + dy * dy); }

        /// <summary>Distancia perpendicular de p a la recta por a y b (a distancia a a si coinciden).</summary>
        public static double PerpDist(XYZ p, XYZ a, XYZ b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy);
            if (l < 1e-12) return Dist(p, a);
            return Math.Abs(dy * (p.X - a.X) - dx * (p.Y - a.Y)) / l;
        }

        public static double TriArea(XYZ a, XYZ b, XYZ c) { return Math.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) / 2; }

        public static XYZ Lerp(XYZ a, XYZ b, double t) { return new XYZ(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t); }

        /// <summary>Cruce en planta de los segmentos a1-a2 y b1-b2: parámetros t (en a) y u (en b) en [0, 1]; falso si son paralelos o no se cortan.</summary>
        public static bool Cross(XYZ a1, XYZ a2, XYZ b1, XYZ b2, out double t, out double u)
        {
            t = u = 0;
            double rx = a2.X - a1.X, ry = a2.Y - a1.Y, sx = b2.X - b1.X, sy = b2.Y - b1.Y;
            double den = rx * sy - ry * sx;
            if (Math.Abs(den) < 1e-12) return false;
            double qx = b1.X - a1.X, qy = b1.Y - a1.Y;
            t = (qx * sy - qy * sx) / den; u = (qx * ry - qy * rx) / den;
            return t >= -1e-9 && t <= 1 + 1e-9 && u >= -1e-9 && u <= 1 + 1e-9;
        }

        /// <summary>Vértices de la polilínea como segmentos (incluye el de cierre si es cerrada).</summary>
        public static List<XYZ> Cycle(CurveLine l)
        {
            var p = new List<XYZ>(l.Pts);
            if (l.Closed && p.Count > 1) p.Add(p[0]);
            return p;
        }
    }

    /// <summary>
    /// Generalización (spec 022b, RF-1): Douglas-Peucker (distancia perpendicular máxima) y Visvalingam (área efectiva). Siempre se conservan los extremos
    /// (en una cerrada, el primer vértice y el más alejado de él). La tolerancia propuesta es 0,0002 × la escala del dibujo ([APP] §29).
    /// </summary>
    public static class CurveGeneralize
    {
        public static double DefaultTolerance(double scale) { return 0.0002 * scale; }

        public static CurveLine DouglasPeucker(CurveLine line, double tolerance, out int removed)
        {
            if (tolerance < 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
            int n = line.Count;
            removed = 0;
            if (n <= 2 || (line.Closed && n <= 3)) return line.Copy();
            // una cerrada se trata como abierta con el primer vértice repetido al final y el más alejado como ancla
            var q = new List<XYZ>(line.Pts);
            if (line.Closed) q.Add(q[0]);
            int m = q.Count;
            var keep = new bool[m];
            keep[0] = keep[m - 1] = true;
            var stack = new Stack<int[]>();
            if (line.Closed)
            {
                int anchor = 1; double best = -1;
                for (int i = 1; i < n; i++) { double d = CurveGeom.Dist(q[0], q[i]); if (d > best) { best = d; anchor = i; } }
                keep[anchor] = true;
                stack.Push(new[] { 0, anchor }); stack.Push(new[] { anchor, m - 1 });
            }
            else stack.Push(new[] { 0, m - 1 });
            while (stack.Count > 0)
            {
                var s = stack.Pop();
                int a = s[0], b = s[1];
                if (b <= a + 1) continue;
                double max = -1; int mi = a;
                for (int i = a + 1; i < b; i++)
                {
                    double d = CurveGeom.PerpDist(q[i], q[a], q[b]);
                    if (d > max) { max = d; mi = i; }
                }
                if (max > tolerance) { keep[mi] = true; stack.Push(new[] { a, mi }); stack.Push(new[] { mi, b }); }
            }
            var pts = new List<XYZ>();
            for (int i = 0; i < n; i++) if (keep[i]) pts.Add(q[i]);
            removed = n - pts.Count;
            return new CurveLine(pts, line.Closed, line.Layer);
        }

        public static CurveLine Visvalingam(CurveLine line, double minArea, out int removed)
        {
            if (minArea < 0) throw new ArgumentOutOfRangeException(nameof(minArea));
            var idx = Enumerable.Range(0, line.Count).ToList();
            var p = line.Pts;
            removed = 0;
            int minKeep = line.Closed ? 3 : 2;
            while (idx.Count > minKeep)
            {
                int best = -1; double ba = double.MaxValue;
                int lo = line.Closed ? 0 : 1, hi = line.Closed ? idx.Count : idx.Count - 1;
                for (int k = lo; k < hi; k++)
                {
                    XYZ a = p[idx[(k + idx.Count - 1) % idx.Count]], b = p[idx[k]], c = p[idx[(k + 1) % idx.Count]];
                    double ar = CurveGeom.TriArea(a, b, c);
                    if (ar < ba) { ba = ar; best = k; }
                }
                if (best < 0 || ba >= minArea) break;
                idx.RemoveAt(best); removed++;
            }
            return new CurveLine(idx.Select(i => p[i]), line.Closed, line.Layer);
        }
    }

    /// <summary>Filtrado (spec 022b, RF-2): Túnel, Punto Medio y Segmento Interior (D-B: diseño propio donde el manual es ambiguo).</summary>
    public static class CurveFilter
    {
        /// <summary>
        /// Túnel: añade vértices cada <paramref name="addDist"/> en los segmentos más largos (0 = no añade) y elimina el vértice cuyas distancias a los
        /// vecinos no superan <paramref name="removeDist"/> y cuyo ángulo de desviación no supera <paramref name="angleDeg"/> (0 = no elimina).
        /// </summary>
        public static CurveLine Tunnel(CurveLine line, double addDist, double removeDist, double angleDeg, out int added, out int removed)
        {
            added = removed = 0;
            var pts = new List<XYZ>();
            var src = line.Pts;
            for (int i = 0; i < src.Count; i++)
            {
                pts.Add(src[i]);
                if (addDist > 0 && i + 1 < src.Count)
                {
                    double l = CurveGeom.Dist(src[i], src[i + 1]);
                    int parts = (int)Math.Ceiling(l / addDist - 1e-9);
                    for (int k = 1; k < parts; k++) { pts.Add(CurveGeom.Lerp(src[i], src[i + 1], (double)k / parts)); added++; }
                }
            }
            if (removeDist > 0 && angleDeg > 0)
            {
                var kept = new List<XYZ> { pts[0] };
                for (int i = 1; i < pts.Count - 1; i++)
                {
                    XYZ prev = kept[kept.Count - 1], cur = pts[i], next = pts[i + 1];
                    bool close = CurveGeom.Dist(prev, cur) <= removeDist && CurveGeom.Dist(cur, next) <= removeDist;
                    if (close && Deflection(prev, cur, next) <= angleDeg) { removed++; continue; }
                    kept.Add(cur);
                }
                kept.Add(pts[pts.Count - 1]);
                pts = kept;
            }
            return new CurveLine(pts, line.Closed, line.Layer);
        }

        static double Deflection(XYZ a, XYZ b, XYZ c)
        {
            double ux = b.X - a.X, uy = b.Y - a.Y, vx = c.X - b.X, vy = c.Y - b.Y;
            double lu = Math.Sqrt(ux * ux + uy * uy), lv = Math.Sqrt(vx * vx + vy * vy);
            if (lu < 1e-12 || lv < 1e-12) return 0;
            double cos = Math.Max(-1, Math.Min(1, (ux * vx + uy * vy) / (lu * lv)));
            return Math.Acos(cos) * 180 / Math.PI;
        }

        /// <summary>
        /// Punto Medio: subdivide los segmentos mayores que <paramref name="maxLen"/>, agrupa los tramos hasta sumar al menos <paramref name="minLen"/> y
        /// sustituye cada grupo por su punto medio; se conservan los dos extremos (D-B).
        /// </summary>
        public static CurveLine MidPoint(CurveLine line, double minLen, double maxLen)
        {
            if (minLen < 0 || maxLen <= 0 || maxLen < minLen) throw new ArgumentException("La longitud máxima debe ser mayor que la mínima.");
            var pts = new List<XYZ>();
            for (int i = 0; i < line.Count; i++)
            {
                pts.Add(line.Pts[i]);
                if (i + 1 < line.Count)
                {
                    int parts = (int)Math.Ceiling(CurveGeom.Dist(line.Pts[i], line.Pts[i + 1]) / maxLen - 1e-9);
                    for (int k = 1; k < parts; k++) pts.Add(CurveGeom.Lerp(line.Pts[i], line.Pts[i + 1], (double)k / parts));
                }
            }
            var res = new List<XYZ> { pts[0] };
            int s = 0; double acc = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                acc += CurveGeom.Dist(pts[i - 1], pts[i]);
                if (acc >= minLen && i < pts.Count - 1) { res.Add(CurveGeom.Lerp(pts[s], pts[i], 0.5)); s = i; acc = 0; }
            }
            res.Add(pts[pts.Count - 1]);
            return new CurveLine(res, line.Closed, line.Layer);
        }

        /// <summary>Segmento Interior: quita vértices (nunca los extremos) hasta que ningún segmento sea más corto que <paramref name="size"/> (D-B).</summary>
        public static CurveLine InteriorSegment(CurveLine line, double size, out int removed)
        {
            var pts = new List<XYZ>(line.Pts);
            removed = 0;
            while (pts.Count > 2)
            {
                int bestSeg = -1; double bl = size;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    double l = CurveGeom.Dist(pts[i], pts[i + 1]);
                    if (l < bl) { bl = l; bestSeg = i; }
                }
                if (bestSeg < 0) break;
                int a = bestSeg, b = bestSeg + 1, drop;
                if (a == 0) drop = b; else if (b == pts.Count - 1) drop = a;
                else drop = CurveGeom.TriArea(pts[a - 1], pts[a], pts[a + 1]) <= CurveGeom.TriArea(pts[b - 1], pts[b], pts[b + 1]) ? a : b;
                if (drop == 0 || drop == pts.Count - 1) break;
                pts.RemoveAt(drop); removed++;
            }
            return new CurveLine(pts, line.Closed, line.Layer);
        }
    }

    /// <summary>
    /// Suavizado (spec 022b, RF-3; D-A): spline de Catmull-Rom centrípeta que pasa por todos los vértices; el factor (1-10, por defecto 3) es el número de
    /// puntos por tramo. La cota se interpola con la misma spline (una curva de nivel conserva su cota).
    /// </summary>
    public static class CurveSmooth
    {
        public static CurveLine Apply(CurveLine line, double factor)
        {
            if (factor < 1 || factor > 10) throw new ArgumentOutOfRangeException(nameof(factor), "El factor de suavizado va de 1 a 10.");
            int k = (int)Math.Round(factor);
            var p = line.Pts;
            int n = p.Count;
            if (n < 3 || k <= 1) return line.Copy();
            var res = new List<XYZ>();
            int segs = line.Closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                XYZ p0 = At(p, i - 1, line.Closed), p1 = p[i], p2 = At(p, i + 1, line.Closed), p3 = At(p, i + 2, line.Closed);
                res.Add(p1);
                for (int s = 1; s < k; s++) res.Add(CatmullRom(p0, p1, p2, p3, (double)s / k));
            }
            if (!line.Closed) res.Add(p[n - 1]);
            return new CurveLine(res, line.Closed, line.Layer);
        }

        static XYZ At(List<XYZ> p, int i, bool closed)
        {
            int n = p.Count;
            if (closed) return p[((i % n) + n) % n];
            if (i < 0) return new XYZ(2 * p[0].X - p[1].X, 2 * p[0].Y - p[1].Y, 2 * p[0].Z - p[1].Z);
            if (i >= n) return new XYZ(2 * p[n - 1].X - p[n - 2].X, 2 * p[n - 1].Y - p[n - 2].Y, 2 * p[n - 1].Z - p[n - 2].Z);
            return p[i];
        }

        static double Knot(XYZ a, XYZ b) { return Math.Max(1e-9, Math.Pow(CurveGeom.Dist(a, b), 0.5)); }

        static XYZ CatmullRom(XYZ p0, XYZ p1, XYZ p2, XYZ p3, double u)
        {
            double t0 = 0, t1 = t0 + Knot(p0, p1), t2 = t1 + Knot(p1, p2), t3 = t2 + Knot(p2, p3);
            double t = t1 + (t2 - t1) * u;
            Func<XYZ, XYZ, double, double, double, XYZ> mix = (a, b, ta, tb, tt) => { double w = (tt - ta) / (tb - ta); return CurveGeom.Lerp(a, b, w); };
            XYZ a1 = mix(p0, p1, t0, t1, t), a2 = mix(p1, p2, t1, t2, t), a3 = mix(p2, p3, t2, t3, t);
            XYZ b1 = mix(a1, a2, t0, t2, t), b2 = mix(a2, a3, t1, t3, t);
            return mix(b1, b2, t1, t2, t);
        }
    }

    /// <summary>Discretizar (spec 022b, RF-10): añade vértices equidistantes en los segmentos más largos que el intervalo.</summary>
    public static class CurveDiscretize
    {
        public static CurveLine Apply(CurveLine line, double interval, out int added)
        {
            if (!(interval > 0)) throw new ArgumentOutOfRangeException(nameof(interval));
            added = 0;
            var res = new List<XYZ>();
            var src = CurveGeom.Cycle(line);
            for (int i = 0; i + 1 < src.Count; i++)
            {
                res.Add(src[i]);
                int parts = (int)Math.Ceiling(CurveGeom.Dist(src[i], src[i + 1]) / interval - 1e-9);
                for (int k = 1; k < parts; k++) { res.Add(CurveGeom.Lerp(src[i], src[i + 1], (double)k / parts)); added++; }
            }
            if (!line.Closed) res.Add(src[src.Count - 1]);
            else if (src.Count == 1) res.Add(src[0]);
            return new CurveLine(res, line.Closed, line.Layer);
        }
    }
}
