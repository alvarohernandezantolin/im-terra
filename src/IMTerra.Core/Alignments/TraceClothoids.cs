using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Clotoides entre elementos (spec 056, RF-8 a RF-10): clotoide-curva-clotoide y clotoide-clotoide entre rectas; clotoide-recta-clotoide,
    /// clotoide-clotoide y clotoide entre dos curvas; clotoide tangente a recta y curva y a recta y punto final. Las ecuaciones sin forma
    /// cerrada se resuelven por bisección acotada; si no hay raíz, «No hay soluciones».
    /// </summary>
    public static class TraceClothoids
    {
        const string NoCross = "Las rectas no se cortan";

        /// <summary>Clotoide de 0 a R con parámetro A: longitud, ángulo, coordenadas del final y abscisa m y retranqueo p del centro.</summary>
        internal static void Shift(double a, double r, out double length, out double tau, out double m, out double p)
        {
            if (a <= 0) { length = tau = m = p = 0; return; } // sin clotoide (spec 057, D-4)
            length = a * a / r;
            tau = length / (2 * r);
            double x, y;
            ClothoidMath.Local(a, length, out x, out y);
            m = x - r * Math.Sin(tau);
            p = y + r * Math.Cos(tau) - r;
        }

        static double Az(double ux, double uy) { return AxisMath.AzimuthGon(ux, uy); }

        static TraceSolution Finish(TraceSolution s, TraceRef r1, TraceRef r2)
        {
            var first = s.New[0]; var last = s.New[s.New.Count - 1];
            s.T1x = first.X; s.T1y = first.Y;
            last.EndPoint(out s.T2x, out s.T2y);
            if (!TraceFit.Fit(s, r1, first.Azimuth, r2, last.EndAzimuth)) return null;
            s.Message = string.Join(", ", s.New.Select(TraceCurves.Report));
            return s;
        }

        /// <summary>
        /// Clotoide-curva-clotoide entre rectas (RF-8), con los parámetros A1 y A2. Con <paramref name="allowZero"/> (Edición de Curva, spec 057
        /// D-4) un parámetro 0 quiere decir que no hay clotoide en ese lado: la curva puede ser asimétrica o quedar sola.
        /// </summary>
        public static TraceSolution CurveClothoidLines(TraceRef l1, TraceRef l2, double radius, double a1, double a2, bool allowZero = false)
        {
            radius = Math.Abs(radius);
            if (allowZero ? !(radius > 0) || a1 < 0 || a2 < 0 : !(radius > 0) || !(a1 > 0) || !(a2 > 0)) throw new TraceException("El radio y los parámetros deben ser mayores que 0");
            var c = TraceCorner.Of(l1, l2, NoCross);
            double L1, t1, m1, p1, L2, t2, m2, p2;
            Shift(a1, radius, out L1, out t1, out m1, out p1);
            Shift(a2, radius, out L2, out t2, out m2, out p2);
            double arcAngle = c.Theta - t1 - t2;
            if (arcAngle < -1e-12) throw new TraceException("La longitud de las clotoides es demasiado larga");
            // centro relativo al vértice: a R+p1 de la recta 1 y a R+p2 de la 2, por el lado del giro
            double n1x = c.Sign * c.D1y, n1y = -c.Sign * c.D1x, n2x = c.Sign * c.D2y, n2y = -c.Sign * c.D2x;
            double det = n1x * n2y - n1y * n2x;
            double b1 = radius + p1, b2 = radius + p2;
            double cx = (b1 * n2y - b2 * n1y) / det, cy = (n1x * b2 - n2x * b1) / det;
            double T1 = -(cx * c.D1x + cy * c.D1y - m1), T2 = cx * c.D2x + cy * c.D2y + m2;
            double sr = c.Sign * radius;
            var s = new TraceSolution();
            double x = c.Vx - T1 * c.D1x, y = c.Vy - T1 * c.D1y, az = c.Az1;
            if (a1 > 0)
            {
                var k1 = TraceElement.NewClothoid(x, y, az, 0, sr, a1);
                s.New.Add(k1);
                k1.EndPoint(out x, out y); az = k1.EndAzimuth;
            }
            if (arcAngle * radius > TraceFit.Tol || (a1 <= 0 && a2 <= 0))
            {
                if (!(arcAngle * radius > TraceFit.Tol)) throw new TraceException("La curva no tiene desarrollo");
                var arc = TraceElement.NewArc(x, y, az, sr, arcAngle * radius);
                s.New.Add(arc);
                arc.EndPoint(out x, out y); az = arc.EndAzimuth;
            }
            if (a2 > 0) s.New.Add(TraceElement.NewClothoid(x, y, az, sr, 0, a2));
            var res = Finish(s, l1, l2);
            if (res == null) throw new TraceException("No hay soluciones: las clotoides no caben en las rectas");
            return res;
        }

        /// <summary>Clotoide-clotoide de vértice entre rectas (RF-8): dos clotoides simétricas de L = R·θ.</summary>
        public static TraceSolution ClothoidClothoidLines(TraceRef l1, TraceRef l2, double radius)
        {
            radius = Math.Abs(radius);
            if (!(radius > 0)) throw new TraceException("El radio debe ser mayor que 0");
            var c = TraceCorner.Of(l1, l2, NoCross);
            double len = radius * c.Theta, a = Math.Sqrt(radius * len);
            double x, y;
            ClothoidMath.Local(a, len, out x, out y);
            double t = x + y * Math.Tan(c.Theta / 2);
            double sr = c.Sign * radius;
            var s = new TraceSolution();
            var k1 = TraceElement.NewClothoid(c.Vx - t * c.D1x, c.Vy - t * c.D1y, c.Az1, 0, sr, a);
            double ex, ey; k1.EndPoint(out ex, out ey);
            s.New.Add(k1);
            s.New.Add(TraceElement.NewClothoid(ex, ey, k1.EndAzimuth, sr, 0, a));
            var res = Finish(s, l1, l2);
            if (res == null) throw new TraceException("No hay soluciones: las clotoides no caben en las rectas");
            return res;
        }

        static void CheckCurves(TraceRef c1, TraceRef c2)
        {
            if (c1.IsLine || c2.IsLine) throw new TraceException("Seleccione una curva");
            if (Math.Abs(c1.Cx - c2.Cx) < 1e-9 && Math.Abs(c1.Cy - c2.Cy) < 1e-9)
                throw new TraceException(Math.Abs(c1.R - c2.R) < 1e-9 ? "Las curvas deben ser distintas" : "No hay soluciones");
        }

        /// <summary>
        /// Clotoide (R1 → 0), recta y clotoide (0 → R2) entre dos curvas con los signos σ1, σ2 y la tangente <paramref name="which"/> (0/1):
        /// la recta es tangente a las circunferencias desplazadas R + p. Devuelve la longitud de la recta (puede ser negativa) o NaN.
        /// </summary>
        static double Crc(TraceRef c1, TraceRef c2, double a1, double a2, int s1, int s2, int which, out TraceSolution sol)
        {
            sol = null;
            double L1, t1, m1, p1, L2, t2, m2, p2;
            Shift(a1, c1.R, out L1, out t1, out m1, out p1);
            Shift(a2, c2.R, out L2, out t2, out m2, out p2);
            if (t1 > Math.PI || t2 > Math.PI) return double.NaN;
            var tg = TraceCurves.CommonTangents(c1.Cx, c1.Cy, c1.R + p1, c2.Cx, c2.Cy, c2.R + p2, s1, s2).ToList();
            if (which >= tg.Count) return double.NaN;
            var t = tg[which];
            double ux = t[4], uy = t[5];
            double s1x = t[0] + m1 * ux, s1y = t[1] + m1 * uy, s2x = t[2] - m2 * ux, s2y = t[3] - m2 * uy;
            double line = (s2x - s1x) * ux + (s2y - s1y) * uy;
            double az = Az(ux, uy);
            var s = new TraceSolution();
            s.New.Add(TraceElement.NewClothoid(s1x, s1y, az + 200, 0, -s1 * c1.R, a1).Reversed());
            if (line > TraceFit.Tol) s.New.Add(TraceElement.NewLine(s1x, s1y, az, line));
            s.New.Add(TraceElement.NewClothoid(s2x, s2y, az, 0, s2 * c2.R, a2));
            sol = s;
            return line;
        }

        /// <summary>Clotoide-recta-clotoide entre curvas (RF-9), con los parámetros A1 y A2.</summary>
        public static TraceSolution ClothoidLineClothoid(TraceRef c1, TraceRef c2, double a1, double a2)
        {
            CheckCurves(c1, c2);
            if (!(a1 > 0) || !(a2 > 0)) throw new TraceException("Los parámetros deben ser mayores que 0");
            var res = new List<TraceSolution>();
            foreach (int s1 in new[] { 1, -1 })
                foreach (int s2 in new[] { 1, -1 })
                    for (int w = 0; w < 2; w++)
                    {
                        TraceSolution s;
                        double line = Crc(c1, c2, a1, a2, s1, s2, w, out s);
                        if (double.IsNaN(line) || line < -TraceFit.Tol) continue;
                        res.Add(Finish(s, c1, c2));
                    }
            if (res.All(r => r == null))
            {
                double d = Math.Sqrt((c2.Cx - c1.Cx) * (c2.Cx - c1.Cx) + (c2.Cy - c1.Cy) * (c2.Cy - c1.Cy));
                throw new TraceException(d < c1.R + c2.R ? "Los circulos no pueden cortarse" : "No hay soluciones");
            }
            return TraceFit.Best(res);
        }

        /// <summary>
        /// Clotoide-clotoide entre curvas (RF-9): como C-R-C con la recta de longitud 0. La razón A1/A2 es la de los radios
        /// (<paramref name="ratio"/> ≤ 0), como resultó en el programa de referencia (§72: 55,516/74,021 = 30/40), y se busca el factor k = A/R.
        /// </summary>
        public static TraceSolution ClothoidClothoidCurves(TraceRef c1, TraceRef c2, double ratio = 0)
        {
            CheckCurves(c1, c2);
            if (!(ratio > 0)) ratio = c1.R / c2.R;
            var res = new List<TraceSolution>();
            foreach (int s1 in new[] { 1, -1 })
                foreach (int s2 in new[] { 1, -1 })
                    for (int w = 0; w < 2; w++)
                    {
                        // A2 = k·R2, A1 = ratio·A2
                        Func<double, double> g = k => { TraceSolution tmp; return Crc(c1, c2, ratio * k * c2.R, k * c2.R, s1, s2, w, out tmp); };
                        double root;
                        if (!Root(g, 1e-4, Math.Sqrt(2 * Math.PI), 400, out root)) continue;
                        TraceSolution s;
                        Crc(c1, c2, ratio * root * c2.R, root * c2.R, s1, s2, w, out s);
                        // la recta de longitud nula no se dibuja
                        s.New.RemoveAll(e => e.Kind == TraceKind.Line);
                        res.Add(Finish(s, c1, c2));
                    }
            return TraceFit.Best(res);
        }

        /// <summary>Primera raíz de f en [lo, hi] (muestreo y bisección); f = NaN cuenta como fuera de dominio.</summary>
        internal static bool Root(Func<double, double> f, double lo, double hi, int samples, out double root)
        {
            root = double.NaN;
            double px = lo, pf = f(lo);
            for (int i = 1; i <= samples; i++)
            {
                double x = lo * Math.Pow(hi / lo, (double)i / samples), fx = f(x);
                if (!double.IsNaN(pf) && !double.IsNaN(fx) && Math.Sign(pf) != Math.Sign(fx))
                {
                    double a = px, b = x, fa = pf;
                    for (int it = 0; it < 200; it++)
                    {
                        double m = 0.5 * (a + b), fm = f(m);
                        if (double.IsNaN(fm)) break;
                        if (Math.Sign(fm) == Math.Sign(fa)) { a = m; fa = fm; } else b = m;
                        if (b - a < 1e-13 * Math.Max(1, b)) break;
                    }
                    root = 0.5 * (a + b);
                    return true;
                }
                px = x; pf = fx;
            }
            return false;
        }

        /// <summary>
        /// Clotoide entre dos curvas (RF-9): de R1 a R2, con una circunferencia dentro de la otra; el parámetro A es el que deja los
        /// centros de curvatura de los extremos a la distancia de los centros de las curvas.
        /// </summary>
        public static TraceSolution ClothoidBetweenCurves(TraceRef c1, TraceRef c2)
        {
            CheckCurves(c1, c2);
            if (Math.Abs(c1.R - c2.R) < 1e-9) throw new TraceException("Un circulo debe ser interior al otro");
            double dx = c2.Cx - c1.Cx, dy = c2.Cy - c1.Cy, d = Math.Sqrt(dx * dx + dy * dy);
            if (d >= Math.Abs(c1.R - c2.R) - 1e-9) throw new TraceException("Un circulo debe ser interior al otro");
            var res = new List<TraceSolution>();
            foreach (int sg in new[] { 1, -1 })
            {
                Func<double, double> f = a => CentreDistance(sg * c1.R, sg * c2.R, a) - d;
                double root;
                double scale = Math.Max(c1.R, c2.R);
                if (!Root(f, 1e-3 * scale, 10 * scale, 600, out root)) continue;
                var loc = TraceElement.NewClothoid(0, 0, 0, sg * c1.R, sg * c2.R, root);
                double csx, csy, cex, cey;
                loc.CenterAt(0, out csx, out csy); loc.CenterAt(loc.Length, out cex, out cey);
                double ang = Math.Atan2(dy, dx) - Math.Atan2(cey - csy, cex - csx);
                double ca = Math.Cos(ang), sa = Math.Sin(ang);
                var s = new TraceSolution();
                s.New.Add(TraceElement.NewClothoid(c1.Cx + (-csx) * ca - (-csy) * sa, c1.Cy + (-csx) * sa + (-csy) * ca,
                    -AxisMath.RadToGon(ang), sg * c1.R, sg * c2.R, root));
                res.Add(Finish(s, c1, c2));
            }
            return TraceFit.Best(res);
        }

        static double CentreDistance(double re, double rs, double a)
        {
            var e = TraceElement.NewClothoid(0, 0, 0, re, rs, a);
            double x0, y0, x1, y1;
            e.CenterAt(0, out x0, out y0); e.CenterAt(e.Length, out x1, out y1);
            return Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        }

        /// <summary>Clotoide tangente a recta y curva (RF-10): de la recta (curvatura 0) a la curva de radio R; A tal que p(A, R) = distancia − R.</summary>
        public static TraceSolution ClothoidLineCurve(TraceRef line, TraceRef curve)
        {
            if (!line.IsLine) throw new TraceException("Seleccione una recta");
            if (curve.IsLine) throw new TraceException("Seleccione una curva");
            double ex = line.X2 - line.X1, ey = line.Y2 - line.Y1, n = Math.Sqrt(ex * ex + ey * ey);
            ex /= n; ey /= n;
            double r = curve.R;
            var res = new List<TraceSolution>();
            foreach (int dir in new[] { 1, -1 })
            {
                double ux = dir * ex, uy = dir * ey, nx = -uy, ny = ux; // n: a la izquierda
                double h = (curve.Cx - line.X1) * nx + (curve.Cy - line.Y1) * ny;
                int sg = h < 0 ? 1 : -1;
                double target = Math.Abs(h) - r;
                if (target <= 1e-9) continue;
                Func<double, double> f = a => { double L, t, m, p; Shift(a, r, out L, out t, out m, out p); return p - target; };
                double root;
                if (!Root(f, 1e-4 * r, r * Math.Sqrt(Math.PI), 400, out root)) continue;
                double L0, t0, m0, p0;
                Shift(root, r, out L0, out t0, out m0, out p0);
                double fs = (curve.Cx - line.X1) * ux + (curve.Cy - line.Y1) * uy;
                double sx = line.X1 + (fs - m0) * ux, sy = line.Y1 + (fs - m0) * uy;
                var s = new TraceSolution();
                s.New.Add(TraceElement.NewClothoid(sx, sy, Az(ux, uy), 0, sg * r, root));
                res.Add(Finish(s, line, curve));
            }
            return TraceFit.Best(res);
        }

        /// <summary>
        /// Clotoide tangente a recta y punto final (RF-10): desde el extremo de la recta más próximo al punto de designación, con su
        /// azimut, hasta el punto exacto; se calculan Rs y A. La recta no cambia ni se agrupa (como el programa de referencia).
        /// </summary>
        public static TraceSolution ClothoidLineEndPoint(TraceRef line, double px, double py)
        {
            if (!line.IsLine) throw new TraceException("Seleccione una recta");
            double d1 = (line.PickX - line.X1) * (line.PickX - line.X1) + (line.PickY - line.Y1) * (line.PickY - line.Y1);
            double d2 = (line.PickX - line.X2) * (line.PickX - line.X2) + (line.PickY - line.Y2) * (line.PickY - line.Y2);
            double sx = line.X1, sy = line.Y1, ex = line.X2, ey = line.Y2;
            if (d1 < d2) { sx = line.X2; sy = line.Y2; ex = line.X1; ey = line.Y1; }
            double ux = ex - sx, uy = ey - sy, n = Math.Sqrt(ux * ux + uy * uy);
            ux /= n; uy /= n;
            double x = (px - ex) * ux + (py - ey) * uy, yl = (px - ex) * (-uy) + (py - ey) * ux;
            if (x <= TraceFit.Tol) throw new TraceException("El punto no puede proyectarse sobre la recta");
            if (Math.Abs(yl) <= TraceFit.Tol) throw new TraceException("No hay soluciones");
            double rho = Math.Abs(yl) / x;
            Func<double, double> f = tau =>
            {
                double gx, gy; ClothoidMath.Local(1 / Math.Sqrt(2 * tau), 1, out gx, out gy);
                return gx <= 0 ? double.NaN : gy / gx - rho;
            };
            double root;
            if (!Root(f, 1e-8, Math.PI, 2000, out root)) throw new TraceException("No hay soluciones");
            double hx, hy; ClothoidMath.Local(1 / Math.Sqrt(2 * root), 1, out hx, out hy);
            double len = x / hx, a = len / Math.Sqrt(2 * root);
            int sg = yl > 0 ? -1 : 1;
            var s = new TraceSolution { Chain = false };
            s.New.Add(TraceElement.NewClothoid(ex, ey, Az(ux, uy), 0, sg * a * a / len, a));
            s.T1x = ex; s.T1y = ey; s.New[0].EndPoint(out s.T2x, out s.T2y);
            s.Message = TraceCurves.Report(s.New[0]) + " Rs=" + TraceCurves.F(s.New[0].Rs);
            return s;
        }
    }
}
