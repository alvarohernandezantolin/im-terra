using System;
using System.Collections.Generic;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>
    /// Cubicación: celdas parciales del borde entre dos triangulaciones (el programa de referencia: «Usar celdas parciales en contorno»).
    /// Una celda de la que solo algunos nodos están dentro de la zona común cuenta con su área recortada a esa zona
    /// y con la media de las cotas de sus nodos válidos.
    /// </summary>
    static partial class Program
    {
        static void TestVolumePartialCells()
        {
            // Dos cuadrados [0,3; 9,7]² (94 x 94 dm) fuera de la retícula de 1 m: celdas completas = 8 x 8 = 64
            var a = VolSquareTin(0.3, 0.3, 9.4, 9.4, 10);
            var b = VolSquareTin(0.3, 0.3, 9.4, 9.4, 9);
            var off = VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = 1, UsePartialBorderCells = false });
            VolNear(off.CutArea, 64, 1e-9, "sin celdas parciales: 64 celdas completas"); Check(off.CellsEvaluated == 64, "celdas " + off.CellsEvaluated);

            var on = VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = 1 });
            VolNear(on.CutArea, 9.4 * 9.4, 1e-9, "con celdas parciales el área es la de la zona común (88,36)");
            VolNear(on.Cut, 9.4 * 9.4, 1e-9, "Δ = 1 en todas las celdas parciales: volumen = área"); VolNear(on.Fill, 0, 1e-12, "sin terraplén");
            Check(new VolumeOptions().UsePartialBorderCells, "por defecto activadas, como en el programa de referencia");

            // Zona común no rectangular: triángulos; el área total sigue siendo la del recinto
            var t1 = VolTriangle(0.3, 0.3, 9.3, 0.3, 0.3, 9.3, (x, y) => 10);
            var t2 = VolTriangle(0.3, 0.3, 9.3, 0.3, 0.3, 9.3, (x, y) => 9);
            var rt = VolumeEngine.Compute(t1, t2, new VolumeOptions { CellSize = 1 });
            VolNear(rt.CutArea, 40.5 - 2 * 0.045, 1e-9, "área del triángulo (40,5) menos las dos puntas de 0,045 en celdas sin ningún nodo válido");
            VolNear(rt.Cut, 40.5 - 2 * 0.045, 1e-9, "volumen del triángulo");

            // Celdas cuyo Δ cambia de signo en el borde se clasifican por la media de los nodos válidos (sin fallar)
            var c1 = VolSquareTin(0.3, 0.3, 9.4, 9.4, 10, 0.2);
            var c2 = VolSquareTin(0.3, 0.3, 9.4, 9.4, 10 + 0.2 * 5);
            var rc = VolumeEngine.Compute(c1, c2, new VolumeOptions { CellSize = 1 });
            VolNear(rc.CutArea + rc.FillArea + rc.NoVolumeArea, 9.4 * 9.4, 1e-9, "las tres áreas suman la zona común");

            // El visitante recibe el área recortada de cada celda parcial
            double sum = 0; int partial = 0;
            VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = 1 }, c => { sum += c.Area; if (c.Area < 1 - 1e-9) partial++; });
            VolNear(sum, 88.36, 1e-9, "áreas del visitante"); Check(partial == 36, "celdas parciales: " + partial);

            // Sin efecto con una malla (no hay contorno de superficie), con contorno o con filtro de cotas
            var g = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var mixed = VolumeEngine.Compute(VolSquareTin(0.3, 0.3, 9.4, 9.4, 10), g, new VolumeOptions { CellSize = 1 });
            Check(mixed.CellsEvaluated == 64, "malla y TIN: solo celdas completas " + mixed.CellsEvaluated);
            var withContour = VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = 1, Contour = new List<List<XYZ>> { VolRect(-1, -1, 12, 12) } });
            Check(withContour.CellsEvaluated == 64, "con contorno solo celdas completas " + withContour.CellsEvaluated);
            var withFilter = VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = 1, UseZFilter = true, ZMin = 0, ZMax = 100 });
            Check(withFilter.CellsEvaluated == 64, "con filtro solo celdas completas " + withFilter.CellsEvaluated);
        }

        static void TestVolumePartialExample()
        {
            // el programa de referencia, .SUP de Ejemplo03 con celdas de 0,5, 1 y 2 m: con las celdas parciales del borde se llega al área total de la zona
            // común (63 408) y el volumen queda a menos de 0,005 % (antes del tratamiento del borde, el área sin volumen se quedaba 1,7 % corta)
            var a = SupFile.Read(Ex25(System.IO.Path.Combine("Ejemplo03", "topograficoInicial.SUP")));
            var b = SupFile.Read(Ex25(System.IO.Path.Combine("Ejemplo03", "topograficoFinal.SUP")));
            //             celda, desmonte, terraplén, áreaD, áreaT, áreaN  (el programa de referencia) y tolerancias: volumen desmonte, terraplén, áreas D, T, N
            var cases = new[]
            {
                new { Cell = 0.5, T = new[] { 1162.922, 15877.727, 745.492, 5022.137, 57640.712 }, Tol = new[] { 0.02, 0.3, 0.3, 0.3, 1.5 } },
                new { Cell = 1.0, T = new[] { 1161.985, 15876.455, 774.000, 5149.881, 57484.146 }, Tol = new[] { 0.01, 0.8, 0.01, 1.0, 4.0 } },
                new { Cell = 2.0, T = new[] { 1164.494, 15874.705, 825.937, 5429.412, 57150.514 }, Tol = new[] { 0.06, 0.6, 2.0, 0.5, 9.0 } },
            };
            foreach (var cs in cases)
            {
                var r = VolumeEngine.Compute(a, b, new VolumeOptions { CellSize = cs.Cell });
                Console.WriteLine("       celda {0}: desmonte {1:F3} terraplén {2:F3} áreas {3:F3} / {4:F3} / {5:F3} (total {6:F3})",
                    cs.Cell, r.Cut, r.Fill, r.CutArea, r.FillArea, r.NoVolumeArea, r.CutArea + r.FillArea + r.NoVolumeArea);
                string w = "celda " + cs.Cell + ": ";
                VolNear(r.Cut, cs.T[0], cs.Tol[0], w + "desmonte"); VolNear(r.Fill, cs.T[1], cs.Tol[1], w + "terraplén");
                VolNear(r.CutArea, cs.T[2], cs.Tol[2], w + "área en desmonte"); VolNear(r.FillArea, cs.T[3], cs.Tol[3], w + "área en terraplén");
                VolNear(r.NoVolumeArea, cs.T[4], cs.Tol[4], w + "área sin volumen");
            }
        }
    }
}
