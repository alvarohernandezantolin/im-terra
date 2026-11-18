using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Rejilla regular de análisis (fila 0 = norte). Valores NaN = sin dato.</summary>
    public sealed class Grid
    {
        public readonly int Nx, Ny;
        public readonly double X0, Y1, Res;

        public Grid(Bounds2 b, double res)
        {
            Res = res;
            X0 = b.MinX; Y1 = b.MaxY;
            Nx = Math.Max(1, (int)Math.Ceiling(b.Width / res));
            Ny = Math.Max(1, (int)Math.Ceiling(b.Height / res));
        }

        public int Count => Nx * Ny;
        public double X(int i) => X0 + (i + 0.5) * Res;
        public double Y(int j) => Y1 - (j + 0.5) * Res;
        public int Col(double x) => (int)Math.Floor((x - X0) / Res);
        public int Row(double y) => (int)Math.Floor((Y1 - y) / Res);
        public bool Inside(int i, int j) => i >= 0 && j >= 0 && i < Nx && j < Ny;

        public float[] Sample(ISurface s, IList<XYZ> zone = null)
        {
            var z = new float[Count];
            for (int j = 0; j < Ny; j++)
                for (int i = 0; i < Nx; i++)
                {
                    double x = X(i), y = Y(j);
                    bool inside = zone == null || zone.Count < 3 || SpotPlanner.PointInPolygon(zone, x, y);
                    z[j * Nx + i] = inside && s.TryGetZ(x, y, out double v) ? (float)v : float.NaN;
                }
            return z;
        }
    }

    /// <summary>Operaciones ráster usadas por la detección de pistas.</summary>
    public static class RasterOps
    {
        /// <summary>Imagen integral de valores y de cuadrados (para medias y desviaciones en ventanas).</summary>
        sealed class Integral
        {
            public double[] S, S2; public int[] N; public int W;
            public Integral(Grid g, float[] z)
            {
                W = g.Nx + 1;
                S = new double[(g.Nx + 1) * (g.Ny + 1)]; S2 = new double[S.Length]; N = new int[S.Length];
                for (int j = 0; j < g.Ny; j++)
                    for (int i = 0; i < g.Nx; i++)
                    {
                        float v = z[j * g.Nx + i];
                        int k = (j + 1) * W + i + 1;
                        bool ok = !float.IsNaN(v);
                        S[k] = S[k - 1] + S[k - W] - S[k - W - 1] + (ok ? v : 0);
                        S2[k] = S2[k - 1] + S2[k - W] - S2[k - W - 1] + (ok ? (double)v * v : 0);
                        N[k] = N[k - 1] + N[k - W] - N[k - W - 1] + (ok ? 1 : 0);
                    }
            }
            public bool Window(Grid g, int i, int j, int r, out double mean, out double var)
            {
                int i0 = i - r, i1 = i + r + 1, j0 = j - r, j1 = j + r + 1;
                mean = var = double.NaN;
                if (i0 < 0 || j0 < 0 || i1 > g.Nx || j1 > g.Ny) return false;
                int a = j0 * W + i0, b = j0 * W + i1, c = j1 * W + i0, d = j1 * W + i1;
                int n = N[d] - N[b] - N[c] + N[a];
                if (n < (i1 - i0) * (j1 - j0)) return false;
                double s = S[d] - S[b] - S[c] + S[a], s2 = S2[d] - S2[b] - S2[c] + S2[a];
                mean = s / n;
                var = Math.Max(0, s2 / n - mean * mean);
                return true;
            }
        }

        /// <summary>
        /// Pendiente (%) del terreno suavizado (media en ventana ±r) con base ±r, y rugosidad
        /// (desviación típica de la cota respecto a la media local, m).
        /// </summary>
        public static void SlopeAndRoughness(Grid g, float[] z, int r, out float[] slope, out float[] rough)
        {
            var I = new Integral(g, z);
            var mean = new float[g.Count];
            var variance = new float[g.Count];
            for (int j = 0; j < g.Ny; j++)
                for (int i = 0; i < g.Nx; i++)
                {
                    bool ok = I.Window(g, i, j, r, out double m, out double v);
                    mean[j * g.Nx + i] = ok ? (float)m : float.NaN;
                    variance[j * g.Nx + i] = ok ? (float)v : float.NaN;
                }
            // Varianza de las coordenadas en la ventana: la parte de la varianza de cota debida al plano
            // es (gx² + gy²)·σc²; lo que queda es la rugosidad respecto al plano local.
            int n = 2 * r + 1;
            double sc2 = g.Res * g.Res * (n * n - 1) / 12.0;
            slope = new float[g.Count];
            rough = new float[g.Count];
            for (int j = 0; j < g.Ny; j++)
                for (int i = 0; i < g.Nx; i++)
                {
                    int k = j * g.Nx + i;
                    slope[k] = rough[k] = float.NaN;
                    if (i < r || j < r || i >= g.Nx - r || j >= g.Ny - r) continue;
                    float zl = mean[k - r], zr = mean[k + r], zu = mean[k - r * g.Nx], zd = mean[k + r * g.Nx];
                    if (float.IsNaN(zl) || float.IsNaN(zr) || float.IsNaN(zu) || float.IsNaN(zd) || float.IsNaN(variance[k])) continue;
                    double gx = (zr - zl) / (2 * r * g.Res), gy = (zu - zd) / (2 * r * g.Res);
                    slope[k] = (float)(100 * Math.Sqrt(gx * gx + gy * gy));
                    rough[k] = (float)Math.Sqrt(Math.Max(0, variance[k] - (gx * gx + gy * gy) * sc2));
                }
        }

        public static bool[] Morph(Grid g, bool[] m, int r, bool erode)
        {
            var d = new bool[m.Length];
            for (int j = 0; j < g.Ny; j++)
                for (int i = 0; i < g.Nx; i++)
                {
                    bool v = erode;
                    for (int dj = -r; dj <= r && v == erode; dj++)
                        for (int di = -r; di <= r; di++)
                        {
                            int ii = i + di, jj = j + dj;
                            bool x = g.Inside(ii, jj) && m[jj * g.Nx + ii];
                            if (erode && !x) { v = false; break; }
                            if (!erode && x) { v = true; break; }
                        }
                    d[j * g.Nx + i] = v;
                }
            return d;
        }

        /// <summary>Elimina manchas conexas de menos de <paramref name="minCells"/> celdas.</summary>
        public static bool[] RemoveSmall(Grid g, bool[] m, int minCells)
        {
            var seen = new bool[m.Length];
            var outp = new bool[m.Length];
            var q = new Queue<int>();
            var comp = new List<int>();
            for (int k = 0; k < m.Length; k++)
            {
                if (!m[k] || seen[k]) continue;
                comp.Clear();
                seen[k] = true; q.Enqueue(k);
                while (q.Count > 0)
                {
                    int c = q.Dequeue(); comp.Add(c);
                    int i = c % g.Nx, j = c / g.Nx;
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int ii = i + di, jj = j + dj;
                            if (!g.Inside(ii, jj)) continue;
                            int n = jj * g.Nx + ii;
                            if (m[n] && !seen[n]) { seen[n] = true; q.Enqueue(n); }
                        }
                }
                if (comp.Count >= minCells) foreach (int c in comp) outp[c] = true;
            }
            return outp;
        }

        /// <summary>Adelgazamiento de Zhang-Suen: esqueleto de un píxel de ancho.</summary>
        public static bool[] Thin(Grid g, bool[] m)
        {
            int nx = g.Nx, ny = g.Ny;
            var img = (bool[])m.Clone();
            var del = new List<int>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int step = 0; step < 2; step++)
                {
                    del.Clear();
                    for (int j = 1; j < ny - 1; j++)
                        for (int i = 1; i < nx - 1; i++)
                        {
                            int k = j * nx + i;
                            if (!img[k]) continue;
                            bool p2 = img[k - nx], p3 = img[k - nx + 1], p4 = img[k + 1], p5 = img[k + nx + 1],
                                 p6 = img[k + nx], p7 = img[k + nx - 1], p8 = img[k - 1], p9 = img[k - nx - 1];
                            int b = (p2 ? 1 : 0) + (p3 ? 1 : 0) + (p4 ? 1 : 0) + (p5 ? 1 : 0) + (p6 ? 1 : 0) + (p7 ? 1 : 0) + (p8 ? 1 : 0) + (p9 ? 1 : 0);
                            if (b < 2 || b > 6) continue;
                            int a = (!p2 && p3 ? 1 : 0) + (!p3 && p4 ? 1 : 0) + (!p4 && p5 ? 1 : 0) + (!p5 && p6 ? 1 : 0) +
                                    (!p6 && p7 ? 1 : 0) + (!p7 && p8 ? 1 : 0) + (!p8 && p9 ? 1 : 0) + (!p9 && p2 ? 1 : 0);
                            if (a != 1) continue;
                            if (step == 0 ? (p2 && p4 && p6) || (p4 && p6 && p8) : (p2 && p4 && p8) || (p2 && p6 && p8)) continue;
                            del.Add(k);
                        }
                    foreach (int k in del) img[k] = false;
                    if (del.Count > 0) changed = true;
                }
            }
            return img;
        }

        /// <summary>
        /// Polilíneas a partir de un esqueleto: nudos por número de cruces (1 = extremo, ≥3 = cruce),
        /// elimina ramitas de menos de <paramref name="spur"/> m y une tramos a través de nudos con sólo dos tramos.
        /// </summary>
        public static List<List<XYZ>> Trace(Grid g, bool[] sk, double spur)
        {
            int nx = g.Nx;
            int[] di8 = { 0, 1, 1, 1, 0, -1, -1, -1 }, dj8 = { -1, -1, 0, 1, 1, 1, 0, -1 };
            bool On(int i, int j) => g.Inside(i, j) && sk[j * nx + i];
            int Crossings(int k)
            {
                int i = k % nx, j = k / nx, c = 0;
                for (int t = 0; t < 8; t++)
                    if (!On(i + di8[t], j + dj8[t]) && On(i + di8[(t + 1) % 8], j + dj8[(t + 1) % 8])) c++;
                return c;
            }
            var isNode = new bool[sk.Length];
            for (int k = 0; k < sk.Length; k++) if (sk[k] && Crossings(k) != 2) isNode[k] = true;

            var visited = new bool[sk.Length];
            var segs = new List<List<int>>();
            void Walk(int start, int first)
            {
                var seg = new List<int> { start, first };
                int prev = start, cur = first;
                while (!isNode[cur])
                {
                    visited[cur] = true;
                    int next = -1, i = cur % nx, j = cur / nx;
                    foreach (int t in new[] { 0, 2, 4, 6, 1, 3, 5, 7 })
                    {
                        int ii = i + di8[t], jj = j + dj8[t];
                        if (!On(ii, jj)) continue;
                        int n = jj * nx + ii;
                        if (n == prev || (visited[n] && !isNode[n])) continue;
                        if (!isNode[n] && seg.Contains(n)) continue;
                        next = n; break;
                    }
                    if (next < 0) break;
                    seg.Add(next);
                    prev = cur; cur = next;
                }
                segs.Add(seg);
            }
            for (int k = 0; k < sk.Length; k++)
            {
                if (!isNode[k]) continue;
                int i = k % nx, j = k / nx;
                for (int t = 0; t < 8; t++)
                {
                    int ii = i + di8[t], jj = j + dj8[t];
                    if (!On(ii, jj)) continue;
                    int n = jj * nx + ii;
                    if (isNode[n]) { if (n > k) segs.Add(new List<int> { k, n }); continue; }
                    if (!visited[n]) Walk(k, n);
                }
            }
            for (int k = 0; k < sk.Length; k++)
            {
                if (!sk[k] || visited[k] || isNode[k]) continue;
                isNode[k] = true; // bucle cerrado sin nudos
                int i = k % nx, j = k / nx;
                for (int t = 0; t < 8; t++)
                {
                    int ii = i + di8[t], jj = j + dj8[t];
                    if (On(ii, jj) && !visited[jj * nx + ii] && !isNode[jj * nx + ii]) { Walk(k, jj * nx + ii); break; }
                }
            }

            double Len(List<int> s)
            {
                double L = 0;
                for (int t = 1; t < s.Count; t++) L += Math.Sqrt(Math.Pow(s[t] % nx - s[t - 1] % nx, 2) + Math.Pow(s[t] / nx - s[t - 1] / nx, 2)) * g.Res;
                return L;
            }
            for (int pass = 0; pass < 3; pass++)
            {
                var ends = new Dictionary<int, int>();
                foreach (var s in segs)
                    foreach (int e in new[] { s[0], s[s.Count - 1] }) ends[e] = ends.TryGetValue(e, out int c) ? c + 1 : 1;
                segs = segs.Where(s =>
                {
                    bool free0 = ends[s[0]] == 1, free1 = ends[s[s.Count - 1]] == 1;
                    return !((free0 ^ free1) && Len(s) < spur);
                }).ToList();
            }
            bool merged = true;
            while (merged)
            {
                merged = false;
                var byNode = new Dictionary<int, List<int>>();
                for (int t = 0; t < segs.Count; t++)
                    foreach (int e in new[] { segs[t][0], segs[t][segs[t].Count - 1] })
                    {
                        if (!byNode.TryGetValue(e, out var l)) byNode[e] = l = new List<int>();
                        l.Add(t);
                    }
                foreach (var kv in byNode)
                {
                    if (kv.Value.Count != 2 || kv.Value[0] == kv.Value[1]) continue;
                    var a = segs[kv.Value[0]]; var b = segs[kv.Value[1]];
                    if (a[a.Count - 1] != kv.Key) a.Reverse();
                    if (b[0] != kv.Key) b.Reverse();
                    a.AddRange(b.Skip(1));
                    segs.RemoveAt(kv.Value[1]);
                    merged = true;
                    break;
                }
            }
            return segs.Select(s => s.Select(k => new XYZ(g.X(k % nx), g.Y(k / nx), 0)).ToList()).ToList();
        }

        /// <summary>Simplificación de Douglas-Peucker en planta.</summary>
        public static List<XYZ> Simplify(IList<XYZ> pts, double tol)
        {
            if (pts.Count < 3) return pts.ToList();
            var keep = new bool[pts.Count];
            keep[0] = keep[pts.Count - 1] = true;
            var st = new Stack<int[]>();
            st.Push(new[] { 0, pts.Count - 1 });
            while (st.Count > 0)
            {
                var ab = st.Pop();
                int a = ab[0], b = ab[1];
                double dmax = 0; int idx = -1;
                for (int i = a + 1; i < b; i++)
                {
                    double d = SegDist(pts[i], pts[a], pts[b]);
                    if (d > dmax) { dmax = d; idx = i; }
                }
                if (dmax > tol) { keep[idx] = true; st.Push(new[] { a, idx }); st.Push(new[] { idx, b }); }
            }
            var res = new List<XYZ>();
            for (int i = 0; i < pts.Count; i++) if (keep[i]) res.Add(pts[i]);
            return res;
        }

        public static double SegDist(XYZ p, XYZ a, XYZ b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            double t = l2 == 0 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            double qx = a.X + t * dx - p.X, qy = a.Y + t * dy - p.Y;
            return Math.Sqrt(qx * qx + qy * qy);
        }

        public static double Length(IList<XYZ> l)
        {
            double s = 0;
            for (int i = 1; i < l.Count; i++) s += Math.Sqrt(Math.Pow(l[i].X - l[i - 1].X, 2) + Math.Pow(l[i].Y - l[i - 1].Y, 2));
            return s;
        }

        /// <summary>Remuestrea una polilínea cada <paramref name="step"/> m (incluye extremos).</summary>
        public static List<XYZ> Resample(IList<XYZ> l, double step)
        {
            var al = new Alignment(l);
            var res = new List<XYZ>();
            int n = Math.Max(1, (int)Math.Round(al.Length / step));
            for (int k = 0; k <= n; k++)
            {
                al.PointAt(al.Length * k / n, out double x, out double y, out _, out _);
                res.Add(new XYZ(x, y, 0));
            }
            return res;
        }

        /// <summary>Media móvil de una polilínea (suaviza escalones de la rejilla); conserva los extremos.</summary>
        public static List<XYZ> SmoothLine(IList<XYZ> l, int half)
        {
            var res = new List<XYZ>(l.Count);
            for (int i = 0; i < l.Count; i++)
            {
                if (i == 0 || i == l.Count - 1) { res.Add(l[i]); continue; }
                int a = Math.Max(0, i - half), b = Math.Min(l.Count - 1, i + half);
                double sx = 0, sy = 0; int n = 0;
                for (int k = a; k <= b; k++) { sx += l[k].X; sy += l[k].Y; n++; }
                res.Add(new XYZ(sx / n, sy / n, 0));
            }
            return res;
        }
    }

    /// <summary>Imagen RGB georreferenciada (ortofoto) para muestrear colores.</summary>
    public sealed class RgbRaster
    {
        public readonly int Width, Height;
        public readonly byte[] Bgra; // 4 bytes por píxel
        readonly double _a, _b, _c, _d, _e, _f; // terreno -> píxel (centro de píxel)

        /// <param name="wf">Georreferencia de la imagen tal como está en memoria (centro de píxel).</param>
        public RgbRaster(int width, int height, byte[] bgra, WorldFile wf)
        {
            Width = width; Height = height; Bgra = bgra;
            // Inversa de X = A col + B row + C ; Y = D col + E row + F
            double det = wf.A * wf.E - wf.B * wf.D;
            _a = wf.E / det; _b = -wf.B / det; _d = -wf.D / det; _e = wf.A / det;
            _c = -(_a * wf.C + _b * wf.F); _f = -(_d * wf.C + _e * wf.F);
        }

        public bool TryGet(double x, double y, out double r, out double g, out double b)
        {
            int col = (int)Math.Round(_a * x + _b * y + _c), row = (int)Math.Round(_d * x + _e * y + _f);
            r = g = b = 0;
            if (col < 0 || row < 0 || col >= Width || row >= Height) return false;
            int o = (row * Width + col) * 4;
            if (Bgra[o + 3] < 128) return false; // transparente = sin imagen
            b = Bgra[o]; g = Bgra[o + 1]; r = Bgra[o + 2];
            return true;
        }
    }
}
