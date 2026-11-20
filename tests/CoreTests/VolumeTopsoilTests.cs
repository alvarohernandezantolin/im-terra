using System;
using System.Collections.Generic;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: tierra vegetal (RF-12; Funciones_probadas.md §19.5).</summary>
    static partial class Program
    {
        static void TestVolumeTopsoil()
        {
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var b = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var all = new List<List<XYZ>> { VolRect(-1, -1, 12, 12) }; // contorno que abarca toda la malla: 100 celdas

            Check(new VolumeOptions().TopsoilThickness == 0, "espesor 0 por defecto");

            // Δ = z1 − espesor − z2 con la misma regla de contorno; Vol. tierra vegetal = espesor × área evaluada
            var r = VolumeEngine.Compute(a, b, new VolumeOptions { Contour = all, TopsoilThickness = 0.3 });
            VolNear(r.Cut, 70, 1e-6, "desmonte = (1 − 0,3) × 100"); VolNear(r.TopsoilVolume, 30, 1e-9, "tierra vegetal = 0,3 × 100 m²");
            VolNear(r.CutArea, 100, 1e-9, "área en desmonte"); VolNear(r.Fill, 0, 1e-12, "sin terraplén");

            // Un espesor igual a la diferencia deja las celdas «sin volumen» y uno mayor las convierte en terraplén
            var eq = VolumeEngine.Compute(a, b, new VolumeOptions { Contour = all, TopsoilThickness = 1.0 });
            VolNear(eq.NoVolumeArea, 100, 1e-9, "espesor = diferencia: sin volumen"); VolNear(eq.TopsoilVolume, 100, 1e-9, "tierra vegetal 1 × 100");
            var more = VolumeEngine.Compute(a, b, new VolumeOptions { Contour = all, TopsoilThickness = 1.5 });
            VolNear(more.Fill, 50, 1e-6, "espesor 1,5: terraplén 0,5 × 100"); VolNear(more.FillArea, 100, 1e-9, "área en terraplén"); VolNear(more.Cut, 0, 1e-12, "sin desmonte");

            // Solo las celdas evaluadas cuentan para la tierra vegetal (contorno parcial): 16 celdas -> 0,3 × 16
            var part = VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(1.2, 1.2, 5.8, 5.8) }, TopsoilThickness = 0.3 });
            VolNear(part.TopsoilVolume, 0.3 * 16, 1e-9, "tierra vegetal de las celdas dentro del contorno"); VolNear(part.Cut, 0.7 * 16, 1e-6, "desmonte parcial");

            // Sin contorno el espesor no tiene efecto
            var none = VolumeEngine.Compute(a, b, new VolumeOptions { TopsoilThickness = 0.3 });
            VolNear(none.Cut, 100, 1e-9, "sin contorno, desmonte sin cambio"); VolNear(none.TopsoilVolume, 0, 1e-12, "sin contorno, sin tierra vegetal");

            // El detalle celda a celda lleva la diferencia ya con el espesor y las cotas medias originales
            var cells = new List<VolumeCell>();
            VolumeEngine.Compute(a, b, new VolumeOptions { Contour = all, TopsoilThickness = 0.3 }, cells.Add);
            VolNear(cells[0].Delta, 0.7, 1e-6, "Δ con el espesor"); VolNear(cells[0].Z1, 10, 1e-6, "Z1 sin bajar");

            // Con factores: el factor del desmonte multiplica el volumen calculado con el espesor; la tierra vegetal no se multiplica
            var fac = VolumeEngine.Compute(a, b, new VolumeOptions { Contour = all, TopsoilThickness = 0.3, CutFactor = 2 });
            VolNear(fac.Cut, 140, 1e-6, "factor sobre el desmonte con espesor"); VolNear(fac.TopsoilVolume, 30, 1e-9, "la tierra vegetal no lleva factor");

            // Validación
            VolExpectError("espesor negativo", new VolumeOptions { TopsoilThickness = -0.1 }.Validate, "tierra vegetal");
            VolExpectError("espesor NaN", new VolumeOptions { TopsoilThickness = double.NaN }.Validate, "tierra vegetal");

            // Muestreo: malla (z = 10) y TIN (z = 9), celda 1 m y contorno -> nodos 2..5 en X e Y = 3 x 3 celdas
            var tin = VolTinPlane(0, 0, 12, 12, (x, y) => 9);
            var s = VolumeEngine.Compute(a, tin, new VolumeOptions { CellSize = 1, TopsoilThickness = 0.5, Contour = new List<List<XYZ>> { VolRect(1.6, 1.6, 5.4, 5.4) } });
            Check(s.CellsEvaluated == 9, "celdas del muestreo " + s.CellsEvaluated);
            VolNear(s.Cut, 0.5 * 9, 1e-6, "desmonte del muestreo con espesor"); VolNear(s.TopsoilVolume, 0.5 * 9, 1e-9, "tierra vegetal del muestreo");
        }

        static void TestVolumeTopsoilExample()
        {
            // el programa de referencia, mallas de Ejemplo03, contorno de prueba y tierra vegetal 0,3:
            // desmonte 400.607, terraplén 14 506.924, tierra vegetal 2 968.575, áreas 360.500 / 9 532.000 / 2.750
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var o = new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(335300.3, 4084600.4, 335400.3, 4084700.4) }, TopsoilThickness = 0.3 };
            var r = VolumeEngine.Compute(a, b, o);
            Console.WriteLine("       desmonte {0:F3} terraplén {1:F3} tierra vegetal {2:F3} áreas {3:F3} / {4:F3} / {5:F3}", r.Cut, r.Fill, r.TopsoilVolume, r.CutArea, r.FillArea, r.NoVolumeArea);
            VolNear(r.Cut, 400.607, 0.01, "desmonte (el programa de referencia)"); VolNear(r.Fill, 14506.924, 0.01, "terraplén (el programa de referencia 506.924)");
            VolNear(r.TopsoilVolume, 2968.575, 0.01, "tierra vegetal (el programa de referencia 968.575)");
            VolNear(r.CutArea, 360.500, 1e-6, "área en desmonte"); VolNear(r.FillArea, 9532.000, 1e-6, "área en terraplén"); VolNear(r.NoVolumeArea, 2.750, 1e-6, "área sin volumen");
        }
    }
}
