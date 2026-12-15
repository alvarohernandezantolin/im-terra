using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using IngemisurTerra.Core;

namespace Lab
{
    /// <summary>
    /// Experimentos de delineación automática con ortofoto RGB + MDS de dron (métodos clásicos, sin IA):
    ///   vegetación y árboles, ejes de pistas, edificaciones, asfalto.
    /// Uso: Lab.exe mds.tif orto.png orto.pgw carpeta_salida [resolución_m] [xmin ymin xmax ymax]
    /// </summary>
    static class Program
    {
        static int nx, ny;
        static double res, gx0, gy1; // celda (i,j): centro x = gx0+(i+0.5)res ; y = gy1-(j+0.5)res (fila 0 arriba)
        static float[] dsm, ndsm;
        static byte[] R, G, B;
        static bool[] valid;
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        /// <summary>
        /// Modo "seguir": Lab.exe seguir mds.tif orto.png orto.pgw salida.png x1 y1 x2 y2 [x3 y3 ...]
        /// Sigue la pista por los puntos dados, calcula los bordes (modelo del terreno + color) y dibuja el resultado.
        /// </summary>
        static int Follow(string[] a)
        {
            var dem = SurfaceIO.Load(a[1]);
            var wf = WorldFile.Read(a[3]);
            var pts = new List<XYZ>();
            for (int k = 5; k + 1 < a.Length; k += 2) pts.Add(new XYZ(double.Parse(a[k], CI), double.Parse(a[k + 1], CI), 0));
            var bb = Bounds2.Empty;
            foreach (var p in pts) bb.Add(p.X, p.Y);
            bb.MinX -= 40; bb.MinY -= 40; bb.MaxX += 40; bb.MaxY += 40;

            // Ortofoto recortada y remuestreada a 0,2 m alrededor de la zona
            double pr = 0.2;
            int W = (int)(bb.Width / pr), H = (int)(bb.Height / pr);
            byte[] bgra;
            using (var img = Image.FromFile(a[2]))
            using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                double left = wf.C - wf.A / 2, top = wf.F - wf.E / 2;
                using (var gr = Graphics.FromImage(bmp))
                {
                    gr.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    gr.DrawImage(img, new Rectangle(0, 0, W, H), (float)((bb.MinX - left) / wf.A), (float)((top - bb.MaxY) / -wf.E),
                        (float)(bb.Width / wf.A), (float)(bb.Height / -wf.E), GraphicsUnit.Pixel);
                }
                var data = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                bgra = new byte[W * H * 4];
                for (int j = 0; j < H; j++) Marshal.Copy(data.Scan0 + j * data.Stride, bgra, j * W * 4, W * 4);
                bmp.UnlockBits(data);
            }
            var raster = new RgbRaster(W, H, bgra, new WorldFile { A = pr, E = -pr, C = bb.MinX + pr / 2, F = bb.MaxY - pr / 2 });

            var sw = Stopwatch.StartNew();
            var ta = new TrackAnalyzer(dem, new TrackOptions(), raster);
            var axis = new List<XYZ>();
            for (int k = 1; k < pts.Count; k++)
            {
                var seg = ta.FollowPath(pts[k - 1], pts[k]);
                Console.WriteLine("  tramo {0}: {1:F0} m, fuera de pista {2:F0} m", k, RasterOps.Length(seg), ta.LastOffTrackLength);
                if (axis.Count > 0) seg.RemoveAt(0);
                axis.AddRange(seg);
            }
            var e = ta.Edges(axis, true);
            Console.WriteLine("Seguir pista: {0:F0} m, ancho medio {1:F1} m, bordes detectados en {2:P0} de los perfiles ({3} ms)",
                RasterOps.Length(e.Axis), e.MeanWidth, e.Detected, sw.ElapsedMilliseconds);
            var eNoImg = new TrackAnalyzer(dem, new TrackOptions()).Edges(axis, true);
            Console.WriteLine("  sólo con el modelo del terreno: ancho medio {0:F1} m, detectados {1:P0}", eNoImg.MeanWidth, eNoImg.Detected);

