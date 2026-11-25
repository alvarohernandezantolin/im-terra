using System;
using System.Collections.Generic;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación exacta con triangulaciones completas y comparación con el método de mallas (RF-7).</summary>
    static partial class Program
    {
        /// <summary>TIN de n puntos aleatorios (semilla fija) más las cuatro esquinas del cuadrado [0, size]².</summary>
        static Tin VolRandomTin(int seed, int n, double size, Func<double, double, double> z)
        {
            var rnd = new Random(seed);
            var pts = new List<XYZ>();
            foreach (double x in new[] { 0.0, size }) foreach (double y in new[] { 0.0, size }) pts.Add(new XYZ(x, y, z(x, y)));
            for (int i = 0; i < n; i++) { double x = rnd.NextDouble() * size, y = rnd.NextDouble() * size; pts.Add(new XYZ(x, y, z(x, y))); }
            int dup;
            return TinBuilder.Build(pts, new TinBuildOptions(), out dup);
        }

        static void TestVolumeTinPlanes()
        {
            // Dos triangulaciones planas del mismo cuadrado con distinta diagonal: z = 10 + 0,1x frente a z = 9 -> ∫(1 + 0,1x) = 150
            var a = new Tin(new[] { 0.0, 10, 10, 0 }, new[] { 0.0, 0, 10, 10 }, new[] { 10.0, 11, 11, 10 }, new[] { 0, 1, 2, 0, 2, 3 });
            var b = new Tin(new[] { 0.0, 10, 10, 0 }, new[] { 0.0, 0, 10, 10 }, new[] { 9.0, 9, 9, 9 }, new[] { 0, 1, 3, 1, 2, 3 });
            var r = VolumeEngine.Compute(a, b, VolExact());
            VolNear(r.Cut, 150, 1e-9, "prisma inclinado con otra diagonal"); VolNear(r.CutArea, 100, 1e-9, "área"); VolNear(r.Fill, 0, 1e-12, "sin terraplén");
            Check(r.CellsEvaluated >= 4, "cada triángulo se recorta con los del otro: " + r.CellsEvaluated + " piezas");

            // Cuña frente a plano horizontal a media altura: Δ = 0,2(x − 5): desmonte y terraplén iguales (∫ = 0,2 · 25 · 10 / 2 = 25)
            var w = new Tin(new[] { 0.0, 10, 10, 0 }, new[] { 0.0, 0, 10, 10 }, new[] { 10.0, 12, 12, 10 }, new[] { 0, 1, 2, 0, 2, 3 });
            var f = new Tin(new[] { 0.0, 10, 10, 0 }, new[] { 0.0, 0, 10, 10 }, new[] { 11.0, 11, 11, 11 }, new[] { 0, 1, 3, 1, 2, 3 });
            var c = VolumeEngine.Compute(w, f, VolExact());
            VolNear(c.Cut, 50.0 / 2.0, 1e-9, "cuña: desmonte"); VolNear(c.Fill, 25, 1e-9, "cuña: terraplén"); VolNear(c.Difference, 0, 1e-9, "cuña: diferencia nula");
            VolNear(c.CutArea, 50, 1e-9, "cuña: área en desmonte"); VolNear(c.FillArea, 50, 1e-9, "cuña: área en terraplén");

            // Superficies idénticas con distinta triangulación: nada de volumen (todo «sin volumen»)
            var same1 = new Tin(new[] { 0.0, 10, 10, 0 }, new[] { 0.0, 0, 10, 10 }, new[] { 10.0, 11, 11, 10 }, new[] { 0, 1, 2, 0, 2, 3 });
            var same2 = new Tin(new[] { 0.0, 10, 10, 0 }, new[] { 0.0, 0, 10, 10 }, new[] { 10.0, 11, 11, 10 }, new[] { 0, 1, 3, 1, 2, 3 });
            var s = VolumeEngine.Compute(same1, same2, VolExact());
            VolNear(s.Cut, 0, 1e-8, "iguales: sin desmonte"); VolNear(s.Fill, 0, 1e-8, "iguales: sin terraplén"); VolNear(s.NoVolumeArea, 100, 1e-8, "iguales: área sin volumen");
        }

        static void TestVolumeTinVsGrid()
        {
            // Dos triangulaciones de 400 puntos aleatorios en 100 x 100 m con relieve suave y distinto
            var a = VolRandomTin(1, 400, 100, (x, y) => 50 + 0.10 * x + 0.03 * y + 3.0 * Math.Sin(x / 10.0) * Math.Cos(y / 9.0));
            var b = VolRandomTin(2, 400, 100, (x, y) => 50 + 0.08 * x + 0.04 * y + 2.5 * Math.Cos(x / 12.0) + 1.0 * Math.Sin(y / 7.0));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ex = VolumeEngine.Compute(a, b, VolExact());
            long ms = sw.ElapsedMilliseconds;
            Console.WriteLine("       exacto: desmonte {0:F3} terraplén {1:F3} áreas {2:F3} / {3:F3} / {4:F3} ({5} piezas, {6} ms)", ex.Cut, ex.Fill, ex.CutArea, ex.FillArea, ex.NoVolumeArea, ex.CellsEvaluated, ms);
            Check(ex.Cut > 1000 && ex.Fill > 1000, "el caso tiene desmonte y terraplén importantes");
            VolNear(ex.CutArea + ex.FillArea + ex.NoVolumeArea, 10000, 1e-6, "las piezas cubren todo el cuadrado de 100 x 100");

            // El método de mallas converge al exacto al reducir la celda
            double prev = double.MaxValue;
            foreach (double cell in new[] { 2.0, 1.0, 0.5, 0.25 })
            {
                var g = VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = cell, MinDifference = 0 });
                double eCut = Math.Abs(g.Cut - ex.Cut) / ex.Cut, eFill = Math.Abs(g.Fill - ex.Fill) / ex.Fill;
                Console.WriteLine("       mallas {0} m: desmonte {1:F3} ({2:P2}) terraplén {3:F3} ({4:P2})", cell, g.Cut, eCut, g.Fill, eFill);
                if (cell == 0.25) Check(eCut < 0.01 && eFill < 0.01, "con celda de 0,25 m las mallas se acercan al exacto en menos de 1 %");
                double err = Math.Max(eCut, eFill);
                Check(err <= prev * 1.5 + 1e-3, "el error no crece al reducir la celda (" + cell + " m: " + err + " frente a " + prev + ")");
                prev = err;
            }
            Check(ms < 10000, "el cálculo exacto tarda menos de 10 s: " + ms + " ms");
        }

        static void TestVolumeTinSupExample()
        {
            // .SUP de Ejemplo03: el método exacto frente a las mallas de 1 m de el programa de referencia (1 161.985 / 15 876.455) y a mallas de 0,25 m
            var a = SupFile.Read(Ex25(System.IO.Path.Combine("Ejemplo03", "topograficoInicial.SUP")));
            var b = SupFile.Read(Ex25(System.IO.Path.Combine("Ejemplo03", "topograficoFinal.SUP")));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ex = VolumeEngine.Compute(a, b, VolExact());
            long ms = sw.ElapsedMilliseconds;
            var fine = VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = 0.25, MinDifference = 0 });
            Console.WriteLine("       exacto: desmonte {0:F3} terraplén {1:F3} áreas {2:F3} / {3:F3} ({4} piezas, {5} ms); mallas 0,25 m: {6:F3} / {7:F3}",
                ex.Cut, ex.Fill, ex.CutArea, ex.FillArea, ex.CellsEvaluated, ms, fine.Cut, fine.Fill);
            Check(ms < 10000, "tarda menos de 10 s: " + ms + " ms");
            VolNear(ex.Cut, fine.Cut, fine.Cut * 0.003, "desmonte exacto frente a mallas de 0,25 m (0,3 %)");
            VolNear(ex.Fill, fine.Fill, fine.Fill * 0.003, "terraplén exacto frente a mallas de 0,25 m (0,3 %)");
            // El método de mallas de 1 m de el programa de referencia queda a pocas unidades por mil del exacto
            VolNear(ex.Fill, 15876.455, 15876.455 * 0.01, "terraplén exacto frente al de el programa de referencia (1 %)");
        }
    }
}
