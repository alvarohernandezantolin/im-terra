using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace IMTerra.Core
{
    /// <summary>Un sondeo en planta con la profundidad de la capa.</summary>
    public sealed class BoreholeSample
    {
        public double X, Y, Depth;
        public BoreholeSample() { }
        public BoreholeSample(double x, double y, double depth) { X = x; Y = y; Depth = depth; }
    }

    /// <summary>Opciones de la superficie geotécnica (spec 048, RF-9 a RF-12).</summary>
    public sealed class GeotechSurfaceOptions
    {
        public double CellSize = 1.0;
        public bool UseMinDepth = true;
        public double MinDepth = 0.0;
        /// <summary>Anillos del contorno: solo quedan los nodos de dentro (borde incluido). Null = sin contorno.</summary>
        public IList<IList<XYZ>> Contour;
        /// <summary>Verdadero si hay ventana de actuación (<see cref="Window"/>).</summary>
        public bool UseWindow;
        public Bounds2 Window;
        /// <summary>Anillos de las islas: dentro la profundidad es la mínima.</summary>
        public IList<IList<XYZ>> Islands;
        /// <summary>
        /// Los puntos con los que las islas entran en la interpolación. Null = a lo largo de todo su contorno (decisión D-1). Solo se usa para
        /// comprobar el cálculo frente a el programa de referencia, que únicamente reparte puntos por el último lado (§64).
        /// </summary>
        public IList<BoreholeSample> IslandSamples;
    }

    public sealed class GeotechSurfaceResult
    {
        public GridDem Grid;
        /// <summary>Sondeos usados (los que están en el mismo sitio cuentan una vez) y puntos añadidos por las islas.</summary>
        public int Samples, IslandPoints;
        public int Nodes;
        /// <summary>Profundidad mínima y máxima de los nodos.</summary>
        public double MinDepth, MaxDepth;
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// La superficie de una capa de geotecnia (spec 048): malla en múltiplos de la celda donde la superficie de referencia tiene cota;
    /// cota = referencia − profundidad, con la profundidad interpolada por inverso de la distancia de potencia 1 sobre todos los sondeos.
    /// Reproduce a el programa de referencia (§64).
    /// </summary>
    public static class GeotechSurface
    {
        const double SamePlace = 1e-3;
        const double OnEdge = 1e-6;

        /// <summary>Columnas y filas de la malla: desde el múltiplo de la celda anterior al mínimo hasta el siguiente al máximo.</summary>
        static void Frame(Bounds2 b, double cell, out long i0, out long j0, out long cols, out long rows)
        {
            if (!(cell > 0) || double.IsInfinity(cell)) throw new SurfaceException("La dimensión de celda debe ser mayor que cero.");
            i0 = (long)Math.Floor(b.MinX / cell + 1e-9); j0 = (long)Math.Floor(b.MinY / cell + 1e-9);
            cols = (long)Math.Floor(b.MaxX / cell + 1e-9) + 1 - i0 + 1; rows = (long)Math.Floor(b.MaxY / cell + 1e-9) + 1 - j0 + 1;
        }

        /// <summary>Nodos de la malla (con o sin dato) para una celda: sirve para avisar antes de calcular una malla enorme.</summary>
        public static long NodeCount(Bounds2 reference, double cell)
        {
            long i0, j0, cols, rows;
            Frame(reference, cell, out i0, out j0, out cols, out rows);
            return cols * rows;
        }

        /// <summary>Junta los sondeos que están en el mismo sitio, con la media de sus profundidades.</summary>
        public static List<BoreholeSample> Merge(IEnumerable<BoreholeSample> samples, out int repeated, out int conflicting)
        {
            var res = new List<BoreholeSample>(); var count = new List<int>(); var min = new List<double>(); var max = new List<double>();
            var cells = new Dictionary<string, List<int>>();
            repeated = 0;
            foreach (var s in samples)
            {
                long cx = (long)Math.Floor(s.X / SamePlace), cy = (long)Math.Floor(s.Y / SamePlace);
                int found = -1;
                for (long i = cx - 1; i <= cx + 1 && found < 0; i++)
                    for (long j = cy - 1; j <= cy + 1 && found < 0; j++)
                    {
                        List<int> l;
                        if (!cells.TryGetValue(i + "," + j, out l)) continue;
                        foreach (int k in l)
                            if (Math.Abs(res[k].X - s.X) <= SamePlace && Math.Abs(res[k].Y - s.Y) <= SamePlace) { found = k; break; }
                    }
                if (found >= 0)
                {
                    repeated++;
                    res[found].Depth = (res[found].Depth * count[found] + s.Depth) / (count[found] + 1);
                    count[found]++; min[found] = Math.Min(min[found], s.Depth); max[found] = Math.Max(max[found], s.Depth);
                    continue;
                }
                string key = cx + "," + cy;
                List<int> list;
                if (!cells.TryGetValue(key, out list)) cells[key] = list = new List<int>();
                list.Add(res.Count);
                res.Add(new BoreholeSample(s.X, s.Y, s.Depth)); count.Add(1); min.Add(s.Depth); max.Add(s.Depth);
            }
            conflicting = Enumerable.Range(0, res.Count).Count(k => max[k] - min[k] > 1e-6);
            return res;
        }

        /// <summary>Puntos a lo largo de todo el contorno de las islas: los vértices y, en cada lado, equiespaciados a no más de una celda (D-1).</summary>
        public static List<BoreholeSample> IslandPerimeter(IList<IList<XYZ>> rings, double cell, double depth)
        {
            var res = new List<BoreholeSample>();
            var seen = new HashSet<string>();
            Action<double, double> add = (x, y) =>
            {
                if (seen.Add(Math.Round(x / SamePlace).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(y / SamePlace).ToString(CultureInfo.InvariantCulture)))
                    res.Add(new BoreholeSample(x, y, depth));
            };
            foreach (var ring in rings ?? new List<IList<XYZ>>())
                for (int i = 0; i < ring.Count; i++)
                {
                    var a = ring[i]; var b = ring[(i + 1) % ring.Count];
                    double len = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                    int n = Math.Max(1, (int)Math.Ceiling(len / cell - 1e-9));
                    // desde el extremo menor: así los puntos no dependen del sentido en que se dibujó la isla
                    bool swap = a.X > b.X || (a.X == b.X && a.Y > b.Y);
                    XYZ p = swap ? b : a, q = swap ? a : b;
                    for (int k = 0; k <= n; k++) add(p.X + (q.X - p.X) * k / n, p.Y + (q.Y - p.Y) * k / n);
                }
            return res;
        }

        /// <summary>Dentro de alguno de los anillos, borde incluido.</summary>
        static bool Inside(IList<IList<XYZ>> rings, double x, double y)
        {
            foreach (var r in rings)
            {
                if (SpotPlanner.PointInPolygon(r, x, y)) return true;
                for (int i = 0; i < r.Count; i++)
                {
                    var a = r[i]; var b = r[(i + 1) % r.Count];
                    double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
                    double t = l2 > 0 ? Math.Max(0, Math.Min(1, ((x - a.X) * dx + (y - a.Y) * dy) / l2)) : 0;
                    double ex = a.X + t * dx - x, ey = a.Y + t * dy - y;
                    if (ex * ex + ey * ey <= OnEdge * OnEdge) return true;
                }
            }
            return false;
        }

        public static GeotechSurfaceResult Build(ISurface reference, IEnumerable<BoreholeSample> boreholes, GeotechSurfaceOptions options)
        {
            if (reference == null) throw new SurfaceException("No hay superficie de referencia.");
            var o = options ?? new GeotechSurfaceOptions();
            if (o.UseMinDepth && (double.IsNaN(o.MinDepth) || double.IsInfinity(o.MinDepth))) throw new SurfaceException("La profundidad mínima no es un número.");
            var res = new GeotechSurfaceResult();
            int repeated, conflicting;
            var samples = Merge(boreholes ?? new BoreholeSample[0], out repeated, out conflicting);
            if (samples.Count == 0) throw new SurfaceException("La capa no tiene prospecciones.");
            res.Samples = samples.Count;
            if (conflicting > 0) res.Warnings.Add(conflicting + " sitio(s) con varios sondeos de distinta profundidad: se ha tomado la media.");
            if (samples.Count == 1) res.Warnings.Add("La capa tiene un solo sondeo: toda la superficie queda a esa profundidad.");
            int outside = samples.Count(s => { double q; return !reference.TryGetZ(s.X, s.Y, out q); });
            if (outside > 0) res.Warnings.Add(outside + " sondeo(s) fuera de la superficie de referencia: cuentan en la interpolación.");

            double floor = o.UseMinDepth ? o.MinDepth : 0;
            var islands = o.Islands != null && o.Islands.Count > 0 ? o.Islands : null;
            var extra = islands == null ? new List<BoreholeSample>()
                : o.IslandSamples != null ? o.IslandSamples.ToList() : IslandPerimeter(islands, o.CellSize, floor);
            res.IslandPoints = extra.Count;

            long i0, j0, lcols, lrows;
            var box = reference.Bounds;
            Frame(box, o.CellSize, out i0, out j0, out lcols, out lrows);
            if (lcols * lrows > 100000000L) throw new SurfaceException("La malla tendría demasiados nodos: aumente la dimensión de celda.");
            int cols = (int)lcols, rows = (int)lrows;
            double cell = o.CellSize;

            // la cota de la referencia en cada nodo que se calcula (en un solo hilo: la búsqueda en la superficie no admite varios)
            var ground = new double[cols * rows];
            var island = new bool[cols * rows];
            int nodes = 0;
            for (int r = 0; r < rows; r++)
            {
                double y = (j0 + rows - 1 - r) * cell;
                for (int c = 0; c < cols; c++)
                {
                    double x = (i0 + c) * cell, z;
                    int k = r * cols + c;
                    ground[k] = double.NaN;
                    if (o.UseWindow && (x < o.Window.MinX - OnEdge || x > o.Window.MaxX + OnEdge || y < o.Window.MinY - OnEdge || y > o.Window.MaxY + OnEdge)) continue;
                    if (o.Contour != null && !Inside(o.Contour, x, y)) continue;
                    if (!reference.TryGetZ(x, y, out z) || double.IsNaN(z)) continue;
                    ground[k] = z; nodes++;
                    island[k] = islands != null && Inside(islands, x, y);
                }
            }
            if (nodes == 0) throw new SurfaceException("No queda ningún nodo: revise la superficie de referencia, el contorno, la ventana y la dimensión de celda.");

            int total = samples.Count + extra.Count;
            double[] sx = new double[total], sy = new double[total], sd = new double[total];
            for (int s = 0; s < total; s++)
            {
                var p = s < samples.Count ? samples[s] : extra[s - samples.Count];
                sx[s] = p.X; sy[s] = p.Y; sd[s] = p.Depth;
            }
            var data = new float[cols * rows];
            var depths = new double[cols * rows];
            Parallel.For(0, rows, r =>
            {
                double y = (j0 + rows - 1 - r) * cell;
                for (int c = 0; c < cols; c++)
                {
                    int k = r * cols + c;
                    if (double.IsNaN(ground[k])) { data[k] = float.NaN; depths[k] = double.NaN; continue; }
                    double depth;
                    if (island[k]) depth = floor;
                    else
                    {
                        double x = (i0 + c) * cell, num = 0, den = 0;
                        depth = double.NaN;
                        for (int s = 0; s < total; s++)
                        {
                            double dx = x - sx[s], dy = y - sy[s], d2 = dx * dx + dy * dy;
                            if (d2 < 1e-12) { depth = sd[s]; break; }
                            double w = 1 / Math.Sqrt(d2);
                            num += w * sd[s]; den += w;
                        }
                        if (double.IsNaN(depth)) depth = num / den;
                        if (o.UseMinDepth && depth < o.MinDepth) depth = o.MinDepth;
                    }
                    depths[k] = depth;
                    data[k] = (float)(ground[k] - depth);
                }
            });

            res.Nodes = nodes;
            res.MinDepth = double.MaxValue; res.MaxDepth = double.MinValue;
            int above = 0;
            foreach (double d in depths)
            {
                if (double.IsNaN(d)) continue;
                res.MinDepth = Math.Min(res.MinDepth, d); res.MaxDepth = Math.Max(res.MaxDepth, d);
                if (d < -1e-6) above++;
            }
            if (above > 0) res.Warnings.Add(above + " nodo(s) con profundidad negativa: ahí la capa queda por encima de la superficie de referencia.");
            res.Grid = new GridDem(cols, rows, i0 * cell - cell / 2, (j0 + rows - 1) * cell + cell / 2, cell, cell, data);
            return res;
        }
    }
}
