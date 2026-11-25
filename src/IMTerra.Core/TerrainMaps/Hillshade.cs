using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Sombreado del relieve (spec 023, RF-10): el «hillshade» clásico de una malla con el gradiente de Horn (3×3) y una luz de azimut y altitud dados.
    /// El mapa de sombras de el programa de referencia (<c>…_2024_12_2-9_45.tif</c>) es un sombreado continuo de 8 bits con 0 = sin dato (mismo patrón de sin dato
    /// que este: el borde y los huecos), pero <b>no se reprodujo su fórmula exacta ni su relación con la fecha y la hora</b>: con azimut 2,2° y altitud 43,3° la
    /// correlación con su <c>.tif</c> es de 0,9999, sin coincidir valor a valor. Los valores van de 1 (sin luz) a 255 (luz directa); 0 es sin dato.
    /// El azimut se mide desde el norte en sentido horario, como en GDAL.
    /// </summary>
    public static class Hillshade
    {
        /// <summary>Sombreado de cada nodo (mismo orden que <c>g.Data</c>); 0 = sin dato (bordes y nodos con algún vecino sin cota).</summary>
        public static byte[] Compute(GridDem g, double azimuthDeg, double altitudeDeg, double zFactor = 1)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            if (altitudeDeg < 0 || altitudeDeg > 90) throw new ArgumentOutOfRangeException(nameof(altitudeDeg), "La altitud solar va de 0° a 90°.");
            int nc = g.Cols, nr = g.Rows;
            var res = new byte[nc * nr];
            double az = azimuthDeg * Math.PI / 180, alt = altitudeDeg * Math.PI / 180;
            double sinAlt = Math.Sin(alt), cosAlt = Math.Cos(alt);
            double dx = Math.Abs(g.Dx), dy = Math.Abs(g.Dy);
            var d = g.Data;
            for (int r = 1; r < nr - 1; r++)
                for (int c = 1; c < nc - 1; c++)
                {
                    float a = d[(r - 1) * nc + c - 1], b = d[(r - 1) * nc + c], cc = d[(r - 1) * nc + c + 1];
                    float e = d[r * nc + c - 1], f = d[r * nc + c], gg = d[r * nc + c + 1];
                    float h = d[(r + 1) * nc + c - 1], i = d[(r + 1) * nc + c], j = d[(r + 1) * nc + c + 1];
                    if (float.IsNaN(a) || float.IsNaN(b) || float.IsNaN(cc) || float.IsNaN(e) || float.IsNaN(f) || float.IsNaN(gg) || float.IsNaN(h) || float.IsNaN(i) || float.IsNaN(j)) continue;
                    double x = zFactor * ((cc + 2.0 * gg + j) - (a + 2.0 * e + h)) / (8 * dx);          // dz/dx (este)
                    double y = zFactor * ((a + 2.0 * b + cc) - (h + 2.0 * i + j)) / (8 * dy);           // dz/dy (norte)
                    double xy = x * x + y * y;
                    double aspect = Math.Atan2(y, -x);
                    double cang = (sinAlt - cosAlt * Math.Sqrt(xy) * Math.Sin(aspect - az)) / Math.Sqrt(1 + xy);
                    res[r * nc + c] = cang <= 0 ? (byte)1 : (byte)Math.Min(255, 1.0 + 254.0 * cang);
                }
            return res;
        }
    }
}
