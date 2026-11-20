using System;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: opciones y validación de las entradas (RF-20, RF-21, RF-22).</summary>
    static partial class Program
    {
        static void VolExpectError(string what, Action a, string textInMessage)
        {
            try { a(); }
            catch (VolumeException e)
            {
                Check(e.Message.IndexOf(textInMessage, StringComparison.OrdinalIgnoreCase) >= 0,
                    what + ": el mensaje no menciona «" + textInMessage + "»: " + e.Message);
                return;
            }
            throw new Exception("Comprobación fallida: " + what + ": debía lanzar VolumeException");
        }

        static void TestVolumeOptions()
        {
            var o = new VolumeOptions();
            Check(o.Method == VolumeMethod.Grid, "método por defecto: mallas");
            Check(double.IsNaN(o.CellSize), "celda sin indicar por defecto");
            Check(Math.Abs(o.MinDifference - 0.010) < 1e-15, "diferencia mínima por defecto 0,010");
            o.Validate(); // los valores por defecto son válidos

            foreach (double bad in new[] { 0.0, -1.0, double.PositiveInfinity, double.NegativeInfinity })
            {
                var p = new VolumeOptions { CellSize = bad };
                VolExpectError("celda " + bad, p.Validate, "celda");
            }
            var okCell = new VolumeOptions { CellSize = 0.25 };
            okCell.Validate();

            VolExpectError("diferencia mínima negativa", new VolumeOptions { MinDifference = -0.01 }.Validate, "diferencia mínima");
            VolExpectError("diferencia mínima NaN", new VolumeOptions { MinDifference = double.NaN }.Validate, "diferencia mínima");
            new VolumeOptions { MinDifference = 0 }.Validate(); // 0 es válida

            // El resultado calcula la diferencia como desmonte menos terraplén
            var r = new VolumeResult { Cut = 1162.234, Fill = 15874.731 };
            Check(Math.Abs(r.Difference - (-14712.497)) < 1e-9, "Diferencia = desmonte - terraplén");
        }

        static void TestVolumeInputChecks()
        {
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var b = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var opt = new VolumeOptions();

            // Misma cuadrícula: 10 x 10 celdas de 4 nodos, la celda de las mallas
            Check(VolumeEngine.CountCells(a, b, opt) == 100, "100 celdas con la misma cuadrícula");

            VolExpectError("sin superficie", () => VolumeEngine.CountCells(null, b, opt), "superficie");
            VolExpectError("misma superficie", () => VolumeEngine.CountCells(a, a, opt), "misma superficie");
            var copyOfPath = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 8);
            a.SourcePath = @"C:\datos\terreno.mde"; copyOfPath.SourcePath = @"c:\DATOS\terreno.MDE";
            VolExpectError("mismo fichero", () => VolumeEngine.CountCells(a, copyOfPath, opt), "misma superficie");
            a.SourcePath = null;

            // Sin zona común: separadas y solo en contacto por un borde de nodos
            var far = VolGrid(11, 11, 100, 11, 1, 1, (x, y) => 9);
            VolExpectError("sin zona común", () => VolumeEngine.CountCells(a, far, new VolumeOptions { CellSize = 1 }), "zona común");
            var touch = VolGrid(11, 11, 10, 11, 1, 1, (x, y) => 9); // su primer nodo (x = 10,5) coincide con el último de a: contacto sin área
            VolExpectError("contacto sin área", () => VolumeEngine.CountCells(a, touch, new VolumeOptions { CellSize = 1 }), "zona común");

            // Celda obligatoria si las mallas no coinciden
            var coarse = VolGrid(6, 6, 0, 12, 2, 2, (x, y) => 9);
            VolExpectError("celda sin indicar", () => VolumeEngine.CountCells(a, coarse, opt), "dimensión de celda");
            long n = VolumeEngine.CountCells(a, coarse, new VolumeOptions { CellSize = 1 });
            Check(n > 0 && n <= 121, "con celda indicada se cuentan celdas: " + n);

            // Demasiadas celdas: mallas de 2 x 2 nodos con celda de 2 km (zona de 2 km x 2 km); el mensaje da la celda mínima que cabe
            var big1 = VolGrid(2, 2, 0, 4000, 2000, 2000, (x, y) => 1);
            var big2 = VolGrid(2, 2, 10, 4000, 2000, 2000, (x, y) => 2); // desplazada 10 m: no es la misma cuadrícula
            var big3 = VolGrid(2, 2, 0, 4000, 2000, 2000, (x, y) => 2);  // misma cuadrícula que big1
            VolExpectError("demasiadas celdas", () => VolumeEngine.CountCells(big1, big2, new VolumeOptions { CellSize = 0.01 }), "celda mínima");
            // Con la misma cuadrícula se usa la de las mallas (una celda) y la celda indicada se ignora
            Check(VolumeEngine.CountCells(big1, big3, opt) == 1, "una celda con las mallas de 2 km");
            Check(VolumeEngine.CountCells(big1, big3, new VolumeOptions { CellSize = 0.01 }) == 1, "la celda indicada se ignora con la misma cuadrícula");

            // La celda mínima admisible es coherente con el límite
            double min = VolumeEngine.MinimumCell(big1, big2);
            Check(min > 0.01 && min < 1.0, "celda mínima razonable: " + min);
            Check(VolumeEngine.CountCells(big1, big2, new VolumeOptions { CellSize = min * 1.001 }) <= VolumeOptions.MaxCells, "con la celda mínima cabe");
        }
    }
}
