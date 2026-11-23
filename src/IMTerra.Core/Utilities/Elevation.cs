using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Resultado de elevar una polilínea: los puntos 3D (vértices más los puntos intermedios de los tramos con bulge) y cuántos quedan fuera de la superficie.</summary>
    public sealed class ElevatedLine
    {
        public List<XYZ> Points = new List<XYZ>();
        /// <summary>Puntos fuera de la superficie: conservan la cota que traían (el programa de referencia hace lo mismo y no avisa) [APP §37].</summary>
        public int Outside;
        public int Total;
    }

    /// <summary>Elevar entidades a la cota de la superficie actual (spec 029b, RF-1 y RF-4).</summary>
    public static class Elevation
    {
        /// <summary>
        /// Asigna a cada vértice la cota de la superficie; los tramos con bulge se discretizan (la polilínea 3D no admite arcos) con una flecha máxima
        /// <paramref name="maxSag"/>. <paramref name="zInit"/> son las cotas previas de los vértices (null = 0); un punto fuera de la superficie conserva la suya.
        /// </summary>
        public static ElevatedLine Polyline(ISurface s, IList<PolyVertex> v, IList<double> zInit, bool closed, double maxSag)
        {
            var res = new ElevatedLine();
            int n = v.Count;
            if (n == 0) return res;
            Func<int, double> z0 = i => zInit != null && i < zInit.Count ? zInit[i] : 0.0;
            var raw = new List<double[]> { new[] { v[0].X, v[0].Y, z0(0) } };
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                var a = v[i]; var b = v[(i + 1) % n];
                double za = z0(i), zb = z0((i + 1) % n);
                if (Math.Abs(a.Bulge) > 1e-12)
                {
                    foreach (var p in BulgePoints(a.X, a.Y, b.X, b.Y, a.Bulge, maxSag, za, zb)) raw.Add(p);
                }
                if (!(closed && i == n - 1)) raw.Add(new[] { b.X, b.Y, zb });
            }
            foreach (var p in raw)
            {
                double z = p[2];
                double zs;
                res.Total++;
                if (s.TryGetZ(p[0], p[1], out zs)) z = zs; else res.Outside++;
                res.Points.Add(new XYZ(p[0], p[1], z));
            }
            return res;
        }

        static int Segments(double sweep, double r, double maxSag)
        {
            double dth = 2 * Math.Acos(Math.Max(-1.0, 1.0 - Math.Max(1e-9, maxSag) / r));
            if (double.IsNaN(dth) || dth <= 1e-9) dth = Math.PI / 4;
            return Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / dth - 1e-9));
        }

        /// <summary>Puntos intermedios (sin los extremos) de un tramo con bulge; la cota previa se interpola entre los extremos.</summary>
        static IEnumerable<double[]> BulgePoints(double x0, double y0, double x1, double y1, double bulge, double maxSag, double za, double zb)
        {
            double dx = x1 - x0, dy = y1 - y0, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-12) yield break;
            double theta = 4 * Math.Atan(bulge);
            double r = len / (2 * Math.Abs(Math.Sin(theta / 2)));
            double off = (len / 2) / Math.Tan(theta / 2);
            double cx = (x0 + x1) / 2 + (-dy / len) * off, cy = (y0 + y1) / 2 + (dx / len) * off;
            double a0 = Math.Atan2(y0 - cy, x0 - cx);
            int k = Segments(theta, r, maxSag);
            for (int j = 1; j < k; j++)
            {
                double t = (double)j / k, a = a0 + theta * t;
                yield return new[] { cx + r * Math.Cos(a), cy + r * Math.Sin(a), za + (zb - za) * t };
            }
        }

        /// <summary>Discretiza un arco (antihorario de a0 a a1) en tramos de flecha máxima <paramref name="maxSag"/>; incluye los dos extremos.</summary>
        public static List<XYZ> DiscretizeArc(double cx, double cy, double r, double a0, double a1, double maxSag)
        {
            while (a1 <= a0) a1 += 2 * Math.PI;
            double sweep = a1 - a0;
            int k = Segments(sweep, r, maxSag);
            var res = new List<XYZ>();
            for (int j = 0; j <= k; j++)
            {
                double a = a0 + sweep * j / k;
                res.Add(new XYZ(cx + r * Math.Cos(a), cy + r * Math.Sin(a), 0));
            }
            return res;
        }
    }
}
