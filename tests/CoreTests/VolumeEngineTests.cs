using System;
using System.Collections.Generic;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación por mallas: celdas de cuatro nodos, clasificación y totales (RF-1, RF-3, RF-6).</summary>
    static partial class Program
    {
        static void VolNear(double got, double expected, double tol, string what)
            => Check(Math.Abs(got - expected) <= tol, what + ": esperado " + expected.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)
                + " y salió " + got.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));

        static void TestVolumeCells()
        {
            // Mallas de 11 x 11 nodos, celda de 1 m: nodos en 0,5 .. 10,5 y 10 x 10 celdas
            var terrain = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var lower = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var higher = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 11);

            // Prisma: la primera superficie 1 m por encima
            var r = VolumeEngine.Compute(terrain, lower, new VolumeOptions());
            VolNear(r.Cut, 100, 1e-9, "desmonte del prisma"); VolNear(r.Fill, 0, 1e-12, "terraplén del prisma");
            VolNear(r.CutArea, 100, 1e-9, "área en desmonte"); VolNear(r.FillArea, 0, 1e-12, "área en terraplén"); VolNear(r.NoVolumeArea, 0, 1e-12, "área sin volumen");
            VolNear(r.Difference, 100, 1e-9, "diferencia = desmonte - terraplén");
            Check(r.CellsEvaluated == 100, "celdas evaluadas: " + r.CellsEvaluated);
            Check(r.Method == VolumeMethod.Grid && Math.Abs(r.CellSize - 1) < 1e-12, "método y celda del resultado");

            // Terraplén y superficies intercambiadas
            var f = VolumeEngine.Compute(terrain, higher, new VolumeOptions());
            VolNear(f.Fill, 100, 1e-9, "terraplén del prisma"); VolNear(f.Cut, 0, 1e-12, "desmonte con terraplén"); VolNear(f.Difference, -100, 1e-9, "diferencia negativa");
            var swapped = VolumeEngine.Compute(lower, terrain, new VolumeOptions());
            VolNear(swapped.Fill, 100, 1e-9, "al intercambiar las superficies el desmonte pasa a terraplén");

            // Cuña: Δ = 0,1·x sobre 10 filas; volumen analítico = 0,1·(10,5² − 0,5²)/2·10 = 55
            var wedge = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 5 + 0.1 * x);
            var flat = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 5);
            var w = VolumeEngine.Compute(wedge, flat, new VolumeOptions());
            VolNear(w.Cut, 55, 1e-4, "desmonte de la cuña");

            // Plano inclinado que cruza: Δ = 0,1·(x − 5); celdas de centro 1..10; la de x = 5 queda «sin volumen»
            var tilt = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10 + 0.1 * (x - 5));
            var t = VolumeEngine.Compute(tilt, terrain, new VolumeOptions());
            VolNear(t.Cut, 15, 1e-4, "desmonte del plano inclinado"); VolNear(t.Fill, 10, 1e-4, "terraplén del plano inclinado");
            VolNear(t.Difference, 5, 1e-4, "diferencia del plano inclinado");
            VolNear(t.CutArea, 50, 1e-9, "área en desmonte del plano inclinado"); VolNear(t.FillArea, 40, 1e-9, "área en terraplén"); VolNear(t.NoVolumeArea, 10, 1e-9, "área sin volumen");

            // Celda con un nodo sin dato en una superficie: no se evalúa (las 4 celdas que lo comparten)
            var hole = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => Math.Abs(x - 5.5) < 1e-9 && Math.Abs(y - 5.5) < 1e-9 ? double.NaN : 10);
            var h = VolumeEngine.Compute(hole, lower, new VolumeOptions());
            Check(h.CellsEvaluated == 96, "un nodo sin dato descarta 4 celdas: " + h.CellsEvaluated);
            VolNear(h.Cut, 96, 1e-9, "desmonte sin las celdas del hueco");
            var h2 = VolumeEngine.Compute(lower, hole, new VolumeOptions()); // el hueco en la segunda superficie también descarta
            Check(h2.CellsEvaluated == 96, "hueco en la segunda superficie: " + h2.CellsEvaluated);

            // Celdas rectangulares: el área es dx·dy
            var rt = VolGrid(5, 5, 0, 4, 0.5, 2, (x, y) => 3);
            var rb = VolGrid(5, 5, 0, 4, 0.5, 2, (x, y) => 2);
            var rr = VolumeEngine.Compute(rt, rb, new VolumeOptions());
            VolNear(rr.Cut, 16 * 1.0, 1e-9, "celdas de 0,5 x 2: 16 celdas de 1 m²"); VolNear(rr.CutArea, 16, 1e-9, "área rectangular");
        }

        static void TestVolumeMinimumDifference()
        {
            var b = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var below = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9.0095);   // Δ 0,0095 < 0,010
            var above = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9.0105);   // Δ 0,0105 > 0,010

            var r1 = VolumeEngine.Compute(below, b, new VolumeOptions());
            VolNear(r1.Cut, 0, 1e-12, "por debajo de la mínima no hay volumen"); VolNear(r1.NoVolumeArea, 100, 1e-9, "todo es «sin volumen»");
            var r2 = VolumeEngine.Compute(above, b, new VolumeOptions());
            VolNear(r2.Cut, 1.05, 1e-3, "por encima de la mínima, volumen = Δ · área"); VolNear(r2.CutArea, 100, 1e-9, "área en desmonte");

            // La mínima se puede cambiar; con 0, solo las celdas con Δ exactamente 0 quedan «sin volumen»
            var r3 = VolumeEngine.Compute(below, b, new VolumeOptions { MinDifference = 0.005 });
            VolNear(r3.Cut, 0.95, 1e-3, "con mínima 0,005 cuenta el 0,0095");
            var same1 = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var r4 = VolumeEngine.Compute(same1, b, new VolumeOptions { MinDifference = 0 });
            VolNear(r4.NoVolumeArea, 100, 1e-9, "superficies iguales con mínima 0: todo sin volumen"); VolNear(r4.CutArea + r4.FillArea, 0, 1e-12, "sin áreas de desmonte ni terraplén");
        }

        static void TestVolumeVisitor()
        {
            var tilt = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10 + 0.1 * (x - 5));
            var terrain = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var cells = new List<VolumeCell>();
            var r = VolumeEngine.Compute(tilt, terrain, new VolumeOptions(), cells.Add);
            Check(cells.Count == r.CellsEvaluated && cells.Count == 100, "el visitante recibe todas las celdas evaluadas: " + cells.Count);
            double cut = 0, fill = 0, area = 0; int none = 0;
            foreach (var c in cells)
            {
                area += c.Area;
                if (c.Class == VolumeClass.Cut) cut += c.Volume; else if (c.Class == VolumeClass.Fill) fill += c.Volume; else none++;
                Check(c.Volume >= 0, "el volumen de una celda es positivo");
                VolNear(c.Delta, c.Z1 - c.Z2, 1e-12, "Δ = cota 1 − cota 2");
            }
            VolNear(cut, r.Cut, 1e-9, "suma de celdas = desmonte"); VolNear(fill, r.Fill, 1e-9, "suma de celdas = terraplén");
            VolNear(area, 100, 1e-9, "las celdas cubren el área total"); Check(none == 10, "10 celdas sin volumen: " + none);
            // Centro de la primera celda: entre los nodos (0,5; 10,5) y (1,5; 9,5) = (1, 10)
            VolNear(cells[0].X, 1, 1e-12, "X del centro de la primera celda"); VolNear(cells[0].Y, 10, 1e-12, "Y del centro de la primera celda");
        }
    }
}
