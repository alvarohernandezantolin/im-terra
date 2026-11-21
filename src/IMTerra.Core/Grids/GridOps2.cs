using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Rellenar huecos (spec 022a, RF-6): solo los huecos <b>cerrados</b> (un nodo sin dato con dato en las cuatro direcciones) y la cota es la media ponderada
    /// por 1/d² de los nodos con dato más cercanos en esas cuatro direcciones ([APP] §28: 10 nodos rellenados y el hueco abierto intacto; la ponderación de el programa de referencia
    /// no es exacta: ±0,15 m con este diseño, D-D).
    /// </summary>
    public static class GridFillHoles
    {
        public static GridDem Apply(GridDem g, out int filled)
        {
            int nc = g.Cols, nr = g.Rows;
            var res = GridGeom.Clone(g);
            filled = 0;
            int[] dr = { 0, 0, -1, 1 }, dc = { -1, 1, 0, 0 };
            for (int r = 0; r < nr; r++)
                for (int c = 0; c < nc; c++)
                {
                    if (!float.IsNaN(g.Data[r * nc + c])) continue;
                    double num = 0, den = 0; int dirs = 0;
                    for (int d = 0; d < 4; d++)
                    {
                        int k = 1;
                        while (true)
                        {
                            int rr = r + k * dr[d], cc = c + k * dc[d];
                            if (rr < 0 || cc < 0 || rr >= nr || cc >= nc) break;
                            float v = g.Data[rr * nc + cc];
                            if (!float.IsNaN(v)) { double w = 1.0 / ((double)k * k); num += w * v; den += w; dirs++; break; }
                            k++;
                        }
                    }
                    if (dirs == 4) { res.Data[r * nc + c] = (float)(num / den); filled++; }
                }
            res.UpdateStats();
            return res;
        }
    }

    /// <summary>
    /// Eliminar picos (spec 022a, RF-5; diseño propio D-A a partir de [APP] §28): un nodo es pico si es el único máximo (o mínimo) estricto de su ventana de
    /// radio y difiere de la media del anillo de radio en más que la tolerancia; se sustituye por esa media. Con radio 1 o 2 quita el pico de un nodo y no toca
    /// un grupo de 2 × 2, como el programa de referencia. La tolerancia por defecto es el 5 % del rango de cotas.
    /// </summary>
    public static class GridDespike
    {
        public static double DefaultTolerance(GridDem g) { return 0.05 * (g.MaxZ - g.MinZ); }

        public static GridDem Apply(GridDem g, int radiusCells, int iterations, double tolerance, out int modified)
        {
            if (radiusCells < 1) throw new ArgumentOutOfRangeException(nameof(radiusCells));
            if (iterations < 1) throw new ArgumentOutOfRangeException(nameof(iterations));
            int nc = g.Cols, nr = g.Rows;
            var cur = (float[])g.Data.Clone();
            modified = 0;
            for (int it = 0; it < iterations; it++)
            {
                var next = (float[])cur.Clone();
                int changed = 0;
                for (int r = 0; r < nr; r++)
                    for (int c = 0; c < nc; c++)
                    {
                        float z = cur[r * nc + c];
                        if (float.IsNaN(z)) continue;
                        bool strictMax = true, strictMin = true; double ringSum = 0; int ringN = 0;
                        for (int rr = Math.Max(0, r - radiusCells); rr <= Math.Min(nr - 1, r + radiusCells) && (strictMax || strictMin); rr++)
                            for (int cc = Math.Max(0, c - radiusCells); cc <= Math.Min(nc - 1, c + radiusCells); cc++)
                            {
                                if (rr == r && cc == c) continue;
                                float v = cur[rr * nc + cc];
                                if (float.IsNaN(v)) continue;
                                if (v >= z) strictMax = false;
                                if (v <= z) strictMin = false;
                                if (Math.Max(Math.Abs(rr - r), Math.Abs(cc - c)) == radiusCells) { ringSum += v; ringN++; }
                            }
                        if (!(strictMax || strictMin) || ringN == 0) continue;
                        double mean = ringSum / ringN;
                        if (Math.Abs(z - mean) > tolerance) { next[r * nc + c] = (float)mean; changed++; }
                    }
                modified += changed;
                cur = next;
                if (changed == 0) break;
            }
            var res = GridGeom.Clone(g, cur);
            res.UpdateStats();
            return res;
        }
    }

    /// <summary>Filtrar (spec 022a, RF-7; D-E): intervalo de cotas válidas y diferencia máxima con la mediana de las vecinas dentro de un radio; lo filtrado pasa a sin dato.</summary>
    public static class GridFilter
    {
        public static GridDem Apply(GridDem g, double zMin, double zMax, double maxDiff, int radiusCells, out int removed)
        {
            if (zMin > zMax) throw new ArgumentException("La cota mínima es mayor que la máxima.");
            int nc = g.Cols, nr = g.Rows;
            var res = GridGeom.Clone(g);
            removed = 0;
            var buf = new List<float>();
            for (int r = 0; r < nr; r++)
                for (int c = 0; c < nc; c++)
                {
                    float z = g.Data[r * nc + c];
                    if (float.IsNaN(z)) continue;
                    bool bad = z < zMin || z > zMax;
                    if (!bad && maxDiff > 0)
                    {
                        buf.Clear();
                        for (int rr = Math.Max(0, r - radiusCells); rr <= Math.Min(nr - 1, r + radiusCells); rr++)
                            for (int cc = Math.Max(0, c - radiusCells); cc <= Math.Min(nc - 1, c + radiusCells); cc++)
                            {
                                if (rr == r && cc == c) continue;
                                float v = g.Data[rr * nc + cc];
                                if (!float.IsNaN(v)) buf.Add(v);
                            }
                        if (buf.Count > 0)
                        {
                            buf.Sort();
                            double med = buf.Count % 2 == 1 ? buf[buf.Count / 2] : (buf[buf.Count / 2 - 1] + buf[buf.Count / 2]) / 2.0;
                            bad = Math.Abs(z - med) > maxDiff;
                        }
                    }
                    if (bad) { res.Data[r * nc + c] = float.NaN; removed++; }
                }
            res.UpdateStats();
            return res;
        }
    }

    /// <summary>Remuestrear (spec 022a, RF-8): nueva celda y ventana con interpolación bilineal (D-F) y las validaciones del manual.</summary>
    public static class GridResample
    {
        public static GridDem Apply(GridDem g, double newCell, double xMin, double yMin, double xMax, double yMax)
        {
            double gx0 = g.CellX(0), gx1 = g.CellX(g.Cols - 1), gy0 = g.CellY(g.Rows - 1), gy1 = g.CellY(0);
            if (!(newCell > 0)) throw new ArgumentOutOfRangeException(nameof(newCell), "Dimensión de celda inválida.");
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            if (xMin < gx0 - 1e-9) throw new ArgumentException("La coordenada X mínima no puede ser menor que " + gx0.ToString("0.000", ci));
            if (yMin < gy0 - 1e-9) throw new ArgumentException("La coordenada Y mínima no puede ser menor que " + gy0.ToString("0.000", ci));
            if (xMax > gx1 + 1e-9) throw new ArgumentException("La coordenada X máxima no puede ser mayor que " + gx1.ToString("0.000", ci));
            if (yMax > gy1 + 1e-9) throw new ArgumentException("La coordenada Y máxima no puede ser mayor que " + gy1.ToString("0.000", ci));
            if (!(xMax > xMin)) throw new ArgumentException("La anchura no puede ser nula");
            if (!(yMax > yMin)) throw new ArgumentException("La altura no puede ser nula");
            long cols = (long)Math.Floor((xMax - xMin) / newCell + 1e-9) + 1, rows = (long)Math.Floor((yMax - yMin) / newCell + 1e-9) + 1;
            if (cols * rows > 200000000L) throw new InvalidOperationException("La malla tendría " + cols * rows + " nodos: elija una celda mayor.");
            double ytop = yMin + (rows - 1) * newCell;
            var res = new GridDem((int)cols, (int)rows, xMin - newCell / 2, ytop + newCell / 2, newCell, newCell, new float[cols * rows]) { Name = g.Name };
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    double z = GridGeom.Bilinear(g, res.CellX(c), res.CellY(r));
                    res.Data[r * cols + c] = double.IsNaN(z) ? float.NaN : (float)z;
                }
            res.UpdateStats();
            return res;
        }

        public static GridDem Apply(GridDem g, double newCell)
        {
            return Apply(g, newCell, g.CellX(0), g.CellY(g.Rows - 1), g.CellX(g.Cols - 1), g.CellY(0));
        }
    }

    /// <summary>Vaciado (spec 022a, RF-9): los nodos dentro de las polilíneas cerradas (par-impar) pasan a sin dato.</summary>
    public static class GridCutOut
    {
        public static GridDem Apply(GridDem g, IList<IList<XYZ>> rings, out int removed)
        {
            if (rings == null || rings.Count == 0) throw new ArgumentException("Falta la polilínea de vaciado.");
            var res = GridGeom.Clone(g);
            removed = 0;
            for (int r = 0; r < g.Rows; r++)
                for (int c = 0; c < g.Cols; c++)
                {
                    int k = r * g.Cols + c;
                    if (float.IsNaN(g.Data[k])) continue;
                    if (GridGeom.InsideEvenOdd(rings, g.CellX(c), g.CellY(r))) { res.Data[k] = float.NaN; removed++; }
                }
            res.UpdateStats();
            return res;
        }
    }

    /// <summary>Desplazar (spec 022a, RF-11): traslación en X, Y y Z.</summary>
    public static class GridShift
    {
        public static GridDem Apply(GridDem g, double dx, double dy, double dz)
        {
            var d = new float[g.Data.Length];
            for (int i = 0; i < d.Length; i++) d[i] = float.IsNaN(g.Data[i]) ? float.NaN : (float)(g.Data[i] + dz);
            return new GridDem(g.Cols, g.Rows, g.X0 + dx, g.Y0 + dy, g.Dx, g.Dy, d) { Name = g.Name };
        }
    }

    /// <summary>
    /// Fusionar (spec 022a, RF-10): extensión unión alineada con la primera malla; en el solape vale la cota de la <b>última</b> malla que tenga dato ([APP] §28:
    /// en el par A, B vale B). Con celdas o alineaciones distintas se remuestrea cada malla a la celda elegida (D-G).
    /// </summary>
    public static class GridMerge
    {
        public static GridDem Apply(IList<GridDem> grids, double cell = 0)
        {
            if (grids == null || grids.Count < 2) throw new ArgumentException("Debe seleccionar al menos dos ficheros de mallas para fusionar.");
            double dx = cell > 0 ? cell : grids[0].Dx;
            double ox = grids[0].CellX(0), oy = grids[0].CellY(0);       // origen de la primera (nodo noroeste)
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            foreach (var g in grids)
            {
                minX = Math.Min(minX, g.CellX(0)); maxX = Math.Max(maxX, g.CellX(g.Cols - 1));
                minY = Math.Min(minY, g.CellY(g.Rows - 1)); maxY = Math.Max(maxY, g.CellY(0));
            }
            int c0 = (int)Math.Floor((minX - ox) / dx + 1e-9), c1 = (int)Math.Ceiling((maxX - ox) / dx - 1e-9);
            int r0 = (int)Math.Floor((oy - maxY) / dx + 1e-9), r1 = (int)Math.Ceiling((oy - minY) / dx - 1e-9);
            long cols = c1 - c0 + 1, rows = r1 - r0 + 1;
            if (cols * rows > 200000000L) throw new InvalidOperationException("La malla tendría " + cols * rows + " nodos.");
            double x0 = ox + c0 * dx, ytop = oy - r0 * dx;
            var res = new GridDem((int)cols, (int)rows, x0 - dx / 2, ytop + dx / 2, dx, dx, new float[cols * rows]);
            for (int i = 0; i < res.Data.Length; i++) res.Data[i] = float.NaN;
            foreach (var g in grids)
            {
                bool direct = Math.Abs(g.Dx - dx) < 1e-9 && Math.Abs(g.Dy - dx) < 1e-9
                    && Math.Abs(((g.CellX(0) - ox) / dx) - Math.Round((g.CellX(0) - ox) / dx)) < 1e-6 && Math.Abs(((oy - g.CellY(0)) / dx) - Math.Round((oy - g.CellY(0)) / dx)) < 1e-6;
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        double x = res.CellX(c), y = res.CellY(r);
                        double z;
                        if (direct)
                        {
                            int gc = (int)Math.Round((x - g.CellX(0)) / g.Dx), gr = (int)Math.Round((g.CellY(0) - y) / g.Dy);
                            z = gc < 0 || gr < 0 || gc >= g.Cols || gr >= g.Rows ? double.NaN : g.Data[gr * g.Cols + gc];
                        }
                        else z = GridGeom.Bilinear(g, x, y);
                        if (!double.IsNaN(z)) res.Data[r * cols + c] = (float)z;
                    }
            }
            res.UpdateStats();
            return res;
        }
    }

    /// <summary>Información de una malla (spec 022a, RF-12): límites, dimensiones, áreas 2D y 3D, nodos con y sin cota e histograma.</summary>
    public sealed class GridInfoResult
    {
        public double MinX, MaxX, MinY, MaxY, MinZ, MaxZ;
        public double Width, Height, Depth;
        public double Area2D, Area3D;
        public int Cols, Rows, ValidNodes, NoDataNodes, ValidCells;
        public double Cell;
        public int[] Histogram;
        public double HistMin, HistMax;
    }

    public static class GridInfo
    {
        public static GridInfoResult Compute(GridDem g, int bins = 20)
        {
            var r = new GridInfoResult { Cols = g.Cols, Rows = g.Rows, Cell = g.Dx, MinX = g.CellX(0), MaxX = g.CellX(g.Cols - 1), MinY = g.CellY(g.Rows - 1), MaxY = g.CellY(0) };
            r.Width = r.MaxX - r.MinX; r.Height = r.MaxY - r.MinY;
            r.MinZ = double.MaxValue; r.MaxZ = double.MinValue;
            foreach (float v in g.Data)
            {
                if (float.IsNaN(v)) { r.NoDataNodes++; continue; }
                r.ValidNodes++; r.MinZ = Math.Min(r.MinZ, v); r.MaxZ = Math.Max(r.MaxZ, v);
            }
            if (r.ValidNodes == 0) { r.MinZ = r.MaxZ = double.NaN; }
            else r.Depth = r.MaxZ - r.MinZ;
            for (int rr = 0; rr < g.Rows - 1; rr++)
                for (int c = 0; c < g.Cols - 1; c++)
                {
                    float a = g.Data[rr * g.Cols + c], b = g.Data[rr * g.Cols + c + 1], d = g.Data[(rr + 1) * g.Cols + c + 1], e = g.Data[(rr + 1) * g.Cols + c];
                    if (float.IsNaN(a) || float.IsNaN(b) || float.IsNaN(d) || float.IsNaN(e)) continue;
                    r.ValidCells++;
                    r.Area2D += g.Dx * g.Dy;
                    r.Area3D += Tri(g.Dx, 0, b - a, g.Dx, -g.Dy, d - a) + Tri(g.Dx, -g.Dy, d - a, 0, -g.Dy, e - a);
                }
            bins = Math.Max(1, bins);
            r.Histogram = new int[bins];
            r.HistMin = r.MinZ; r.HistMax = r.MaxZ;
            if (r.ValidNodes > 0)
            {
                double span = r.MaxZ - r.MinZ;
                foreach (float v in g.Data)
                {
                    if (float.IsNaN(v)) continue;
                    int k = span <= 0 ? 0 : Math.Min(bins - 1, (int)((v - r.MinZ) / span * bins));
                    r.Histogram[k]++;
                }
            }
            return r;
        }

        static double Tri(double ax, double ay, double az, double bx, double by, double bz)
        {
            double cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
            return 0.5 * Math.Sqrt(cx * cx + cy * cy + cz * cz);
        }
    }

    /// <summary>
    /// Malla desde puntos o desde los vértices de curvas (spec 022a, RF-2; diseño propio D-B): triangulación Delaunay de los datos muestreada en los nodos
    /// (como <see cref="GridFromSurface"/>); con límite de interpolación, un nodo a más de esa distancia del dato más próximo queda sin dato.
    /// </summary>
    public static class GridFromPoints
    {
        public static GridDem Create(IList<XYZ> points, double cell, double maxDistance = 0, IList<IList<XYZ>> contour = null)
        {
            int dup;
            var tin = TinBuilder.Build(points, new TinBuildOptions(), out dup);
            var g = GridFromSurface.Create(tin, cell, contour);
            if (maxDistance > 0)
            {
                for (int r = 0; r < g.Rows; r++)
                    for (int c = 0; c < g.Cols; c++)
                    {
                        if (float.IsNaN(g.Data[r * g.Cols + c])) continue;
                        double x = g.CellX(c), y = g.CellY(r), best = double.MaxValue;
                        foreach (var p in points)
                        {
                            double d = (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
                            if (d < best) best = d;
                        }
                        if (Math.Sqrt(best) > maxDistance) g.Data[r * g.Cols + c] = float.NaN;
                    }
                g.UpdateStats();
            }
            return g;
        }
    }

    /// <summary>Leer malla de dibujo (spec 022a, RF-3): caras de cuatro vértices cuadradas del mismo lado y con vértices compartidos → malla.</summary>
    public static class GridFromFaces
    {
        public static GridDem Create(IList<XYZ[]> faces)
        {
            if (faces == null || faces.Count == 0) throw new ArgumentException("No hay caras 3D.");
            double side = 0;
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var f in faces)
            {
                if (f.Length != 4) throw new ArgumentException("Las caras deben tener cuatro vértices.");
                double fx0 = f.Min(p => p.X), fx1 = f.Max(p => p.X), fy0 = f.Min(p => p.Y), fy1 = f.Max(p => p.Y);
                double w = fx1 - fx0, h = fy1 - fy0;
                if (Math.Abs(w - h) > 1e-6 * Math.Max(1, w)) throw new ArgumentException("Las caras 3D deben formar cuadrados con el mismo lado.");
                if (side == 0) side = w;
                else if (Math.Abs(side - w) > 1e-6 * Math.Max(1, side)) throw new ArgumentException("Las caras 3D deben formar cuadrados con el mismo lado.");
                minX = Math.Min(minX, fx0); maxX = Math.Max(maxX, fx1); minY = Math.Min(minY, fy0); maxY = Math.Max(maxY, fy1);
            }
            int cols = (int)Math.Round((maxX - minX) / side) + 1, rows = (int)Math.Round((maxY - minY) / side) + 1;
            var data = new float[cols * rows];
            for (int i = 0; i < data.Length; i++) data[i] = float.NaN;
            foreach (var f in faces)
                foreach (var p in f)
                {
                    int c = (int)Math.Round((p.X - minX) / side), r = rows - 1 - (int)Math.Round((p.Y - minY) / side);
                    int k = r * cols + c;
                    if (!float.IsNaN(data[k]) && Math.Abs(data[k] - p.Z) > 1e-6) throw new ArgumentException("Los cuadrados contiguos deben compartir la cota de los vértices comunes.");
                    data[k] = (float)p.Z;
                }
            return new GridDem(cols, rows, minX - side / 2, maxY + side / 2, side, side, data);
        }
    }
}
