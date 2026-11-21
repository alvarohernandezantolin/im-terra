using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Rugosidad (spec 023, RF-7): <b>máximo menos mínimo</b> de las nueve cotas de la ventana 3×3 centrada en cada nodo, como el
    /// «Roughness» de GDAL que usa el programa de referencia (diferencia máxima con su <c>.tif</c> de <c>Ejemplo04</c>: 3,8·10⁻⁶). La celda queda
    /// sin dato (NaN) si falta cualquiera de las nueve cotas, así que el borde de la malla siempre queda sin dato.
    /// No se confunde con <see cref="RasterOps.SlopeAndRoughness"/>, cuya rugosidad es una desviación típica.
    /// </summary>
    public static class Roughness
    {
        /// <summary>Rugosidad de cada nodo de <paramref name="g"/> (mismo orden que <c>g.Data</c>); NaN = sin dato.</summary>
        public static float[] Compute(GridDem g)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            int nc = g.Cols, nr = g.Rows;
            var r = new float[nc * nr];
            for (int i = 0; i < r.Length; i++) r[i] = float.NaN;
            var d = g.Data;
            for (int row = 1; row < nr - 1; row++)
                for (int col = 1; col < nc - 1; col++)
                {
                    float min = float.MaxValue, max = float.MinValue;
                    bool ok = true;
                    for (int dy = -1; dy <= 1 && ok; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            float v = d[(row + dy) * nc + col + dx];
                            if (float.IsNaN(v)) { ok = false; break; }
                            if (v < min) min = v;
                            if (v > max) max = v;
                        }
                    if (ok) r[row * nc + col] = max - min;
                }
            return r;
        }

        /// <summary>Malla de rugosidad: mismas dimensiones y georreferencia que <paramref name="g"/> (el «…_roughness.MDE» de el programa de referencia).</summary>
        public static GridDem ToGrid(GridDem g)
        {
            var z = Compute(g);
            return new GridDem(g.Cols, g.Rows, g.X0, g.Y0, g.Dx, g.Dy, z) { Name = (g.Name ?? "malla") + "_roughness" };
        }
    }
}
