using System;
using System.IO;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>
    /// Pruebas de la cubicación entre superficies: ayudantes comunes (mallas sintéticas y ejemplos de el programa de referencia).
    /// Los ejemplos de el editor del programa de referencia NO están en el repositorio: se leen de ITCP_EJEMPLOS25 (por defecto C:\REF25_Ejemplos).
    /// </summary>
    static partial class Program
    {
        /// <summary>
        /// Malla sintética: el nodo (c, r) está en (CellX(c), CellY(r)) y vale <paramref name="z"/>(x, y);
        /// si <paramref name="z"/> devuelve NaN, el nodo no tiene dato. La esquina superior izquierda de la celda 0 es (x0, y0).
        /// </summary>
        static GridDem VolGrid(int cols, int rows, double x0, double y0, double dx, double dy, Func<double, double, double> z)
        {
            var data = new float[cols * rows];
            var g = new GridDem(cols, rows, x0, y0, dx, dy, data);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    data[r * cols + c] = (float)z(g.CellX(c), g.CellY(r));
            g.UpdateStats();
            return g;
        }

        /// <summary>Malla de las dos superficies de Ejemplo03 (el programa de referencia) de la carpeta de resultados.</summary>
        static GridDem VolExampleMde(string name) => GridDem.ReadMde(Ex25(Path.Combine("Ejemplo03", "Resultados", name)));

        static void TestVolumeBase()
        {
            // Los nodos de la malla sintética están donde se espera (esquina superior izquierda en (x0, y0), filas de norte a sur)
            var g = VolGrid(5, 4, 100, 200, 0.5, 0.5, (x, y) => 10 + 2 * (x - 100) + 3 * (y - 200));
            Check(g.Cols == 5 && g.Rows == 4, "dimensiones de la malla sintética");
            Check(Math.Abs(g.CellX(0) - 100.25) < 1e-12 && Math.Abs(g.CellY(0) - 199.75) < 1e-12, "el nodo (0,0) está medio paso dentro de la esquina");
            Check(Math.Abs(g.Get(0, 0) - (10 + 2 * 0.25 + 3 * -0.25)) < 1e-5, "cota del nodo (0,0)");
            Check(Math.Abs(g.Get(4, 3) - (10 + 2 * 2.25 + 3 * -1.75)) < 1e-5, "cota del nodo (4,3)");

            // Nodo sin dato
            var h = VolGrid(3, 3, 0, 3, 1, 1, (x, y) => x > 1 && x < 2 && y > 1 && y < 2 ? double.NaN : 5);
            Check(float.IsNaN(h.Get(1, 1)) && !float.IsNaN(h.Get(0, 0)) && h.ValidCount == 8, "un nodo sin dato");
        }

        static void TestVolumeExampleData()
        {
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            Check(a.Cols == 804 && a.Rows == 640 && b.Cols == 804 && b.Rows == 640, "las mallas de Ejemplo03 son de 804 x 640 nodos");
            Check(a.X0 == b.X0 && a.Y0 == b.Y0 && a.Dx == b.Dx && a.Dy == b.Dy, "las dos mallas comparten cuadrícula");
            Check(Math.Abs(a.Dx - 0.5) < 1e-12 && Math.Abs(a.Dy - 0.5) < 1e-12, "celda de 0,5 m");
        }
    }
}
