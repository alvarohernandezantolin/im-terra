using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Techo de taludes de una polilínea <b>abierta</b> (spec 052, RF-1): un plano por tramo, que sube (ascendente, desmonte) o baja
    /// (descendente, terraplén) hacia el lado elegido con la pendiente 1/talud, y un «tapón» perpendicular a la polilínea en cada extremo
    /// [APP §68: el contacto termina en la prolongación del extremo, sobre el eje; el talud de cada tramo gobierna su franja].
    /// Se construye con el mismo método que <see cref="SlopeRoof"/>: una cuña por borde (los tramos y los dos tapones), cuyas facetas se
    /// recortan por el orden de los planos en cada esquina (en una esquina convexa vista desde el lado elegido gana el plano más alto del
    /// ascendente o más bajo del descendente; en una entrante, el contrario) y, donde se solapan cuñas no contiguas, gana la que llega antes.
    /// </summary>
    public sealed class OpenSlopeRoof
    {
        /// <summary>Vértices de la polilínea con la cota de cada uno.</summary>
        public readonly XYZ[] Pts;
        /// <summary>Verdadero para el techo ascendente (sube hacia el lado elegido); falso para el descendente.</summary>
        public readonly bool Cut;
        /// <summary>Lado elegido: verdadero la izquierda del sentido de la polilínea, falso la derecha.</summary>
        public readonly bool Left;
        /// <summary>Talud (relación horizontal/vertical) de cada tramo.</summary>
        public readonly double[] Slopes;
        /// <summary>Facetas del techo; <see cref="RoofFacet.Edge"/> es 0 para el tapón inicial, 1..N para los tramos (1 = el primero) y N + 1 para el final.</summary>
        public readonly List<RoofFacet> Facets = new List<RoofFacet>();
        public readonly Bounds2 Box;

        readonly int _n;                 // tramos
        readonly double[] _tx, _ty, _len;
        double Sigma { get { return Cut ? 1 : -1; } }

        OpenSlopeRoof(XYZ[] pts, bool cut, bool left, double[] slopes, Bounds2 box)
        {
            Pts = pts; Cut = cut; Left = left; Slopes = slopes; Box = box;
            _n = pts.Length - 1;
            _tx = new double[_n]; _ty = new double[_n]; _len = new double[_n];
            for (int i = 0; i < _n; i++)
            {
                double dx = pts[i + 1].X - pts[i].X, dy = pts[i + 1].Y - pts[i].Y, l = Math.Sqrt(dx * dx + dy * dy);
                _len[i] = l; _tx[i] = dx / l; _ty[i] = dy / l;
            }
        }

        /// <summary>
        /// Construye el techo ascendente (<paramref name="rising"/>) o descendente de la polilínea abierta hacia su izquierda o su derecha,
        /// limitado a la caja <paramref name="area"/> (ampliada). <paramref name="slopes"/> da el talud de cada tramo.
        /// </summary>
        public static OpenSlopeRoof Build(IList<XYZ> pts, bool left, bool rising, double[] slopes, Bounds2 area)
        {
            return Build(pts, left, rising, slopes, area, null);
        }

        /// <summary>Como el otro <c>Build</c>, con el redondeo de esquinas (RF-5): <paramref name="round"/> dice, por vértice de la polilínea (ya sin repetidos), si se sustituye la esquina por un cono.</summary>
        public static OpenSlopeRoof Build(IList<XYZ> pts, bool left, bool rising, double[] slopes, Bounds2 area, bool[] round)
        {
            if (pts == null || pts.Count < 2) throw new SurfaceException("La polilínea necesita al menos 2 vértices.");
            var list = new List<XYZ>();
            foreach (var p in pts)
                if (list.Count == 0 || Math.Abs(list[list.Count - 1].X - p.X) > 1e-9 || Math.Abs(list[list.Count - 1].Y - p.Y) > 1e-9) list.Add(p);
            if (list.Count < 2) throw new SurfaceException("La polilínea tiene todos los vértices repetidos.");
            int n = list.Count - 1;
            var sl = new double[n];
            for (int i = 0; i < n; i++)
            {
                double s = slopes != null && i < slopes.Length ? slopes[i] : (slopes != null && slopes.Length > 0 ? slopes[slopes.Length - 1] : 1);
                sl[i] = Math.Max(EarthPolygon.MinSlope, s);
            }
            var all = area;
            foreach (var p in list) all.Add(p.X, p.Y);
            double m = Math.Max(1, 0.01 * Math.Max(all.Width, all.Height));
            var box = new Bounds2 { MinX = all.MinX - m, MinY = all.MinY - m, MaxX = all.MaxX + m, MaxY = all.MaxY + m };
            var roof = new OpenSlopeRoof(list.ToArray(), rising, left, sl, box);
            roof.BuildFacets();
            if (round != null) roof.RoundCorners(round);
            return roof;
        }

        // bordes: 0 = tapón inicial, 1..n = tramos, n + 1 = tapón final
        double[] _x0, _y0, _z0, _pa, _pb;

        double NormalX(int seg) { return Left ? -_ty[seg] : _ty[seg]; }
        double NormalY(int seg) { return Left ? _tx[seg] : -_tx[seg]; }

        /// <summary>Semiplano «el borde <paramref name="e"/> gana al <paramref name="o"/>» según la esquina sea convexa o entrante.</summary>
        HalfPlane Order(int e, int o, bool convex)
        {
            double k = Sigma * (convex ? 1 : -1);
            double ce = _z0[e] - _pa[e] * _x0[e] - _pb[e] * _y0[e];
            double co = _z0[o] - _pa[o] * _x0[o] - _pb[o] * _y0[o];
            return new HalfPlane(k * (_pa[e] - _pa[o]), k * (_pb[e] - _pb[o]), k * (ce - co));
        }

        /// <summary>Semiplano de la cuña del borde <paramref name="e"/> en su esquina inicial o final con el borde contiguo.</summary>
        HalfPlane Wedge(int e, bool atStart)
        {
            int o = atStart ? e - 1 : e + 1;
            int v = atStart ? e - 1 : e;                 // vértice de la polilínea (0..n) donde se tocan
            bool capHere = e == 0 || e == _n + 1 || o == 0 || o == _n + 1;
            if (capHere) return Order(e, o, true);       // el tapón forma 90° con el tramo: convexo
            int a = atStart ? o - 1 : e - 1, b = atStart ? e - 1 : o - 1;   // índices de tramo: a llega al vértice, b sale
            double cross = _tx[a] * _ty[b] - _ty[a] * _tx[b];
            if (Math.Abs(cross) < 1e-9)
            {
                // tramos alineados: frontera perpendicular por el vértice
                double sg = atStart ? 1 : -1;
                int t = e - 1;
                return new HalfPlane(sg * _tx[t], sg * _ty[t], -sg * (_tx[t] * Pts[v].X + _ty[t] * Pts[v].Y));
            }
            // convexo visto desde el lado elegido: el giro se aleja de él
            bool convex = Left ? cross < 0 : cross > 0;
            return Order(e, o, convex);
        }

        void BuildFacets()
        {
            int n = _n, m = n + 2;
            _x0 = new double[m]; _y0 = new double[m]; _z0 = new double[m]; _pa = new double[m]; _pb = new double[m];
            var ext = new List<HalfPlane>[m];
            double sg = Sigma;
            for (int e = 0; e < m; e++)
            {
                ext[e] = new List<HalfPlane>();
                if (e >= 1 && e <= n)
                {
                    int i = e - 1;
                    double nx = NormalX(i), ny = NormalY(i);
                    double gt = (Pts[i + 1].Z - Pts[i].Z) / _len[i];
                    _x0[e] = Pts[i].X; _y0[e] = Pts[i].Y; _z0[e] = Pts[i].Z;
                    _pa[e] = gt * _tx[i] + sg * nx / Slopes[i];
                    _pb[e] = gt * _ty[i] + sg * ny / Slopes[i];
                    ext[e].Add(new HalfPlane(nx, ny, -(nx * Pts[i].X + ny * Pts[i].Y)));
                }
                else
                {
                    bool start = e == 0;
                    int seg = start ? 0 : n - 1;
                    var v = start ? Pts[0] : Pts[n];
                    double dx = start ? -_tx[seg] : _tx[seg], dy = start ? -_ty[seg] : _ty[seg];
                    _x0[e] = v.X; _y0[e] = v.Y; _z0[e] = v.Z;
                    _pa[e] = sg * dx / Slopes[seg];
                    _pb[e] = sg * dy / Slopes[seg];
                    ext[e].Add(new HalfPlane(dx, dy, -(dx * v.X + dy * v.Y)));                       // más allá del extremo
                    double nx = NormalX(seg), ny = NormalY(seg);
                    ext[e].Add(new HalfPlane(nx, ny, -(nx * v.X + ny * v.Y)));                       // solo el lado elegido
                }
            }

            var wedgeHp = new List<HalfPlane>[m];
            var wedgePoly = new List<double[]>[m];
            for (int e = 0; e < m; e++)
            {
                var hps = new List<HalfPlane>(ext[e]);
                if (e > 0) hps.Add(Wedge(e, true));
                if (e < m - 1) hps.Add(Wedge(e, false));
                wedgeHp[e] = hps;
                var cur = new List<double[]> { new[] { Box.MinX, Box.MinY }, new[] { Box.MaxX, Box.MinY }, new[] { Box.MaxX, Box.MaxY }, new[] { Box.MinX, Box.MaxY } };
                foreach (var h in hps) { if (cur == null) break; cur = ConvexClip.Clip(cur, h); }
                wedgePoly[e] = cur;
            }

            for (int i = 0; i < m; i++)
            {
                if (wedgePoly[i] == null) continue;
                var pieces = new List<List<double[]>> { wedgePoly[i] };
                for (int j = 0; j < m && pieces.Count > 0; j++)
                {
                    if (j == i || wedgePoly[j] == null) continue;
                    if (j == i - 1 || j == i + 1) continue;               // las cuñas contiguas ya están separadas por su semiplano de esquina
                    HalfPlane order = Order(i, j, true);                   // σ(z_i − z_j) ≥ 0
                    if (Math.Abs(order.A) < 1e-12 && Math.Abs(order.B) < 1e-12 && Math.Abs(order.C) < 1e-9)
                    {
                        if (j > i) continue;
                        order = new HalfPlane(0, 0, 1);
                    }
                    var next = new List<List<double[]>>();
                    foreach (var piece in pieces)
                    {
                        var hps = new List<HalfPlane>(wedgeHp[j]); hps.Add(order);
                        var inter = piece;
                        foreach (var h in hps) { inter = ConvexClip.Clip(inter, h); if (inter == null) break; }
                        if (inter == null) { next.Add(piece); continue; }
                        var cur = piece;
                        foreach (var h in hps)
                        {
                            var outside = ConvexClip.Clip(cur, h.Neg());
                            if (outside != null) next.Add(outside);
                            cur = ConvexClip.Clip(cur, h);
                            if (cur == null) break;
                        }
                    }
                    pieces = next;
                }
                foreach (var piece in pieces)
                {
                    var f = new RoofFacet { Edge = i, X0 = _x0[i], Y0 = _y0[i], Z0 = _z0[i], A = _pa[i], B = _pb[i] };
                    f.X = new double[piece.Count]; f.Y = new double[piece.Count]; f.Z = new double[piece.Count];
                    for (int k = 0; k < piece.Count; k++) { f.X[k] = piece[k][0]; f.Y[k] = piece[k][1]; f.Z[k] = f.ZAt(f.X[k], f.Y[k]); }
                    Facets.Add(f);
                }
            }
        }

        // normal del borde e (0 = tapón inicial, 1..n = tramos, n + 1 = tapón final)
        void EdgeNormal(int e, out double nx, out double ny)
        {
            if (e == 0) { nx = -_tx[0]; ny = -_ty[0]; }
            else if (e == _n + 1) { nx = _tx[_n - 1]; ny = _ty[_n - 1]; }
            else { nx = NormalX(e - 1); ny = NormalY(e - 1); }
        }

        void RoundCorners(bool[] round)
        {
            for (int v = 0; v <= _n; v++)
            {
                if (v >= round.Length || !round[v]) continue;
                int a = v, b = v + 1;
                if (a >= 1 && b <= _n)
                {
                    double cross = _tx[a - 1] * _ty[b - 1] - _ty[a - 1] * _tx[b - 1];
                    if (Math.Abs(cross) < 1e-9) continue;
                    bool convex = Left ? cross < 0 : cross > 0;          // las esquinas entrantes no se redondean
                    if (!convex) continue;
                }
                double nax, nay, nbx, nby;
                EdgeNormal(a, out nax, out nay); EdgeNormal(b, out nbx, out nby);
                double slope = Slopes[Math.Max(0, Math.Min(_n - 1, a - 1))];
                SlopeCorners.Apply(Facets, a, b, Pts[v].X, Pts[v].Y, Pts[v].Z, nax, nay, nbx, nby, slope, Cut, Box);
            }
        }

        /// <summary>La faceta que contiene el punto (null si no cae en ninguna).</summary>
        public RoofFacet FacetAt(double x, double y)
        {
            foreach (var f in Facets) if (f.Contains(x, y, 1e-9)) return f;
            return null;
        }

        /// <summary>Cota del techo en (x, y); falso si el punto no cae en ninguna faceta (del otro lado, o fuera de la caja).</summary>
        public bool TryGetZ(double x, double y, out double z) { return TryGetZ(x, y, 1e-9, out z); }

        /// <summary>Como <see cref="TryGetZ(double, double, out double)"/> con una tolerancia (m) en los bordes de las facetas.</summary>
        public bool TryGetZ(double x, double y, double tol, out double z)
        {
            foreach (var f in Facets)
                if (f.Contains(x, y, tol)) { z = f.ZAt(x, y); return true; }
            z = double.NaN;
            return false;
        }
    }
}
