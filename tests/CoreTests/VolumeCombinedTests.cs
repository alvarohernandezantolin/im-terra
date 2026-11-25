using System;
using System.Collections.Generic;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>
    /// Cubicación: todas las opciones a la vez frente a un cálculo de referencia independiente (bucles simples,
    /// sin filas ni búsquedas binarias) sobre mallas con huecos (RF-9 a RF-12).
    /// </summary>
    static partial class Program
    {
        static bool VolInsideRings(List<List<XYZ>> rings, double x, double y)
        {
            bool inside = false;
            foreach (var r in rings) if (SpotPlanner.PointInPolygon(r, x, y)) inside = !inside;
            return inside;
        }

        /// <summary>Referencia: cada celda de 4 nodos con todo evaluado una a una. Devuelve cut, fill, tierra vegetal, áreas y celdas.</summary>
        static double[] VolReference(Func<int, int, double[]> nodes, int cols, int rows, Func<int, int, double[]> pos, double cellArea,
            VolumeOptions o)
        {
            double cut = 0, fill = 0, ca = 0, fa = 0, na = 0, n = 0;
            for (int r = 0; r < rows - 1; r++)
                for (int c = 0; c < cols - 1; c++)
                {
                    double[] z1 = new double[4], z2 = new double[4]; bool ok = true;
                    int[] dc = { 0, 1, 0, 1 }, dr = { 0, 0, 1, 1 };
                    for (int k = 0; k < 4 && ok; k++)
                    {
                        var v = nodes(c + dc[k], r + dr[k]);
                        if (double.IsNaN(v[0]) || double.IsNaN(v[1])) ok = false; else { z1[k] = v[0]; z2[k] = v[1]; }
                    }
                    if (!ok) continue;
                    if (o.UseZFilter) { bool inr = true; for (int k = 0; k < 4; k++) if (z1[k] < o.ZMin || z1[k] > o.ZMax) inr = false; if (!inr) continue; }
                    if (o.Contour != null && o.Contour.Count > 0)
                    {
                        bool all = true;
                        for (int k = 0; k < 4; k++) { var p = pos(c + dc[k], r + dr[k]); if (!VolInsideRings(o.Contour, p[0], p[1])) all = false; }
                        if (!all) continue;
                    }
                    double m1 = (z1[0] + z1[1] + z1[2] + z1[3]) / 4, m2 = (z2[0] + z2[1] + z2[2] + z2[3]) / 4;
                    double th = o.Contour != null && o.Contour.Count > 0 ? o.TopsoilThickness : 0;
                    double dz = m1 - th - m2;
                    n++;
                    if (dz == 0 || Math.Abs(dz) < o.MinDifference) na += cellArea;
                    else if (dz > 0) { cut += dz * cellArea; ca += cellArea; }
                    else { fill += -dz * cellArea; fa += cellArea; }
                }
            double topsoil = (o.Contour != null && o.Contour.Count > 0 ? o.TopsoilThickness : 0) * n * cellArea;
            return new[] { cut * o.CutFactor + o.InitialCut, fill * o.FillFactor + o.InitialFill, topsoil, ca, fa, na, n };
        }

        static void TestVolumeCombinedOptions()
        {
            var rnd = new Random(20261120);
            int cols = 70, rows = 55;
            Func<double, double, double> surf1 = (x, y) =>
                100 + 0.05 * x + 0.03 * y + 1.5 * Math.Sin(x / 7.0) * Math.Cos(y / 9.0);
            // Superficie 2: otra forma, más ruido y huecos sin dato en las dos
            var holes = new HashSet<long>();
            for (int i = 0; i < 40; i++) holes.Add(rnd.Next(cols) * 1000L + rnd.Next(rows));
            var ga = VolGrid(cols, rows, 0, rows, 1, 1, (x, y) => holes.Contains((long)Math.Floor(x) * 1000L + (long)Math.Floor(rows - y)) && ((int)x % 2 == 0)
                ? double.NaN : surf1(x, y));
            var gb = VolGrid(cols, rows, 0, rows, 1, 1, (x, y) => surf1(x, y) + 0.8 * Math.Sin(x / 5.0) - 0.02 * x + 0.3 * Math.Sin(y)
                + (holes.Contains((long)Math.Floor(x) * 1000L + (long)Math.Floor(rows - y)) && ((int)x % 2 == 1) ? double.NaN : 0));

            var o = new VolumeOptions
            {
                MinDifference = 0.05,
                CutFactor = 1.25, FillFactor = 0.9, InitialCut = 12.5, InitialFill = 7.25,
                UseZFilter = true, ZMin = 100.5, ZMax = 104,
                TopsoilThickness = 0.2,
                Contour = new List<List<XYZ>>
                {
                    new List<XYZ> { new XYZ(4.3, 3.1, 0), new XYZ(60.7, 5.2, 0), new XYZ(55.2, 47.9, 0), new XYZ(30.4, 40.6, 0), new XYZ(6.6, 49.3, 0) },
                    VolRect(20.2, 15.3, 32.8, 28.9)   // isla
                }
            };
            var r = VolumeEngine.Compute(ga, gb, o);

            Func<int, int, double[]> nodes = (c, rr) => new[] { (double)ga.Get(c, rr), (double)gb.Get(c, rr) };
            Func<int, int, double[]> pos = (c, rr) => new[] { ga.CellX(c), ga.CellY(rr) };
            var e = VolReference(nodes, cols, rows, pos, 1.0, o);

            Console.WriteLine("       directo: desmonte {0:F4} terraplén {1:F4} tierra vegetal {2:F4} áreas {3:F2} / {4:F2} / {5:F2} ({6} celdas)", r.Cut, r.Fill, r.TopsoilVolume, r.CutArea, r.FillArea, r.NoVolumeArea, r.CellsEvaluated);
            Check(e[6] > 100, "la referencia evalúa celdas suficientes: " + e[6]);
            Check(r.CellsEvaluated == (long)e[6], "celdas: " + r.CellsEvaluated + " frente a " + e[6]);
            VolNear(r.Cut, e[0], 1e-9, "desmonte frente a la referencia"); VolNear(r.Fill, e[1], 1e-9, "terraplén frente a la referencia");
            VolNear(r.TopsoilVolume, e[2], 1e-9, "tierra vegetal"); VolNear(r.CutArea, e[3], 1e-9, "área en desmonte");
            VolNear(r.FillArea, e[4], 1e-9, "área en terraplén"); VolNear(r.NoVolumeArea, e[5], 1e-9, "área sin volumen");
            Check(r.CutArea > 0 && r.FillArea > 0 && r.NoVolumeArea > 0, "el caso tiene desmonte, terraplén y celdas sin volumen");

            // Muestreo (celda 1 m) de las mismas superficies como TIN: se compara con la misma referencia sobre una rejilla
            // de nodos enteros, con las cotas de los TIN (que reproducen las mallas lineales entre nodos)
            var tinA = VolTinPlane(0, 0, cols, rows, (x, y) => 100 + 0.05 * x + 0.03 * y);
            var tinB = VolTinPlane(0, 0, cols, rows, (x, y) => 99 + 0.03 * x + 0.04 * y);
            var so = new VolumeOptions
            {
                CellSize = 1, MinDifference = 0.05, CutFactor = 2, InitialFill = 3, UseZFilter = true, ZMin = 100.5, ZMax = 103,
                TopsoilThickness = 0.1, Contour = new List<List<XYZ>> { VolRect(3.2, 2.2, 50.8, 40.8), VolRect(10.4, 10.4, 20.6, 20.6) }
            };
            var s = VolumeEngine.Compute(tinA, tinB, so);
            Func<int, int, double[]> nodes2 = (c, rr) =>
            {
                double x = c, y = rr; double u, v;
                return tinA.TryGetZ(x, y, out u) && tinB.TryGetZ(x, y, out v) ? new[] { u, v } : new[] { double.NaN, double.NaN };
            };
            Func<int, int, double[]> pos2 = (c, rr) => new[] { (double)c, (double)rr };
            var e2 = VolReference(nodes2, cols + 1, rows + 1, pos2, 1.0, so);
            Console.WriteLine("       muestreo: desmonte {0:F4} terraplén {1:F4} tierra vegetal {2:F4} ({3} celdas)", s.Cut, s.Fill, s.TopsoilVolume, s.CellsEvaluated);
            Check(s.CellsEvaluated == (long)e2[6] && e2[6] > 100, "celdas del muestreo: " + s.CellsEvaluated + " frente a " + e2[6]);
            VolNear(s.Cut, e2[0], 1e-9, "desmonte del muestreo"); VolNear(s.Fill, e2[1], 1e-9, "terraplén del muestreo");
            VolNear(s.TopsoilVolume, e2[2], 1e-9, "tierra vegetal del muestreo");
            VolNear(s.CutArea, e2[3], 1e-9, "área en desmonte del muestreo"); VolNear(s.FillArea, e2[4], 1e-9, "área en terraplén del muestreo");
        }
    }
}
