using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Tramo de polilínea: recta (Bulge = 0) o arco (Bulge = tan(ángulo/4), positivo antihorario).</summary>
    public struct ArcSegment
    {
        public XYZ Start, End;
        public double Bulge;
    }

    /// <summary>Utilidades de polilíneas: bucles, recubrimientos, curvatura y ajuste de arcos.</summary>
    public static class PolylineTools
    {
        /// <summary>
        /// Elimina los bucles que se forman al desplazar una polilínea hacia el interior de curvas cerradas:
        /// si dos tramos no consecutivos se cortan, se suprime el lazo entre ellos.
        /// </summary>
        public static List<XYZ> RemoveLoops(IList<XYZ> pts, int lookahead = 400)
        {
            var res = pts.ToList();
            for (int i = 0; i < res.Count - 1; i++)
            {
                bool cut = true;
                while (cut)
                {
                    cut = false;
                    int jmax = Math.Min(res.Count - 1, i + lookahead);
                    for (int j = jmax - 1; j >= i + 2; j--) // el corte más lejano elimina el lazo completo
                    {
                        if (Intersect(res[i], res[i + 1], res[j], res[j + 1], out double t, out double u))
                        {
                            var x = Lerp(res[i], res[i + 1], t);
                            res.RemoveRange(i + 1, j - i);
                            res.Insert(i + 1, x);
                            cut = true;
                            break;
                        }
                    }
                }
            }
            return res;
        }

        static XYZ Lerp(XYZ a, XYZ b, double t) => new XYZ(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

        static bool Intersect(XYZ p1, XYZ p2, XYZ q1, XYZ q2, out double t, out double u)
        {
            double rx = p2.X - p1.X, ry = p2.Y - p1.Y, sx = q2.X - q1.X, sy = q2.Y - q1.Y;
            double den = rx * sy - ry * sx;
            t = u = 0;
            if (Math.Abs(den) < 1e-12) return false;
            double qx = q1.X - p1.X, qy = q1.Y - p1.Y;
            t = (qx * sy - qy * sx) / den;
            u = (qx * ry - qy * rx) / den;
            return t > 1e-9 && t < 1 - 1e-9 && u > 1e-9 && u < 1 - 1e-9;
        }

        /// <summary>
        /// Trocea un eje quitando las partes ya cubiertas: las que vuelven sobre un tramo anterior del propio eje
        /// (a menos de <paramref name="corridor"/> m) y las que caen dentro de alguno de los polígonos <paramref name="existing"/>
        /// (viales ya dibujados). Devuelve los trozos de al menos <paramref name="minLength"/> m.
        /// </summary>
        public static List<List<XYZ>> SplitCovered(IList<XYZ> axis, double corridor, IList<IList<XYZ>> existing, double minLength, out double removed)
        {
            var pts = axis.Count >= 2 ? RasterOps.Resample(axis, Math.Max(0.5, corridor / 3)) : axis.ToList();
            var cum = new double[pts.Count];
            for (int i = 1; i < pts.Count; i++) cum[i] = cum[i - 1] + Dist(pts[i], pts[i - 1]);
            var covered = new bool[pts.Count];
            double cell = Math.Max(corridor, 0.5);
            var hash = new Dictionary<long, List<int>>();
            long Key(double x, double y) => ((long)Math.Floor(x / cell) << 32) ^ (uint)(int)Math.Floor(y / cell);
            int lag = 0; // índice hasta el que se han añadido puntos al índice espacial
            for (int i = 0; i < pts.Count; i++)
            {
                // Sólo cuentan los puntos anteriores a más de 3 pasillos de recorrido (no los inmediatos ni los de una herradura)
                while (lag < i && cum[i] - cum[lag] > 3 * corridor)
                {
                    long k = Key(pts[lag].X, pts[lag].Y);
                    if (!hash.TryGetValue(k, out var l)) hash[k] = l = new List<int>();
                    l.Add(lag);
                    lag++;
                }
                int cx = (int)Math.Floor(pts[i].X / cell), cy = (int)Math.Floor(pts[i].Y / cell);
                for (int a = -1; a <= 1 && !covered[i]; a++)
                    for (int b = -1; b <= 1 && !covered[i]; b++)
                    {
                        long k = ((long)(cx + a) << 32) ^ (uint)(cy + b);
                        if (!hash.TryGetValue(k, out var l)) continue;
                        foreach (int j in l) if (Dist(pts[i], pts[j]) < corridor) { covered[i] = true; break; }
                    }
                if (!covered[i] && existing != null)
                    foreach (var poly in existing)
                        if (poly.Count >= 3 && SpotPlanner.PointInPolygon(poly, pts[i].X, pts[i].Y)) { covered[i] = true; break; }
            }
            var res = new List<List<XYZ>>();
            removed = 0;
            List<XYZ> cur = null;
            for (int i = 0; i < pts.Count; i++)
            {
                if (covered[i])
                {
                    if (i > 0) removed += cum[i] - cum[i - 1];
                    cur = null;
                    continue;
                }
                if (cur == null) { cur = new List<XYZ>(); res.Add(cur); }
                cur.Add(pts[i]);
            }
            return res.Where(p => p.Count >= 2 && RasterOps.Length(p) >= minLength).ToList();
        }

        static double Dist(XYZ a, XYZ b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        /// <summary>
        /// Radio con signo en cada punto (positivo = giro a la izquierda), por la circunferencia que pasa
        /// por los puntos a ±<paramref name="span"/> índices. double.PositiveInfinity en rectas.
        /// </summary>
        public static double[] SignedRadius(IList<XYZ> pts, int span)
        {
            var r = new double[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                int a = Math.Max(0, i - span), b = Math.Min(pts.Count - 1, i + span);
                if (b - a < 2 || a == i || b == i) { r[i] = double.PositiveInfinity; continue; }
                r[i] = SignedCircumradius(pts[a], pts[i], pts[b]);
            }
            return r;
        }

        static double SignedCircumradius(XYZ a, XYZ b, XYZ c)
        {
            double ab = Dist(a, b), bc = Dist(b, c), ca = Dist(c, a);
            double cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(cross) < 1e-9) return double.PositiveInfinity;
            return ab * bc * ca / (2 * cross); // = R · signo (cross = 2·área con signo)
        }

        /// <summary>
        /// Ajusta una sucesión de puntos con rectas y arcos de circunferencia que se desvían menos de
        /// <paramref name="tol"/> m (como trazar con polilínea - arco - segundo punto).
        /// </summary>
        public static List<ArcSegment> FitArcs(IList<XYZ> pts, double tol, double minRadius = 1.0)
        {
            var res = new List<ArcSegment>();
            int n = pts.Count;
            if (n < 2) return res;
            int i = 0;
            while (i < n - 1)
            {
                // Recta más larga posible
                int jl = i + 1;
                for (int j = i + 2, fails = 0; j < n && fails < 3; j++)
                {
                    if (LineFits(pts, i, j, tol)) { jl = j; fails = 0; } else fails++;
                }
                // Arco más largo posible
                int ja = -1; double bulgeA = 0;
                for (int j = i + 2, fails = 0; j < n && fails < 3; j++)
                {
                    if (ArcFits(pts, i, j, tol, minRadius, out double bulge)) { ja = j; bulgeA = bulge; fails = 0; } else fails++;
                }
                if (ja > jl + 1)
                {
                    res.Add(new ArcSegment { Start = pts[i], End = pts[ja], Bulge = bulgeA });
                    i = ja;
                }
                else
                {
                    res.Add(new ArcSegment { Start = pts[i], End = pts[jl], Bulge = 0 });
                    i = jl;
                }
            }
            return res;
        }

        /// <summary>
        /// Une los extremos de una línea a las líneas existentes cercanas (bordes de otros viales): si un extremo
        /// está a menos de <paramref name="tol"/> m de otra línea, se lleva al punto más próximo de ésta.
        /// Devuelve cuántos extremos se han unido.
        /// </summary>
        public static int SnapEnds(List<XYZ> line, IEnumerable<IList<XYZ>> targets, double tol)
        {
            if (line.Count < 2) return 0;
            int n = 0;
            foreach (int end in new[] { 0, line.Count - 1 })
            {
                var p = line[end];
                double best = tol; XYZ? to = null;
                foreach (var t in targets)
                    for (int i = 1; i < t.Count; i++)
                    {
                        var q = Closest(p, t[i - 1], t[i]);
                        double d = Dist(p, q);
                        if (d < best && d > 1e-6) { best = d; to = q; }
                    }
                if (to.HasValue) { line[end] = new XYZ(to.Value.X, to.Value.Y, p.Z); n++; }
            }
            return n;
        }

        static XYZ Closest(XYZ p, XYZ a, XYZ b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            double t = l2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            return new XYZ(a.X + t * dx, a.Y + t * dy, a.Z + t * (b.Z - a.Z));
        }

        /// <summary>
        /// Ajusta los puntos sólo con arcos tangentes entre sí (biarcos), como un camino dibujado con polilínea
        /// en modo arco: sin tramos rectos ni esquinas. Los puntos clave están sobre los datos, la tangente en cada
        /// uno es la del recorrido y entre dos claves hay dos arcos que se desvían menos de <paramref name="tol"/>.
        /// </summary>
        public static List<ArcSegment> FitTangentArcs(IList<XYZ> input, double tol, double maxSpan = 50)
        {
            var p = new List<XYZ>();
            foreach (var q in input)
                if (p.Count == 0 || Dist(p[p.Count - 1], q) > 1e-6) p.Add(q);
            var res = new List<ArcSegment>();
            int n = p.Count;
            if (n < 2) return res;
            var cum = new double[n];
            for (int k = 1; k < n; k++) cum[k] = cum[k - 1] + Dist(p[k], p[k - 1]);
            // Tangente del recorrido: diferencia centrada en unos 3 m
            double spacing = cum[n - 1] / (n - 1);
            int s = Math.Max(1, (int)Math.Round(1.5 / Math.Max(spacing, 1e-6)));
            var tx = new double[n]; var ty = new double[n];
            for (int k = 0; k < n; k++)
            {
                var a = p[Math.Max(0, k - s)]; var b = p[Math.Min(n - 1, k + s)];
                double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy);
                if (l < 1e-12) { dx = p[Math.Min(n - 1, k + 1)].X - p[Math.Max(0, k - 1)].X; dy = p[Math.Min(n - 1, k + 1)].Y - p[Math.Max(0, k - 1)].Y; l = Math.Max(1e-12, Math.Sqrt(dx * dx + dy * dy)); }
                tx[k] = dx / l; ty[k] = dy / l;
            }
            int i = 0;
            while (i < n - 1)
            {
                int best = i + 1;
                List<ArcSegment> bestArcs = Biarc(p[i], tx[i], ty[i], p[i + 1], tx[i + 1], ty[i + 1]) ?? new List<ArcSegment> { ArcFromTangent(p[i], tx[i], ty[i], p[i + 1]) };
                for (int j = i + 2, fails = 0; j < n && cum[j] - cum[i] <= maxSpan && fails < 3; j++)
                {
                    var arcs = Biarc(p[i], tx[i], ty[i], p[j], tx[j], ty[j]);
                    if (arcs != null && Deviation(arcs, p, i, j) <= tol) { best = j; bestArcs = arcs; fails = 0; }
                    else fails++;
                }
                foreach (var a in bestArcs) res.Add(a);
                i = best;
            }
            // Nada de tramos rectos: los casi rectos quedan como arcos de radio muy grande
            for (int k = 0; k < res.Count; k++)
                if (Math.Abs(res[k].Bulge) < 1e-4)
                    res[k] = new ArcSegment { Start = res[k].Start, End = res[k].End, Bulge = res[k].Bulge < 0 ? -1e-4 : 1e-4 };
            return res;
        }

        static double SignedAngle(double ax, double ay, double bx, double by) => Math.Atan2(ax * by - ay * bx, ax * bx + ay * by);

        /// <summary>Arco de a a b que sale con la tangente (tx, ty).</summary>
        static ArcSegment ArcFromTangent(XYZ a, double tx, double ty, XYZ b)
        {
            double th = 2 * SignedAngle(tx, ty, b.X - a.X, b.Y - a.Y);
            return new ArcSegment { Start = a, End = b, Bulge = Math.Tan(th / 4) };
        }

        /// <summary>Biarco de igual cuerda entre (p1, t1) y (p2, t2); null si no es razonable.</summary>
        static List<ArcSegment> Biarc(XYZ p1, double t1x, double t1y, XYZ p2, double t2x, double t2y)
        {
            double vx = p2.X - p1.X, vy = p2.Y - p1.Y, vv = vx * vx + vy * vy;
            if (vv < 1e-12) return null;
            double tx = t1x + t2x, ty = t1y + t2y, vt = vx * tx + vy * ty;
            double denom = 2 * (1 - (t1x * t2x + t1y * t2y));
            double d;
            if (denom < 1e-9)
            {
                double vt2 = vx * t2x + vy * t2y;
                if (Math.Abs(vt2) < 1e-9) return null;
                d = vv / (4 * vt2);
            }
            else d = (-vt + Math.Sqrt(vt * vt + denom * vv)) / denom;
            if (double.IsNaN(d) || d <= 0) return null;
            var pm = new XYZ((p1.X + p2.X + d * (t1x - t2x)) / 2, (p1.Y + p2.Y + d * (t1y - t2y)) / 2, (p1.Z + p2.Z) / 2);
            double th1 = 2 * SignedAngle(t1x, t1y, pm.X - p1.X, pm.Y - p1.Y);
            double th2 = 2 * SignedAngle(p2.X - pm.X, p2.Y - pm.Y, t2x, t2y);
            if (Math.Abs(th1) > Math.PI * 1.2 || Math.Abs(th2) > Math.PI * 1.2) return null;
            var res = new List<ArcSegment>();
            if (Dist(p1, pm) > 1e-6) res.Add(new ArcSegment { Start = p1, End = pm, Bulge = Math.Tan(th1 / 4) });
            if (Dist(pm, p2) > 1e-6) res.Add(new ArcSegment { Start = pm, End = p2, Bulge = Math.Tan(th2 / 4) });
            return res.Count > 0 ? res : null;
        }

        /// <summary>Máxima distancia de los puntos intermedios i..j a los arcos.</summary>
        static double Deviation(List<ArcSegment> arcs, IList<XYZ> p, int i, int j)
        {
            var poly = new List<XYZ>();
            foreach (var a in arcs)
            {
                var sp = Sample(a, 0.25);
                if (poly.Count > 0) sp.RemoveAt(0);
                poly.AddRange(sp);
            }
            double worst = 0;
            for (int k = i + 1; k < j; k++)
            {
                double best = double.MaxValue;
                for (int m = 1; m < poly.Count; m++) best = Math.Min(best, RasterOps.SegDist(p[k], poly[m - 1], poly[m]));
                worst = Math.Max(worst, best);
            }
            return worst;
        }

        /// <summary>Puntos de un tramo recto o de arco, separados como mucho <paramref name="step"/> m.</summary>
        public static List<XYZ> Sample(ArcSegment sg, double step)
        {
            var res = new List<XYZ>();
            double dx = sg.End.X - sg.Start.X, dy = sg.End.Y - sg.Start.Y, chord = Math.Sqrt(dx * dx + dy * dy);
            if (Math.Abs(sg.Bulge) < 1e-9 || chord < 1e-12) { res.Add(sg.Start); res.Add(sg.End); return res; }
            double theta = 4 * Math.Atan(sg.Bulge);
            double rad = chord / (2 * Math.Sin(Math.Abs(theta) / 2));
            double mx = (sg.Start.X + sg.End.X) / 2, my = (sg.Start.Y + sg.End.Y) / 2;
            double h = rad * Math.Cos(theta / 2);
            // Centro a la izquierda de la cuerda para bulge positivo (antihorario)
            double sgn = Math.Sign(sg.Bulge);
            double cx = mx - dy / chord * h * sgn, cy = my + dx / chord * h * sgn;
            double a0 = Math.Atan2(sg.Start.Y - cy, sg.Start.X - cx);
            int steps = Math.Max(2, Math.Min(2000, (int)Math.Ceiling(rad * Math.Abs(theta) / Math.Max(step, 1e-3))));
            for (int k = 0; k <= steps; k++)
            {
                double a = a0 + theta * k / steps;
                res.Add(new XYZ(cx + rad * Math.Cos(a), cy + rad * Math.Sin(a), sg.Start.Z + (sg.End.Z - sg.Start.Z) * k / steps));
            }
            return res;
        }

        static bool LineFits(IList<XYZ> p, int i, int j, double tol)
        {
            for (int k = i + 1; k < j; k++) if (RasterOps.SegDist(p[k], p[i], p[j]) > tol) return false;
            return true;
        }

        static bool ArcFits(IList<XYZ> p, int i, int j, double tol, double minRadius, out double bulge)
        {
            bulge = 0;
            int m = (i + j) / 2;
            var a = p[i]; var b = p[m]; var c = p[j];
            double d = 2 * (a.X * (b.Y - c.Y) + b.X * (c.Y - a.Y) + c.X * (a.Y - b.Y));
            if (Math.Abs(d) < 1e-9) return false;
            double a2 = a.X * a.X + a.Y * a.Y, b2 = b.X * b.X + b.Y * b.Y, c2 = c.X * c.X + c.Y * c.Y;
            double ux = (a2 * (b.Y - c.Y) + b2 * (c.Y - a.Y) + c2 * (a.Y - b.Y)) / d;
            double uy = (a2 * (c.X - b.X) + b2 * (a.X - c.X) + c2 * (b.X - a.X)) / d;
            double r = Math.Sqrt((a.X - ux) * (a.X - ux) + (a.Y - uy) * (a.Y - uy));
            if (r < minRadius || r > 1e5) return false;
            for (int k = i + 1; k < j; k++)
            {
                double rk = Math.Sqrt((p[k].X - ux) * (p[k].X - ux) + (p[k].Y - uy) * (p[k].Y - uy));
                if (Math.Abs(rk - r) > tol) return false;
            }
            // Ángulo central con signo de a a c pasando por b
            double angA = Math.Atan2(a.Y - uy, a.X - ux), angC = Math.Atan2(c.Y - uy, c.X - ux);
            double cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); // >0 antihorario
            double sweep = angC - angA;
            if (cross > 0) { while (sweep <= 0) sweep += 2 * Math.PI; }
            else { while (sweep >= 0) sweep -= 2 * Math.PI; }
            if (Math.Abs(sweep) > Math.PI * 1.5) return false; // evita arcos casi completos
            bulge = Math.Tan(sweep / 4);
            return true;
        }
    }
}
