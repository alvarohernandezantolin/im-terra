using System;
using System.Collections.Generic;
using System.Diagnostics;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: progreso, cancelación y rendimiento (RF-19, RF-22).</summary>
    static partial class Program
    {
        static void TestVolumeProgress()
        {
            var a = VolGrid(101, 51, 0, 51, 1, 1, (x, y) => 10);
            var b = VolGrid(101, 51, 0, 51, 1, 1, (x, y) => 9);
            var seen = new List<double>();
            var r = VolumeEngine.Compute(a, b, new VolumeOptions(), null, p => { seen.Add(p); return true; });
            VolNear(r.Cut, 100 * 50, 1e-9, "el cálculo con progreso da el mismo resultado");
            Check(seen.Count >= 50, "el progreso se informa por filas: " + seen.Count + " avisos");
            for (int i = 0; i < seen.Count; i++)
            {
                Check(seen[i] >= 0 && seen[i] <= 1, "el progreso está entre 0 y 1: " + seen[i]);
                if (i > 0) Check(seen[i] >= seen[i - 1], "el progreso no retrocede");
            }
            VolNear(seen[seen.Count - 1], 1, 1e-12, "el último aviso es 1");

            // Lo mismo en el muestreo (celdas distintas)
            var c = VolGrid(51, 26, 0, 51, 2, 2, (x, y) => 9);
            seen.Clear();
            VolumeEngine.Compute(a, c, new VolumeOptions { CellSize = 1 }, null, p => { seen.Add(p); return true; });
            Check(seen.Count >= 40 && seen[seen.Count - 1] == 1, "progreso en el muestreo: " + seen.Count);
        }

        static void TestVolumeCancel()
        {
            var a = VolGrid(101, 51, 0, 51, 1, 1, (x, y) => 10);
            var b = VolGrid(101, 51, 0, 51, 1, 1, (x, y) => 9);
            int calls = 0;
            VolumeResult res = null; bool cancelled = false;
            try { res = VolumeEngine.Compute(a, b, new VolumeOptions(), null, p => ++calls < 10); }
            catch (VolumeException e) { cancelled = e.Cancelled; Check(e.Message.IndexOf("cancelado", StringComparison.OrdinalIgnoreCase) >= 0, "mensaje: " + e.Message); }
            Check(cancelled && res == null, "cancelar lanza VolumeException con Cancelled y no devuelve resultado parcial");
            Check(calls == 10, "se deja de calcular al cancelar: " + calls + " avisos");

            // En el muestreo también
            var c = VolGrid(51, 26, 0, 51, 2, 2, (x, y) => 9);
            calls = 0; cancelled = false;
            try { VolumeEngine.Compute(a, c, new VolumeOptions { CellSize = 1 }, null, p => ++calls < 5); }
            catch (VolumeException e) { cancelled = e.Cancelled; }
            Check(cancelled, "cancelación en el muestreo");

            // Un error de entradas no es una cancelación
            try { VolumeEngine.Compute(a, a, new VolumeOptions()); }
            catch (VolumeException e) { Check(!e.Cancelled, "un error de entradas no es una cancelación"); }
        }

        static void TestVolumePerformance()
        {
            // Mallas sintéticas de 2001 x 2001 nodos (4 millones de celdas) con la misma cuadrícula: directo
            var a = VolGrid(2001, 2001, 0, 2001, 1, 1, (x, y) => 10 + 0.001 * x);
            var b = VolGrid(2001, 2001, 0, 2001, 1, 1, (x, y) => 10 + 0.0005 * y);
            var sw = Stopwatch.StartNew();
            var r = VolumeEngine.Compute(a, b, new VolumeOptions());
            long direct = sw.ElapsedMilliseconds;
            Check(r.CellsEvaluated == 4000000L, "4 millones de celdas: " + r.CellsEvaluated);
            Check(direct < 10000, "directo: " + direct + " ms (debe ser < 10 s)");

            // Muestreo: una de las mallas con celdas de 2,5 m; celda de cálculo 1 m (unos 4 millones de celdas)
            var c = VolGrid(801, 801, 0, 2001, 2.5, 2.5, (x, y) => 10 + 0.0005 * y);
            sw.Restart();
            var q = VolumeEngine.Compute(a, c, new VolumeOptions { CellSize = 1 });
            long sampled = sw.ElapsedMilliseconds;
            Check(q.CellsEvaluated > 3500000L, "celdas muestreadas: " + q.CellsEvaluated);
            Check(sampled < 10000, "muestreo: " + sampled + " ms (debe ser < 10 s)");
            Console.WriteLine("       rendimiento: {0} ms directo (4 M celdas) y {1} ms muestreado ({2} celdas)", direct, sampled, q.CellsEvaluated);
        }
    }
}
