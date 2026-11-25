using System;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: oráculos de el programa de referencia con las mallas de Ejemplo03 (Funciones_probadas.md §19.1).</summary>
    static partial class Program
    {
        static void TestVolumeExampleMeshes()
        {
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = VolumeEngine.Compute(a, b, new VolumeOptions());
            long ms = sw.ElapsedMilliseconds;
            Console.WriteLine("       desmonte {0:F3} terraplén {1:F3} diferencia {2:F3} áreas {3:F3} / {4:F3} / {5:F3} ({6} celdas, {7} ms)",
                r.Cut, r.Fill, r.Difference, r.CutArea, r.FillArea, r.NoVolumeArea, r.CellsEvaluated, ms);

            Check(ms < 10000, "las mallas de 804 x 640 nodos deben cubicarse en menos de 10 s: " + ms + " ms");
            // Resultado de Diferencia de Mallas de el programa de referencia con los parámetros por defecto
            VolNear(r.Cut, 1162.234, 0.01, "volumen en desmonte (el programa de referencia 162.234)");
            VolNear(r.Fill, 15874.731, 0.01, "volumen en terraplén (el programa de referencia 874.731)");
            VolNear(r.Difference, -14712.496, 0.02, "diferencia (el programa de referencia 712.496)");
            VolNear(r.CutArea, 742.750, 1e-6, "área en desmonte"); VolNear(r.FillArea, 5018.250, 1e-6, "área en terraplén");
            VolNear(r.NoVolumeArea, 57151.250, 1e-6, "área sin volumen");
            VolNear(r.TopsoilVolume, 0, 1e-12, "sin tierra vegetal");
            Check(r.Method == VolumeMethod.Grid && Math.Abs(r.CellSize - 0.5) < 1e-12, "método y celda");

            // Con el visitante se obtienen las caras del mapa que dibuja el programa de referencia: 2 971 de desmonte y 20 073 de terraplén (§19.4)
            int cut = 0, fill = 0;
            VolumeEngine.Compute(a, b, new VolumeOptions(), c => { if (c.Class == VolumeClass.Cut) cut++; else if (c.Class == VolumeClass.Fill) fill++; });
            Check(cut == 2971 && fill == 20073, "celdas con volumen: " + cut + " de desmonte y " + fill + " de terraplén");
        }
    }
}
