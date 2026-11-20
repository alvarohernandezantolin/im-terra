using System;
using System.Collections.Generic;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación por triangulación exacta (RF-7, RF-8; plan D-5).</summary>
    static partial class Program
    {
        /// <summary>Triangulación de un solo triángulo con la cota z(x, y) en cada vértice.</summary>
        static Tin VolTriangle(double x0, double y0, double x1, double y1, double x2, double y2, Func<double, double, double> z)
            => new Tin(new[] { x0, x1, x2 }, new[] { y0, y1, y2 }, new[] { z(x0, y0), z(x1, y1), z(x2, y2) }, new[] { 0, 1, 2 });

        static VolumeOptions VolExact() => new VolumeOptions { Method = VolumeMethod.ExactTin };

        static void TestVolumeTinClip()
        {
            // 1) Mismo triángulo, cota 10 frente a 9: Δ = 1 sobre el área 8
            var a = VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 10);
            var b = VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 9);
            var r = VolumeEngine.Compute(a, b, VolExact());
            VolNear(r.Cut, 8, 1e-9, "desmonte de triángulos iguales"); VolNear(r.CutArea, 8, 1e-9, "área en desmonte"); VolNear(r.Fill, 0, 1e-12, "sin terraplén");
            Check(r.Method == VolumeMethod.ExactTin, "método del resultado");

            // 2) La segunda triangulación es un triángulo mayor e inclinado: Δ = 1 − 0,1·x sobre el triángulo (0,0),(4,0),(0,4)
            //    ∫Δ = 8 − 0,1·(8 · 4/3) = 6,93333
            var big = VolTriangle(-10, -10, 20, -10, -10, 20, (x, y) => 9 + 0.1 * x);
            var r2 = VolumeEngine.Compute(a, big, VolExact());
            VolNear(r2.Cut, 8 - 0.1 * 8 * 4.0 / 3.0, 1e-9, "desmonte con plano inclinado"); VolNear(r2.CutArea, 8, 1e-9, "área del solape");

            // 3) Δ cruza el cero: primera z = 10, segunda z = 10 + 0,5·(x − 2) -> Δ = −0,5·(x − 2)
            //    desmonte = ∫0..2 0,5(2−x)(4−x)dx = 10/3 en 6 m²; terraplén = ∫2..4 0,5(x−2)(4−x)dx = 2/3 en 2 m²
            var cross = VolTriangle(-10, -10, 20, -10, -10, 20, (x, y) => 10 + 0.5 * (x - 2));
            var r3 = VolumeEngine.Compute(VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 10), cross, VolExact());
            VolNear(r3.Cut, 10.0 / 3.0, 1e-9, "desmonte donde Δ > 0"); VolNear(r3.Fill, 2.0 / 3.0, 1e-9, "terraplén donde Δ < 0");
            VolNear(r3.CutArea, 6, 1e-9, "área en desmonte"); VolNear(r3.FillArea, 2, 1e-9, "área en terraplén"); VolNear(r3.NoVolumeArea, 0, 1e-9, "sin área sin volumen");
            VolNear(r3.Difference, 10.0 / 3.0 - 2.0 / 3.0, 1e-9, "diferencia");

            // Al revés: el desmonte y el terraplén se intercambian
            var r3b = VolumeEngine.Compute(cross, VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 10), VolExact());
            VolNear(r3b.Fill, 10.0 / 3.0, 1e-9, "al revés: terraplén"); VolNear(r3b.Cut, 2.0 / 3.0, 1e-9, "al revés: desmonte");

            // 4) Solape parcial: (0,0),(4,0),(0,4) frente a (2,0),(6,0),(2,4): el solape es el triángulo (2,0),(4,0),(2,2), de área 2
            var c = VolTriangle(2, 0, 6, 0, 2, 4, (x, y) => 9);
            var r4 = VolumeEngine.Compute(VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 10), c, VolExact());
            VolNear(r4.Cut, 2, 1e-9, "desmonte del solape parcial"); VolNear(r4.CutArea, 2, 1e-9, "área del solape");

            // 5) Sin solape o con un solo punto en común: no hay zona común
            var far = VolTriangle(10, 10, 14, 10, 10, 14, (x, y) => 9);
            VolExpectError("triángulos separados", () => VolumeEngine.Compute(a, far, VolExact()), "zona común");
            var touch = VolTriangle(4, 0, 8, 0, 4, 4, (x, y) => 9);
            VolExpectError("triángulos en contacto por un borde", () => VolumeEngine.Compute(a, touch, VolExact()), "zona común");

            // 6) Superficie que no es una triangulación con el método exacto: error que propone las mallas (RF-8)
            var grid = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            VolExpectError("malla con el método exacto", () => VolumeEngine.Compute(a, grid, VolExact()), "mallas");
            VolExpectError("malla como primera superficie", () => VolumeEngine.Compute(grid, a, VolExact()), "mallas");

            // 7) Factores e iniciales también en el método exacto
            var o = VolExact(); o.CutFactor = 2; o.InitialCut = 5; o.FillFactor = 3; o.InitialFill = 1;
            var r7 = VolumeEngine.Compute(VolTriangle(0, 0, 4, 0, 0, 4, (x, y) => 10), cross, o);
            VolNear(r7.Cut, 10.0 / 3.0 * 2 + 5, 1e-9, "factor e inicial del desmonte"); VolNear(r7.Fill, 2.0 / 3.0 * 3 + 1, 1e-9, "factor e inicial del terraplén");
            VolNear(r7.CutRaw, 10.0 / 3.0, 1e-9, "volumen calculado");

            // 8) Opciones que el método exacto no admite: contorno, filtro de cotas y tierra vegetal
            var oc = VolExact(); oc.Contour = new List<List<XYZ>> { VolRect(0, 0, 3, 3) };
            VolExpectError("contorno con el método exacto", () => VolumeEngine.Compute(a, b, oc), "método de mallas");
            var of = VolExact(); of.UseZFilter = true; of.ZMin = 0; of.ZMax = 20;
            VolExpectError("filtro con el método exacto", () => VolumeEngine.Compute(a, b, of), "método de mallas");
            var ot = VolExact(); ot.TopsoilThickness = 0.3;
            Check(VolumeEngine.Compute(a, b, ot).TopsoilVolume == 0, "la tierra vegetal sin contorno no tiene efecto, como en mallas");
        }
    }
}
