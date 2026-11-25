using System;

namespace IMTerra.Core
{
    /// <summary>Resultado del mapa de alturas: una clase por celda de cuatro nodos.</summary>
    public sealed class HeightCells
    {
        /// <summary>Celdas por fila y por columna (nodos − 1).</summary>
        public int Cols, Rows;
        /// <summary>Índice del intervalo de la paleta; −1 = cota fuera de la paleta (sin color); −2 = algún nodo sin dato (no se dibuja).</summary>
        public int[] Class;
        /// <summary>Cota máxima de los cuatro nodos (NaN si la celda está incompleta).</summary>
        public float[] MaxZ;
        public int Uncolored, Incomplete;

        public int Drawn => Cols * Rows - Incomplete;
    }

    /// <summary>
    /// Mapa de alturas de una malla (spec 023, RF-3). Cada celda se forma con cuatro nodos vecinos de la malla (la celda (c, r) usa los nodos
    /// (c, r), (c+1, r), (c, r+1) y (c+1, r+1); r crece hacia el sur) y se colorea por el intervalo de la <b>cota máxima de sus cuatro
    /// nodos</b>, como el programa de referencia (coincide el 99,997 % de las celdas de <c>Ejemplo04</c>; con la media, el 94 %). Una celda con algún
    /// nodo sin dato no se dibuja.
    /// </summary>
    public static class HeightMap
    {
        public static HeightCells Compute(GridDem g, Palette palette)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            if (palette == null) throw new ArgumentNullException(nameof(palette));
            int cc = Math.Max(0, g.Cols - 1), cr = Math.Max(0, g.Rows - 1);
            var res = new HeightCells { Cols = cc, Rows = cr, Class = new int[cc * cr], MaxZ = new float[cc * cr] };
            var d = g.Data;
            int nc = g.Cols;
            for (int r = 0; r < cr; r++)
                for (int c = 0; c < cc; c++)
                {
                    float a = d[r * nc + c], b = d[r * nc + c + 1], e = d[(r + 1) * nc + c], f = d[(r + 1) * nc + c + 1];
                    int k = r * cc + c;
                    if (float.IsNaN(a) || float.IsNaN(b) || float.IsNaN(e) || float.IsNaN(f))
                    {
                        res.Class[k] = -2; res.MaxZ[k] = float.NaN; res.Incomplete++;
                        continue;
                    }
                    float m = Math.Max(Math.Max(a, b), Math.Max(e, f));
                    res.MaxZ[k] = m;
                    int cls = palette.Classify(m);
                    res.Class[k] = cls;
                    if (cls < 0) res.Uncolored++;
                }
            return res;
        }

        /// <summary>Paleta automática de alturas de una malla: <paramref name="n"/> intervalos iguales entre la cota mínima y la máxima de sus nodos.</summary>
        public static Palette AutoPalette(GridDem g, int n, System.Collections.Generic.IList<int> baseColors, bool invert)
        {
            return Palette.Auto(g.MinZ, g.MaxZ, n, baseColors, invert);
        }
    }
}
