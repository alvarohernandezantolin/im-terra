using System;
using System.Collections.Generic;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: contorno con islas (RF-10; Funciones_probadas.md §19.5).</summary>
    static partial class Program
    {
        static List<XYZ> VolRect(double x0, double y0, double x1, double y1)
            => new List<XYZ> { new XYZ(x0, y0, 0), new XYZ(x1, y0, 0), new XYZ(x1, y1, 0), new XYZ(x0, y1, 0) };

        static void TestVolumeContour()
        {
            // Mallas de 11 x 11 nodos (0,5..10,5), celda de 1 m: Δ = 1 en cada celda
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var b = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);

            // Una celda cuenta solo si sus cuatro nodos están dentro: nodos 1,5..5,5 en X e Y (5 x 5) -> 4 x 4 = 16 celdas
            var o = new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(1.2, 1.2, 5.8, 5.8) } };
            var r = VolumeEngine.Compute(a, b, o);
            Check(r.CellsEvaluated == 16, "celdas con los cuatro nodos dentro del contorno: " + r.CellsEvaluated);
            VolNear(r.Cut, 16, 1e-9, "desmonte dentro del contorno"); VolNear(r.CutArea, 16, 1e-9, "área dentro del contorno");

            // Isla: los nodos dentro de un segundo anillo quedan fuera (regla par-impar). Exterior 7 x 7 nodos = 36 celdas;
            // isla con 3 x 3 nodos: dejan de contar las celdas que tocan alguno (4 x 4 = 16) -> 20
            var island = new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(1.2, 1.2, 7.8, 7.8), VolRect(3.2, 3.2, 5.8, 5.8) } };
            var ri = VolumeEngine.Compute(a, b, island);
            Check(ri.CellsEvaluated == 20, "con una isla: " + ri.CellsEvaluated);
            VolNear(ri.Cut, 20, 1e-9, "desmonte con isla");

            // Varios contornos separados se suman: 3 x 3 nodos cada uno -> 2 x 2 celdas
            var two = new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(1.2, 1.2, 3.8, 3.8), VolRect(6.2, 6.2, 8.8, 8.8) } };
            Check(VolumeEngine.Compute(a, b, two).CellsEvaluated == 8, "dos contornos de 2 x 2 celdas");

            // La regla de los cuatro nodos: un cuadrado que contiene exactamente los de la celda (0,0)
            var node = new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(0.3, 9.3, 1.7, 10.7) } };
            var rn = VolumeEngine.Compute(a, b, node);
            Check(rn.CellsEvaluated == 1, "solo la celda con sus cuatro nodos dentro: " + rn.CellsEvaluated);
            var c = new List<VolumeCell>();
            VolumeEngine.Compute(a, b, node, c.Add);
            VolNear(c[0].X, 1, 1e-12, "es la celda de centro (1, 10)"); VolNear(c[0].Y, 10, 1e-12, "es la celda de centro (1, 10)");

            // El contorno puede ir en sentido horario o antihorario y dar la vuelta con el primer punto repetido
            var rev = VolRect(1.2, 1.2, 5.8, 5.8); rev.Reverse(); rev.Add(rev[0]);
            Check(VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>> { rev } }).CellsEvaluated == 16, "sentido contrario y anillo cerrado con punto repetido");

            // Contorno no cóncavo (L): barra horizontal 7 x 2 celdas + barra vertical 2 x 7 - solape 2 x 2 = 24
            var l = new List<XYZ> { new XYZ(1.2, 1.2, 0), new XYZ(8.8, 1.2, 0), new XYZ(8.8, 3.8, 0), new XYZ(3.8, 3.8, 0), new XYZ(3.8, 8.8, 0), new XYZ(1.2, 8.8, 0) };
            var rl = VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>> { l } });
            Check(rl.CellsEvaluated == 24, "contorno en L: " + rl.CellsEvaluated);
        }

        static void TestVolumeContourEdgeCases()
        {
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var b = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            // Contorno fuera de la zona común, más pequeño que una celda o con una sola fila de nodos: nada que calcular (RF-20)
            VolExpectError("contorno fuera", () => VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(100, 100, 120, 120) } }), "zona común");
            VolExpectError("contorno diminuto", () => VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(2.1, 2.1, 2.3, 2.3) } }), "zona común");
            VolExpectError("una fila de nodos", () => VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(0.3, 9.7, 2.7, 10.7) } }), "zona común");
            // Filtro de cotas sin celdas: también es una zona común vacía
            VolExpectError("filtro sin celdas", () => VolumeEngine.Compute(a, b, new VolumeOptions { UseZFilter = true, ZMin = 50, ZMax = 60 }), "zona común");

            // Validación de los anillos
            VolExpectError("anillo de dos puntos", () => VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>> { new List<XYZ> { new XYZ(0, 0, 0), new XYZ(1, 1, 0) } } }), "contorno");
            VolExpectError("anillo con NaN", () => VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>> { new List<XYZ> { new XYZ(0, 0, 0), new XYZ(1, double.NaN, 0), new XYZ(2, 0, 0) } } }), "contorno");
            // Lista vacía o nula = sin contorno
            Check(VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>>() }).CellsEvaluated == 100, "lista vacía = sin contorno");
            // Autointersección (lazo): par-impar sin fallar
            var bow = new List<XYZ> { new XYZ(1.2, 1.2, 0), new XYZ(8.8, 8.8, 0), new XYZ(8.8, 1.2, 0), new XYZ(1.2, 8.8, 0) };
            var rb = VolumeEngine.Compute(a, b, new VolumeOptions { Contour = new List<List<XYZ>> { bow } });
            Check(rb.CellsEvaluated > 0 && rb.CellsEvaluated < 100, "contorno con autointersección: " + rb.CellsEvaluated);
        }

        static void TestVolumeContourSampled()
        {
            // Muestreo: malla (z = x) frente a TIN (z = x − 1), celda 1 m, nodos enteros x, y = 1..10
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => x);
            var tin = VolTinPlane(0, 0, 12, 12, (x, y) => x - 1);
            // Nodos dentro de [1,6; 5,4] x [1,6; 4,4]: x = 2..5 (4) e y = 2..4 (3) -> 3 x 2 = 6 celdas
            var o = new VolumeOptions { CellSize = 1, Contour = new List<List<XYZ>> { VolRect(1.6, 1.6, 5.4, 4.4) } };
            var r = VolumeEngine.Compute(a, tin, o);
            Check(r.CellsEvaluated == 6, "celdas del muestreo con los cuatro nodos dentro del contorno: " + r.CellsEvaluated);
            VolNear(r.Cut, 6, 1e-6, "desmonte del muestreo dentro del contorno");
        }

        static void TestVolumeContourExample()
        {
            // el programa de referencia, mallas de Ejemplo03 y contorno rectangular de prueba: desmonte 519.312 y terraplén 11 657.001
            // (regla: los cuatro nodos de la celda dentro del contorno; áreas de el programa de referencia / 3 407.250 / 6 057.250)
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var o = new VolumeOptions { Contour = new List<List<XYZ>> { VolRect(335300.3, 4084600.4, 335400.3, 4084700.4) } };
            var r = VolumeEngine.Compute(a, b, o);
            Console.WriteLine("       desmonte {0:F3} terraplén {1:F3} áreas {2:F3} / {3:F3} / {4:F3}", r.Cut, r.Fill, r.CutArea, r.FillArea, r.NoVolumeArea);
            VolNear(r.Cut, 519.312, 0.01, "desmonte con contorno (el programa de referencia)");
            VolNear(r.Fill, 11657.001, 0.01, "terraplén con contorno (el programa de referencia 657.001)");
            VolNear(r.CutArea, 430.750, 1e-6, "área en desmonte (el programa de referencia)"); VolNear(r.FillArea, 3407.250, 1e-6, "área en terraplén (el programa de referencia 407.250)");
            VolNear(r.NoVolumeArea, 6057.250, 1e-6, "área sin volumen (el programa de referencia 057.250)");
        }
    }
}
