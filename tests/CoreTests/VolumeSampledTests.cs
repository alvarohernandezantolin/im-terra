using System;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación de superficies que no son mallas con la misma cuadrícula (RF-2, RF-4, RF-5).</summary>
    static partial class Program
    {
        /// <summary>Triangulación cuadrada [x0, x0+w] x [y0, y0+h] con la cota z(x, y) lineal, hecha con dos triángulos.</summary>
        static Tin VolTinPlane(double x0, double y0, double w, double h, Func<double, double, double> z)
        {
            double[] x = { x0, x0 + w, x0 + w, x0 };
            double[] y = { y0, y0, y0 + h, y0 + h };
            var zz = new double[4];
            for (int i = 0; i < 4; i++) zz[i] = z(x[i], y[i]);
            return new Tin(x, y, zz, new[] { 0, 1, 2, 0, 2, 3 });
        }

        static void TestVolumeAlignedGrids()
        {
            // Misma celda y desfase de 3 celdas en X: se intersectan por índices, sin remuestrear
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var b = VolGrid(11, 11, 3, 11, 1, 1, (x, y) => 9);
            Check(VolumeEngine.CountCells(a, b, new VolumeOptions()) == 70, "7 x 10 celdas en el solape");
            var r = VolumeEngine.Compute(a, b, new VolumeOptions());
            VolNear(r.Cut, 70, 1e-9, "desmonte en el solape"); VolNear(r.CutArea, 70, 1e-9, "área en el solape");
            Check(r.CellsEvaluated == 70, "celdas evaluadas " + r.CellsEvaluated);
            // Desfase también en Y (la segunda más al sur) y cotas lineales: cada celda con su media
            var c = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 5 + 0.1 * x - 0.05 * y);
            var d = VolGrid(11, 11, 2, 8, 1, 1, (x, y) => 4 + 0.1 * x - 0.05 * y);
            var q = VolumeEngine.Compute(c, d, new VolumeOptions());
            // d cubre x 2,5..12,5 e y 7,5..-2,5 -> nodos comunes: x 2,5..10,5 (9) e y 7,5..0,5 (8) -> 8 x 7 celdas; Δ = 1 en todas
            Check(q.CellsEvaluated == 56, "celdas del solape con desfase en X e Y: " + q.CellsEvaluated);
            VolNear(q.Cut, 56, 1e-4, "desmonte con Δ = 1");
        }

        static void TestVolumeSampledMeshes()
        {
            // Mallas de 1 m y de 2 m: hay que indicar la celda y se muestrea en nodos de coordenadas enteras
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var b = VolGrid(6, 6, 0, 12, 2, 2, (x, y) => 9 + 0.1 * x);
            var o = new VolumeOptions { CellSize = 1 };
            var r = VolumeEngine.Compute(a, b, o);
            // Nodos comunes x 1..10 e y 1..10 -> 9 x 9 celdas; Δ = 1 − 0,1·xc con xc = 1,5..9,5
            Check(r.CellsEvaluated == 81, "celdas muestreadas " + r.CellsEvaluated);
            VolNear(r.Cut, 9 * (9 - 0.1 * 49.5), 1e-3, "desmonte muestreado (36,45)");
            VolNear(r.CutArea, 81, 1e-9, "área"); Check(Math.Abs(r.CellSize - 1) < 1e-12, "la celda del resultado es la indicada");

            // Con celda de 0,5 m el ancla es la misma (x = y = 1) pero la zona llega hasta 10,5 m en Y (los nodos de la malla de 1 m):
            // desmonte analítico = 9,5 (alto en Y) x ∫(1 − 0,1x)dx de 1 a 10 = 9,5 x 4,05; de x = 10 a 10,5 la diferencia es negativa (terraplén)
            var half = VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = 0.5 });
            VolNear(half.Cut, 9.5 * 4.05, 1e-3, "desmonte con celda de 0,5 m (38,475)");
            Check(half.Fill > 0, "con celda de 0,5 m aparece el terraplén de x = 10 a 10,5");

            // Una malla solo es válida en su rejilla de nodos: el medio paso de borde no cuenta (D-4)
            var edge = VolGrid(4, 4, 0, 4, 1, 1, (x, y) => 1);          // nodos 0,5..3,5
            var big = VolGrid(8, 8, -2, 6, 1, 1, (x, y) => 0);          // nodos -1,5..5,5: misma celda pero desfasada 2 -> alineadas
            var shift = VolGrid(4, 4, 0.25, 4, 1, 1, (x, y) => 0);      // desfasada 0,25: no alineada -> muestreo
            var e = VolumeEngine.Compute(edge, shift, new VolumeOptions { CellSize = 1 });
            // Nodos de edge: 0,5..3,5; nodos de shift: 0,75..3,75; común 0,75..3,5; lattice entera: 1,2,3 -> 2 x 2 celdas
            Check(e.CellsEvaluated == 4, "solo celdas con los 4 nodos dentro de las dos rejillas: " + e.CellsEvaluated);
            VolNear(e.Cut, 4, 1e-9, "desmonte de las 4 celdas");
            Check(VolumeEngine.CountCells(edge, big, new VolumeOptions()) == 9, "alineadas: 3 x 3 celdas en el solape");
        }

        static void TestVolumeTinSampled()
        {
            // TIN (plano z = 10 + 0,1 x en [0,10]²) frente a una malla (z = 9), celda 1 m
            var tin = VolTinPlane(0, 0, 10, 10, (x, y) => 10 + 0.1 * x);
            var grid = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var r = VolumeEngine.Compute(tin, grid, new VolumeOptions { CellSize = 1 });
            // Nodos comunes: x 1..10, y 1..10 (la malla no vale en x = 0 ni en y = 0, medio paso fuera de su rejilla)
            Check(r.CellsEvaluated == 81, "celdas TIN-malla " + r.CellsEvaluated);
            VolNear(r.Cut, 9 * (9 + 0.1 * 49.5), 1e-3, "desmonte TIN-malla (125,55)");

            // Dos TIN de la misma extensión: 10 x 10 celdas, también en el borde
            var tin2 = VolTinPlane(0, 0, 10, 10, (x, y) => 9);
            var rt = VolumeEngine.Compute(tin, tin2, new VolumeOptions { CellSize = 1 });
            Check(rt.CellsEvaluated == 100, "celdas TIN-TIN " + rt.CellsEvaluated);
            VolNear(rt.Cut, 100 + 0.1 * 5 * 100, 1e-6, "desmonte TIN-TIN (150)");
            // Superficies al revés: terraplén
            var rf = VolumeEngine.Compute(tin2, tin, new VolumeOptions { CellSize = 1 });
            VolNear(rf.Fill, 150, 1e-6, "terraplén TIN-TIN"); VolNear(rf.Cut, 0, 1e-12, "sin desmonte");
            // Sin celda indicada con TIN: error
            VolExpectError("TIN sin celda", () => VolumeEngine.Compute(tin, tin2, new VolumeOptions()), "dimensión de celda");
        }

        static void TestVolumeSupExample()
        {
            // Diferencia de Superficies de el programa de referencia con los .SUP de Ejemplo03 y celda 1 m (Funciones_probadas.md §11 y §19.2):
            // desmonte 1 161.985 (área 774.000) exactos; terraplén 15 876.455 (a un 0,04 % por las celdas parciales del borde)
            var a = SupFile.Read(Ex25(System.IO.Path.Combine("Ejemplo03", "topograficoInicial.SUP")));
            var b = SupFile.Read(Ex25(System.IO.Path.Combine("Ejemplo03", "topograficoFinal.SUP")));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = 1 });
            Console.WriteLine("       desmonte {0:F3} terraplén {1:F3} áreas {2:F3} / {3:F3} / {4:F3} ({5} ms)",
                r.Cut, r.Fill, r.CutArea, r.FillArea, r.NoVolumeArea, sw.ElapsedMilliseconds);
            VolNear(r.Cut, 1161.985, 0.01, "desmonte (el programa de referencia 161.985)");
            VolNear(r.CutArea, 774.000, 1e-6, "área en desmonte (el programa de referencia)");
            VolNear(r.Fill, 15876.455, 15876.455 * 0.001, "terraplén (el programa de referencia 876.455, tolerancia 0,1 %)");
            VolNear(r.FillArea, 5149.881, 5149.881 * 0.005, "área en terraplén (el programa de referencia 149.881)");
        }
    }
}
