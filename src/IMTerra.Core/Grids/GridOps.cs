using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Informe de una operación de edición de mallas (spec 022a): nodos tocados y desplazamiento de cota.</summary>
    public sealed class GridReport
    {
        /// <summary>Nodos procesados o modificados (en el suavizado, los nodos con dato por iteración, como el informe de el programa de referencia).</summary>
        public int Modified;
        public double MaxChange, MeanChange;
        /// <summary>Posición (X, Y) del mayor desplazamiento.</summary>
        public double MaxX, MaxY;

        public string Summary()
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return Modified + " vértices modificados; desplazamiento máximo " + MaxChange.ToString("0.###", ci) + " m en (" + MaxX.ToString("0.###", ci) + ", " + MaxY.ToString("0.###", ci) + "); medio " + MeanChange.ToString("0.###", ci) + " m";
        }

        internal static GridReport Compare(GridDem a, GridDem b, int modified)
        {
            var r = new GridReport { Modified = modified };
            double sum = 0; int n = 0;
            for (int i = 0; i < a.Data.Length; i++)
            {
                if (float.IsNaN(a.Data[i]) || float.IsNaN(b.Data[i])) continue;
                double d = Math.Abs(b.Data[i] - a.Data[i]);
                if (d > r.MaxChange) { r.MaxChange = d; r.MaxX = a.CellX(i % a.Cols); r.MaxY = a.CellY(i / a.Cols); }
                sum += d; n++;
            }
            r.MeanChange = n > 0 ? sum / n : 0;
            return r;
        }
    }

    /// <summary>Utilidades comunes de las mallas (spec 022a).</summary>
    public static class GridGeom
    {
        /// <summary>Regla par-impar: dentro de un número impar de anillos (los interiores son islas).</summary>
        public static bool InsideEvenOdd(IList<IList<XYZ>> rings, double x, double y)
        {
            bool inside = false;
            foreach (var ring in rings)
            {
                bool in1 = false;
                for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
                {
                    if ((ring[i].Y > y) != (ring[j].Y > y) && x < (ring[j].X - ring[i].X) * (y - ring[i].Y) / (ring[j].Y - ring[i].Y) + ring[i].X) in1 = !in1;
                }
                if (in1) inside = !inside;
            }
            return inside;
        }

        public static GridDem Clone(GridDem g, float[] data = null)
        {
            return new GridDem(g.Cols, g.Rows, g.X0, g.Y0, g.Dx, g.Dy, data ?? (float[])g.Data.Clone()) { Name = g.Name, SourcePath = g.SourcePath };
        }

        /// <summary>Cota bilineal de los cuatro nodos que rodean (x, y); NaN fuera de la malla o con algún nodo sin dato.</summary>
        public static double Bilinear(GridDem g, double x, double y)
        {
            double fc = (x - g.CellX(0)) / g.Dx, fr = (g.CellY(0) - y) / g.Dy;
            if (fc < -1e-9 || fr < -1e-9 || fc > g.Cols - 1 + 1e-9 || fr > g.Rows - 1 + 1e-9) return double.NaN;
            int c0 = Math.Min(Math.Max((int)Math.Floor(fc), 0), Math.Max(0, g.Cols - 2)), r0 = Math.Min(Math.Max((int)Math.Floor(fr), 0), Math.Max(0, g.Rows - 2));
            int c1 = Math.Min(c0 + 1, g.Cols - 1), r1 = Math.Min(r0 + 1, g.Rows - 1);
            double u = c1 == c0 ? 0 : fc - c0, v = r1 == r0 ? 0 : fr - r0;
            double a = g.Data[r0 * g.Cols + c0], b = g.Data[r0 * g.Cols + c1], c = g.Data[r1 * g.Cols + c0], d = g.Data[r1 * g.Cols + c1];
            if (double.IsNaN(a) || double.IsNaN(b) || double.IsNaN(c) || double.IsNaN(d)) return double.NaN;
            return a * (1 - u) * (1 - v) + b * u * (1 - v) + c * (1 - u) * v + d * u * v;
        }
    }

    /// <summary>
    /// Suavizado de mallas (spec 022a, RF-4): cada nodo pasa a ser la <b>media de los nodos con dato de la ventana (2r+1)²</b> de la malla anterior,
    /// con r = radio / celda (mínimo 1), y las iteraciones repiten el filtro; los bordes usan la ventana recortada y un nodo sin dato sigue sin dato
    /// ([APP] el programa de referencia, §28; reproducido a 4·10⁻⁶).
    /// </summary>
    public static class GridSmooth
    {
        public static GridDem Apply(GridDem g, double radius, int iterations, out GridReport report, IList<IList<XYZ>> contour = null)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            if (iterations < 1) throw new ArgumentOutOfRangeException(nameof(iterations), "Las iteraciones deben ser al menos 1.");
            if (!(radius > 0)) throw new ArgumentOutOfRangeException(nameof(radius), "El radio debe ser positivo.");
            int nc = g.Cols, nr = g.Rows;
            int rx = Math.Max(1, (int)Math.Round(radius / g.Dx)), ry = Math.Max(1, (int)Math.Round(radius / g.Dy));
            var cur = (float[])g.Data.Clone();
            var mask = contour == null ? null : new bool[nc * nr];
            if (mask != null)
                for (int r = 0; r < nr; r++)
                    for (int c = 0; c < nc; c++) mask[r * nc + c] = GridGeom.InsideEvenOdd(contour, g.CellX(c), g.CellY(r));
            int valid = 0;
            foreach (float v in g.Data) if (!float.IsNaN(v)) valid++;
            var sum = new double[(nc + 1) * (nr + 1)];
            var cnt = new int[(nc + 1) * (nr + 1)];
            for (int it = 0; it < iterations; it++)
            {
                for (int r = 0; r < nr; r++)
                {
                    double rs = 0; int rc = 0;
                    for (int c = 0; c < nc; c++)
                    {
                        float v = cur[r * nc + c];
                        if (!float.IsNaN(v)) { rs += v; rc++; }
                        sum[(r + 1) * (nc + 1) + c + 1] = sum[r * (nc + 1) + c + 1] + rs;
                        cnt[(r + 1) * (nc + 1) + c + 1] = cnt[r * (nc + 1) + c + 1] + rc;
                    }
                }
                var next = new float[cur.Length];
                for (int r = 0; r < nr; r++)
                    for (int c = 0; c < nc; c++)
                    {
                        int k = r * nc + c;
                        if (float.IsNaN(cur[k]) || (mask != null && !mask[k])) { next[k] = cur[k]; continue; }
                        int r0 = Math.Max(0, r - ry), r1 = Math.Min(nr, r + ry + 1), c0 = Math.Max(0, c - rx), c1 = Math.Min(nc, c + rx + 1);
                        double s = sum[r1 * (nc + 1) + c1] - sum[r0 * (nc + 1) + c1] - sum[r1 * (nc + 1) + c0] + sum[r0 * (nc + 1) + c0];
                        int n = cnt[r1 * (nc + 1) + c1] - cnt[r0 * (nc + 1) + c1] - cnt[r1 * (nc + 1) + c0] + cnt[r0 * (nc + 1) + c0];
                        next[k] = (float)(s / n);
                    }
                cur = next;
            }
            var res = GridGeom.Clone(g, cur);
            report = GridReport.Compare(g, res, valid * iterations);
            return res;
        }
    }

    /// <summary>Creación de una malla desde una superficie (spec 022a, RF-1): nodos en múltiplos de la celda y la cota de la superficie en cada nodo ([APP] §28: 224 de 224 nodos).</summary>
    public static class GridFromSurface
    {
        public static GridDem Create(ISurface s, double cell, IList<IList<XYZ>> contour = null, bool extrapolate = false)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (!(cell > 0)) throw new ArgumentOutOfRangeException(nameof(cell), "Dimensión de celda inválida.");
            var b = s.Bounds;
            double x0 = Math.Floor(b.MinX / cell + 1e-9) * cell, x1 = Math.Ceiling(b.MaxX / cell - 1e-9) * cell;
            double y0 = Math.Floor(b.MinY / cell + 1e-9) * cell, y1 = Math.Ceiling(b.MaxY / cell - 1e-9) * cell;
            long cols = (long)Math.Round((x1 - x0) / cell) + 1, rows = (long)Math.Round((y1 - y0) / cell) + 1;
            if (cols * rows > 200000000L) throw new InvalidOperationException("La malla tendría " + cols * rows + " nodos: elija una celda mayor.");
            var g = new GridDem((int)cols, (int)rows, x0 - cell / 2, y1 + cell / 2, cell, cell, new float[cols * rows]);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    double x = g.CellX(c), y = g.CellY(r);
                    g.Data[r * cols + c] = s.TryGetZ(x, y, out double z) ? (float)z : float.NaN;
                }
            if (extrapolate)
            {
                // diseño propio (D-C): los nodos vacíos junto a uno con dato toman la media de sus vecinos con dato
                var copy = (float[])g.Data.Clone();
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        if (!float.IsNaN(copy[r * cols + c])) continue;
                        double sum = 0; int n = 0;
                        for (int dr = -1; dr <= 1; dr++)
                            for (int dc = -1; dc <= 1; dc++)
                            {
                                int rr = r + dr, cc = c + dc;
                                if (rr < 0 || cc < 0 || rr >= rows || cc >= cols) continue;
                                float v = copy[rr * cols + cc];
                                if (!float.IsNaN(v)) { sum += v; n++; }
                            }
                        if (n > 0) g.Data[r * cols + c] = (float)(sum / n);
                    }
            }
            if (contour != null && contour.Count > 0)
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                        if (!GridGeom.InsideEvenOdd(contour, g.CellX(c), g.CellY(r))) g.Data[r * cols + c] = float.NaN;
            g.UpdateStats();
            g.Name = s.Name;
            return g;
        }
    }
}
