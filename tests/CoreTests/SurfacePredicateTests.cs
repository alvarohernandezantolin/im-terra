using System;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        // Oráculos independientes con decimal: las coordenadas de prueba son múltiplos de 1/64 (exactas en double y en decimal).
        static int DecSign(decimal d) { return d > 0 ? 1 : d < 0 ? -1 : 0; }

        static int DecOrient(double ax, double ay, double bx, double by, double cx, double cy)
        {
            decimal Ax = (decimal)ax, Ay = (decimal)ay, Bx = (decimal)bx, By = (decimal)by, Cx = (decimal)cx, Cy = (decimal)cy;
            return DecSign((Ax - Cx) * (By - Cy) - (Ay - Cy) * (Bx - Cx));
        }

        static int DecInCircle(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
        {
            decimal adx = (decimal)ax - (decimal)dx, ady = (decimal)ay - (decimal)dy;
            decimal bdx = (decimal)bx - (decimal)dx, bdy = (decimal)by - (decimal)dy;
            decimal cdx = (decimal)cx - (decimal)dx, cdy = (decimal)cy - (decimal)dy;
            decimal al = adx * adx + ady * ady, bl = bdx * bdx + bdy * bdy, cl = cdx * cdx + cdy * cdy;
            return DecSign(al * (bdx * cdy - cdx * bdy) + bl * (cdx * ady - adx * cdy) + cl * (adx * bdy - bdx * ady));
        }

        static void TestSurfacePredicates()
        {
            // Casos evidentes
            Check(GeomPredicates.Orient2D(0, 0, 1, 0, 0, 1) == 1, "orientación antihoraria");
            Check(GeomPredicates.Orient2D(0, 0, 0, 1, 1, 0) == -1, "orientación horaria");
            Check(GeomPredicates.Orient2D(0, 0, 1, 1, 2, 2) == 0, "puntos colineales");
            Check(GeomPredicates.Orient2D(0.5, 0.5, 12, 12, 24, 24) == 0, "colineales no enteros (exactos)");
            Check(GeomPredicates.Orient2D(0.5, 0.5, 12, 12, 24, 24 + Math.Pow(2, -40)) == 1, "casi colineal con giro a la izquierda (c por encima de la recta)");
            Check(GeomPredicates.Orient2D(0.5, 0.5, 12, 12, 24, 24 - Math.Pow(2, -40)) == -1, "casi colineal con giro a la derecha (c por debajo de la recta)");

            Check(GeomPredicates.InCircle(1, 0, 0, 1, -1, 0, 0, 0) == 1, "punto dentro de la circunferencia");
            Check(GeomPredicates.InCircle(1, 0, 0, 1, -1, 0, 2, 2) == -1, "punto fuera de la circunferencia");
            Check(GeomPredicates.InCircle(1, 0, 0, 1, -1, 0, 0, -1) == 0, "punto cocircular");

            // Casos aleatorios cerca de la degeneración, con coordenadas UTM grandes: contra el oráculo decimal
            var rnd = new Random(12345);
            int bad = 0, zeros = 0;
            for (int i = 0; i < 10000; i++)
            {
                double bx0 = 330000 + rnd.Next(0, 6400) / 64.0, by0 = 4080000 + rnd.Next(0, 6400) / 64.0;
                double dxv = rnd.Next(-6400, 6400) / 64.0, dyv = rnd.Next(-6400, 6400) / 64.0;
                double k = rnd.Next(2, 5) / 2.0; // 1, 1.5, 2: c queda sobre la recta a-b (o muy cerca)
                double ax = bx0, ay = by0, bx = bx0 + dxv, by = by0 + dyv;
                double cx = bx0 + dxv * k, cy = by0 + dyv * k;
                int mode = i % 3;
                if (mode == 1) cy += 1.0 / 64; else if (mode == 2) cx -= 1.0 / 64;
                int exp = DecOrient(ax, ay, bx, by, cx, cy);
                if (exp == 0) zeros++;
                if (GeomPredicates.Orient2D(ax, ay, bx, by, cx, cy) != exp) bad++;
                if (GeomPredicates.Orient2DExact(ax, ay, bx, by, cx, cy) != exp) bad++;
            }
            Check(bad == 0, "Orient2D coincide con el oráculo exacto en 10 000 casos degenerados (fallos: " + bad + ")");
            Check(zeros > 1000, "hay casos exactamente colineales (" + zeros + ")");

            bad = 0; zeros = 0;
            for (int i = 0; i < 6000; i++)
            {
                // circunferencia con 4 puntos cocirculares (3-4-5) y variaciones de 1/64
                double cx0 = 330000 + rnd.Next(0, 640) / 64.0, cy0 = 4080000 + rnd.Next(0, 640) / 64.0;
                double r = 5 * rnd.Next(1, 6);
                double[][] pts = {
                    new[] { cx0 + r, cy0 }, new[] { cx0, cy0 + r }, new[] { cx0 - r, cy0 }, new[] { cx0 - 0.6 * r, cy0 - 0.8 * r },
                };
                if (i % 2 == 1) pts[3][0] += 1.0 / 64;
                if (i % 5 == 4) pts[3][1] -= 1.0 / 64;
                int exp = DecInCircle(pts[0][0], pts[0][1], pts[1][0], pts[1][1], pts[2][0], pts[2][1], pts[3][0], pts[3][1]);
                if (exp == 0) zeros++;
                if (GeomPredicates.InCircle(pts[0][0], pts[0][1], pts[1][0], pts[1][1], pts[2][0], pts[2][1], pts[3][0], pts[3][1]) != exp) bad++;
                if (GeomPredicates.InCircleExact(pts[0][0], pts[0][1], pts[1][0], pts[1][1], pts[2][0], pts[2][1], pts[3][0], pts[3][1]) != exp) bad++;
            }
            Check(bad == 0, "InCircle coincide con el oráculo exacto en 6 000 casos cocirculares (fallos: " + bad + ")");
            Check(zeros > 500, "hay casos exactamente cocirculares (" + zeros + ")");

            // Valores no finitos: sin excepción, resultado 0
            Check(GeomPredicates.Orient2D(double.NaN, 0, 1, 0, 0, 1) == 0, "NaN no lanza excepción");
        }
    }
}