            using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                var data = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                for (int j = 0; j < H; j++) Marshal.Copy(bgra, j * W * 4, data.Scan0 + j * data.Stride, W * 4);
                bmp.UnlockBits(data);
                using (var gr = Graphics.FromImage(bmp))
                {
                    gr.SmoothingMode = SmoothingMode.AntiAlias;
                    PointF S(XYZ p) => new PointF((float)((p.X - bb.MinX) / pr), (float)((bb.MaxY - p.Y) / pr));
                    using (var pen = new Pen(Color.FromArgb(200, Color.Red), 2) { DashStyle = DashStyle.Dash }) gr.DrawLines(pen, e.Axis.Select(S).ToArray());
                    using (var pen = new Pen(Color.Yellow, 3)) { gr.DrawLines(pen, e.Left.Select(S).ToArray()); gr.DrawLines(pen, e.Right.Select(S).ToArray()); }
                    foreach (var p in pts) gr.FillEllipse(Brushes.Cyan, S(p).X - 7, S(p).Y - 7, 14, 14);
                }
                bmp.Save(a[4], ImageFormat.Png);
            }
            return 0;
        }

        static int Main(string[] a)
        {
            if (a.Length > 0 && a[0] == "seguir") return Follow(a);
            var sw = Stopwatch.StartNew();
            string demPath = a[0], orthoPath = a[1], worldPath = a[2], outDir = a[3];
            res = a.Length > 4 ? double.Parse(a[4], CI) : 0.5;
            Directory.CreateDirectory(outDir);

            var dem = (GridDem)SurfaceIO.Load(demPath);
            var bb = dem.Bounds;
            if (a.Length > 8)
            {
                bb.MinX = double.Parse(a[5], CI); bb.MinY = double.Parse(a[6], CI);
                bb.MaxX = double.Parse(a[7], CI); bb.MaxY = double.Parse(a[8], CI);
            }
            gx0 = bb.MinX; gy1 = bb.MaxY;
            nx = (int)(bb.Width / res); ny = (int)(bb.Height / res);
            Console.WriteLine("Malla de análisis {0} x {1} celdas de {2} m", nx, ny, res);

            // MDS remuestreado
            dsm = new float[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                    dsm[j * nx + i] = dem.TryGetZ(X(i), Y(j), out double z) ? (float)z : float.NaN;

            LoadOrtho(orthoPath, WorldFile.Read(worldPath));
            Console.WriteLine("Datos cargados en {0} ms", sw.ElapsedMilliseconds);

            // Altura sobre el terreno (nDSM) = MDS - apertura morfológica (terreno aproximado) con ventana de 15 m
            int w = (int)Math.Round(7.5 / res);
            var ground = Max(Min(dsm, w), w);
            ndsm = new float[dsm.Length];
            for (int k = 0; k < dsm.Length; k++) ndsm[k] = valid[k] ? Math.Max(0, dsm[k] - ground[k]) : float.NaN;

            // ---------------- Vegetación
            var exg = new float[nx * ny];
            for (int k = 0; k < exg.Length; k++)
            {
                if (!valid[k]) { exg[k] = float.NaN; continue; }
                float r = R[k], g = G[k], b = B[k], s = r + g + b + 1;
                exg[k] = (2 * g - r - b) / s;
            }
            float vegT = Math.Max(0.02f, Otsu(exg));
            var veg = new bool[nx * ny];
            for (int k = 0; k < veg.Length; k++) veg[k] = valid[k] && exg[k] > vegT;
            veg = Open(veg, 1);
            int vegCells = veg.Count(v => v);
            Console.WriteLine("Vegetación: umbral ExG={0:F3}, {1:F1} % de la superficie ({2:F0} m²)", vegT, 100.0 * vegCells / valid.Count(v => v), vegCells * res * res);

            // Árboles: máximos locales de la altura en vegetación (> 2 m), separación 3 m
            var trees = new List<int>();
            int rr = Math.Max(1, (int)Math.Round(2.0 / res));
            var cand = new List<int>();
            for (int j = rr; j < ny - rr; j++)
                for (int i = rr; i < nx - rr; i++)
                {
                    int k = j * nx + i;
                    if (!veg[k] || !(ndsm[k] > 2.0f)) continue;
                    bool max = true;
                    for (int dj = -rr; dj <= rr && max; dj++)
                        for (int di = -rr; di <= rr; di++)
                            if (ndsm[k + dj * nx + di] > ndsm[k]) { max = false; break; }
                    if (max) cand.Add(k);
                }
            cand.Sort((p, q) => ndsm[q].CompareTo(ndsm[p]));
            double minTree = 3.0;
            foreach (int k in cand)
            {
                int i = k % nx, j = k / nx;
                if (trees.Any(t => Math.Abs(t % nx - i) * res < minTree && Math.Abs(t / nx - j) * res < minTree &&
                                   Math.Sqrt(Math.Pow((t % nx - i) * res, 2) + Math.Pow((t / nx - j) * res, 2)) < minTree)) continue;
                trees.Add(k);
            }
            // Zonas verdes: manchas de vegetación > 100 m²
            var greenZones = Components(veg, (int)(100 / (res * res)), int.MaxValue);
            Console.WriteLine("Árboles (copas > 2 m): {0}; zonas verdes > 100 m²: {1}", trees.Count, greenZones.Count);

            // ---------------- Pistas: franja casi plana (≤12 %) en entorno más inclinado (+10 %), sin vegetación ni objetos
            var slopeRoad = SmoothedSlope(dsm, (int)Math.Round(2.0 / res));
            var slopeCtx = SmoothedSlope(dsm, (int)Math.Round(12.0 / res));
            var road = new bool[nx * ny];
            for (int k = 0; k < road.Length; k++)
                road[k] = valid[k] && !veg[k] && ndsm[k] < 0.5f && slopeRoad[k] <= 12 && slopeCtx[k] - slopeRoad[k] >= 10;
            Console.WriteLine("  diagnóstico pistas: válidas {0}, sin veg {1}, nDSM<0.5 {2}, pend≤12 {3}, contraste≥10 {4}, todas {5}",
                Enumerable.Range(0, road.Length).Count(k => valid[k]),
                Enumerable.Range(0, road.Length).Count(k => valid[k] && !veg[k]),
                Enumerable.Range(0, road.Length).Count(k => valid[k] && ndsm[k] < 0.5f),
                Enumerable.Range(0, road.Length).Count(k => valid[k] && slopeRoad[k] <= 12),
                Enumerable.Range(0, road.Length).Count(k => valid[k] && slopeCtx[k] - slopeRoad[k] >= 10),
                road.Count(v => v));
            road = Close(road, 1);
            road = Keep(road, Components(road, (int)(150 / (res * res)), int.MaxValue));
            var skel = Thin(road);
            var lines = Trace(skel).Select(l => Simplify(l, 1.0)).Where(l => Length(l) >= 40).ToList();
            Console.WriteLine("Pistas: {0} ejes, {1:F0} m de longitud total", lines.Count, lines.Sum(Length));

            // ---------------- Edificaciones: objetos > 2,5 m no vegetales, compactos y rectangulares
            var bld = new bool[nx * ny];
            for (int k = 0; k < bld.Length; k++) bld[k] = valid[k] && ndsm[k] > 2.5f && exg[k] < vegT - 0.01f;
            bld = Open(bld, 1);
            var bcomp = Components(bld, (int)(25 / (res * res)), (int)(5000 / (res * res)));
            var buildings = new List<PointF[]>();
            foreach (var c in bcomp)
            {
                var rect = MinAreaRect(c, out double rectArea);
                double fill = c.Count * res * res / rectArea;
                if (fill >= 0.6) buildings.Add(rect);
            }
            Console.WriteLine("Edificaciones candidatas: {0} (de {1} objetos elevados no vegetales)", buildings.Count, bcomp.Count);

            // ---------------- Asfalto / hormigón: gris (poca saturación), oscuro-medio, plano y sin objetos
            int asph = 0;
            for (int k = 0; k < valid.Length; k++)
            {
                if (!valid[k] || veg[k] || ndsm[k] > 0.3f) continue;
                int mx = Math.Max(R[k], Math.Max(G[k], B[k])), mn = Math.Min(R[k], Math.Min(G[k], B[k]));
                if (mx - mn < 14 && mx > 40 && mx < 120) asph++;
            }
            Console.WriteLine("Superficie de aspecto asfáltico: {0:F0} m² ({1:F2} %)", asph * res * res, 100.0 * asph / valid.Count(v => v));

            Render(Path.Combine(outDir, "delineacion.png"), veg, trees, lines, buildings);
            WriteDxf(Path.Combine(outDir, "delineacion.dxf"), trees, lines, buildings, greenZones);
            Console.WriteLine("Hecho en {0} ms -> {1}", sw.ElapsedMilliseconds, outDir);
            return 0;
        }

        static double X(int i) => gx0 + (i + 0.5) * res;
        static double Y(int j) => gy1 - (j + 0.5) * res;

        // ------------------------------------------------------------------ Ortofoto
        static void LoadOrtho(string path, WorldFile wf)
        {
            double left = wf.C - wf.A / 2, top = wf.F - wf.E / 2;
            using (var img = Image.FromFile(path))
            using (var bmp = new Bitmap(nx, ny, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float sx = (float)((gx0 - left) / wf.A), sy = (float)((top - gy1) / -wf.E);
                    float sw = (float)(nx * res / wf.A), sh = (float)(ny * res / -wf.E);
                    g.DrawImage(img, new Rectangle(0, 0, nx, ny), sx, sy, sw, sh, GraphicsUnit.Pixel);
                }
                var data = bmp.LockBits(new Rectangle(0, 0, nx, ny), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var buf = new byte[data.Stride * ny];
                Marshal.Copy(data.Scan0, buf, 0, buf.Length);
                bmp.UnlockBits(data);
                R = new byte[nx * ny]; G = new byte[nx * ny]; B = new byte[nx * ny]; valid = new bool[nx * ny];
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int o = j * data.Stride + i * 4, k = j * nx + i;
                        B[k] = buf[o]; G[k] = buf[o + 1]; R[k] = buf[o + 2];
                        valid[k] = buf[o + 3] > 200 && !float.IsNaN(dsm[k]);
                    }
            }
        }

        // ------------------------------------------------------------------ Morfología y filtros
        static float[] Min(float[] s, int w) => Filter(s, w, true);
        static float[] Max(float[] s, int w) => Filter(s, w, false);

        static float[] Filter(float[] src, int w, bool min)
        {
            var tmp = new float[src.Length];
            var dst = new float[src.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                var a = pass == 0 ? src : tmp;
                var b = pass == 0 ? tmp : dst;
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        float best = float.NaN;
                        for (int d = -w; d <= w; d++)
                        {
                            int ii = pass == 0 ? i + d : i, jj = pass == 0 ? j : j + d;
                            if (ii < 0 || jj < 0 || ii >= nx || jj >= ny) continue;
                            float v = a[jj * nx + ii];
                            if (float.IsNaN(v)) continue;
                            if (float.IsNaN(best) || (min ? v < best : v > best)) best = v;
                        }
                        b[j * nx + i] = best;
                    }
            }
            return dst;
        }

        static float[] SmoothedSlope(float[] z, int r)
        {
            // media en ventana (2r+1)² mediante imagen integral, pendiente con base ±r
            var sum = new double[(nx + 1) * (ny + 1)];
            var cnt = new int[(nx + 1) * (ny + 1)];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    float v = z[j * nx + i];
                    int k = (j + 1) * (nx + 1) + i + 1;
                    sum[k] = sum[k - 1] + sum[k - nx - 1] - sum[k - nx - 2] + (float.IsNaN(v) ? 0 : v);
                    cnt[k] = cnt[k - 1] + cnt[k - nx - 1] - cnt[k - nx - 2] + (float.IsNaN(v) ? 0 : 1);
                }
            double Mean(int i, int j)
            {
                int i0 = Math.Max(0, i - r), i1 = Math.Min(nx, i + r + 1), j0 = Math.Max(0, j - r), j1 = Math.Min(ny, j + r + 1);
                int a = j0 * (nx + 1) + i0, b = j0 * (nx + 1) + i1, c = j1 * (nx + 1) + i0, d = j1 * (nx + 1) + i1;
                int n = cnt[d] - cnt[b] - cnt[c] + cnt[a];
                return n < (i1 - i0) * (j1 - j0) ? double.NaN : (sum[d] - sum[b] - sum[c] + sum[a]) / n;
            }
            var s = new float[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (i < 2 * r || j < 2 * r || i >= nx - 2 * r || j >= ny - 2 * r) { s[j * nx + i] = float.NaN; continue; }
                    double gx = (Mean(i + r, j) - Mean(i - r, j)) / (2 * r * res);
                    double gy = (Mean(i, j - r) - Mean(i, j + r)) / (2 * r * res);
                    s[j * nx + i] = (float)(100 * Math.Sqrt(gx * gx + gy * gy));
                }
            return s;
        }

        static bool[] Erode(bool[] m, int r) => Morph(m, r, true);
        static bool[] Dilate(bool[] m, int r) => Morph(m, r, false);
        static bool[] Open(bool[] m, int r) => Dilate(Erode(m, r), r);
        static bool[] Close(bool[] m, int r) => Erode(Dilate(m, r), r);

        static bool[] Morph(bool[] m, int r, bool erode)
        {
            var d = new bool[m.Length];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    bool v = erode;
                    for (int dj = -r; dj <= r && v == erode; dj++)
                        for (int di = -r; di <= r; di++)
                        {
                            int ii = i + di, jj = j + dj;
                            bool x = ii >= 0 && jj >= 0 && ii < nx && jj < ny && m[jj * nx + ii];
                            if (erode && !x) { v = false; break; }
                            if (!erode && x) { v = true; break; }
                        }
                    d[j * nx + i] = v;
                }
            return d;
        }

        static float Otsu(float[] v)
        {
            var vals = v.Where(x => !float.IsNaN(x)).ToArray();
            float lo = vals.Min(), hi = vals.Max();
            int nb = 256;
            var h = new int[nb];
            foreach (var x in vals) h[Math.Min(nb - 1, (int)((x - lo) / (hi - lo + 1e-9) * nb))]++;
            double total = vals.Length, sumAll = 0;
            for (int i = 0; i < nb; i++) sumAll += i * h[i];
            double wB = 0, sumB = 0, best = -1; int bi = 0;
            for (int i = 0; i < nb; i++)
            {
                wB += h[i]; if (wB == 0) continue;
                double wF = total - wB; if (wF == 0) break;
                sumB += i * h[i];
                double mB = sumB / wB, mF = (sumAll - sumB) / wF, between = wB * wF * (mB - mF) * (mB - mF);
                if (between > best) { best = between; bi = i; }
            }
            return lo + (bi + 0.5f) / nb * (hi - lo);
        }

        static List<List<int>> Components(bool[] m, int minCells, int maxCells)
        {
            var seen = new bool[m.Length];
            var res2 = new List<List<int>>();
            var q = new Queue<int>();
            for (int k = 0; k < m.Length; k++)
            {
                if (!m[k] || seen[k]) continue;
                var comp = new List<int>();
                seen[k] = true; q.Enqueue(k);
                while (q.Count > 0)
                {
                    int c = q.Dequeue(); comp.Add(c);
                    int i = c % nx, j = c / nx;
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int ii = i + di, jj = j + dj;
                            if (ii < 0 || jj < 0 || ii >= nx || jj >= ny) continue;
                            int n = jj * nx + ii;
                            if (m[n] && !seen[n]) { seen[n] = true; q.Enqueue(n); }
                        }
                }
                if (comp.Count >= minCells && comp.Count <= maxCells) res2.Add(comp);
            }
            return res2;
        }

        static bool[] Keep(bool[] m, List<List<int>> comps)
        {
            var d = new bool[m.Length];
            foreach (var c in comps) foreach (int k in c) d[k] = true;
            return d;
        }

        /// <summary>Adelgazamiento de Zhang-Suen: esqueleto de un píxel de ancho.</summary>
        static bool[] Thin(bool[] m)
        {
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
                            int bcount = (p2 ? 1 : 0) + (p3 ? 1 : 0) + (p4 ? 1 : 0) + (p5 ? 1 : 0) + (p6 ? 1 : 0) + (p7 ? 1 : 0) + (p8 ? 1 : 0) + (p9 ? 1 : 0);
                            if (bcount < 2 || bcount > 6) continue;
                            bool[] seq = { p2, p3, p4, p5, p6, p7, p8, p9, p2 };
                            int a = 0;
                            for (int t = 0; t < 8; t++) if (!seq[t] && seq[t + 1]) a++;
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
        /// Convierte el esqueleto en polilíneas: nudos por número de cruces (1 = extremo, ≥3 = cruce),
        /// elimina ramitas cortas y une los tramos que continúan a través de un nudo con sólo dos tramos.
        /// </summary>
        static List<List<PointF>> Trace(bool[] sk)
        {
            int[] di8 = { 0, 1, 1, 1, 0, -1, -1, -1 }, dj8 = { -1, -1, 0, 1, 1, 1, 0, -1 }; // p2..p9 en sentido horario
            bool On(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny && sk[j * nx + i];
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
                    int next = -1;
                    int i = cur % nx, j = cur / nx;
                    // primero vecinos ortogonales, luego diagonales
                    foreach (int t in new[] { 0, 2, 4, 6, 1, 3, 5, 7 })
                    {
                        int ii = i + di8[t], jj = j + dj8[t];
                        if (!On(ii, jj)) continue;
                        int n = jj * nx + ii;
                        if (n == prev || seg.Contains(n) && !isNode[n]) continue;
                        if (visited[n] && !isNode[n]) continue;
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
            // Bucles cerrados sin nudos
            for (int k = 0; k < sk.Length; k++)
                if (sk[k] && !visited[k] && !isNode[k]) { isNode[k] = true; int i = k % nx, j = k / nx; for (int t = 0; t < 8; t++) { int ii = i + di8[t], jj = j + dj8[t]; if (On(ii, jj) && !visited[jj * nx + ii] && !isNode[jj * nx + ii]) { Walk(k, jj * nx + ii); break; } } }

            double SegLen(List<int> s) { double L = 0; for (int t = 1; t < s.Count; t++) L += Math.Sqrt(Math.Pow((s[t] % nx - s[t - 1] % nx), 2) + Math.Pow((s[t] / nx - s[t - 1] / nx), 2)) * res; return L; }

            // Eliminar ramitas: tramos cortos con un extremo libre (repetido para limpiar ramitas de ramitas)
            for (int pass = 0; pass < 3; pass++)
            {
                var ends = new Dictionary<int, int>();
                foreach (var s in segs) { ends[s[0]] = ends.TryGetValue(s[0], out int a) ? a + 1 : 1; ends[s[s.Count - 1]] = ends.TryGetValue(s[s.Count - 1], out int b) ? b + 1 : 1; }
                segs = segs.Where(s => !(SegLen(s) < 8 && (ends[s[0]] == 1 || ends[s[s.Count - 1]] == 1) && !(ends[s[0]] == 1 && ends[s[s.Count - 1]] == 1 && SegLen(s) >= 8))).ToList();
            }
            // Unir tramos a través de nudos con exactamente dos extremos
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
            return segs.Select(s => s.Select(P).ToList()).ToList();
        }

        static List<List<PointF>> TraceOld(bool[] sk)
        {
            int Deg(int k)
            {
                int i = k % nx, j = k / nx, n = 0;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        if (di == 0 && dj == 0) continue;
                        int ii = i + di, jj = j + dj;
                        if (ii >= 0 && jj >= 0 && ii < nx && jj < ny && sk[jj * nx + ii]) n++;
                    }
                return n;
            }
            var used = new HashSet<long>();
            long E(int p, int q) => Math.Min(p, q) * (long)sk.Length + Math.Max(p, q);
            var lines = new List<List<PointF>>();
            var starts = new List<int>();
            for (int k = 0; k < sk.Length; k++) if (sk[k] && Deg(k) != 2) starts.Add(k);
            for (int k = 0; k < sk.Length; k++) if (sk[k] && Deg(k) == 2) starts.Add(k); // bucles
            foreach (int s in starts)
            {
                while (true)
                {
                    // siguiente vecino por una arista no usada
                    int cur = s, next = -1;
                    var line = new List<PointF> { P(cur) };
                    while (true)
                    {
                        next = -1;
                        int i = cur % nx, j = cur / nx;
                        for (int dj = -1; dj <= 1 && next < 0; dj++)
                            for (int di = -1; di <= 1; di++)
                            {
                                if (di == 0 && dj == 0) continue;
                                int ii = i + di, jj = j + dj;
                                if (ii < 0 || jj < 0 || ii >= nx || jj >= ny) continue;
                                int n = jj * nx + ii;
                                if (sk[n] && !used.Contains(E(cur, n))) { next = n; break; }
                            }
                        if (next < 0) break;
                        used.Add(E(cur, next));
                        line.Add(P(next));
                        cur = next;
                        if (Deg(cur) != 2) break;
                    }
                    if (line.Count < 2) break;
                    lines.Add(line);
                }
            }
            return lines;
        }

        static PointF P(int k) => new PointF((float)(X(k % nx) - gx0), (float)(Y(k / nx) - gy1 + 0)); // relativo (precisión float)

        static List<PointF> Simplify(List<PointF> pts, double tol)
        {
            if (pts.Count < 3) return pts;
            var keep = new bool[pts.Count];
            keep[0] = keep[pts.Count - 1] = true;
            var st = new Stack<(int, int)>();
            st.Push((0, pts.Count - 1));
            while (st.Count > 0)
            {
                var (a, b) = st.Pop();
                double dmax = 0; int idx = -1;
                for (int i = a + 1; i < b; i++)
                {
                    double d = SegDist(pts[i], pts[a], pts[b]);
                    if (d > dmax) { dmax = d; idx = i; }
                }
                if (dmax > tol) { keep[idx] = true; st.Push((a, idx)); st.Push((idx, b)); }
            }
            return pts.Where((p, i) => keep[i]).ToList();
        }

        static double SegDist(PointF p, PointF a, PointF b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            double t = l2 == 0 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            double qx = a.X + t * dx - p.X, qy = a.Y + t * dy - p.Y;
            return Math.Sqrt(qx * qx + qy * qy);
        }

        static double Length(List<PointF> l)
        {
            double s = 0;
            for (int i = 1; i < l.Count; i++) s += Math.Sqrt(Math.Pow(l[i].X - l[i - 1].X, 2) + Math.Pow(l[i].Y - l[i - 1].Y, 2));
            return s;
        }

        /// <summary>Rectángulo de área mínima (ángulos de 1º) de un conjunto de celdas; vértices relativos.</summary>
        static PointF[] MinAreaRect(List<int> cells, out double area)
        {
            var pts = cells.Select(P).ToList();
            double best = double.MaxValue; PointF[] rect = null;
            for (int deg = 0; deg < 90; deg++)
            {
                double t = deg * Math.PI / 180, c = Math.Cos(t), s = Math.Sin(t);
                double minU = double.MaxValue, maxU = double.MinValue, minV = double.MaxValue, maxV = double.MinValue;
                foreach (var p in pts)
                {
                    double u = p.X * c + p.Y * s, v = -p.X * s + p.Y * c;
                    if (u < minU) minU = u; if (u > maxU) maxU = u; if (v < minV) minV = v; if (v > maxV) maxV = v;
                }
                minU -= res / 2; maxU += res / 2; minV -= res / 2; maxV += res / 2;
                double a2 = (maxU - minU) * (maxV - minV);
                if (a2 < best)
                {
                    best = a2;
                    PointF W(double u, double v) => new PointF((float)(u * c - v * s), (float)(u * s + v * c));
                    rect = new[] { W(minU, minV), W(maxU, minV), W(maxU, maxV), W(minU, maxV) };
                }
            }
            area = best;
            return rect;
        }

        // ------------------------------------------------------------------ Salidas
        static void Render(string path, bool[] veg, List<int> trees, List<List<PointF>> lines, List<PointF[]> buildings)
        {
            using (var bmp = new Bitmap(nx, ny, PixelFormat.Format24bppRgb))
            {
                var data = bmp.LockBits(new Rectangle(0, 0, nx, ny), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                var buf = new byte[data.Stride * ny];
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int k = j * nx + i, o = j * data.Stride + i * 3;
                        byte r = R[k], g = G[k], b = B[k];
                        if (!valid[k]) { r = g = b = 30; }
                        else if (veg[k]) { r = (byte)(r * 0.5); g = (byte)Math.Min(255, g * 0.5 + 110); b = (byte)(b * 0.5); }
                        buf[o] = b; buf[o + 1] = g; buf[o + 2] = r;
                    }
                Marshal.Copy(buf, 0, data.Scan0, buf.Length);
                bmp.UnlockBits(data);
                using (var gr = Graphics.FromImage(bmp))
                {
                    gr.SmoothingMode = SmoothingMode.AntiAlias;
                    PointF S(PointF p) => new PointF((float)(p.X / res), (float)(-p.Y / res));
                    using (var pen = new Pen(Color.Red, 3)) foreach (var l in lines) gr.DrawLines(pen, l.Select(S).ToArray());
                    using (var pen = new Pen(Color.Magenta, 2)) foreach (var r in buildings) gr.DrawPolygon(pen, r.Select(S).ToArray());
                    using (var pen = new Pen(Color.Yellow, 1.5f))
                        foreach (int k in trees) gr.DrawEllipse(pen, k % nx - 3, k / nx - 3, 6, 6);
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        static void WriteDxf(string path, List<int> trees, List<List<PointF>> lines, List<PointF[]> buildings, List<List<int>> green)
        {
            var sb = new StringBuilder();
            void G(int code, string v) { sb.Append(code).Append("\r\n").Append(v).Append("\r\n"); }
            string F(double v) => v.ToString("0.###", CI);
            void Poly(string layer, IEnumerable<PointF> pts, bool closed)
            {
                G(0, "POLYLINE"); G(8, layer); G(66, "1"); G(10, "0"); G(20, "0"); G(30, "0"); G(70, closed ? "1" : "0");
                foreach (var p in pts) { G(0, "VERTEX"); G(8, layer); G(10, F(gx0 + p.X)); G(20, F(gy1 + p.Y)); G(30, "0"); }
                G(0, "SEQEND"); G(8, layer);
            }
            G(0, "SECTION"); G(2, "BLOCKS");
            G(0, "BLOCK"); G(8, "0"); G(2, "ARBOL"); G(70, "0"); G(10, "0"); G(20, "0"); G(30, "0"); G(3, "ARBOL");
            G(0, "CIRCLE"); G(8, "0"); G(10, "0"); G(20, "0"); G(30, "0"); G(40, "1.5");
            G(0, "LINE"); G(8, "0"); G(10, "-0.4"); G(20, "0"); G(30, "0"); G(11, "0.4"); G(21, "0"); G(31, "0");
            G(0, "LINE"); G(8, "0"); G(10, "0"); G(20, "-0.4"); G(30, "0"); G(11, "0"); G(21, "0.4"); G(31, "0");
            G(0, "ENDBLK"); G(8, "0");
            G(0, "ENDSEC");
            G(0, "SECTION"); G(2, "ENTITIES");
            foreach (var l in lines) Poly("AUTO-PISTAS", l, false);
            foreach (var b in buildings) Poly("AUTO-EDIFICACIONES", b, true);
            foreach (int k in trees)
            {
                G(0, "INSERT"); G(8, "AUTO-ARBOLES"); G(2, "ARBOL");
                G(10, F(X(k % nx))); G(20, F(Y(k / nx))); G(30, F(dsm[k]));
                double s = Math.Max(0.6, Math.Min(2.5, ndsm[k] / 3)); G(41, F(s)); G(42, F(s)); G(43, F(s));
            }
            G(0, "ENDSEC"); G(0, "EOF");
            File.WriteAllText(path, sb.ToString(), Encoding.ASCII);
        }
    }
}
