using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    public sealed class VegetationParams
    {
        /// <summary>Tamaño de celda del análisis (m).</summary>
        public double Resolution = 0.5;
        /// <summary>Altura mínima sobre el terreno para considerar árbol (m).</summary>
        public double MinTreeHeight = 2;
        /// <summary>Separación mínima entre árboles (m).</summary>
        public double MinTreeSpacing = 3;
        /// <summary>Umbral del índice de verde ExG (0 = automático por Otsu).</summary>
        public double GreenThreshold = 0;
        /// <summary>Superficie mínima de una zona verde (m²).</summary>
        public double MinZoneArea = 100;
        /// <summary>Radio de la ventana con que se estima el terreno bajo la vegetación (m).</summary>
        public double GroundWindow = 7.5;
    }

    public sealed class TreeSpot
    {
        public double X, Y, Ground, Height, Radius;
    }

    public sealed class VegetationResult
    {
        public List<TreeSpot> Trees = new List<TreeSpot>();
        public List<List<XYZ>> Zones = new List<List<XYZ>>();
        public double GreenThreshold;
        public double VegetationArea;
    }

    /// <summary>
    /// Árboles y zonas verdes con métodos clásicos (sin IA) a partir del MDS de dron y la ortofoto:
    /// altura sobre el terreno = MDS − apertura morfológica; vegetación = índice de exceso de verde
    /// (2G − R − B) / (R + G + B) con umbral de Otsu; árboles = máximos locales de la altura dentro de la
    /// vegetación; copa = distancia a la que la altura cae a la mitad; zonas verdes = contorno de las manchas.
    /// </summary>
    public static class Vegetation
    {
        public static VegetationResult Detect(ISurface dsm, RgbRaster ortho, Bounds2 area, IList<XYZ> zone, VegetationParams p)
        {
            var res = new VegetationResult();
            double r = p.Resolution;
            while ((area.Width / r) * (area.Height / r) > 16e6) r *= 1.25;
            var g = new Grid(area, r);
            int nx = g.Nx, ny = g.Ny, n = nx * ny;
            var z = g.Sample(dsm, zone);

            // Terreno aproximado: apertura (mínimo y después máximo) con ventana de GroundWindow
            int w = Math.Max(1, (int)Math.Round(p.GroundWindow / r));
            var ground = MinMax(MinMax(z, nx, ny, w, true), nx, ny, w, false);
            var h = new float[n];
            for (int k = 0; k < n; k++) h[k] = float.IsNaN(z[k]) || float.IsNaN(ground[k]) ? float.NaN : Math.Max(0, z[k] - ground[k]);

            // Índice de verde
            var exg = new float[n];
            var vals = new List<float>();
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    if (float.IsNaN(z[k]) || ortho == null || !ortho.TryGet(g.X(i), g.Y(j), out double R, out double G, out double B)) { exg[k] = float.NaN; continue; }
                    exg[k] = (float)((2 * G - R - B) / (R + G + B + 1));
                    if ((k & 7) == 0) vals.Add(exg[k]);
                }
            res.GreenThreshold = p.GreenThreshold > 0 ? p.GreenThreshold : Math.Max(0.02, Otsu(vals));
            var veg = new bool[n];
            for (int k = 0; k < n; k++) veg[k] = !float.IsNaN(exg[k]) && exg[k] > res.GreenThreshold;
            veg = RasterOps.Morph(g, RasterOps.Morph(g, veg, 1, true), 1, false); // apertura: quita píxeles sueltos
            res.VegetationArea = veg.Count(v => v) * r * r;

            // Árboles: máximos locales de la altura en vegetación, de más alto a más bajo, con separación mínima
            int rr = Math.Max(1, (int)Math.Round(Math.Max(1.5, p.MinTreeSpacing / 2) / r));
            var cand = new List<int>();
            for (int j = rr; j < ny - rr; j++)
                for (int i = rr; i < nx - rr; i++)
                {
                    int k = j * nx + i;
                    if (!veg[k] || !(h[k] >= p.MinTreeHeight)) continue;
                    bool max = true;
                    for (int dj = -rr; dj <= rr && max; dj++)
                        for (int di = -rr; di <= rr; di++)
                        {
                            float v = h[k + dj * nx + di];
                            if (v > h[k]) { max = false; break; }
                        }
                    if (max) cand.Add(k);
                }
            cand.Sort((a, b) => h[b].CompareTo(h[a]));
            double minSep2 = p.MinTreeSpacing * p.MinTreeSpacing;
            foreach (int k in cand)
            {
                double x = g.X(k % nx), y = g.Y(k / nx);
                if (res.Trees.Any(t => (t.X - x) * (t.X - x) + (t.Y - y) * (t.Y - y) < minSep2)) continue;
                res.Trees.Add(new TreeSpot { X = x, Y = y, Ground = ground[k], Height = h[k], Radius = Crown(g, h, veg, k % nx, k / nx, h[k]) });
            }

            // Zonas verdes: contorno de cada mancha de vegetación suficientemente grande
            var big = RasterOps.RemoveSmall(g, RasterOps.Morph(g, RasterOps.Morph(g, veg, 2, false), 2, true), (int)(p.MinZoneArea / (r * r)));
            res.Zones = Outlines(g, big).Where(o => Math.Abs(Area(o)) >= p.MinZoneArea).ToList();
            return res;
        }

        /// <summary>Radio de copa: media, en 8 direcciones, de la distancia a la que la altura baja de la mitad.</summary>
        static double Crown(Grid g, float[] h, bool[] veg, int i0, int j0, float top)
        {
            int[] di = { 1, 1, 0, -1, -1, -1, 0, 1 }, dj = { 0, 1, 1, 1, 0, -1, -1, -1 };
            double sum = 0; int cnt = 0;
            int maxSteps = (int)Math.Ceiling(10 / g.Res);
            for (int d = 0; d < 8; d++)
            {
                double step = (di[d] != 0 && dj[d] != 0 ? Math.Sqrt(2) : 1) * g.Res;
                int s = 1;
                for (; s <= maxSteps; s++)
                {
                    int i = i0 + di[d] * s, j = j0 + dj[d] * s;
                    if (!g.Inside(i, j)) break;
                    int k = j * g.Nx + i;
                    if (float.IsNaN(h[k]) || h[k] < top / 2 || !veg[k]) break;
                }
                sum += (s - 0.5) * step; cnt++;
            }
            return Math.Max(g.Res, Math.Min(10, sum / cnt));
        }

        /// <summary>Mínimo (o máximo) en una ventana cuadrada (2w+1), separable; ignora NaN.</summary>
        static float[] MinMax(float[] src, int nx, int ny, int w, bool min)
        {
            var tmp = new float[src.Length];
            var dst = new float[src.Length];
            Pass(src, tmp, nx, ny, w, min, true);
            Pass(tmp, dst, nx, ny, w, min, false);
            return dst;
        }

        static void Pass(float[] src, float[] dst, int nx, int ny, int w, bool min, bool horizontal)
        {
            int len = horizontal ? nx : ny, lines = horizontal ? ny : nx;
            var dq = new int[len];
            for (int line = 0; line < lines; line++)
            {
                int Idx(int t) => horizontal ? line * nx + t : t * nx + line;
                bool Better(float a, float b) => min ? a <= b : a >= b;
                int head = 0, tail = 0;
                // Cola monótona: el extremo de la ventana [t-w, t+w] está siempre en la cabeza
                for (int t = 0, added = 0; t < len; t++)
                {
                    for (; added < len && added <= t + w; added++)
                    {
                        float v = src[Idx(added)];
                        if (float.IsNaN(v)) continue;
                        while (tail > head && Better(v, src[Idx(dq[tail - 1])])) tail--;
                        dq[tail++] = added;
                    }
                    while (tail > head && dq[head] < t - w) head++;
                    dst[Idx(t)] = tail > head && !float.IsNaN(src[Idx(t)]) ? src[Idx(dq[head])] : float.NaN;
                }
            }
        }

        /// <summary>Umbral de Otsu de una muestra de valores.</summary>
        public static double Otsu(List<float> v)
        {
            var x = v.Where(a => !float.IsNaN(a)).ToList();
            if (x.Count < 10) return 0.05;
            float lo = x.Min(), hi = x.Max();
            if (hi - lo < 1e-6) return lo;
            const int bins = 256;
            var hist = new double[bins];
            foreach (var a in x) hist[Math.Min(bins - 1, (int)((a - lo) / (hi - lo) * bins))]++;
            double total = x.Count, sumAll = 0;
            for (int i = 0; i < bins; i++) sumAll += i * hist[i];
            double wB = 0, sumB = 0, best = -1; int bestI = 0, bestLast = 0;
            for (int i = 0; i < bins; i++)
            {
                wB += hist[i];
                if (wB == 0) continue;
                double wF = total - wB;
                if (wF == 0) break;
                sumB += i * hist[i];
                double mB = sumB / wB, mF = (sumAll - sumB) / wF, between = wB * wF * (mB - mF) * (mB - mF);
                if (between > best * (1 + 1e-9)) { best = between; bestI = bestLast = i; }
                else if (between >= best * (1 - 1e-9)) bestLast = i; // mismo valor: hueco entre clases
            }
            // Centro del hueco entre las dos clases (no su borde, pegado a una de ellas)
            return lo + ((bestI + bestLast) / 2.0 + 0.5) * (hi - lo) / bins;
        }

        /// <summary>
        /// Contornos exteriores de las manchas de una máscara (seguimiento del borde por las aristas de las celdas),
        /// simplificados a la resolución.
        /// </summary>
        public static List<List<XYZ>> Outlines(Grid g, bool[] m)
        {
            var res = new List<List<XYZ>>();
            int nx = g.Nx, ny = g.Ny;
            bool M(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny && m[j * nx + i];
            var label = new int[nx * ny];
            int next = 0;
            for (int j0 = 0; j0 < ny; j0++)
                for (int i0 = 0; i0 < nx; i0++)
                {
                    if (!M(i0, j0) || label[j0 * nx + i0] != 0) continue;
                    // Marcar la mancha entera
                    next++;
                    var stack = new Stack<int>();
                    stack.Push(j0 * nx + i0);
                    label[j0 * nx + i0] = next;
                    while (stack.Count > 0)
                    {
                        int k = stack.Pop(), i = k % nx, j = k / nx;
                        foreach (var q in new[] { (j) * nx + i + 1, j * nx + i - 1, (j + 1) * nx + i, (j - 1) * nx + i })
                        {
                            int qi = q % nx, qj = q / nx;
                            if (q < 0 || q >= nx * ny || Math.Abs(qi - i) + Math.Abs(qj - j) != 1) continue;
                            if (m[q] && label[q] == 0) { label[q] = next; stack.Push(q); }
                        }
                    }
                    // El primer píxel (arriba a la izquierda) está en el borde exterior: seguir sus aristas.
                    // Vértices = esquinas de celda (i, j) en coordenadas de la malla; se avanza con la mancha a la derecha.
                    var corners = TraceBoundary(M, i0, j0);
                    if (corners.Count < 4) continue;
                    var pts = corners.Select(c => new XYZ(g.X0 + c.Item1 * g.Res, g.Y1 - c.Item2 * g.Res, 0)).ToList();
                    res.Add(RasterOps.Simplify(pts, g.Res));
                }
            return res;
        }

        /// <summary>Borde exterior de la mancha que contiene la celda (i0, j0), su celda superior izquierda.</summary>
        static List<Tuple<int, int>> TraceBoundary(Func<int, int, bool> M, int i0, int j0)
        {
            // Direcciones (este, sur, oeste, norte) en la malla (j crece hacia abajo)
            int[] dx = { 1, 0, -1, 0 }, dy = { 0, 1, 0, -1 };
            var res = new List<Tuple<int, int>>();
            int x = i0, y = j0, dir = 0; // esquina superior izquierda de la celda, avanzando al este por su lado superior
            int sx = x, sy = y, sdir = dir, guard = 0;
            do
            {
                res.Add(Tuple.Create(x, y));
                x += dx[dir]; y += dy[dir];
                // Celdas a la izquierda y derecha del siguiente tramo según la dirección
                for (int turn = 0; turn < 4; turn++)
                {
                    int nd = (dir + 3 + turn) % 4; // primero girar a la izquierda, luego recto, derecha...
                    // Celda a la derecha del tramo que empieza en (x, y) en la dirección nd
                    int rx = nd == 0 ? x : nd == 1 ? x - 1 : nd == 2 ? x - 1 : x;
                    int ry = nd == 0 ? y : nd == 1 ? y : nd == 2 ? y - 1 : y - 1;
                    // Celda a la izquierda
                    int lx = nd == 0 ? x : nd == 1 ? x : nd == 2 ? x - 1 : x - 1;
                    int ly = nd == 0 ? y - 1 : nd == 1 ? y : nd == 2 ? y : y - 1;
                    if (M(rx, ry) && !M(lx, ly)) { dir = nd; break; }
                }
                if (++guard > 4_000_000) break;
            } while (!(x == sx && y == sy && dir == sdir));
            return res;
        }

        static double Area(IList<XYZ> p)
        {
            double a = 0;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += p[j].X * p[i].Y - p[i].X * p[j].Y;
            return a / 2;
        }
    }
}
