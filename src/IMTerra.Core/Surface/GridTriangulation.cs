using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones de «Crear superficie a partir de malla» (spec 046, RF-1 a RF-5).</summary>
    public sealed class GridTriangulationOptions
    {
        /// <summary>Dimensión de celda de la superficie; 0 = la de la malla (sin remuestrear).</summary>
        public double CellSize;
        /// <summary>Triángulos por celda: 2 (diagonal SO-NE) o 4 (con el centro a la media de las esquinas).</summary>
        public int PerCell = 2;
        /// <summary>Anillos cerrados que limitan la zona (regla par-impar sobre los nodos); null = sin contorno.</summary>
        public IList<IList<XYZ>> Contour;
    }

    /// <summary>Celdas y triángulos de la malla y de lo que se va a crear (spec 046, RF-6).</summary>
    public sealed class GridTriangulationCount
    {
        public double SourceCell, Cell;
        /// <summary>Celdas de la malla con las cuatro esquinas con dato.</summary>
        public long SourceCells;
        public long Cells;
        public long Triangles;
    }

    /// <summary>
    /// Superficie triangulada a partir de una malla regular, con las reglas observadas en el programa de referencia (§62): diagonal SO-NE o centro a la media,
    /// una celda con alguna esquina sin dato no se triangula, otra dimensión = nodos en múltiplos de ella con cota bilineal, y el contorno
    /// descarta nodos sin recortar triángulos.
    /// </summary>
    public static class GridTriangulation
    {
        /// <summary>Máximo de nodos tras remuestrear.</summary>
        const long MaxNodes = 20000000L;

        /// <summary>Malla de nodos de la que salen los triángulos: remuestreada si se pide otra dimensión y con NaN fuera del contorno.</summary>
        static GridDem Nodes(GridDem g, GridTriangulationOptions o)
        {
            if (g == null) throw new SurfaceException("No hay malla.");
            if (o == null) o = new GridTriangulationOptions();
            if (o.PerCell != 2 && o.PerCell != 4) throw new SurfaceException("Los triángulos por celda tienen que ser 2 o 4.");
            if (o.CellSize < 0 || double.IsNaN(o.CellSize) || double.IsInfinity(o.CellSize)) throw new SurfaceException("La dimensión de celda tiene que ser positiva.");
            var res = o.CellSize == 0 || (Math.Abs(o.CellSize - g.Dx) < 1e-9 && Math.Abs(o.CellSize - g.Dy) < 1e-9) ? g : Resample(g, o.CellSize);
            if (o.Contour == null || o.Contour.Count == 0) return res;
            var data = (float[])res.Data.Clone();
            for (int r = 0; r < res.Rows; r++)
                for (int c = 0; c < res.Cols; c++)
                    if (!GridGeom.InsideEvenOdd(o.Contour, res.CellX(c), res.CellY(r))) data[r * res.Cols + c] = float.NaN;
            return GridGeom.Clone(res, data);
        }

        /// <summary>Nodos en múltiplos de <paramref name="cell"/> dentro de la extensión de los de la malla, con cota bilineal.</summary>
        static GridDem Resample(GridDem g, double cell)
        {
            double xmin = g.CellX(0), xmax = g.CellX(g.Cols - 1), ymin = g.CellY(g.Rows - 1), ymax = g.CellY(0);
            double x0 = Math.Ceiling(xmin / cell - 1e-9) * cell, x1 = Math.Floor(xmax / cell + 1e-9) * cell;
            double y0 = Math.Ceiling(ymin / cell - 1e-9) * cell, y1 = Math.Floor(ymax / cell + 1e-9) * cell;
            double nc = Math.Round((x1 - x0) / cell) + 1, nr = Math.Round((y1 - y0) / cell) + 1;
            if (nc < 2 || nr < 2) throw new SurfaceException("Con esa dimensión no queda ninguna celda completa: elija una menor.");
            if (nc * nr > MaxNodes) throw new SurfaceException("Con esa dimensión habría " + (nc * nr).ToString("0") + " nodos: elija una celda mayor.");
            int cols = (int)nc, rows = (int)nr;
            var res = new GridDem(cols, rows, x0 - cell / 2, y1 + cell / 2, cell, cell, new float[cols * rows]);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++) res.Data[r * cols + c] = (float)Interpolate(g, res.CellX(c), res.CellY(r));
            res.UpdateStats();
            res.Name = g.Name;
            return res;
        }

        /// <summary>
        /// Cota bilineal que solo exige dato en los nodos que pesan: un punto que cae sobre un nodo, o sobre la línea entre dos, no se pierde
        /// porque falte otro de la celda.
        /// </summary>
        static double Interpolate(GridDem g, double x, double y)
        {
            double fc = (x - g.CellX(0)) / g.Dx, fr = (g.CellY(0) - y) / g.Dy;
            if (fc < -1e-6 || fr < -1e-6 || fc > g.Cols - 1 + 1e-6 || fr > g.Rows - 1 + 1e-6) return double.NaN;
            int c = (int)Math.Floor(fc + 1e-6), r = (int)Math.Floor(fr + 1e-6);
            double u = fc - c, v = fr - r;
            if (u < 1e-6) u = 0;
            if (v < 1e-6) v = 0;
            double z = 0;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    double w = (i == 0 ? 1 - u : u) * (j == 0 ? 1 - v : v);
                    if (w <= 0) continue;
                    z += w * g.Data[Math.Min(r + j, g.Rows - 1) * g.Cols + Math.Min(c + i, g.Cols - 1)];   // NaN se propaga
                }
            return z;
        }

        /// <summary>La celda cuyo nodo noroeste es (c, r) tiene las cuatro esquinas con dato.</summary>
        static bool Full(GridDem g, int c, int r)
        {
            return !float.IsNaN(g.Data[r * g.Cols + c]) && !float.IsNaN(g.Data[r * g.Cols + c + 1]) &&
                   !float.IsNaN(g.Data[(r + 1) * g.Cols + c]) && !float.IsNaN(g.Data[(r + 1) * g.Cols + c + 1]);
        }

        static long FullCells(GridDem g)
        {
            long n = 0;
            for (int r = 0; r < g.Rows - 1; r++)
                for (int c = 0; c < g.Cols - 1; c++) if (Full(g, c, r)) n++;
            return n;
        }

        /// <summary>Lo que se crearía con esas opciones, sin construir la superficie.</summary>
        public static GridTriangulationCount Count(GridDem g, GridTriangulationOptions o)
        {
            var nodes = Nodes(g, o);
            long cells = FullCells(nodes);
            return new GridTriangulationCount
            {
                SourceCell = g.Dx, Cell = nodes.Dx, SourceCells = FullCells(g), Cells = cells, Triangles = cells * (o == null ? 2 : o.PerCell)
            };
        }

        /// <summary>La superficie triangulada. Puede tener varias zonas, huecos y uniones por un solo vértice.</summary>
        public static TriMesh Create(GridDem g, GridTriangulationOptions o)
        {
            if (o == null) o = new GridTriangulationOptions();
            var n = Nodes(g, o);
            long cells = FullCells(n);
            if (cells == 0) throw new SurfaceException("La malla no tiene ninguna celda completa en esa zona: no se puede crear la superficie.");
            if (cells * o.PerCell > int.MaxValue / 6) throw new SurfaceException("La superficie tendría demasiados triángulos: elija una celda mayor.");

            var x = new List<double>(); var y = new List<double>(); var z = new List<double>();
            var index = new int[n.Cols * n.Rows];
            for (int k = 0; k < index.Length; k++) index[k] = -1;
            Func<int, int, int> vertex = (c, r) =>
            {
                int k = r * n.Cols + c;
                if (index[k] < 0) { index[k] = x.Count; x.Add(n.CellX(c)); y.Add(n.CellY(r)); z.Add(n.Data[k]); }
                return index[k];
            };
            var t = new List<int>((int)(cells * o.PerCell * 3));
            for (int r = n.Rows - 2; r >= 0; r--)
                for (int c = 0; c < n.Cols - 1; c++)
                {
                    if (!Full(n, c, r)) continue;
                    // la fila 0 de la malla es la del norte: la celda (c, r) tiene al sur la fila r + 1
                    int sw = vertex(c, r + 1), se = vertex(c + 1, r + 1), ne = vertex(c + 1, r), nw = vertex(c, r);
                    if (o.PerCell == 2) t.AddRange(new[] { sw, se, ne, sw, ne, nw });
                    else
                    {
                        int mid = x.Count;
                        x.Add((x[sw] + x[ne]) / 2); y.Add((y[sw] + y[ne]) / 2); z.Add((z[sw] + z[se] + z[ne] + z[nw]) / 4);
                        t.AddRange(new[] { sw, se, mid, se, ne, mid, ne, nw, mid, nw, sw, mid });
                    }
                }
            return TriMesh.FromTriangles(x.ToArray(), y.ToArray(), z.ToArray(), t.ToArray());
        }
    }
}
