using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Arco por tres puntos para una línea de rotura 3D, que no admite arcos: se divide en tramos rectos (spec 050, RF-2, decisión D-2).</summary>
    public static class ThreePointArc
    {
        /// <summary>
        /// Los vértices del arco de <paramref name="start"/> a <paramref name="end"/> que pasa por <paramref name="mid"/>, con los tres incluidos. Las
        /// cotas se reparten por la longitud recorrida de cada uno de los dos trozos. Con los tres alineados salen dos tramos rectos.
        /// </summary>
        public static List<XYZ> Build(XYZ start, XYZ mid, XYZ end, double maxSag)
        {
            if (CurveGeom.Dist(start, mid) < 1e-6 || CurveGeom.Dist(mid, end) < 1e-6) return new List<XYZ> { start, end };
            double ax = mid.X - start.X, ay = mid.Y - start.Y, bx = end.X - start.X, by = end.Y - start.Y;
            double cross = ax * by - ay * bx;
            double scale = Math.Max(Math.Sqrt(ax * ax + ay * ay), Math.Sqrt(bx * bx + by * by));
            if (Math.Abs(cross) <= 1e-9 * scale * scale) return new List<XYZ> { start, mid, end };

            double a2 = ax * ax + ay * ay, b2 = bx * bx + by * by;
            double ux = (by * a2 - ay * b2) / (2 * cross), uy = (ax * b2 - bx * a2) / (2 * cross);
            double cx = start.X + ux, cy = start.Y + uy, r = Math.Sqrt(ux * ux + uy * uy);
            double turn = cross > 0 ? 1 : -1;

            var res = new List<XYZ> { start };
            Append(res, cx, cy, r, turn, start, mid, maxSag);
            Append(res, cx, cy, r, turn, mid, end, maxSag);
            return res;
        }

        /// <summary>El tramo de polilínea con <paramref name="bulge"/> (positivo = antihorario) dividido en rectas, con los dos extremos.</summary>
        public static List<XYZ> FromBulge(XYZ start, XYZ end, double bulge, double maxSag)
        {
            if (Math.Abs(bulge) < 1e-12 || CurveGeom.Dist(start, end) < 1e-9) return new List<XYZ> { start, end };
            double dx = end.X - start.X, dy = end.Y - start.Y, len = Math.Sqrt(dx * dx + dy * dy);
            double theta = 4 * Math.Atan(bulge), r = len / (2 * Math.Abs(Math.Sin(theta / 2))), off = (len / 2) / Math.Tan(theta / 2);
            var res = new List<XYZ> { start };
            Append(res, (start.X + end.X) / 2 - dy / len * off, (start.Y + end.Y) / 2 + dx / len * off, r, Math.Sign(bulge), start, end, maxSag);
            return res;
        }

        /// <summary>Una polilínea con arcos como lista de vértices rectos; en una cerrada no se repite el primero. <paramref name="bulges"/>: uno por vértice.</summary>
        public static List<XYZ> Flatten(IList<XYZ> vertices, IList<double> bulges, bool closed, double maxSag)
        {
            var res = new List<XYZ>();
            int n = vertices.Count;
            if (n == 0) return res;
            res.Add(vertices[0]);
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                var part = FromBulge(vertices[i], vertices[(i + 1) % n], bulges != null && i < bulges.Count ? bulges[i] : 0, maxSag);
                for (int k = 1; k < part.Count; k++)
                    if (!(closed && i == n - 1 && k == part.Count - 1)) res.Add(part[k]);
            }
            return res;
        }

        static void Append(List<XYZ> res, double cx, double cy, double r, double turn, XYZ from, XYZ to, double maxSag)
        {
            double a0 = Math.Atan2(from.Y - cy, from.X - cx), a1 = Math.Atan2(to.Y - cy, to.X - cx);
            double sweep = turn * (a1 - a0);
            while (sweep <= 0) sweep += 2 * Math.PI;
            double step = 2 * Math.Acos(Math.Max(-1.0, 1.0 - Math.Max(1e-9, maxSag) / r));
            if (double.IsNaN(step) || step <= 1e-9) step = Math.PI / 4;
            step = Math.Min(step, Math.PI / 4);
            int k = Math.Max(1, (int)Math.Ceiling(sweep / step - 1e-9));
            for (int j = 1; j < k; j++)
            {
                double t = (double)j / k, a = a0 + turn * sweep * t;
                res.Add(new XYZ(cx + r * Math.Cos(a), cy + r * Math.Sin(a), from.Z + (to.Z - from.Z) * t));
            }
            res.Add(to);
        }
    }
}
