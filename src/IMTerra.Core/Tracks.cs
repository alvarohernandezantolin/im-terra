using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    public class TrackOptions
    {
        /// <summary>Tamaño de celda del análisis (m).</summary>
        public double Resolution = 0.5;
        /// <summary>Pendiente máxima de la plataforma, rampas incluidas (%).</summary>
        public double MaxSlope = 12;
        /// <summary>Ancho mínimo y máximo del vial (m).</summary>
        public double MinWidth = 4, MaxWidth = 25;
        /// <summary>Detección automática: el entorno debe ser al menos estos puntos (%) más inclinado que la pista.</summary>
        public double Contrast = 10;
        /// <summary>Detección automática: longitud mínima de pista (m).</summary>
        public double MinLength = 40;
        /// <summary>Pendiente transversal (%) a partir de la cual empieza el talud / cuneta (borde).</summary>
        public double EdgeSlope = 30;
        /// <summary>Escalón (m) respecto a la plataforma que marca el borde (bordillo, cuneta, cordón).</summary>
        public double EdgeHeight = 0.25;
        /// <summary>Diferencia de color (0-441, RGB) respecto al firme que marca el borde. 0 = no usar la ortofoto.</summary>
        public double ColorDistance = 55;
        /// <summary>Longitud (m) de suavizado de los anchos a lo largo del vial.</summary>
        public double WidthSmoothing = 7;
        /// <summary>Separación (m) entre perfiles transversales.</summary>
        public double Step = 1;
        /// <summary>Ancho supuesto donde no se encuentra el borde (m).</summary>
        public double DefaultWidth = 6;
        /// <summary>Radio (m) por debajo del cual la curva se considera cerrada: los perfiles allí no son fiables
        /// (cruzan el otro ramal) y el ancho se interpola desde los tramos vecinos.</summary>
        public double TightRadius = 12;
        /// <summary>Añadir sobreancho en curvas en el lado interior: S = R − √(R² − L²).</summary>
        public bool CurveWidening = true;
        /// <summary>Longitud del vehículo de proyecto L (m) para el sobreancho.</summary>
        public double VehicleLength = 9;
        /// <summary>No se aplica sobreancho en curvas de radio mayor (m).</summary>
        public double WideningMaxRadius = 250;
    }

    public class TrackEdges
    {
        public List<XYZ> Axis, Left, Right;
        /// <summary>Ancho medio (m).</summary>
        public double MeanWidth;
        /// <summary>Fracción de perfiles con ambos bordes encontrados en el terreno o la imagen.</summary>
        public double Detected;
        /// <summary>Firme según la ortofoto: true = asfalto u hormigón, false = tierra, null = sin imagen.</summary>
        public bool? Paved;
        /// <summary>Color medio de la plataforma (0-255) y su saturación (0-1).</summary>
        public double Brightness, Saturation;
    }

    /// <summary>Delineación de pistas, caminos y viales sobre un modelo del terreno (y opcionalmente una ortofoto).</summary>
    public sealed class TrackAnalyzer
    {
        readonly ISurface _s;
        readonly TrackOptions _o;
        readonly RgbRaster _img;

        /// <summary>
        /// Clasifica el firme por el color de la plataforma (franja central, entre los bordes): el asfalto y el
        /// hormigón son grises (poco saturados) y de tono medio-oscuro; los caminos de tierra son claros u ocres.
        /// </summary>
        public void ClassifySurface(TrackEdges e)
        {
            if (_img == null || e.Left.Count < 2 || e.Right.Count < 2) return;
            double sumR = 0, sumG = 0, sumB = 0; int n = 0;
            int m = Math.Min(e.Left.Count, e.Right.Count);
            for (int i = 0; i < m; i++)
                for (double f = 0.3; f <= 0.71; f += 0.1) // sólo el centro: los bordes tienen cunetas y vegetación
                {
                    double x = e.Left[i].X + (e.Right[i].X - e.Left[i].X) * f, y = e.Left[i].Y + (e.Right[i].Y - e.Left[i].Y) * f;
                    if (!_img.TryGet(x, y, out double r, out double g, out double b)) continue;
                    sumR += r; sumG += g; sumB += b; n++;
                }
            if (n < 10) return;
            double R = sumR / n, G = sumG / n, B = sumB / n, mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B));
            e.Brightness = (R + G + B) / 3;
            e.Saturation = mx > 0 ? (mx - mn) / mx : 0;
            e.Paved = IsPaved(e.Brightness, e.Saturation);
        }

        /// <summary>Asfalto u hormigón: gris (saturación &lt; 0,18) y no muy claro (los caminos de tierra y polvo de mármol son claros).</summary>
        public static bool IsPaved(double brightness, double saturation) => saturation < 0.18 && brightness < 135;

        public TrackAnalyzer(ISurface s, TrackOptions o, RgbRaster image = null)
        {
            _s = s; _o = o ?? new TrackOptions(); _img = image;
        }

        // ------------------------------------------------------------------ Seguir pista

        /// <summary>Metros del último camino que discurren por terreno con pendiente &gt; 1,5 × la máxima de pista.</summary>
        public double LastOffTrackLength { get; private set; }

        /// <summary>
        /// Camino de mínimo coste entre dos puntos sobre la pista. El coste penaliza la pendiente por encima
        /// de la máxima de pista y la rugosidad, de modo que el camino se ciñe a la plataforma.
        /// </summary>
        public List<XYZ> FollowPath(XYZ a, XYZ b)
        {
            double d = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
            double margin = Math.Max(40, d * 0.4);
            var bb = Bounds2.Empty;
            bb.Add(a.X - margin, a.Y - margin); bb.Add(b.X + margin, b.Y + margin);
            bb.Add(a.X + margin, a.Y + margin); bb.Add(b.X - margin, b.Y - margin);
            var sb = _s.Bounds;
            bb.MinX = Math.Max(bb.MinX, sb.MinX); bb.MinY = Math.Max(bb.MinY, sb.MinY);
            bb.MaxX = Math.Min(bb.MaxX, sb.MaxX); bb.MaxY = Math.Min(bb.MaxY, sb.MaxY);
            double res = _o.Resolution;
            while ((bb.Width / res) * (bb.Height / res) > 6e6) res *= 1.25;
            var g = new Grid(bb, res);
            var z = g.Sample(_s);
            int r = Math.Max(1, (int)Math.Round(_o.MinWidth / 2 / res));
            RasterOps.SlopeAndRoughness(g, z, r, out var slope, out var rough);

            var cost = new float[g.Count];
            for (int k = 0; k < cost.Length; k++)
            {
                if (float.IsNaN(slope[k]) || float.IsNaN(rough[k])) { cost[k] = float.PositiveInfinity; continue; }
                double s = slope[k];
                double pen = s <= _o.MaxSlope ? s / _o.MaxSlope : 1 + (s - _o.MaxSlope) / 4;
                cost[k] = (float)(1 + 6 * pen * pen + 10 * Math.Min(1, rough[k] / 0.3));
            }

            int ia = g.Col(a.X), ja = g.Row(a.Y), ib = g.Col(b.X), jb = g.Row(b.Y);
            if (!g.Inside(ia, ja) || !g.Inside(ib, jb)) throw new ArgumentException("Los puntos están fuera de la superficie.");
            int start = ja * g.Nx + ia, goal = jb * g.Nx + ib;
            // Si un extremo cae en celda sin dato, se toma la celda válida más próxima
            start = NearestValid(g, cost, start); goal = NearestValid(g, cost, goal);
            if (start < 0 || goal < 0) throw new InvalidOperationException("No hay terreno válido junto a los puntos.");

            var path = AStar(g, cost, start, goal);
            if (path == null) throw new InvalidOperationException("No se ha encontrado un camino entre los puntos.");
            // Calidad: metros del camino por terreno más inclinado que una pista (probablemente fuera de pista)
            LastOffTrackLength = 0;
            for (int t = 1; t < path.Count; t++)
            {
                float s = slope[path[t]];
                if (!float.IsNaN(s) && s > _o.MaxSlope * 1.5)
                    LastOffTrackLength += Math.Sqrt(Math.Pow(path[t] % g.Nx - path[t - 1] % g.Nx, 2) + Math.Pow(path[t] / g.Nx - path[t - 1] / g.Nx, 2)) * g.Res;
            }
            var line = path.Select(k => new XYZ(g.X(k % g.Nx), g.Y(k / g.Nx), 0)).ToList();
            line[0] = new XYZ(a.X, a.Y, 0);
            line[line.Count - 1] = new XYZ(b.X, b.Y, 0);
            // Quitar los escalones de la rejilla
            line = RasterOps.Resample(line, Math.Max(_o.Step, res));
            line = RasterOps.SmoothLine(line, Math.Max(1, (int)Math.Round(2.0 / Math.Max(_o.Step, res))));
            return line;
        }

        static int NearestValid(Grid g, float[] cost, int k)
        {
            if (!float.IsInfinity(cost[k])) return k;
            int i0 = k % g.Nx, j0 = k / g.Nx;
            for (int rad = 1; rad < 20; rad++)
                for (int dj = -rad; dj <= rad; dj++)
                    for (int di = -rad; di <= rad; di++)
                    {
                        int i = i0 + di, j = j0 + dj;
                        if (g.Inside(i, j) && !float.IsInfinity(cost[j * g.Nx + i])) return j * g.Nx + i;
                    }
            return -1;
        }

        static List<int> AStar(Grid g, float[] cost, int start, int goal)
        {
            int n = g.Count, nx = g.Nx;
            var dist = new float[n];
            var from = new int[n];
            var closed = new bool[n];
            for (int k = 0; k < n; k++) { dist[k] = float.PositiveInfinity; from[k] = -1; }
            dist[start] = 0;
            int gi = goal % nx, gj = goal / nx;
            var heap = new MinHeap();
            heap.Push(0, start);
            int[] di = { 1, -1, 0, 0, 1, 1, -1, -1 }, dj = { 0, 0, 1, -1, 1, -1, 1, -1 };
            double[] dl = { 1, 1, 1, 1, Math.Sqrt(2), Math.Sqrt(2), Math.Sqrt(2), Math.Sqrt(2) };
            while (heap.Count > 0)
            {
                int cur = heap.Pop();
                if (closed[cur]) continue;
                if (cur == goal) break;
                closed[cur] = true;
                int ci = cur % nx, cj = cur / nx;
                for (int t = 0; t < 8; t++)
                {
                    int ii = ci + di[t], jj = cj + dj[t];
                    if (!g.Inside(ii, jj)) continue;
                    int nb = jj * nx + ii;
                    if (closed[nb] || float.IsInfinity(cost[nb])) continue;
                    float nd = dist[cur] + (float)(dl[t] * g.Res * (cost[cur] + cost[nb]) / 2);
                    if (nd < dist[nb])
                    {
                        dist[nb] = nd; from[nb] = cur;
                        double h = Math.Sqrt((ii - gi) * (ii - gi) + (jj - gj) * (jj - gj)) * g.Res; // coste mínimo 1 por metro
                        heap.Push(nd + h, nb);
                    }
                }
            }
            if (from[goal] < 0 && goal != start) return null;
            var path = new List<int>();
            for (int k = goal; k >= 0; k = from[k]) { path.Add(k); if (k == start) break; }
            path.Reverse();
            return path;
        }

        sealed class MinHeap
        {
            readonly List<double> _k = new List<double>();
            readonly List<int> _v = new List<int>();
            public int Count => _k.Count;
            public void Push(double key, int v)
            {
                _k.Add(key); _v.Add(v);
                int i = _k.Count - 1;
                while (i > 0) { int p = (i - 1) / 2; if (_k[p] <= _k[i]) break; Swap(i, p); i = p; }
            }
            public int Pop()
            {
                int top = _v[0], last = _k.Count - 1;
                Swap(0, last); _k.RemoveAt(last); _v.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, m = i;
                    if (l < _k.Count && _k[l] < _k[m]) m = l;
                    if (r < _k.Count && _k[r] < _k[m]) m = r;
                    if (m == i) break;
                    Swap(i, m); i = m;
                }
                return top;
            }
            void Swap(int a, int b) { var tk = _k[a]; _k[a] = _k[b]; _k[b] = tk; var tv = _v[a]; _v[a] = _v[b]; _v[b] = tv; }
        }

        // ------------------------------------------------------------------ Bordes

        /// <summary>
        /// Bordes izquierdo y derecho a partir de un eje: perfiles transversales cada <see cref="TrackOptions.Step"/> m.
        /// Con <paramref name="recenter"/> el eje se desplaza al centro de la plataforma y se repite el cálculo.
        /// </summary>
        public TrackEdges Edges(IList<XYZ> axis, bool recenter = true)
        {
            var pts = RasterOps.Resample(axis, _o.Step);
            Measure(pts, out var dl, out var dr, out var nrm);
            DropTight(pts, dl, dr);
            if (recenter)
            {
                // Desplazar al centro donde se han encontrado los dos bordes, suavizando el desplazamiento
                var shift = new double[pts.Count];
                for (int i = 0; i < pts.Count; i++)
                    shift[i] = !double.IsNaN(dl[i]) && !double.IsNaN(dr[i]) ? (dl[i] - dr[i]) / 2 : double.NaN;
                shift = SmoothSeries(shift, (int)Math.Round(_o.WidthSmoothing / _o.Step), 0);
                var moved = new List<XYZ>(pts.Count);
                for (int i = 0; i < pts.Count; i++)
                    moved.Add(new XYZ(pts[i].X + nrm[i][0] * shift[i], pts[i].Y + nrm[i][1] * shift[i], 0));
                pts = RasterOps.Resample(RasterOps.SmoothLine(moved, 3), _o.Step);
                Measure(pts, out dl, out dr, out nrm);
                DropTight(pts, dl, dr);
            }

            int found = 0;
            for (int i = 0; i < pts.Count; i++) if (!double.IsNaN(dl[i]) && !double.IsNaN(dr[i])) found++;
            int win = Math.Max(1, (int)Math.Round(_o.WidthSmoothing / _o.Step));
            dl = SmoothSeries(dl, win, _o.DefaultWidth / 2);
            dr = SmoothSeries(dr, win, _o.DefaultWidth / 2);

            // Sobreancho en el lado interior de las curvas, con transición suave
            var widen = new double[pts.Count];
            var radius = PolylineTools.SignedRadius(pts, Math.Max(2, (int)Math.Round(5 / _o.Step)));
            if (_o.CurveWidening)
            {
                double L = _o.VehicleLength;
                for (int i = 0; i < pts.Count; i++)
                {
                    double R = Math.Abs(radius[i]);
                    if (double.IsInfinity(R) || R > _o.WideningMaxRadius) continue;
                    double s = R > L ? R - Math.Sqrt(R * R - L * L) : L / 2;
                    widen[i] = Math.Sign(radius[i]) * s; // positivo: interior a la izquierda
                }
                widen = MovingAverage(widen, Math.Max(1, (int)Math.Round(10 / _o.Step)));
            }

            var res = new TrackEdges { Axis = new List<XYZ>(), Left = new List<XYZ>(), Right = new List<XYZ>() };
            double wsum = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i];
                double l = dl[i] + Math.Max(0, widen[i]), r = dr[i] + Math.Max(0, -widen[i]);
                // El borde interior no pasa del centro de la curva: queda un arco pequeño en vez de un pico
                double R = Math.Abs(radius[i]);
                if (!double.IsInfinity(R))
                {
                    if (radius[i] > 0) l = Math.Min(l, 0.8 * R);
                    else r = Math.Min(r, 0.8 * R);
                }
                res.Axis.Add(WithZ(p.X, p.Y));
                res.Left.Add(new XYZ(p.X + nrm[i][0] * l, p.Y + nrm[i][1] * l, 0));
                res.Right.Add(new XYZ(p.X - nrm[i][0] * r, p.Y - nrm[i][1] * r, 0));
                wsum += l + r;
            }
            // Las curvas cerradas hacen que el borde interior se cruce consigo mismo: se eliminan los lazos
            int look = Math.Max(20, (int)Math.Round(4 * _o.MaxWidth / _o.Step));
            res.Left = PolylineTools.RemoveLoops(res.Left, look).Select(q => WithZ(q.X, q.Y)).ToList();
            res.Right = PolylineTools.RemoveLoops(res.Right, look).Select(q => WithZ(q.X, q.Y)).ToList();
            res.MeanWidth = pts.Count > 0 ? wsum / pts.Count : 0;
            res.Detected = pts.Count > 0 ? (double)found / pts.Count : 0;
            return res;
        }

        /// <summary>En curvas cerradas los perfiles cruzan el otro ramal o la cabeza del talud: se descartan.</summary>
        void DropTight(List<XYZ> pts, double[] dl, double[] dr)
        {
            var radius = PolylineTools.SignedRadius(pts, Math.Max(2, (int)Math.Round(5 / _o.Step)));
            for (int i = 0; i < pts.Count; i++)
                if (Math.Abs(radius[i]) < _o.TightRadius) dl[i] = dr[i] = double.NaN;
        }

        static double[] MovingAverage(double[] v, int half)
        {
            var r = new double[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                double s = 0; int n = 0;
                for (int k = Math.Max(0, i - half); k <= Math.Min(v.Length - 1, i + half); k++) { s += v[k]; n++; }
                r[i] = s / n;
            }
            return r;
        }

        XYZ WithZ(double x, double y) => new XYZ(x, y, _s.TryGetZ(x, y, out double z) ? z : double.NaN);

        void Measure(List<XYZ> pts, out double[] dl, out double[] dr, out double[][] nrm)
        {
            int n = pts.Count;
            dl = new double[n]; dr = new double[n]; nrm = new double[n][];
            for (int i = 0; i < n; i++)
            {
                var a = pts[Math.Max(0, i - 1)]; var b = pts[Math.Min(n - 1, i + 1)];
                double tx = b.X - a.X, ty = b.Y - a.Y, tl = Math.Sqrt(tx * tx + ty * ty);
                if (tl < 1e-9) { tx = 1; ty = 0; tl = 1; }
                double nx = -ty / tl, ny = tx / tl; // normal a la izquierda
                nrm[i] = new[] { nx, ny };
                double[] c0 = CenterColor(pts[i], nx, ny);
                dl[i] = Search(pts[i], nx, ny, c0);
                dr[i] = Search(pts[i], -nx, -ny, c0);
            }
        }

        double[] CenterColor(XYZ p, double nx, double ny)
        {
            if (_img == null || _o.ColorDistance <= 0) return null;
            var rs = new List<double>(); var gs = new List<double>(); var bs = new List<double>();
            for (double d = -1; d <= 1.001; d += 0.25)
                if (_img.TryGet(p.X + nx * d, p.Y + ny * d, out double r, out double g, out double b)) { rs.Add(r); gs.Add(g); bs.Add(b); }
            if (rs.Count < 3) return null;
            return new[] { Median(rs), Median(gs), Median(bs) };
        }

        static double Median(List<double> v) { v.Sort(); return v[v.Count / 2]; }

        /// <summary>Distancia al borde desde el eje en la dirección (nx, ny); NaN si no se encuentra.</summary>
        double Search(XYZ p, double nx, double ny, double[] c0)
        {
            const double ds = 0.25;
            double half = _o.MaxWidth / 2;
            if (!_s.TryGetZ(p.X, p.Y, out double z0)) return double.NaN;
            // Inclinación transversal de la plataforma (bombeo / peralte) en el primer metro
            double s0 = 0;
            if (_s.TryGetZ(p.X + nx * 1.0, p.Y + ny * 1.0, out double z1)) s0 = z1 - z0;
            if (Math.Abs(s0) > _o.EdgeSlope / 100) s0 = 0;
            // Al detectar el talud, el borde es el último punto que sigue en el plano de la plataforma
            double tol = Math.Max(0.05, _o.EdgeHeight / 4);
            double Refine(double d)
            {
                for (double t = d; t >= Math.Max(0.5, d - 1.0) - 1e-9; t -= ds)
                    if (_s.TryGetZ(p.X + nx * t, p.Y + ny * t, out double zt) && Math.Abs(zt - (z0 + s0 * t)) <= tol) return t;
                return d - ds;
            }
            int colorRun = 0; double colorStart = double.NaN;
            for (double d = ds; d <= half + 1e-9; d += ds)
            {
                double x = p.X + nx * d, y = p.Y + ny * d;
                if (!_s.TryGetZ(x, y, out double z)) return d > 0.5 ? d : double.NaN;
                if (d >= 0.75)
                {
                    // Cambio de pendiente (talud, cuneta) sobre una base de 0,5 m
                    if (_s.TryGetZ(p.X + nx * (d - 0.5), p.Y + ny * (d - 0.5), out double zb) &&
                        Math.Abs(z - zb) / 0.5 * 100 > _o.EdgeSlope) return Refine(d);
                    // Escalón respecto al plano de la plataforma
                    if (Math.Abs(z - (z0 + s0 * d)) > _o.EdgeHeight) return Refine(d);
                }
                if (c0 != null && d >= 1.0 && _img.TryGet(x, y, out double r, out double g, out double b))
                {
                    double dc = Math.Sqrt((r - c0[0]) * (r - c0[0]) + (g - c0[1]) * (g - c0[1]) + (b - c0[2]) * (b - c0[2]));
                    // El cambio de color debe mantenerse 1 m (las rodadas y manchas del firme no son borde)
                    if (dc > _o.ColorDistance) { if (colorRun++ == 0) colorStart = d; if (colorRun >= 4) return colorStart; }
                    else colorRun = 0;
                }
            }
            return double.NaN;
        }

        /// <summary>Mediana móvil + rellenado de huecos por interpolación (o valor por defecto).</summary>
        static double[] SmoothSeries(double[] v, int half, double fallback)
        {
            int n = v.Length;
            var med = new double[n];
            var buf = new List<double>();
            for (int i = 0; i < n; i++)
            {
                buf.Clear();
                for (int k = Math.Max(0, i - half); k <= Math.Min(n - 1, i + half); k++) if (!double.IsNaN(v[k])) buf.Add(v[k]);
                med[i] = buf.Count == 0 ? double.NaN : Median(buf);
            }
            // Interpolar huecos
            int last = -1;
            for (int i = 0; i < n; i++)
            {
                if (double.IsNaN(med[i])) continue;
                if (last < 0) for (int k = 0; k < i; k++) med[k] = med[i];
                else for (int k = last + 1; k < i; k++) med[k] = med[last] + (med[i] - med[last]) * (k - last) / (i - last);
                last = i;
            }
            if (last < 0) for (int k = 0; k < n; k++) med[k] = fallback;
            else for (int k = last + 1; k < n; k++) med[k] = med[last];
            return med;
        }

        // ------------------------------------------------------------------ Detección automática

        /// <summary>
        /// Ejes de pistas en una zona: franjas casi planas (≤ pendiente máxima, poco rugosas) en terreno más inclinado.
        /// </summary>
        public List<List<XYZ>> DetectAxes(IList<XYZ> zone)
        {
            var bb = Bounds2.Empty;
            if (zone != null && zone.Count >= 3) foreach (var p in zone) bb.Add(p.X, p.Y);
            else bb = _s.Bounds;
            var sb = _s.Bounds;
            bb.MinX = Math.Max(bb.MinX, sb.MinX); bb.MinY = Math.Max(bb.MinY, sb.MinY);
            bb.MaxX = Math.Min(bb.MaxX, sb.MaxX); bb.MaxY = Math.Min(bb.MaxY, sb.MaxY);
            if (bb.MinX >= bb.MaxX || bb.MinY >= bb.MaxY) return new List<List<XYZ>>();
            double res = _o.Resolution;
            while ((bb.Width / res) * (bb.Height / res) > 8e6) res *= 1.25;
            var g = new Grid(bb, res);
            var z = g.Sample(_s, zone);
            int rr = Math.Max(1, (int)Math.Round(_o.MinWidth / 2 / res));
            int rc = Math.Max(rr + 1, (int)Math.Round(Math.Max(3 * _o.MinWidth, 10) / res));
            RasterOps.SlopeAndRoughness(g, z, rr, out var slopeR, out var roughR);
            RasterOps.SlopeAndRoughness(g, z, rc, out var slopeC, out _);
            var mask = new bool[g.Count];
            for (int k = 0; k < mask.Length; k++)
                mask[k] = slopeR[k] <= _o.MaxSlope && roughR[k] <= 0.25f && slopeC[k] - slopeR[k] >= _o.Contrast;
            mask = RasterOps.Morph(g, RasterOps.Morph(g, mask, 1, false), 1, true); // cierre
            mask = RasterOps.RemoveSmall(g, mask, (int)(150 / (res * res)));
            var sk = RasterOps.Thin(g, mask);
            return RasterOps.Trace(g, sk, 8)
                .Where(l => RasterOps.Length(l) >= _o.MinLength)
                .Select(l => RasterOps.SmoothLine(RasterOps.Resample(RasterOps.Simplify(l, res), _o.Step), 2))
                .ToList();
        }

        /// <summary>Detección completa: ejes y bordes de las pistas de la zona.</summary>
        public List<TrackEdges> Detect(IList<XYZ> zone)
        {
            return DetectAxes(zone).Select(a => Edges(a, true)).Where(e => e.Axis.Count >= 2).ToList();
        }
    }
}
