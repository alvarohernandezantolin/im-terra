using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Semiplano <c>a·x + b·y + c ≥ 0</c>.</summary>
    struct HalfPlane
    {
        public double A, B, C;
        public HalfPlane(double a, double b, double c) { A = a; B = b; C = c; }
        public double F(double x, double y) { return A * x + B * y + C; }
        public HalfPlane Neg() { return new HalfPlane(-A, -B, -C); }
    }

    /// <summary>Recorte de polígonos convexos (listas de [x, y]) por semiplanos (Sutherland-Hodgman).</summary>
    static class ConvexClip
    {
        /// <summary>Parte del polígono con <c>f ≥ 0</c>; null si queda vacía o degenerada (área &lt; 1e-9).</summary>
        public static List<double[]> Clip(List<double[]> poly, HalfPlane h)
        {
            var res = new List<double[]>();
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                var c = poly[i]; var nx = poly[(i + 1) % n];
                double fc = h.F(c[0], c[1]), fn = h.F(nx[0], nx[1]);
                if (fc >= 0) res.Add(c);
                if ((fc > 0 && fn < 0) || (fc < 0 && fn > 0))
                {
                    double t = fc / (fc - fn);
                    res.Add(new[] { c[0] + t * (nx[0] - c[0]), c[1] + t * (nx[1] - c[1]) });
                }
            }
            return Tidy(res);
        }

        public static List<double[]> Tidy(List<double[]> pts)
        {
            var r = new List<double[]>();
            foreach (var p in pts)
                if (r.Count == 0 || Math.Abs(r[r.Count - 1][0] - p[0]) > 1e-9 || Math.Abs(r[r.Count - 1][1] - p[1]) > 1e-9) r.Add(p);
            while (r.Count > 1 && Math.Abs(r[0][0] - r[r.Count - 1][0]) <= 1e-9 && Math.Abs(r[0][1] - r[r.Count - 1][1]) <= 1e-9) r.RemoveAt(r.Count - 1);
            if (r.Count < 3 || Area(r) < 1e-9) return null;
            return r;
        }

        public static double Area(List<double[]> p)
        {
            double a = 0;
            for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; a += q[0] * r[1] - r[0] * q[1]; }
            return a / 2;
        }
    }
}
