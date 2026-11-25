using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Convierte una triangulación (TIN) en una malla de píxeles (spec 023, RF-8). el programa de referencia hace lo mismo antes de calcular la visibilidad:
    /// el ráster de cotas tiene píxeles cuadrados (1 m en la prueba), la rejilla se alinea con los múltiplos del tamaño de píxel
    /// (<c>x₀ = ⌊x<sub>mín</sub>/p⌋·p</c>, <c>x₁ = ⌈x<sub>máx</sub>/p⌉·p</c>, y lo mismo en Y), cada píxel toma la cota del TIN en su <b>esquina inferior izquierda</b>
    /// (comprobado: 5 649 de 5 649 píxeles iguales a los de el programa de referencia; muestrear el centro da 5 533 distintos) y los píxeles fuera de la triangulación quedan sin dato ([APP] §27: 62 × 154 píxeles, 3 898 sin dato, de la superficie de 178 triángulos).
    /// </summary>
    public static class TinRaster
    {
        /// <summary>Tope de píxeles por defecto (D-A): si se supera, se agranda el píxel.</summary>
        public const int DefaultMaxPixels = 4000000;

        /// <summary>Rasteriza el TIN con píxeles de <paramref name="pixel"/> m; si saldrían más de <paramref name="maxPixels"/>, usa un píxel mayor (múltiplo entero) y lo devuelve en <paramref name="usedPixel"/>.</summary>
        public static GridDem Build(Tin tin, double pixel, int maxPixels, out double usedPixel)
        {
            if (tin == null) throw new ArgumentNullException(nameof(tin));
            if (!(pixel > 0)) throw new ArgumentOutOfRangeException(nameof(pixel), "El tamaño de píxel debe ser positivo.");
            if (tin.TriangleCount == 0) throw new ArgumentException("La superficie no tiene triángulos.");
            if (maxPixels < 1) maxPixels = DefaultMaxPixels;
            var b = tin.Bounds;
            double p = pixel;
            int cols, rows; double x0, y1;
            while (true)
            {
                x0 = Math.Floor(b.MinX / p) * p; double x1 = Math.Ceiling(b.MaxX / p) * p;
                double y0 = Math.Floor(b.MinY / p) * p; y1 = Math.Ceiling(b.MaxY / p) * p;
                if (x1 <= x0) x1 = x0 + p;
                if (y1 <= y0) y0 = y1 - p;
                cols = (int)Math.Round((x1 - x0) / p); rows = (int)Math.Round((y1 - y0) / p);
                if ((long)cols * rows <= maxPixels) break;
                p += pixel * Math.Max(1, Math.Ceiling(Math.Sqrt((double)cols * rows / maxPixels) - 1));
            }
            usedPixel = p;
            var data = new float[cols * rows];
            for (int i = 0; i < data.Length; i++) data[i] = float.NaN;
            for (int t = 0; t < tin.TriangleCount; t++)
            {
                int a = tin.T[3 * t], bb = tin.T[3 * t + 1], c = tin.T[3 * t + 2];
                double ax = tin.X[a], ay = tin.Y[a], az = tin.Z[a], bx = tin.X[bb], by = tin.Y[bb], bz = tin.Z[bb], cx = tin.X[c], cy = tin.Y[c], cz = tin.Z[c];
                double den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
                if (den == 0) continue;
                double minx = Math.Min(ax, Math.Min(bx, cx)), maxx = Math.Max(ax, Math.Max(bx, cx));
                double miny = Math.Min(ay, Math.Min(by, cy)), maxy = Math.Max(ay, Math.Max(by, cy));
                int c0 = Math.Max(0, (int)Math.Floor((minx - x0) / p) - 1), c1 = Math.Min(cols - 1, (int)Math.Ceiling((maxx - x0) / p) + 1);
                int r0 = Math.Max(0, (int)Math.Floor((y1 - maxy) / p) - 1), r1 = Math.Min(rows - 1, (int)Math.Ceiling((y1 - miny) / p) + 1);
                for (int r = r0; r <= r1; r++)
                {
                    double py = y1 - (r + 1) * p;
                    for (int cc = c0; cc <= c1; cc++)
                    {
                        double px = x0 + cc * p;
                        double l1 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den;
                        double l2 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den;
                        double l3 = 1 - l1 - l2;
                        const double eps = -1e-12;
                        if (l1 < eps || l2 < eps || l3 < eps) continue;
                        int k = r * cols + cc;
                        if (float.IsNaN(data[k])) data[k] = (float)(l1 * az + l2 * bz + l3 * cz);
                    }
                }
            }
            return new GridDem(cols, rows, x0, y1, p, p, data) { Name = tin.Name };
        }
    }
}
