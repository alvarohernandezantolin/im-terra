using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Imagen de un mapa por triángulos (pendientes, orientaciones): cada píxel toma el color del triángulo que contiene su centro
    /// (spec 023, RF-11, modo «Imagen» de el programa de referencia). Los píxeles fuera de la superficie o de triángulos sin color quedan negros.
    /// </summary>
    public static class TriangleRaster
    {
        /// <summary>Colores por píxel (fila superior primero; −1 = sin color) y su fichero de mundo (centro del primer píxel).</summary>
        public static int[] Render(TerrainTriangles t, int[] colors, double pixel, int maxPixels, out int cols, out int rows, out WorldFile world, out double usedPixel)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (colors == null || colors.Length != t.Count) throw new ArgumentException("Falta el color de cada triángulo.");
            if (!(pixel > 0)) throw new ArgumentOutOfRangeException(nameof(pixel));
            if (t.Count == 0) throw new ArgumentException("La superficie no tiene triángulos.");
            double minx = double.MaxValue, maxx = double.MinValue, miny = double.MaxValue, maxy = double.MinValue;
            for (int i = 0; i < t.X.Length; i++)
            {
                if (t.X[i] < minx) minx = t.X[i]; if (t.X[i] > maxx) maxx = t.X[i];
                if (t.Y[i] < miny) miny = t.Y[i]; if (t.Y[i] > maxy) maxy = t.Y[i];
            }
            double p = pixel;
            double x0, y1;
            while (true)
            {
                x0 = Math.Floor(minx / p) * p; double x1 = Math.Ceiling(maxx / p) * p;
                double y0 = Math.Floor(miny / p) * p; y1 = Math.Ceiling(maxy / p) * p;
                if (x1 <= x0) x1 = x0 + p;
                if (y1 <= y0) y0 = y1 - p;
                cols = (int)Math.Round((x1 - x0) / p); rows = (int)Math.Round((y1 - y0) / p);
                if ((long)cols * rows <= maxPixels || maxPixels < 1) break;
                p += pixel * Math.Max(1, Math.Ceiling(Math.Sqrt((double)cols * rows / maxPixels) - 1));
            }
            usedPixel = p;
            var img = new int[cols * rows];
            for (int i = 0; i < img.Length; i++) img[i] = -1;
            for (int k = 0; k < t.Count; k++)
            {
                if (colors[k] < 0) continue;
                double ax = t.X[3 * k], ay = t.Y[3 * k], bx = t.X[3 * k + 1], by = t.Y[3 * k + 1], cx = t.X[3 * k + 2], cy = t.Y[3 * k + 2];
                double den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
                if (den == 0) continue;
                int c0 = Math.Max(0, (int)Math.Floor((Math.Min(ax, Math.Min(bx, cx)) - x0) / p - 0.5)), c1 = Math.Min(cols - 1, (int)Math.Ceiling((Math.Max(ax, Math.Max(bx, cx)) - x0) / p - 0.5));
                int r0 = Math.Max(0, (int)Math.Floor((y1 - Math.Max(ay, Math.Max(by, cy))) / p - 0.5)), r1 = Math.Min(rows - 1, (int)Math.Ceiling((y1 - Math.Min(ay, Math.Min(by, cy))) / p - 0.5));
                for (int r = r0; r <= r1; r++)
                {
                    double py = y1 - (r + 0.5) * p;
                    for (int c = c0; c <= c1; c++)
                    {
                        double px = x0 + (c + 0.5) * p;
                        double l1 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, l2 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den, l3 = 1 - l1 - l2;
                        if (l1 < -1e-12 || l2 < -1e-12 || l3 < -1e-12) continue;
                        if (img[r * cols + c] < 0) img[r * cols + c] = colors[k];
                    }
                }
            }
            world = new WorldFile { A = p, B = 0, C = x0 + p / 2, D = 0, E = -p, F = y1 - p / 2 };
            return img;
        }
    }
}
