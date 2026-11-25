using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Descarta los triángulos de fuera del contorno y de dentro de las islas de una malla que ya tiene el contorno y las islas como
    /// aristas marcadas. Se parte del exterior de la malla y se cuenta cuántas aristas de contorno hay que cruzar para llegar a cada
    /// triángulo (regla par-impar: dentro = profundidad impar). Cada isla lleva, además del indicador <see cref="TriMesh.EdgeIsland"/>,
    /// un indicador de color (bits 3 a 30) y las islas que se solapan o se tocan reciben colores distintos: así cada color es un
    /// conjunto de islas disjuntas, se evalúa por separado y el resultado es la unión de todas.
    /// </summary>
    public static class SurfaceRegions
    {
        /// <summary>Primer bit de color de isla.</summary>
        public const int FirstIslandColorBit = 3;
        /// <summary>Número máximo de colores de isla distintos.</summary>
        public const int MaxIslandColors = 28;

        /// <summary>Máscara con todos los bits de color de isla.</summary>
        public static int IslandColorMask { get { return unchecked((int)0x7FFFFFF8); } }

        /// <summary>Indicador de la isla de color c (0 a 27): isla más bit de color.</summary>
        public static int IslandKind(int color)
        {
            return TriMesh.EdgeIsland | (1 << (FirstIslandColorBit + (color % MaxIslandColors)));
        }

        /// <summary>
        /// Profundidad de cada triángulo: mínimo de aristas con algún indicador de <paramref name="mask"/> que hay que cruzar desde el
        /// exterior de la malla. Los triángulos inalcanzables (no debería haberlos) quedan en <c>int.MaxValue</c>.
        /// </summary>
        public static int[] Depths(TriMesh m, int mask)
        {
            int nt = m.TriangleCount;
            var depth = new int[nt];
            for (int t = 0; t < nt; t++) depth[t] = int.MaxValue;
            var levels = new List<List<int>>();

            // Triángulos con aristas de borde: profundidad 0 o 1 según la arista esté marcada
            for (int t = 0; t < nt; t++)
                for (int i = 0; i < 3; i++)
                    if (m.N[3 * t + i] < 0)
                    {
                        int d = Marked(m, t, i, mask) ? 1 : 0;
                        if (d < depth[t]) { depth[t] = d; Bucket(levels, d).Add(t); }
                    }

            for (int level = 0; level < levels.Count; level++)
            {
                // Los triángulos pueden añadirse al nivel actual mientras se recorre
                for (int k = 0; k < levels[level].Count; k++)
                {
                    int t = levels[level][k];
                    if (depth[t] != level) continue;
                    for (int i = 0; i < 3; i++)
                    {
                        int s = m.N[3 * t + i];
                        if (s < 0) continue;
                        int nd = level + (Marked(m, t, i, mask) ? 1 : 0);
                        if (nd < depth[s]) { depth[s] = nd; Bucket(levels, nd).Add(s); }
                    }
                }
            }
            return depth;
        }

        /// <summary>
        /// Elimina de la malla los triángulos de fuera del contorno (si lo hay) y los de dentro de cualquier isla, y limpia los
        /// indicadores de color de isla. Devuelve cuántos quitó por cada causa. Después de clasificar, se quitan también los triángulos
        /// que usan alguno de <paramref name="unsupportedVertices"/> (vértices de contorno o isla fuera de la nube de puntos).
        /// </summary>
        public static void Remove(TriMesh m, bool hasContour, ICollection<int> unsupportedVertices, out int outside, out int inIslands)
        {
            int nt = m.TriangleCount;
            var remove = new bool[nt];
            int out0 = 0, isl = 0;

            if (hasContour)
            {
                int[] dc = Depths(m, TriMesh.EdgeContour);
                for (int t = 0; t < nt; t++)
                    if (dc[t] != int.MaxValue && dc[t] % 2 == 0) { remove[t] = true; out0++; }
            }

            // Un recorrido por cada color de isla presente
            int present = 0;
            foreach (var e in m.FlaggedEdges()) present |= e[2] & IslandColorMask;
            for (int bit = FirstIslandColorBit; bit < 31; bit++)
            {
                int mask = 1 << bit;
                if ((present & mask) == 0) continue;
                int[] di = Depths(m, mask);
                for (int t = 0; t < nt; t++)
                    if (di[t] != int.MaxValue && di[t] % 2 == 1 && !remove[t]) { remove[t] = true; isl++; }
            }
            outside = out0; inIslands = isl;
            if (unsupportedVertices != null && unsupportedVertices.Count > 0)
                for (int t = 0; t < nt; t++)
                    if (!remove[t] && (unsupportedVertices.Contains(m.V[3 * t]) || unsupportedVertices.Contains(m.V[3 * t + 1]) || unsupportedVertices.Contains(m.V[3 * t + 2])))
                        remove[t] = true;

            m.RemoveTriangles(t => remove[t]);
            m.RemoveUnusedVertices();
            m.PruneEdgeData();
            m.ClearEdgeFlagBits(IslandColorMask);
        }

        static bool Marked(TriMesh m, int t, int i, int mask)
        {
            return (m.GetEdgeFlags(m.V[3 * t + i], m.V[3 * t + (i + 1) % 3]) & mask) != 0;
        }

        static List<int> Bucket(List<List<int>> levels, int d)
        {
            while (levels.Count <= d) levels.Add(new List<int>());
            return levels[d];
        }
    }
}
