using System;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación exacta: robustez (coordenadas UTM, triángulos degenerados, huecos, extensiones distintas).</summary>
    static partial class Program
    {
        static Tin VolSquareTin(double x0, double y0, double w, double h, double z, double dzdx = 0)
            => new Tin(new[] { x0, x0 + w, x0 + w, x0 }, new[] { y0, y0, y0 + h, y0 + h }, new[] { z + dzdx * x0, z + dzdx * (x0 + w), z + dzdx * (x0 + w), z + dzdx * x0 }, new[] { 0, 1, 2, 0, 2, 3 });

        static void TestVolumeTinRobust()
        {
            // 1) Coordenadas UTM: el mismo caso desplazado 335 000 / 4 084 000 da el mismo resultado
            var r0 = VolumeEngine.Compute(VolSquareTin(0, 0, 10, 10, 10, 0.1), VolSquareTin(0, 0, 10, 10, 9), VolExact());
            double ux = 335000, uy = 4084000;
            var r1 = VolumeEngine.Compute(VolSquareTin(ux, uy, 10, 10, 10 - 0.1 * ux, 0.1), VolSquareTin(ux, uy, 10, 10, 9), VolExact());
            // En UTM la cota de A es 10 + 0,1(x − ux) = (10 − 0,1·ux) + 0,1x
            VolNear(r0.Cut, 150, 1e-9, "caso base"); VolNear(r1.Cut, 150, 1e-6, "mismo caso en coordenadas UTM"); VolNear(r1.CutArea, 100, 1e-6, "área en UTM");

            // 2) Triángulo degenerado (vértices alineados) en la primera triangulación: se ignora
            var deg = new Tin(new[] { 0.0, 10, 10, 0, 5 }, new[] { 0.0, 0, 10, 10, 0 }, new[] { 10.0, 10, 10, 10, 10 }, new[] { 0, 1, 2, 0, 2, 3, 0, 4, 1 });
            var rd = VolumeEngine.Compute(deg, VolSquareTin(0, 0, 10, 10, 9), VolExact());
            VolNear(rd.Cut, 100, 1e-9, "triángulo degenerado ignorado"); Check(!double.IsNaN(rd.Cut), "sin NaN");

            // 3) Hueco: anillo de 8 triángulos alrededor de un cuadrado vacío [4,6]²; desmonte = 1 × (100 − 4)
            var xs = new[] { 0.0, 10, 10, 0, 4, 6, 6, 4 }; var ys = new[] { 0.0, 0, 10, 10, 4, 4, 6, 6 };
            var ring = new Tin(xs, ys, new[] { 10.0, 10, 10, 10, 10, 10, 10, 10 },
                new[] { 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7 });
            var rh = VolumeEngine.Compute(ring, VolSquareTin(0, 0, 10, 10, 9), VolExact());
            VolNear(rh.Cut, 96, 1e-9, "anillo con hueco: volumen"); VolNear(rh.CutArea, 96, 1e-9, "anillo con hueco: área");
            // Y al revés (el hueco en la segunda)
            var rh2 = VolumeEngine.Compute(VolSquareTin(0, 0, 10, 10, 11), ring, VolExact());
            VolNear(rh2.Cut, 96, 1e-9, "hueco en la segunda: volumen");

            // 4) Extensiones distintas: solo cuenta el solape [5,10] x [0,10]
            var rp = VolumeEngine.Compute(VolSquareTin(0, 0, 10, 10, 10), VolSquareTin(5, 0, 10, 10, 9), VolExact());
            VolNear(rp.Cut, 50, 1e-9, "solape parcial de cuadrados"); VolNear(rp.CutArea, 50, 1e-9, "área del solape");

            // 5) Superficies que difieren menos que el ruido numérico: todo «sin volumen», sin signos espurios
            var rn = VolumeEngine.Compute(VolSquareTin(0, 0, 10, 10, 10), VolSquareTin(0, 0, 10, 10, 10 + 1e-11), VolExact());
            VolNear(rn.Cut + rn.Fill, 0, 1e-8, "diferencias de 1e-11: sin volumen"); VolNear(rn.NoVolumeArea, 100, 1e-8, "área sin volumen");

            // 6) Resultados siempre finitos y no negativos con TIN aleatorios
            var a = VolRandomTin(7, 300, 50, (x, y) => 20 + 0.05 * x + 0.5 * Math.Sin(x / 5));
            var b = VolRandomTin(8, 300, 50, (x, y) => 20 + 0.05 * y + 0.5 * Math.Cos(y / 5));
            var rr = VolumeEngine.Compute(a, b, VolExact());
            Check(!double.IsNaN(rr.Cut) && !double.IsNaN(rr.Fill) && rr.Cut >= 0 && rr.Fill >= 0, "volúmenes finitos y no negativos");
            VolNear(rr.CutArea + rr.FillArea + rr.NoVolumeArea, 2500, 1e-6, "las piezas cubren todo el cuadrado de 50 x 50");
        }
    }
}
