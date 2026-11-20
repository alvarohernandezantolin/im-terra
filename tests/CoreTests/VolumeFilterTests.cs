using System;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: filtro de cotas (RF-11; Funciones_probadas.md §19.5).</summary>
    static partial class Program
    {
        static void TestVolumeZFilter()
        {
            // Primera superficie z = x (nodos x = 0,5..10,5); segunda z = x − 1: Δ = 1 en todas las celdas
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => x);
            var b = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => x - 1);

            var all = VolumeEngine.Compute(a, b, new VolumeOptions());
            VolNear(all.Cut, 100, 1e-6, "sin filtro");

            // Nodos con x = 3,5, 4,5 y 5,5 dentro de [3, 6]: dos columnas de celdas por diez filas
            var f = VolumeEngine.Compute(a, b, new VolumeOptions { UseZFilter = true, ZMin = 3, ZMax = 6 });
            Check(f.CellsEvaluated == 20, "celdas con los 4 nodos en el rango: " + f.CellsEvaluated);
            VolNear(f.Cut, 20, 1e-6, "desmonte filtrado"); VolNear(f.CutArea, 20, 1e-9, "el área solo cuenta las celdas evaluadas");
            VolNear(f.NoVolumeArea, 0, 1e-12, "las celdas fuera del rango no son «sin volumen»");

            // Los límites están incluidos; una celda con un solo nodo fuera no se evalúa
            var lim = VolumeEngine.Compute(a, b, new VolumeOptions { UseZFilter = true, ZMin = 3.5, ZMax = 5.5 });
            Check(lim.CellsEvaluated == 20, "límites incluidos: " + lim.CellsEvaluated);
            var tight = VolumeEngine.Compute(a, b, new VolumeOptions { UseZFilter = true, ZMin = 3.5, ZMax = 5.4 });
            Check(tight.CellsEvaluated == 10, "un nodo fuera del rango excluye la celda: " + tight.CellsEvaluated);

            // El filtro mira la primera superficie: los valores de la segunda no cuentan
            var b2 = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => x - 100);
            var g = VolumeEngine.Compute(a, b2, new VolumeOptions { UseZFilter = true, ZMin = 3, ZMax = 6 });
            Check(g.CellsEvaluated == 20, "la segunda superficie fuera del rango no importa: " + g.CellsEvaluated);

            // Rango sin celdas: la zona común queda vacía (RF-20)
            VolExpectError("rango sin celdas", () => VolumeEngine.Compute(a, b, new VolumeOptions { UseZFilter = true, ZMin = 50, ZMax = 60 }), "zona común");

            // Validación
            VolExpectError("mínima mayor que máxima", new VolumeOptions { UseZFilter = true, ZMin = 6, ZMax = 3 }.Validate, "filtro");
            VolExpectError("cota NaN", new VolumeOptions { UseZFilter = true, ZMin = double.NaN, ZMax = 3 }.Validate, "filtro");
            new VolumeOptions { UseZFilter = false, ZMin = 6, ZMax = 3 }.Validate(); // desactivado: no se valida

            // Muestreo (malla y TIN): nodos en coordenadas enteras x = 1..10, z = x; filtro [3, 6] = nodos 3, 4, 5, 6 -> 3 columnas x 9 filas
            var tin = VolTinPlane(0, 0, 12, 12, (x, y) => x - 1);
            var s = VolumeEngine.Compute(a, tin, new VolumeOptions { CellSize = 1, UseZFilter = true, ZMin = 3, ZMax = 6 });
            Check(s.CellsEvaluated == 27, "filtro en el muestreo: " + s.CellsEvaluated);
            VolNear(s.Cut, 27, 1e-6, "desmonte filtrado en el muestreo");
        }

        static void TestVolumeZFilterExample()
        {
            // el programa de referencia, mallas de Ejemplo03, filtro de cotas 350-360: terraplén 4 120.201 y áreas 742.750 / 1 654.000 / 15 888.500
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var r = VolumeEngine.Compute(a, b, new VolumeOptions { UseZFilter = true, ZMin = 350, ZMax = 360 });
            Console.WriteLine("       desmonte {0:F3} terraplén {1:F3} áreas {2:F3} / {3:F3} / {4:F3}", r.Cut, r.Fill, r.CutArea, r.FillArea, r.NoVolumeArea);
            VolNear(r.Fill, 4120.201, 0.01, "terraplén filtrado (el programa de referencia 120.201)");
            VolNear(r.CutArea, 742.750, 1e-6, "área en desmonte"); VolNear(r.FillArea, 1654.000, 1e-6, "área en terraplén");
            VolNear(r.NoVolumeArea, 15888.500, 1e-6, "área sin volumen");
        }

        static void TestVolumeZFilterExample2()
        {
            // el programa de referencia, mallas de Ejemplo03, tres filtros más (T0.3): el filtro mira solo la primera malla y los límites se comparan
            // en doble precisión (cota del nodo en float pasada a double) con ambos incluidos
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var cases = new[]
            {
                // mín, máx, desmonte, terraplén, áreaD, áreaT, áreaN
                new { Min = 355.0, Max = 365.0, T = new[] { 1161.968, 4061.541, 734.250, 1480.750, 16285.000 } },       // 1.ª malla: no la 2.ª ni las dos
                new { Min = 350.442, Max = 360.0, T = new[] { 1162.234, 3099.988, 742.750, 1399.000, 13975.250 } },    // nodos de 350,442 (float) quedan fuera
                new { Min = 345.0, Max = 350.442, T = new[] { 0.0, 8422.651, 0.0, 1973.750, 14584.000 } },              // pero no son «exclusivos»
            };
            foreach (var cs in cases)
            {
                var r = VolumeEngine.Compute(a, b, new VolumeOptions { UseZFilter = true, ZMin = cs.Min, ZMax = cs.Max });
                string w = "filtro " + cs.Min + "-" + cs.Max + ": ";
                VolNear(r.Cut, cs.T[0], 0.01, w + "desmonte"); VolNear(r.Fill, cs.T[1], 0.01, w + "terraplén");
                VolNear(r.CutArea, cs.T[2], 1e-6, w + "área en desmonte"); VolNear(r.FillArea, cs.T[3], 1e-6, w + "área en terraplén");
                VolNear(r.NoVolumeArea, cs.T[4], 1e-6, w + "área sin volumen");
            }
        }
    }
}
