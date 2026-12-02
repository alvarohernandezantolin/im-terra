using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Redondeo de esquinas (spec 052, RF-5): en un vértice convexo el techo de taludes pasa a ser un <b>cono</b> centrado en él
    /// (<i>d</i> = distancia al vértice, no la esquina con inglete) entre las normales de los dos lados [APP §68: los vértices del contacto alrededor
    /// de la esquina salen a pasos de 5°]. El cono se discretiza en un abanico de facetas planas de 5°; el error de la cota es ≤ 0,1 % de <i>r</i>/<i>talud</i>.
    /// </summary>
    static class SlopeCorners
    {
        public const double StepDegrees = 5;

        /// <summary>
        /// Sustituye la cuña con inglete del vértice (<paramref name="vx"/>, <paramref name="vy"/>, <paramref name="vz"/>) por el cono: recorta las facetas
        /// de los bordes <paramref name="edgeA"/> (llega al vértice) y <paramref name="edgeB"/> (sale) por las normales (<paramref name="nax"/>, <paramref name="nay"/>)
        /// y (<paramref name="nbx"/>, <paramref name="nby"/>), y añade las del abanico.
        /// </summary>
        public static void Apply(List<RoofFacet> facets, int edgeA, int edgeB, double vx, double vy, double vz,
            double nax, double nay, double nbx, double nby, double slope, bool rising, Bounds2 box)
        {
            double cross = nax * nby - nay * nbx, dot = nax * nbx + nay * nby;
            double theta = Math.Atan2(cross, dot);
            if (Math.Abs(theta) < 1e-6) return;
            double sg = theta > 0 ? 1 : -1;

            // las facetas de los lados dejan libre el sector entre las dos normales
            HalfPlane keepA = Ray(nax, nay, vx, vy, -sg);       // lado de na opuesto al sector
            HalfPlane keepB = Ray(nbx, nby, vx, vy, sg);
            var res = new List<RoofFacet>();
            foreach (var f in facets)
            {
                if (f.Cone || (f.Edge != edgeA && f.Edge != edgeB)) { res.Add(f); continue; }
                var poly = new List<double[]>();
                for (int k = 0; k < f.X.Length; k++) poly.Add(new[] { f.X[k], f.Y[k] });
                if (f.Edge == edgeA) poly = ConvexClip.Clip(poly, keepA);
                if (poly != null && f.Edge == edgeB) poly = ConvexClip.Clip(poly, keepB);
                if (poly == null) continue;
                res.Add(Rebuild(f, poly));
            }

            double R = 1.5 * Math.Sqrt((box.Width) * (box.Width) + (box.Height) * (box.Height)) + 10;
            int m = (int)Math.Ceiling(Math.Abs(theta) / (StepDegrees * Math.PI / 180) - 1e-9);
            if (m < 1) m = 1;
            double s = rising ? 1 : -1;
            for (int k = 0; k < m; k++)
            {
                double a0 = theta * k / m, a1 = theta * (k + 1) / m;
                double x0 = vx + R * (nax * Math.Cos(a0) - nay * Math.Sin(a0)), y0 = vy + R * (nax * Math.Sin(a0) + nay * Math.Cos(a0));
                double x1 = vx + R * (nax * Math.Cos(a1) - nay * Math.Sin(a1)), y1 = vy + R * (nax * Math.Sin(a1) + nay * Math.Cos(a1));
                double dz = s * R / slope;
                // plano por (v, vz), (p0, vz + dz) y (p1, vz + dz)
                double ux = x0 - vx, uy = y0 - vy, wx = x1 - vx, wy = y1 - vy, det = ux * wy - uy * wx;
                if (Math.Abs(det) < 1e-12) continue;
                double A = (dz * wy - dz * uy) / det, B = (ux * dz - wx * dz) / det;
                var f = new RoofFacet { Edge = -1, Cone = true, CX = vx, CY = vy, X0 = vx, Y0 = vy, Z0 = vz, A = A, B = B };
                if (sg > 0) { f.X = new[] { vx, x0, x1 }; f.Y = new[] { vy, y0, y1 }; }
                else { f.X = new[] { vx, x1, x0 }; f.Y = new[] { vy, y1, y0 }; }
                f.Z = new double[3];
                for (int i = 0; i < 3; i++) f.Z[i] = f.ZAt(f.X[i], f.Y[i]);
                res.Add(f);
            }
            facets.Clear();
            facets.AddRange(res);
        }

        /// <summary>Semiplano del lado de la recta que pasa por (vx, vy) con la dirección (dx, dy) hacia el que apunta <paramref name="side"/> (+1 antihorario).</summary>
        static HalfPlane Ray(double dx, double dy, double vx, double vy, double side)
        {
            double a = -dy * side, b = dx * side;
            return new HalfPlane(a, b, -(a * vx + b * vy));
        }

        static RoofFacet Rebuild(RoofFacet f, List<double[]> poly)
        {
            var g = new RoofFacet { Edge = f.Edge, X0 = f.X0, Y0 = f.Y0, Z0 = f.Z0, A = f.A, B = f.B };
            g.X = new double[poly.Count]; g.Y = new double[poly.Count]; g.Z = new double[poly.Count];
            for (int k = 0; k < poly.Count; k++) { g.X[k] = poly[k][0]; g.Y[k] = poly[k][1]; g.Z[k] = g.ZAt(g.X[k], g.Y[k]); }
            return g;
        }
    }
}
