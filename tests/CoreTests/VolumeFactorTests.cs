using System;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: factores multiplicadores y volúmenes iniciales (RF-9; Funciones_probadas.md §19.5).</summary>
    static partial class Program
    {
        static void TestVolumeFactors()
        {
            var terrain = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var lower = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var higher = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 11);

            var o = new VolumeOptions();
            Check(o.CutFactor == 1 && o.FillFactor == 1 && o.InitialCut == 0 && o.InitialFill == 0, "factores 1 e iniciales 0 por defecto");

            // volumen final = volumen calculado × factor + volumen inicial; las áreas no cambian
            var c = VolumeEngine.Compute(terrain, lower, new VolumeOptions { CutFactor = 2, InitialCut = 10 });
            VolNear(c.Cut, 210, 1e-9, "desmonte 100 × 2 + 10"); VolNear(c.CutRaw, 100, 1e-9, "el volumen calculado se conserva");
            VolNear(c.CutArea, 100, 1e-9, "el área no cambia con el factor"); VolNear(c.Fill, 0, 1e-12, "terraplén sin cambio");
            var f = VolumeEngine.Compute(terrain, higher, new VolumeOptions { FillFactor = 0.5, InitialFill = 50, CutFactor = 7, InitialCut = 3 });
            VolNear(f.Fill, 100, 1e-9, "terraplén 100 × 0,5 + 50"); VolNear(f.FillRaw, 100, 1e-9, "terraplén calculado");
            VolNear(f.Cut, 3, 1e-9, "sin celdas de desmonte, el desmonte final es el inicial"); VolNear(f.Difference, 3 - 100, 1e-9, "diferencia con los valores finales");
            VolNear(f.FillArea, 100, 1e-9, "área en terraplén");

            // El detalle celda a celda conserva los volúmenes sin factor
            double sum = 0;
            VolumeEngine.Compute(terrain, lower, new VolumeOptions { CutFactor = 3 }, cell => sum += cell.Volume);
            VolNear(sum, 100, 1e-9, "las celdas llevan el volumen calculado, sin factor");

            // Factor 0: solo queda el inicial; factores no admisibles: error
            var z = VolumeEngine.Compute(terrain, lower, new VolumeOptions { CutFactor = 0, InitialCut = 5 });
            VolNear(z.Cut, 5, 1e-12, "factor 0");
            VolExpectError("factor negativo", new VolumeOptions { FillFactor = -1 }.Validate, "factor");
            VolExpectError("factor NaN", new VolumeOptions { CutFactor = double.NaN }.Validate, "factor");
            VolExpectError("inicial infinito", new VolumeOptions { InitialFill = double.PositiveInfinity }.Validate, "inicial");
            new VolumeOptions { InitialCut = -20 }.Validate(); // un volumen inicial negativo se admite (descuento)
        }

        static void TestVolumeFactorsExample()
        {
            // el programa de referencia, mallas de Ejemplo03: factores 2 y 0,5, volúmenes iniciales 100 y 50 -> 2 424.469 y 7 987.365; áreas sin cambio
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var r = VolumeEngine.Compute(a, b, new VolumeOptions { CutFactor = 2, FillFactor = 0.5, InitialCut = 100, InitialFill = 50 });
            Console.WriteLine("       desmonte {0:F3} terraplén {1:F3} diferencia {2:F3}", r.Cut, r.Fill, r.Difference);
            VolNear(r.Cut, 2424.469, 0.002, "desmonte con factor 2 y 100 (el programa de referencia 424.469)");
            VolNear(r.Fill, 7987.365, 0.002, "terraplén con factor 0,5 y 50 (el programa de referencia 987.365)");
            VolNear(r.CutArea, 742.750, 1e-6, "área en desmonte sin cambio"); VolNear(r.FillArea, 5018.250, 1e-6, "área en terraplén sin cambio");
        }
    }
}
