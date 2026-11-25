using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Mapa de orientaciones por triángulo (spec 023, RF-5): ocho sectores de 50 gon centrados en N, NE, E, SE, S, SW, W y NW, medidos como el
    /// <b>acimut del descenso máximo</b> en gradianes desde el norte en sentido horario ([APP] el programa de referencia, §27). Un triángulo horizontal no tiene
    /// sentido de descenso y queda sin color (D-B); uno vertical sí tiene orientación (la de su normal).
    /// </summary>
    public static class AspectMap
    {
        /// <summary>Acimut del descenso en gon [0, 400), o NaN si el triángulo es horizontal o degenerado.</summary>
        public static double DownhillAzimuthGon(TerrainTriangles t, int i)
        {
            if (!t.Normal(i, out double nx, out double ny, out double nz)) return double.NaN;
            // con la normal hacia arriba (nz ≥ 0) el descenso apunta hacia (nx, ny)
            if (Math.Abs(nx) <= 1e-12 * (Math.Abs(nz) + 1e-300) && Math.Abs(ny) <= 1e-12 * (Math.Abs(nz) + 1e-300)) return double.NaN;
            double az = Math.Atan2(nx, ny) * 200.0 / Math.PI;   // desde el norte, horario
            if (az < 0) az += 400;
            if (az >= 400) az -= 400;
            return az;
        }

        /// <summary>Clase (índice de la paleta de 8 sectores) de cada triángulo; −1 = sin color.</summary>
        public static int[] Compute(TerrainTriangles t, Palette sectors, out int uncolored)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (sectors == null) throw new ArgumentNullException(nameof(sectors));
            var cls = new int[t.Count];
            uncolored = 0;
            for (int i = 0; i < cls.Length; i++)
            {
                double az = DownhillAzimuthGon(t, i);
                cls[i] = double.IsNaN(az) ? -1 : sectors.Classify(az);
                if (cls[i] < 0) uncolored++;
            }
            return cls;
        }
    }
}
