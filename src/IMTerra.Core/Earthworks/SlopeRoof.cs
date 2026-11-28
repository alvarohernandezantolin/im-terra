using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Semiplano <c>a·x + b·y + c ≥ 0</c>.</summary>
    struct HalfPlane
    {
        public double A, B, C;
        public HalfPlane(double a, double b, double c) { A = a; B = b; C = c; }
        public double F(double x, double y) { return A * x + B * y + C; }
        public HalfPlane Neg() { return new HalfPlane(-A, -B, -C); }
    }

    /// <summary>Faceta plana y convexa de un techo de taludes: polígono 3D cuya cota sigue el plano <c>Z0 + A·(x−X0) + B·(y−Y0)</c>.</summary>
    public sealed class RoofFacet
    {
        /// <summary>Lado de la poligonal (en el orden de <see cref="EarthPolygon"/>) al que pertenece.</summary>
        public int Edge;
        /// <summary>Vértices (sentido antihorario) con la cota del plano.</summary>
        public double[] X, Y, Z;
        public double X0, Y0, Z0, A, B;
        public double ZAt(double x, double y) { return Z0 + A * (x - X0) + B * (y - Y0); }

        /// <summary>Verdadero si (x, y) cae en la faceta (con la tolerancia dada).</summary>
        public bool Contains(double x, double y, double tol)
        {
            int n = X.Length;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                double cr = (X[j] - X[i]) * (y - Y[i]) - (Y[j] - Y[i]) * (x - X[i]);
                double l = Math.Sqrt((X[j] - X[i]) * (X[j] - X[i]) + (Y[j] - Y[i]) * (Y[j] - Y[i]));
                if (l > 0 && cr / l < -tol) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Techo de taludes de una explanada (spec 043, RF-1): superficie formada por una faceta plana por lado que sube (desmonte) o baja
    /// (terraplén) hacia fuera con la pendiente 1/talud, con inglete en las esquinas [APP §59: techo de cuatro aguas; 79 de 79 contactos
    /// de el programa de referencia a ±0,06 m]. La faceta de cada lado se recorta por las bisectrices de sus esquinas (en una esquina convexa gana el plano
    /// más alto del desmonte o más bajo del terraplén; en una cóncava, el contrario) y, donde se solapan las de lados no contiguos, gana
    /// la que llega antes (propagación del frente). En poligonales convexas coincide con «la mayor distancia a las rectas de los lados»;
    /// las cóncavas no se contrastaron con el programa de referencia.
    /// </summary>
    public sealed class SlopeRoof
    {
        public readonly EarthPolygon Poly;
        /// <summary>Verdadero para el techo de desmonte (sube hacia fuera); falso para el de terraplén (baja).</summary>
        public readonly bool Cut;
        public readonly List<RoofFacet> Facets = new List<RoofFacet>();
        public readonly Bounds2 Box;

        SlopeRoof(EarthPolygon poly, bool cut, Bounds2 box) { Poly = poly; Cut = cut; Box = box; }

        double Sign { get { return Cut ? 1 : -1; } }

        /// <summary>Datos del plano del lado <paramref name="i"/>: <c>z = z0 + a·(x−x0) + b·(y−y0)</c>.</summary>
        static void EdgePlane(EarthPolygon p, bool cut, int i, out double x0, out double y0, out double z0, out double a, out double b)
        {
            int j = (i + 1) % p.N;
            double sgn = cut ? 1 : -1;
            double s = cut ? p.CutSlope[i] : p.FillSlope[i];
            double gt = (p.Z[j] - p.Z[i]) / p.Len[i];      // pendiente a lo largo del lado
            x0 = p.X[i]; y0 = p.Y[i]; z0 = p.Z[i];
            a = gt * p.Tx[i] + sgn * p.Nx[i] / s;
            b = gt * p.Ty[i] + sgn * p.Ny[i] / s;
        }

        /// <summary>Construye el techo de desmonte o de terraplén de la poligonal, limitado a la caja <paramref name="area"/> (ampliada).</summary>
        public static SlopeRoof Build(EarthPolygon poly, bool cut, Bounds2 area)
        {
            if (poly == null) throw new ArgumentNullException("poly");
            var all = area; all.Add(poly.Bounds.MinX, poly.Bounds.MinY); all.Add(poly.Bounds.MaxX, poly.Bounds.MaxY);
            double m = Math.Max(1, 0.01 * Math.Max(all.Width, all.Height));
            var box = new Bounds2 { MinX = all.MinX - m, MinY = all.MinY - m, MaxX = all.MaxX + m, MaxY = all.MaxY + m };
            var roof = new SlopeRoof(poly, cut, box);
            roof.BuildFacets();
            return roof;
        }

        // planos de los lados
        double[] _x0, _y0, _z0, _pa, _pb;

        /// <summary>Semiplano <c>sgn·σ·(z_b − z_a) ≥ 0</c> con σ = +1 (desmonte) o −1 (terraplén).</summary>
        HalfPlane PlaneOrder(int b, int a, double sgn)
        {
            double k = sgn * Sign;
            double ca = _z0[a] - _pa[a] * _x0[a] - _pb[a] * _y0[a];
            double cb = _z0[b] - _pa[b] * _x0[b] - _pb[b] * _y0[b];
            return new HalfPlane(k * (_pa[b] - _pa[a]), k * (_pb[b] - _pb[a]), k * (cb - ca));
        }

        /// <summary>Semiplano de la cuña del lado <paramref name="e"/> en su vértice inicial (<paramref name="atStart"/>) o final.</summary>
        HalfPlane WedgeSide(int e, bool atStart)
        {
            var p = Poly; int n = p.N;
            int other = atStart ? (e + n - 1) % n : (e + 1) % n;   // lado contiguo
            int v = atStart ? e : (e + 1) % n;                     // vértice compartido
            // ¿colineales?
            int a = atStart ? other : e, b = atStart ? e : other;   // a llega al vértice, b sale
            double cross = p.Tx[a] * p.Ty[b] - p.Ty[a] * p.Tx[b];
            if (Math.Abs(cross) < 1e-9)
            {
                // frontera perpendicular por el vértice
                double sg = atStart ? 1 : -1;
                return new HalfPlane(sg * p.Tx[e], sg * p.Ty[e], -sg * (p.Tx[e] * p.X[v] + p.Ty[e] * p.Y[v]));
            }
            double s = p.ConvexVertex[v] ? 1 : -1;
            return PlaneOrder(e, other, s);
        }

        static List<double[]> Clip(List<double[]> poly, HalfPlane h)
        {
            var res = new List<double[]>();
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                var c = poly[i]; var nx = poly[(i + 1) % n];
                double fc = h.F(c[0], c[1]), fn = h.F(nx[0], nx[1]);
                if (fc >= 0) res.Add(c);
                if ((fc > 0 && fn < 0) || (fc < 0 && fn > 0))
                {
                    double t = fc / (fc - fn);
                    res.Add(new[] { c[0] + t * (nx[0] - c[0]), c[1] + t * (nx[1] - c[1]) });
                }
            }
            return Tidy(res);
        }

        static List<double[]> Tidy(List<double[]> pts)
        {
            var r = new List<double[]>();
            foreach (var p in pts)
                if (r.Count == 0 || Math.Abs(r[r.Count - 1][0] - p[0]) > 1e-9 || Math.Abs(r[r.Count - 1][1] - p[1]) > 1e-9) r.Add(p);
            while (r.Count > 1 && Math.Abs(r[0][0] - r[r.Count - 1][0]) <= 1e-9 && Math.Abs(r[0][1] - r[r.Count - 1][1]) <= 1e-9) r.RemoveAt(r.Count - 1);
            if (r.Count < 3 || Area(r) < 1e-9) return null;
            return r;
        }

        static double Area(List<double[]> p)
        {
            double a = 0;
            for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; a += q[0] * r[1] - r[0] * q[1]; }
            return a / 2;
        }

        static bool BoxesOverlap(List<double[]> a, List<double[]> b)
        {
            double aminx = double.MaxValue, aminy = double.MaxValue, amaxx = double.MinValue, amaxy = double.MinValue;
            foreach (var p in a) { aminx = Math.Min(aminx, p[0]); amaxx = Math.Max(amaxx, p[0]); aminy = Math.Min(aminy, p[1]); amaxy = Math.Max(amaxy, p[1]); }
            foreach (var p in b) if (p[0] >= aminx && p[0] <= amaxx && p[1] >= aminy && p[1] <= amaxy) return true;
            double bminx = double.MaxValue, bminy = double.MaxValue, bmaxx = double.MinValue, bmaxy = double.MinValue;
            foreach (var p in b) { bminx = Math.Min(bminx, p[0]); bmaxx = Math.Max(bmaxx, p[0]); bminy = Math.Min(bminy, p[1]); bmaxy = Math.Max(bmaxy, p[1]); }
            return !(bmaxx < aminx || bminx > amaxx || bmaxy < aminy || bminy > amaxy);
        }

        void BuildFacets()
        {
            var p = Poly; int n = p.N;
            _x0 = new double[n]; _y0 = new double[n]; _z0 = new double[n]; _pa = new double[n]; _pb = new double[n];
            for (int i = 0; i < n; i++) EdgePlane(p, Cut, i, out _x0[i], out _y0[i], out _z0[i], out _pa[i], out _pb[i]);

            var wedgeHp = new List<HalfPlane>[n];
            var wedgePoly = new List<double[]>[n];
            for (int i = 0; i < n; i++)
            {
                var hps = new List<HalfPlane>();
                hps.Add(new HalfPlane(p.Nx[i], p.Ny[i], -(p.Nx[i] * p.X[i] + p.Ny[i] * p.Y[i])));   // exterior del lado
                hps.Add(WedgeSide(i, true));
                hps.Add(WedgeSide(i, false));
                wedgeHp[i] = hps;
                var cur = new List<double[]> { new[] { Box.MinX, Box.MinY }, new[] { Box.MaxX, Box.MinY }, new[] { Box.MaxX, Box.MaxY }, new[] { Box.MinX, Box.MaxY } };
                foreach (var h in hps) { if (cur == null) break; cur = Clip(cur, h); }
                wedgePoly[i] = cur;
            }

            for (int i = 0; i < n; i++)
            {
                if (wedgePoly[i] == null) continue;
                var pieces = new List<List<double[]>> { wedgePoly[i] };
                for (int j = 0; j < n && pieces.Count > 0; j++)
                {
                    if (j == i || wedgePoly[j] == null) continue;
                    // región donde gana j: cuña de j ∩ {σ·z_j < σ·z_i}
                    HalfPlane order = PlaneOrder(i, j, 1);                     // σ(z_i − z_j) ≥ 0
                    if (Math.Abs(order.A) < 1e-12 && Math.Abs(order.B) < 1e-12 && Math.Abs(order.C) < 1e-9)
                    {
                        if (j > i) continue;                                  // planos idénticos: gana el de menor índice
                        order = new HalfPlane(0, 0, 1);
                    }
                    var next = new List<List<double[]>>();
                    foreach (var piece in pieces)
                    {
                        if (!BoxesOverlap(piece, wedgePoly[j])) { next.Add(piece); continue; }
                        var hps = new List<HalfPlane>(wedgeHp[j]); hps.Add(order);
                        // ¿la región donde gana j toca esta pieza? Si no, la pieza queda entera (sin trocearla)
                        var inter = piece;
                        foreach (var h in hps) { inter = Clip(inter, h); if (inter == null) break; }
                        if (inter == null) { next.Add(piece); continue; }
                        var cur = piece;
                        foreach (var h in hps)
                        {
                            var outside = Clip(cur, h.Neg());
                            if (outside != null) next.Add(outside);
                            cur = Clip(cur, h);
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

        /// <summary>Cota del techo en (x, y); falso si el punto no cae en ninguna faceta (dentro de la poligonal o fuera de la caja).</summary>
        public bool TryGetZ(double x, double y, out double z)
        {
            foreach (var f in Facets)
                if (f.Contains(x, y, 1e-9)) { z = f.ZAt(x, y); return true; }
            z = double.NaN;
            return false;
        }
    }
}
