using System;
using System.Collections.Generic;
using System.IO;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>
    /// Pruebas de superficies avanzadas (spec 005): ayudantes comunes (nubes de puntos sintéticas y ejemplos de el programa de referencia).
    /// Los ejemplos de el editor del programa de referencia NO están en el repositorio: se leen de ITCP_EJEMPLOS25 (por defecto C:\REF25_Ejemplos).
    /// </summary>
    static partial class Program
    {
        /// <summary>Nube aleatoria reproducible: <paramref name="n"/> puntos en un cuadrado de lado <paramref name="size"/> con esquina en (ox, oy); cota = suave + ruido.</summary>
        static List<XYZ> SurfRandom(int n, int seed, double size, double ox, double oy)
        {
            var rnd = new Random(seed);
            var l = new List<XYZ>(n);
            for (int i = 0; i < n; i++)
            {
                double x = ox + rnd.NextDouble() * size, y = oy + rnd.NextDouble() * size;
                l.Add(new XYZ(x, y, 50 + 0.01 * (x - ox) + 0.02 * (y - oy) + rnd.NextDouble()));
            }
            return l;
        }

        /// <summary>Rejilla regular de nx × ny puntos con paso <paramref name="step"/> y esquina inferior izquierda en (ox, oy); cota = z(x, y).</summary>
        static List<XYZ> SurfGrid(int nx, int ny, double step, double ox, double oy, Func<double, double, double> z)
        {
            var l = new List<XYZ>(nx * ny);
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    double x = ox + i * step, y = oy + j * step;
                    l.Add(new XYZ(x, y, z(x, y)));
                }
            return l;
        }

        /// <summary>Puntos de una nube como vectores X, Y, Z (para construir mallas).</summary>
        static void SurfArrays(IList<XYZ> pts, out double[] x, out double[] y, out double[] z)
        {
            x = new double[pts.Count]; y = new double[pts.Count]; z = new double[pts.Count];
            for (int i = 0; i < pts.Count; i++) { x[i] = pts[i].X; y[i] = pts[i].Y; z[i] = pts[i].Z; }
        }

        /// <summary>Ruta de un .SUP de los ejemplos de el programa de referencia.</summary>
        static string SurfEx25(string rel) => Ex25(rel);

        static void TestSurfaceBase()
        {
            var a = SurfRandom(500, 7, 100, 330000, 4080000);
            var b = SurfRandom(500, 7, 100, 330000, 4080000);
            Check(a.Count == 500 && b.Count == 500, "500 puntos aleatorios");
            bool same = true;
            for (int i = 0; i < a.Count; i++) if (a[i].X != b[i].X || a[i].Y != b[i].Y || a[i].Z != b[i].Z) same = false;
            Check(same, "la nube aleatoria es reproducible con la misma semilla");
            foreach (var p in a) Check(p.X >= 330000 && p.X <= 330100 && p.Y >= 4080000 && p.Y <= 4080100, "punto dentro del cuadrado");

            var g = SurfGrid(4, 3, 2.5, 10, 20, (x, y) => x + 2 * y);
            Check(g.Count == 12, "rejilla 4 x 3");
            Check(g[0].X == 10 && g[0].Y == 20 && g[0].Z == 50, "primer punto de la rejilla");
            Check(g[11].X == 17.5 && g[11].Y == 25 && Math.Abs(g[11].Z - 67.5) < 1e-12, "último punto de la rejilla");

            double[] xs, ys, zs;
            SurfArrays(g, out xs, out ys, out zs);
            Check(xs.Length == 12 && ys[5] == 22.5 && zs[5] == 12.5 + 45, "vectores X, Y, Z");
        }
    }
}
