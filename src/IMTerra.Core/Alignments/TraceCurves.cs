using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Dato con que se fija la curva tangente a dos rectas (spec 056, RF-5).</summary>
    public enum TraceCurveBy { Radius, Length, Chord, Tangent, Sagitta, Point }

    /// <summary>
    /// Vértice de dos rectas designadas (tomadas infinitas): la intersección, las direcciones de recorrido (de la primera hacia el
    /// vértice y del vértice hacia la segunda, por el lado de cada punto de designación), la deflexión y el sentido del giro.
    /// </summary>
    internal sealed class TraceCorner
    {
        public double Vx, Vy, D1x, D1y, D2x, D2y, Theta;
        /// <summary>+1 a derechas (horario), −1 a izquierdas.</summary>
        public int Sign;
        public double Az1 { get { return AxisMath.AzimuthGon(D1x, D1y); } }
        public double Az2 { get { return AxisMath.AzimuthGon(D2x, D2y); } }

        public static TraceCorner Of(TraceRef l1, TraceRef l2, string parallelMessage)
        {
            if (!l1.IsLine || !l2.IsLine) throw new TraceException("Seleccione una recta");
            double e1x = l1.X2 - l1.X1, e1y = l1.Y2 - l1.Y1, e2x = l2.X2 - l2.X1, e2y = l2.Y2 - l2.Y1;
            double n1 = Math.Sqrt(e1x * e1x + e1y * e1y), n2 = Math.Sqrt(e2x * e2x + e2y * e2y);
            if (n1 < 1e-9 || n2 < 1e-9) throw new TraceException("Seleccione una recta");
            e1x /= n1; e1y /= n1; e2x /= n2; e2y /= n2;
            double det = e1x * e2y - e1y * e2x;
            if (Math.Abs(det) < 1e-9) throw new TraceException(parallelMessage);
            double t = ((l2.X1 - l1.X1) * e2y - (l2.Y1 - l1.Y1) * e2x) / det;
            var c = new TraceCorner { Vx = l1.X1 + t * e1x, Vy = l1.Y1 + t * e1y };
            // dirección 1: del punto de designación (proyectado) hacia el vértice; dirección 2: del vértice hacia el de la segunda
            double s1 = (l1.PickX - c.Vx) * e1x + (l1.PickY - c.Vy) * e1y;
            if (Math.Abs(s1) < 1e-6) s1 = FarEnd(l1, c, e1x, e1y);
            double s2 = (l2.PickX - c.Vx) * e2x + (l2.PickY - c.Vy) * e2y;
            if (Math.Abs(s2) < 1e-6) s2 = FarEnd(l2, c, e2x, e2y);
            c.D1x = s1 < 0 ? e1x : -e1x; c.D1y = s1 < 0 ? e1y : -e1y;
            c.D2x = s2 > 0 ? e2x : -e2x; c.D2y = s2 > 0 ? e2y : -e2y;
            double dot = Math.Max(-1, Math.Min(1, c.D1x * c.D2x + c.D1y * c.D2y));
            c.Theta = Math.Acos(dot);
            if (c.Theta < 1e-9 || c.Theta > Math.PI - 1e-9) throw new TraceException(parallelMessage);
            c.Sign = c.D1x * c.D2y - c.D1y * c.D2x < 0 ? 1 : -1;
            return c;
        }

        static double FarEnd(TraceRef l, TraceCorner c, double ex, double ey)
        {
            double a = (l.X1 - c.Vx) * ex + (l.Y1 - c.Vy) * ey, b = (l.X2 - c.Vx) * ex + (l.Y2 - c.Vy) * ey;
            return Math.Abs(a) > Math.Abs(b) ? a : b;
        }
    }

    /// <summary>
    /// Curvas y rectas entre elementos (spec 056, RF-5 a RF-7): curva tangente a dos rectas por radio, longitud, cuerda, tangente,
    /// flecha (= sagita, D-7) o punto de paso; curva de radio dado tangente a recta-curva o a dos curvas (hasta 4 soluciones); y recta
    /// tangente a dos curvas. Devuelven la solución elegida por los puntos de designación (D-4).
    /// </summary>
    public static class TraceCurves
    {
        public const string Parallel = "Imposible calcular la curva: rectas paralelas";

        /// <summary>Radio de la curva tangente a dos rectas que forman la deflexión θ (rad) para el dato dado.</summary>
        public static double RadiusFor(TraceCurveBy by, double value, double theta)
        {
            if (!(value > 0)) throw new TraceException("El valor debe ser mayor que 0");
            switch (by)
            {
                case TraceCurveBy.Radius: return value;
                case TraceCurveBy.Length: return value / theta;
                case TraceCurveBy.Chord: return value / (2 * Math.Sin(theta / 2));
                case TraceCurveBy.Tangent: return value / Math.Tan(theta / 2);
                case TraceCurveBy.Sagitta: return value / (1 - Math.Cos(theta / 2));
            }
            throw new ArgumentException("dato no válido");
        }

        /// <summary>Curva tangente a dos rectas (RF-5). Con <see cref="TraceCurveBy.Point"/> pasa por (px, py).</summary>
        public static TraceSolution ArcTangent(TraceRef l1, TraceRef l2, TraceCurveBy by, double value, double px = 0, double py = 0)
        {
            var c = TraceCorner.Of(l1, l2, Parallel);
            double r, t;
            if (by == TraceCurveBy.Point) r = RadiusThrough(c, px, py, out t);
            else { r = RadiusFor(by, value, c.Theta); t = r * Math.Tan(c.Theta / 2); }
            var s = new TraceSolution
            {
                T1x = c.Vx - t * c.D1x, T1y = c.Vy - t * c.D1y, T2x = c.Vx + t * c.D2x, T2y = c.Vy + t * c.D2y,
            };
            s.New.Add(TraceElement.NewArc(s.T1x, s.T1y, c.Az1, c.Sign * r, r * c.Theta));
            if (!TraceFit.Fit(s, l1, c.Az1, l2, c.Az2)) throw new TraceException("No hay soluciones: la curva no cabe en las rectas");
            s.Message = Report(s.New[0]);
            return s;
        }

        /// <summary>Radio de la circunferencia tangente a las dos rectas que pasa por el punto, con el punto sobre el arco entre las tangencias.</summary>
        static double RadiusThrough(TraceCorner c, double px, double py, out double tangent)
        {
            double bx = -c.D1x + c.D2x, by = -c.D1y + c.D2y, bn = Math.Sqrt(bx * bx + by * by);
            bx /= bn; by /= bn;
            double beta = (Math.PI - c.Theta) / 2, cb = Math.Cos(beta), sb = Math.Sin(beta);
            double qx = px - c.Vx, qy = py - c.Vy;
            // el punto no puede estar sobre ninguna de las dos rectas
            if (Math.Abs(qx * c.D1y - qy * c.D1x) < 1e-6 || Math.Abs(qx * c.D2y - qy * c.D2x) < 1e-6) throw new TraceException("El punto pertenece a una recta");
            double w = qx * bx + qy * by, q2 = qx * qx + qy * qy;
            double a = cb * cb, disc = w * w - a * q2;
            if (disc < 0) throw new TraceException("No hay soluciones");
            foreach (double d in new[] { (w + Math.Sqrt(disc)) / a, (w - Math.Sqrt(disc)) / a })
            {
                if (!(d > 0)) continue;
                double cx = c.Vx + d * bx, cy = c.Vy + d * by, r = d * sb;
                // el punto debe quedar en el arco que mira al vértice: ángulo con (V − c) ≤ θ/2
                double ux = px - cx, uy = py - cy, vx = c.Vx - cx, vy = c.Vy - cy;
                double cosang = (ux * vx + uy * vy) / (Math.Sqrt(ux * ux + uy * uy) * Math.Sqrt(vx * vx + vy * vy));
                if (cosang >= Math.Cos(c.Theta / 2) - 1e-9) { tangent = d * cb; return r; }
            }
            throw new TraceException("No hay soluciones");
        }

        internal static string F(double v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }

        internal static string Report(TraceElement e)
        {
            if (e.Kind == TraceKind.Line) return "Recta L=" + F(e.Length);
            if (e.Kind == TraceKind.Arc) return "Curva R=" + F(Math.Abs(e.Radius)) + " L=" + F(e.Length);
            return "Clotoide A=" + F(e.A) + " L=" + F(e.Length);
        }

        /// <summary>Todas las curvas de radio R tangentes a las dos referencias (recta-curva o curva-curva; RF-6), de mejor a peor.</summary>
        public static List<TraceSolution> ArcBetweenCandidates(TraceRef r1, TraceRef r2, double radius)
        {
            radius = Math.Abs(radius);
            if (!(radius > 0)) throw new TraceException("El radio debe ser mayor que 0");
            if (r1.IsLine && r2.IsLine) return new List<TraceSolution> { ArcTangent(r1, r2, TraceCurveBy.Radius, radius) };
            if (!r1.IsLine && !r2.IsLine && Math.Abs(r1.Cx - r2.Cx) < 1e-9 && Math.Abs(r1.Cy - r2.Cy) < 1e-9 && Math.Abs(r1.R - r2.R) < 1e-9)
                throw new TraceException("Las curvas deben ser distintas");
            var res = new List<TraceSolution>();
            foreach (var c in Centers(r1, r2, radius))
            {
                double t1x, t1y, t2x, t2y;
                TangentPoint(r1, c[0], c[1], radius, out t1x, out t1y);
                TangentPoint(r2, c[0], c[1], radius, out t2x, out t2y);
                if (Math.Abs(t1x - t2x) < 1e-6 && Math.Abs(t1y - t2y) < 1e-6) continue;
                double a1 = Math.Atan2(t1y - c[1], t1x - c[0]), a2 = Math.Atan2(t2y - c[1], t2x - c[0]);
                foreach (bool cw in new[] { true, false })
                {
                    double span = cw ? TraceBuild.Norm2Pi(a1 - a2) : TraceBuild.Norm2Pi(a2 - a1);
                    var arc = TraceBuild.FromCenter(t1x, t1y, c[0], c[1], radius, cw, span);
                    var s = new TraceSolution { T1x = t1x, T1y = t1y, T2x = t2x, T2y = t2y };
                    s.New.Add(arc);
                    if (!TraceFit.Fit(s, r1, arc.Azimuth, r2, arc.EndAzimuth)) continue;
                    s.Message = Report(arc);
                    res.Add(s);
                }
            }
            if (res.Count == 0) throw new TraceException("No hay soluciones");
            res = res.OrderBy(s => Math.Round(s.Score, 6)).ThenBy(s => s.New[0].Length).ToList();
            // tipo para el cuadro: por el lado de cada referencia en que queda el centro (0-3)
            foreach (var s in res) s.Type = SolutionType(r1, r2, s);
            return res;
        }

        /// <summary>Curva de radio R tangente a recta-curva o a dos curvas: la automática (D-4).</summary>
        public static TraceSolution ArcBetween(TraceRef r1, TraceRef r2, double radius) { return ArcBetweenCandidates(r1, r2, radius)[0]; }

        static int SolutionType(TraceRef r1, TraceRef r2, TraceSolution s)
        {
            int a = s.Ref1 != null && s.Ref1.Kind == TraceKind.Arc && Math.Sign(s.Ref1.Radius) != Math.Sign(s.New[0].Radius) ? 1 : 0;
            int b = s.Ref2 != null && s.Ref2.Kind == TraceKind.Arc && Math.Sign(s.Ref2.Radius) != Math.Sign(s.New[0].Radius) ? 1 : 0;
            return a * 2 + b;
        }

        /// <summary>Centros de las circunferencias de radio R tangentes a las dos referencias.</summary>
        static List<double[]> Centers(TraceRef r1, TraceRef r2, double radius)
        {
            var res = new List<double[]>();
            foreach (var l1 in Loci(r1, radius))
                foreach (var l2 in Loci(r2, radius))
                    res.AddRange(Intersect(l1, l2));
            // sin repetidos
            var uniq = new List<double[]>();
            foreach (var c in res)
                if (!uniq.Any(u => Math.Abs(u[0] - c[0]) < 1e-7 && Math.Abs(u[1] - c[1]) < 1e-7)) uniq.Add(c);
            return uniq;
        }

        /// <summary>Lugar de centros: recta (x, y, ux, uy, 0) o circunferencia (cx, cy, r, 0, 1).</summary>
        static IEnumerable<double[]> Loci(TraceRef r, double radius)
        {
            if (r.IsLine)
            {
                double ex = r.X2 - r.X1, ey = r.Y2 - r.Y1, n = Math.Sqrt(ex * ex + ey * ey);
                ex /= n; ey /= n;
                yield return new[] { r.X1 - ey * radius, r.Y1 + ex * radius, ex, ey, 0 };
                yield return new[] { r.X1 + ey * radius, r.Y1 - ex * radius, ex, ey, 0 };
            }
            else
            {
                yield return new[] { r.Cx, r.Cy, r.R + radius, 0, 1 };
                double d = Math.Abs(r.R - radius);
                if (d > 1e-9) yield return new[] { r.Cx, r.Cy, d, 0, 1 };
            }
        }

        static IEnumerable<double[]> Intersect(double[] a, double[] b)
        {
            if (a[4] == 0 && b[4] == 0) yield break;
            if (a[4] == 0 || b[4] == 0)
            {
                var l = a[4] == 0 ? a : b; var c = a[4] == 0 ? b : a;
                double fx = l[0] - c[0], fy = l[1] - c[1];
                double bb = fx * l[2] + fy * l[3], cc = fx * fx + fy * fy - c[2] * c[2];
                double disc = bb * bb - cc;
                if (disc < -1e-9) yield break;
                disc = Math.Sqrt(Math.Max(0, disc));
                foreach (double t in disc < 1e-9 ? new[] { -bb } : new[] { -bb + disc, -bb - disc })
                    yield return new[] { l[0] + t * l[2], l[1] + t * l[3] };
                yield break;
            }
            double dx = b[0] - a[0], dy = b[1] - a[1], d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 1e-9 || d > a[2] + b[2] + 1e-9 || d < Math.Abs(a[2] - b[2]) - 1e-9) yield break;
            double x = (d * d + a[2] * a[2] - b[2] * b[2]) / (2 * d);
            double h = Math.Sqrt(Math.Max(0, a[2] * a[2] - x * x));
            double mx = a[0] + x * dx / d, my = a[1] + x * dy / d;
            if (h < 1e-9) { yield return new[] { mx, my }; yield break; }
            yield return new[] { mx - h * dy / d, my + h * dx / d };
            yield return new[] { mx + h * dy / d, my - h * dx / d };
        }

        static void TangentPoint(TraceRef r, double cx, double cy, double radius, out double tx, out double ty)
        {
            if (r.IsLine)
            {
                double ex = r.X2 - r.X1, ey = r.Y2 - r.Y1, n = Math.Sqrt(ex * ex + ey * ey);
                ex /= n; ey /= n;
                double s = (cx - r.X1) * ex + (cy - r.Y1) * ey;
                tx = r.X1 + s * ex; ty = r.Y1 + s * ey;
                return;
            }
            double ux = cx - r.Cx, uy = cy - r.Cy, d = Math.Sqrt(ux * ux + uy * uy);
            ux /= d; uy /= d;
            double ax = r.Cx + r.R * ux, ay = r.Cy + r.R * uy, bx = r.Cx - r.R * ux, by = r.Cy - r.R * uy;
            double da = Math.Abs(Math.Sqrt((ax - cx) * (ax - cx) + (ay - cy) * (ay - cy)) - radius);
            double db = Math.Abs(Math.Sqrt((bx - cx) * (bx - cx) + (by - cy) * (by - cy)) - radius);
            if (da <= db) { tx = ax; ty = ay; } else { tx = bx; ty = by; }
        }

        /// <summary>Tangentes comunes dirigidas de la circunferencia 1 a la 2 con los signos de recorrido σ1, σ2 (+1 horario).</summary>
        internal static IEnumerable<double[]> CommonTangents(double c1x, double c1y, double r1, double c2x, double c2y, double r2, int s1, int s2)
        {
            double dx = c2x - c1x, dy = c2y - c1y, dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < 1e-9) yield break;
            double k = s1 * r1 - s2 * r2;
            if (Math.Abs(k) > dist + 1e-12) yield break;
            double phi = Math.Atan2(dy, dx), ac = Math.Acos(Math.Max(-1, Math.Min(1, k / dist)));
            foreach (double psi in new[] { phi + ac, phi - ac })
            {
                double nx = Math.Cos(psi), ny = Math.Sin(psi);
                double t1x = c1x + s1 * r1 * nx, t1y = c1y + s1 * r1 * ny, t2x = c2x + s2 * r2 * nx, t2y = c2y + s2 * r2 * ny;
                double ux = ny, uy = -nx;
                if ((t2x - t1x) * ux + (t2y - t1y) * uy <= 1e-9) continue;
                yield return new[] { t1x, t1y, t2x, t2y, ux, uy };
            }
        }

        /// <summary>Recta tangente a dos curvas (RF-7): de las 4 tangentes comunes, la más próxima a los puntos de designación.</summary>
        public static TraceSolution LineBetween(TraceRef c1, TraceRef c2)
        {
            if (c1.IsLine || c2.IsLine) throw new TraceException("Seleccione una curva");
            var res = new List<TraceSolution>();
            foreach (int s1 in new[] { 1, -1 })
                foreach (int s2 in new[] { 1, -1 })
                    foreach (var t in CommonTangents(c1.Cx, c1.Cy, c1.R, c2.Cx, c2.Cy, c2.R, s1, s2))
                    {
                        var s = new TraceSolution { T1x = t[0], T1y = t[1], T2x = t[2], T2y = t[3] };
                        double az = AxisMath.AzimuthGon(t[4], t[5]);
                        double len = Math.Sqrt((t[2] - t[0]) * (t[2] - t[0]) + (t[3] - t[1]) * (t[3] - t[1]));
                        s.New.Add(TraceElement.NewLine(t[0], t[1], az, len));
                        if (!TraceFit.Fit(s, c1, az, c2, az)) continue;
                        s.Message = Report(s.New[0]);
                        res.Add(s);
                    }
            return TraceFit.Best(res);
        }
    }
}
