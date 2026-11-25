using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Un intervalo de una paleta de mapas: <c>[Min, Max)</c> con su color y su leyenda.</summary>
    public sealed class PaletteInterval
    {
        public double Min, Max;
        /// <summary>Color como entero <c>R + 256·G + 65536·B</c> (el byte bajo es el rojo), igual que en los <c>.plm</c> de el programa de referencia.</summary>
        public int Color;
        public string Label = "";
    }

    /// <summary>
    /// Paleta de un mapa temático (spec 023, RF-1 y RF-2): lista de intervalos <c>[mín, máx)</c> con un color cada uno.
    /// Un valor que no cae en ningún intervalo queda <b>sin color</b> (se cuenta aparte). Núcleo sin CAD.
    /// </summary>
    public sealed class Palette
    {
        public readonly List<PaletteInterval> Intervals = new List<PaletteInterval>();

        /// <summary>Primer entero de un <c>.plm</c> (en el programa de referencia no es el nº de filas; se conserva tal cual al guardar).</summary>
        public int PlmHeader = -1;

        public int Count => Intervals.Count;

        public static int Rgb(int r, int g, int b) => (r & 255) | ((g & 255) << 8) | ((b & 255) << 16);
        public static void Split(int color, out int r, out int g, out int b) { r = color & 255; g = (color >> 8) & 255; b = (color >> 16) & 255; }

        public void Add(double min, double max, int color, string label = null)
        {
            Intervals.Add(new PaletteInterval { Min = min, Max = max, Color = color, Label = label ?? "" });
        }

        /// <summary>Índice del primer intervalo con <c>Min ≤ v &lt; Max</c>, o −1 (también si <paramref name="v"/> no es un número).</summary>
        public int Classify(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return -1;
            for (int i = 0; i < Intervals.Count; i++)
                if (v >= Intervals[i].Min && v < Intervals[i].Max) return i;
            return -1;
        }

        /// <summary>
        /// Paleta automática (RF-2): <paramref name="n"/> intervalos iguales entre <paramref name="min"/> y <paramref name="max"/>;
        /// el color del intervalo k es el de la posición <c>⌊k·(m−1)/(n−1)⌋</c> de los <c>m</c> colores de la paleta base
        /// (comprobado con los 10 intervalos de alturas de el programa de referencia). El último intervalo incluye el máximo.
        /// </summary>
        public static Palette Auto(double min, double max, int n, IList<int> baseColors, bool invert)
        {
            if (n < 1) throw new ArgumentOutOfRangeException(nameof(n));
            if (baseColors == null || baseColors.Count == 0) throw new ArgumentException("La paleta base está vacía.");
            if (!(max > min)) max = min + 1;
            var p = new Palette();
            int m = baseColors.Count;
            double step = (max - min) / n;
            for (int k = 0; k < n; k++)
            {
                int idx = n == 1 ? 0 : (int)Math.Floor(k * (m - 1.0) / (n - 1.0) + 1e-9);
                if (idx > m - 1) idx = m - 1;
                int ci = invert ? m - 1 - idx : idx;
                double a = min + k * step, b = k == n - 1 ? max : min + (k + 1) * step;
                p.Intervals.Add(new PaletteInterval { Min = a, Max = b, Color = baseColors[ci] });
            }
            // el último intervalo debe contener el máximo
            var last = p.Intervals[p.Intervals.Count - 1];
            last.Max = max + Math.Max(1e-9, Math.Abs(max) * 1e-12);
            return p;
        }
    }
}
