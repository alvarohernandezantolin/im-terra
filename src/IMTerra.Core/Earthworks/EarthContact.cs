using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Qué movimiento se hace: desmonte y terraplén, solo desmonte (*Pie de Desmonte*, *Cabeza de Desmonte*) o solo terraplén (*Pie de Terraplén*, *Cabeza de Terraplén*).</summary>
    public enum EarthMode { Both, CutOnly, FillOnly }

    /// <summary>
    /// Contacto de los taludes de una explanada con el terreno (spec 043, RF-2): la intersección del techo de taludes
    /// (<see cref="SlopeRoof"/>) con cada triángulo del TIN [APP §59: segmentos rectos sobre aristas del TIN, a la cota del terreno].
    /// </summary>
    public sealed class EarthContact
    {
        /// <summary>La poligonal de la explanada y los techos de desmonte y de terraplén (null el que no se usa).</summary>
        public EarthPolygon Poly;
        public SlopeRoof CutRoof, FillRoof;
        /// <summary>Anillos de contacto cerrados (sentido antihorario, sin repetir el primer punto); la cota es la del terreno.</summary>
        public readonly List<List<XYZ>> Rings = new List<List<XYZ>>();
        /// <summary>Tramos de contacto que no cierran (salen de la superficie).</summary>
        public readonly List<List<XYZ>> OpenLines = new List<List<XYZ>>();
        /// <summary>Puntos del contacto donde cambia la faceta del talud (no están sobre una arista del TIN): capa SUP-INFLEXION.</summary>
        public readonly List<XYZ> Inflexion = new List<XYZ>();
        /// <summary>La poligonal de la explanada con los cruces de sus lados con aristas del TIN y los puntos donde el contacto la toca.</summary>
        public readonly List<XYZ> Explanada = new List<XYZ>();
        /// <summary>Todos los anillos de la explanada (la primera es <see cref="Explanada"/>); más de uno si la explanada se divide en varias partes.</summary>
        public readonly List<List<XYZ>> ExplanadaRings = new List<List<XYZ>>();
        /// <summary>Líneas de inglete entre facetas que cruzan el talud: del vértice de la poligonal al punto de inflexión. Se fuerzan como aristas al triangular.</summary>
        public readonly List<XYZ[]> Hips = new List<XYZ[]>();
        /// <summary>Segmentos de contacto obtenidos con el techo de desmonte y con el de terraplén.</summary>
        public int CutSegments, FillSegments;
        public readonly List<string> Warnings = new List<string>();
        /// <summary>Movimiento calculado (desmonte y terraplén, solo desmonte o solo terraplén).</summary>
        public EarthMode Mode = EarthMode.Both;

        internal class Seg { public double X1, Y1, Z1, X2, Y2, Z2; }

        /// <summary>
        /// Contacto «por cota de explanada»: la poligonal es la explanada y los taludes salen hacia fuera.
        /// <paramref name="useCut"/> y <paramref name="useFill"/> limitan el movimiento a los tramos de desmonte o de terraplén.
        /// Lanza <see cref="SurfaceException"/> si los taludes no cortan el terreno.
        /// </summary>
        public static EarthContact ByExplanada(Tin tin, EarthPolygon poly, EarthMode mode)
        {
            return ByExplanada(tin, poly, mode != EarthMode.FillOnly, mode != EarthMode.CutOnly);
        }

        public static EarthContact ByExplanada(Tin tin, EarthPolygon poly, bool useCut, bool useFill)
        {
            if (tin == null || tin.TriangleCount == 0) throw new SurfaceException("No hay superficie.");
            if (poly == null) throw new SurfaceException("No hay polilínea.");
            if (!useCut && !useFill) throw new SurfaceException("Hay que elegir desmonte, terraplén o ambos.");
            var res = new EarthContact { Poly = poly, Mode = useCut && useFill ? EarthMode.Both : (useCut ? EarthMode.CutOnly : EarthMode.FillOnly) };
            var area = tin.Bounds;
            if (useCut) res.CutRoof = SlopeRoof.Build(poly, true, area);
            if (useFill) res.FillRoof = SlopeRoof.Build(poly, false, area);

            var segs = new List<Seg>();
            if (res.CutRoof != null) res.CutSegments = res.Collect(tin, res.CutRoof, segs);
            if (res.FillRoof != null) res.FillSegments = res.Collect(tin, res.FillRoof, segs);
            if (segs.Count == 0) throw new SurfaceException("La explanada debe intersectar con la cota: los taludes no llegan a cortar el terreno.");
            res.Chain(segs, tin);
            res.BuildExplanada(tin);
            res.ExplanadaRings.Add(res.Explanada);
            var roofs = new List<SlopeRoof>();
            if (res.CutRoof != null) roofs.Add(res.CutRoof);
            if (res.FillRoof != null) roofs.Add(res.FillRoof);
            var corners = new List<XYZ>();
            for (int i = 0; i < poly.N; i++) corners.Add(new XYZ(poly.X[i], poly.Y[i], poly.Z[i]));
            res.ComputeHips(roofs, corners, res.Inflexion);
            return res;
        }

        /// <summary>
        /// Contacto «por cota de terreno»: la poligonal (solo X, Y) es el contacto con el terreno y los taludes bajan o suben hacia dentro
        /// hasta la cota de la explanada [APP §59; REF cap. 4]. Los lados toman la cota del terreno (se añaden los cruces con las aristas del
        /// TIN). El terreno bajo el contacto debe quedar entero por encima (desmonte) o por debajo (terraplén) de la cota.
        /// </summary>
        public static EarthContact ByTerreno(Tin tin, IList<XYZ> pts, double cota, SlopePair general, IList<SlopePair> perEdge, EarthMode mode = EarthMode.Both)
        {
            if (tin == null || tin.TriangleCount == 0) throw new SurfaceException("No hay superficie.");
            EarthPolygon.Create(pts, cota, general, perEdge);            // valida la poligonal
            List<XYZ> dense, denseFull; List<SlopePair> denseSlopes;
            DenseContact(tin, pts, general, perEdge, out dense, out denseSlopes, out denseFull);
            var tris = new List<int>();
            bool allCut = true, allFill = true;
            foreach (var p in dense) { if (p.Z < cota - 1e-9) allCut = false; if (p.Z > cota + 1e-9) allFill = false; }
            if (allCut && allFill) throw new SurfaceException("La cota de la explanada coincide con la del terreno bajo el contacto: no hay movimiento de tierras.");
            if (mode == EarthMode.CutOnly && !allCut) throw new SurfaceException("Explanada errónea: para mover solo el desmonte, el terreno bajo todo el contacto debe quedar por encima de la cota.");
            if (mode == EarthMode.FillOnly && !allFill) throw new SurfaceException("Explanada errónea: para mover solo el terraplén, el terreno bajo todo el contacto debe quedar por debajo de la cota.");
            if (!allCut && !allFill) throw new SurfaceException("Explanada errónea: la cota debe quedar por debajo (o por encima) de todo el contacto; no se admite un contacto con partes en desmonte y en terraplén.");
            var poly = EarthPolygon.CreateWithZ(dense, general, denseSlopes, true);
            var res = new EarthContact { Poly = poly, Mode = mode };
            var roof = SlopeRoof.BuildWith(poly, !allCut, allCut ? poly.CutSlope : poly.FillSlope, tin.Bounds);
            if (allCut) res.CutRoof = roof; else res.FillRoof = roof;
            // el contacto es la poligonal (con la cota del terreno) en sentido antihorario
            var ring = new List<XYZ>(denseFull);
            double a2r = 0;
            for (int i = 0; i < ring.Count; i++) { var p = ring[i]; var q = ring[(i + 1) % ring.Count]; a2r += p.X * q.Y - q.X * p.Y; }
            if (a2r < 0) ring.Reverse();
            res.Rings.Add(ring);
            // la explanada es la curva de nivel de la cota sobre las facetas
            var segs = new List<Seg>();
            foreach (var f in roof.Facets)
            {
                int m = f.X.Length;
                var v = new double[m];
                double vmin = double.MaxValue, vmax = double.MinValue;
                for (int i = 0; i < m; i++) { v[i] = f.Z[i] - cota; vmin = Math.Min(vmin, v[i]); vmax = Math.Max(vmax, v[i]); }
                const double eps = 1e-8;
                if (!(vmax > eps && vmin < -eps)) continue;
                var cp = new List<double[]>();
                for (int i = 0; i < m; i++)
                {
                    int j = (i + 1) % m;
                    if (Math.Abs(v[i]) <= eps) cp.Add(new[] { f.X[i], f.Y[i] });
                    else if ((v[i] > eps && v[j] < -eps) || (v[i] < -eps && v[j] > eps))
                    {
                        double s = v[i] / (v[i] - v[j]);
                        cp.Add(new[] { f.X[i] + s * (f.X[j] - f.X[i]), f.Y[i] + s * (f.Y[j] - f.Y[i]) });
                    }
                }
                if (cp.Count < 2) continue;
                int bi = 0, bj = 1; double best = -1;
                for (int i = 0; i < cp.Count; i++)
                    for (int j = i + 1; j < cp.Count; j++)
                    {
                        double dd = (cp[i][0] - cp[j][0]) * (cp[i][0] - cp[j][0]) + (cp[i][1] - cp[j][1]) * (cp[i][1] - cp[j][1]);
                        if (dd > best) { best = dd; bi = i; bj = j; }
                    }
                if (best < 1e-12) continue;
                var p1 = cp[bi]; var p2 = cp[bj];
                if (!poly.Contains((p1[0] + p2[0]) / 2, (p1[1] + p2[1]) / 2)) continue;
                segs.Add(new Seg { X1 = p1[0], Y1 = p1[1], Z1 = cota, X2 = p2[0], Y2 = p2[1], Z2 = cota });
            }
            if (segs.Count == 0) throw new SurfaceException("La explanada debe intersectar con la cota: los taludes no llegan a la cota de la explanada dentro del contacto.");
            List<List<XYZ>> rings, opens;
            ChainLines(segs, out rings, out opens);
            if (rings.Count == 0) throw new SurfaceException("La explanada debe intersectar con la cota: los taludes no cierran dentro del contacto.");
            if (opens.Count > 0) res.Warnings.Add("Hay " + opens.Count + " tramo(s) de la explanada que no cierran.");
            foreach (var r in rings)
            {
                res.Inflexion.AddRange(r);
                res.ExplanadaRings.Add(WithCrossings(tin, r, tris));          // la explanada también lleva los cruces con aristas del TIN
            }
            res.Explanada.AddRange(res.ExplanadaRings[0]);
            if (res.ExplanadaRings.Count > 1) res.Warnings.Add("La explanada se divide en " + res.ExplanadaRings.Count + " partes.");
            var corners = new List<XYZ>();
            for (int i = 0; i < poly.N; i++) corners.Add(new XYZ(poly.X[i], poly.Y[i], poly.Z[i]));
            res.ComputeHips(new List<SlopeRoof> { roof }, corners, res.Inflexion);
            return res;
        }

        /// <summary>
        /// El contorno dibujado con la cota del terreno: un vértice en cada cruce con una arista del TIN. <paramref name="full"/> los tiene todos
        /// y <paramref name="dense"/> solo los que cambian algo (quita los alineados en planta y en cota con el mismo talud).
        /// </summary>
        internal static void DenseContact(Tin tin, IList<XYZ> pts, SlopePair general, IList<SlopePair> perEdge,
            out List<XYZ> dense, out List<SlopePair> denseSlopes, out List<XYZ> full)
        {
            var input = new List<XYZ>(pts);
            if (input.Count > 1 && Math.Abs(input[0].X - input[input.Count - 1].X) < 1e-9 && Math.Abs(input[0].Y - input[input.Count - 1].Y) < 1e-9) input.RemoveAt(input.Count - 1);
            int n = input.Count;
            dense = new List<XYZ>(); denseSlopes = new List<SlopePair>();
            var tris = new List<int>();
            for (int k = 0; k < n; k++)
            {
                var a = input[k]; var b = input[(k + 1) % n];
                SlopePair sp = (perEdge != null && k < perEdge.Count && perEdge[k] != null) ? perEdge[k] : (general ?? SlopePair.Default);
                var ts = TinCrossings(tin, a.X, a.Y, b.X, b.Y, tris);
                ts.Insert(0, 0);
                foreach (double t in ts)
                {
                    double x = a.X + t * (b.X - a.X), y = a.Y + t * (b.Y - a.Y), z;
                    if (!tin.TryGetZ(x, y, out z)) throw new SurfaceException("Atención: hay vértices de la polilínea fuera de la superficie.");
                    dense.Add(new XYZ(x, y, z)); denseSlopes.Add(sp);
                }
            }
            full = new List<XYZ>(dense);
            // se quitan los vértices de cruce que no cambian nada (colineales en planta y en cota, con el mismo talud)
            for (int i = dense.Count - 1; i >= 0 && dense.Count > 3; i--)
            {
                int pi = (i + dense.Count - 1) % dense.Count, ni = (i + 1) % dense.Count;
                XYZ a = dense[pi], b = dense[i], c = dense[ni];
                double cr = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                double span = Math.Sqrt((c.X - a.X) * (c.X - a.X) + (c.Y - a.Y) * (c.Y - a.Y));
                double t = span > 0 ? ((b.X - a.X) * (c.X - a.X) + (b.Y - a.Y) * (c.Y - a.Y)) / (span * span) : 0;
                if (span > 0 && Math.Abs(cr) / span < 1e-9 && t > 0 && t < 1 && Math.Abs(a.Z + t * (c.Z - a.Z) - b.Z) < 1e-9 && ReferenceEquals(denseSlopes[pi], denseSlopes[i]))
                { dense.RemoveAt(i); denseSlopes.RemoveAt(i); }
            }
        }

        /// <summary>El anillo con un vértice más en cada cruce de sus lados con una arista del TIN (cota lineal entre extremos).</summary>
        static List<XYZ> WithCrossings(Tin tin, List<XYZ> ring, List<int> tris)
        {
            var res = new List<XYZ>();
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % ring.Count];
                res.Add(a);
                foreach (double t in TinCrossings(tin, a.X, a.Y, b.X, b.Y, tris))
                    res.Add(new XYZ(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y), a.Z + t * (b.Z - a.Z)));
            }
            return res;
        }

        /// <summary>Parámetros (0..1, en orden) donde el segmento corta aristas del TIN.</summary>
        internal static List<double> TinCrossings(Tin tin, double x1, double y1, double x2, double y2, List<int> tris)
        {
            double dx = x2 - x1, dy = y2 - y1;
            var ts = new List<double>();
            tris.Clear();
            tin.TrianglesInBox(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2), tris);
            foreach (int t in tris)
                for (int k = 0; k < 3; k++)
                {
                    int a = tin.T[3 * t + k], b = tin.T[3 * t + (k + 1) % 3];
                    double ex = tin.X[b] - tin.X[a], ey = tin.Y[b] - tin.Y[a];
                    double den = dx * ey - dy * ex;
                    if (Math.Abs(den) < 1e-7 * Math.Sqrt(dx * dx + dy * dy) * Math.Sqrt(ex * ex + ey * ey) + 1e-12) continue;   // paralelas o casi colineales
                    double s = ((tin.X[a] - x1) * ey - (tin.Y[a] - y1) * ex) / den;        // parámetro sobre el segmento
                    double u = ((tin.X[a] - x1) * dy - (tin.Y[a] - y1) * dx) / den;        // parámetro sobre la arista
                    if (s > 1e-9 && s < 1 - 1e-9 && u >= -1e-9 && u <= 1 + 1e-9) ts.Add(s);
                }
            ts.Sort();
            var r = new List<double>();
            foreach (double s in ts) if (r.Count == 0 || s - r[r.Count - 1] > 1e-9) r.Add(s);
            return r;
        }

        /// <summary>Verdadero si a los dos lados de la arista (dirección unitaria dx, dy) del punto hay facetas de planos distintos: un pliegue real y no el corte de una faceta en trozos.</summary>
        static bool IsCrease(SlopeRoof roof, double x, double y, double dx, double dy)
        {
            const double e = 1e-3;
            var f1 = roof.FacetAt(x - dy * e, y + dx * e);
            var f2 = roof.FacetAt(x + dy * e, y - dx * e);
            if (f1 == null || f2 == null) return false;
            return Math.Abs(f1.ZAt(x - dy * e, y + dx * e) - f2.ZAt(x - dy * e, y + dx * e)) > 1e-7 || Math.Abs(f1.ZAt(x + dy * e, y - dx * e) - f2.ZAt(x + dy * e, y - dx * e)) > 1e-7;
        }

        /// <summary>
        /// Líneas de inglete: de cada punto de inflexión al vértice de la poligonal desde el que sale la arista de unión entre facetas que lo contiene.
        /// </summary>
        void ComputeHips(List<SlopeRoof> roofs, List<XYZ> corners, List<XYZ> inflexion)
        {
            foreach (var I in inflexion)
            {
                XYZ bestV = default(XYZ); double bestD = double.MaxValue; bool found = false;
                foreach (var V in corners)
                {
                    double d = Math.Sqrt((V.X - I.X) * (V.X - I.X) + (V.Y - I.Y) * (V.Y - I.Y));
                    if (d < 1e-6 || d >= bestD) continue;
                    double mx = (V.X + I.X) / 2, my = (V.Y + I.Y) / 2, ux = (I.X - V.X) / d, uy = (I.Y - V.Y) / d;
                    // una línea de inglete sale del vértice hacia dentro del talud: no puede ir a lo largo de un lado de la poligonal que llega a él
                    bool alongEdge = false;
                    for (int k = 0; k < Poly.N && !alongEdge; k++)
                    {
                        if (Math.Abs(Poly.X[k] - V.X) > 1e-9 || Math.Abs(Poly.Y[k] - V.Y) > 1e-9) continue;
                        int pk = (k + Poly.N - 1) % Poly.N;
                        if (Math.Abs(Poly.Tx[k] * uy - Poly.Ty[k] * ux) < 1e-6 || Math.Abs(Poly.Tx[pk] * uy - Poly.Ty[pk] * ux) < 1e-6) alongEdge = true;
                    }
                    if (alongEdge) continue;
                    // es una línea de inglete si a lo largo de todo el segmento hay facetas de planos distintos a sus dos lados
                    bool onRidge = true;
                    foreach (double t in new[] { 0.15, 0.35, 0.5, 0.65, 0.85 })
                    {
                        double px = V.X + t * (I.X - V.X), py = V.Y + t * (I.Y - V.Y);
                        bool crease = false;
                        foreach (var roof in roofs) if (IsCrease(roof, px, py, ux, uy)) { crease = true; break; }
                        if (!crease) { onRidge = false; break; }
                    }
                    if (onRidge) { bestD = d; bestV = V; found = true; }
                }
                if (found) Hips.Add(new[] { bestV, I });
            }
        }

        // ---------- intersección de las facetas con los triángulos ----------

        int Collect(Tin tin, SlopeRoof roof, List<Seg> segs)
        {
            Func<double, double, bool> skip = null;
            if (!Poly.IsConvex) skip = (x, y) => Poly.Contains(x, y);          // tramos bajo la poligonal cóncava
            return CollectFacets(tin, roof.Facets, roof.Cut, skip, segs);
        }

        /// <summary>
        /// Intersección de las facetas de un techo con los triángulos del TIN (spec 052: la usan los techos de poligonales cerradas y abiertas).
        /// <paramref name="cut"/> es verdadero si el techo sube hacia fuera (ascendente); <paramref name="skipMid"/>, si no es null, descarta los tramos
        /// cuyo punto medio cumple la condición.
        /// </summary>
        internal static int CollectFacets(Tin tin, IList<RoofFacet> facets, bool cut, Func<double, double, bool> skipMid, List<Seg> segs)
        {
            int count = 0;
            var tris = new List<int>();
            foreach (var f in facets)
            {
                // solo importa la parte del techo cuya cota cae dentro del rango de cotas del terreno (el resto no puede cortarlo)
                var fp = new List<double[]>();
                for (int k = 0; k < f.X.Length; k++) fp.Add(new[] { f.X[k], f.Y[k] });
                var reach = cut ? new HalfPlane(-f.A, -f.B, tin.MaxZ + 1e-3 - f.Z0 + f.A * f.X0 + f.B * f.Y0)
                                     : new HalfPlane(f.A, f.B, f.Z0 - f.A * f.X0 - f.B * f.Y0 - tin.MinZ + 1e-3);
                fp = ConvexClip.Clip(fp, reach);
                if (fp == null) continue;
                double fminx = double.MaxValue, fminy = double.MaxValue, fmaxx = double.MinValue, fmaxy = double.MinValue;
                for (int k = 0; k < fp.Count; k++) { fminx = Math.Min(fminx, fp[k][0]); fmaxx = Math.Max(fmaxx, fp[k][0]); fminy = Math.Min(fminy, fp[k][1]); fmaxy = Math.Max(fmaxy, fp[k][1]); }
                // semiplanos de la faceta entera (antihoraria: dentro = izquierda); el recorte solo sirve para elegir los triángulos candidatos
                var hps = new List<HalfPlane>();
                for (int k = 0; k < f.X.Length; k++)
                {
                    int j = (k + 1) % f.X.Length;
                    double dx = f.X[j] - f.X[k], dy = f.Y[j] - f.Y[k], l = Math.Sqrt(dx * dx + dy * dy);
                    if (l <= 0) continue;
                    double nx = -dy / l, ny = dx / l;       // normal hacia la izquierda
                    hps.Add(new HalfPlane(nx, ny, -(nx * f.X[k] + ny * f.Y[k])));
                }
                tris.Clear();
                tin.TrianglesInBox(fminx, fminy, fmaxx, fmaxy, tris);
                foreach (int t in tris)
                {
                    int a = tin.T[3 * t], b = tin.T[3 * t + 1], c = tin.T[3 * t + 2];
                    double tminx = Math.Min(tin.X[a], Math.Min(tin.X[b], tin.X[c])), tmaxx = Math.Max(tin.X[a], Math.Max(tin.X[b], tin.X[c]));
                    double tminy = Math.Min(tin.Y[a], Math.Min(tin.Y[b], tin.Y[c])), tmaxy = Math.Max(tin.Y[a], Math.Max(tin.Y[b], tin.Y[c]));
                    if (tmaxx < fminx || tminx > fmaxx || tmaxy < fminy || tminy > fmaxy) continue;
                    var q = new List<double[]> { new[] { tin.X[a], tin.Y[a] }, new[] { tin.X[b], tin.Y[b] }, new[] { tin.X[c], tin.Y[c] } };
                    foreach (var h in hps) { q = ConvexClip.Clip(q, h); if (q == null) break; }
                    if (q == null) continue;
                    // plano del terreno en el triángulo: z = za + ta·(x−xa) + tb·(y−ya)
                    double x1 = tin.X[a], y1 = tin.Y[a], z1 = tin.Z[a];
                    double ux = tin.X[b] - x1, uy = tin.Y[b] - y1, uz = tin.Z[b] - z1, vx = tin.X[c] - x1, vy = tin.Y[c] - y1, vz = tin.Z[c] - z1;
                    double det = ux * vy - uy * vx;
                    if (Math.Abs(det) < 1e-14) continue;
                    double ta = (uz * vy - vz * uy) / det, tb = (ux * vz - vx * uz) / det;
                    var d = new double[q.Count];
                    double dmin = double.MaxValue, dmax = double.MinValue;
                    for (int k = 0; k < q.Count; k++)
                    {
                        double zt = z1 + ta * (q[k][0] - x1) + tb * (q[k][1] - y1);
                        d[k] = zt - f.ZAt(q[k][0], q[k][1]);
                        if (d[k] < dmin) dmin = d[k];
                        if (d[k] > dmax) dmax = d[k];
                    }
                    const double eps = 1e-8;
                    if (!(dmax > eps && dmin < -eps)) continue;           // el terreno no cruza el techo en este trozo
                    var pts = new List<double[]>();
                    for (int k = 0; k < q.Count; k++)
                    {
                        int j = (k + 1) % q.Count;
                        if (Math.Abs(d[k]) <= eps) pts.Add(q[k]);
                        else if ((d[k] > eps && d[j] < -eps) || (d[k] < -eps && d[j] > eps))
                        {
                            double s = d[k] / (d[k] - d[j]);
                            pts.Add(new[] { q[k][0] + s * (q[j][0] - q[k][0]), q[k][1] + s * (q[j][1] - q[k][1]) });
                        }
                    }
                    if (pts.Count < 2) continue;
                    // el par de puntos más separados es el segmento (la recta D = 0 cortando el polígono convexo)
                    int bi = 0, bj = 1; double best = -1;
                    for (int i = 0; i < pts.Count; i++)
                        for (int j = i + 1; j < pts.Count; j++)
                        {
                            double dd = (pts[i][0] - pts[j][0]) * (pts[i][0] - pts[j][0]) + (pts[i][1] - pts[j][1]) * (pts[i][1] - pts[j][1]);
                            if (dd > best) { best = dd; bi = i; bj = j; }
                        }
                    if (best < 1e-12) continue;
                    var p1 = pts[bi]; var p2 = pts[bj];
                    if (skipMid != null && skipMid((p1[0] + p2[0]) / 2, (p1[1] + p2[1]) / 2)) continue;
                    segs.Add(new Seg
                    {
                        X1 = p1[0], Y1 = p1[1], Z1 = z1 + ta * (p1[0] - x1) + tb * (p1[1] - y1),
                        X2 = p2[0], Y2 = p2[1], Z2 = z1 + ta * (p2[0] - x1) + tb * (p2[1] - y1)
                    });
                    count++;
                }
            }
            return count;
        }

        // ---------- zona modificada de las variantes solo desmonte / solo terraplén ----------

        /// <summary>
        /// Anillos que limitan la zona modificada en las variantes de solo desmonte o solo terraplén por cota de explanada: los tramos del contacto
        /// (abiertos, que acaban en la explanada) más la curva de nivel del terreno a la cota de la explanada <b>dentro</b> de la poligonal, que separa
        /// lo que se mueve de lo que no. La explanada debe tener cota constante.
        /// </summary>
        public List<List<XYZ>> VariantRings(Tin tin)
        {
            double c = Poly.Z[0];
            for (int i = 1; i < Poly.N; i++)
                if (Math.Abs(Poly.Z[i] - c) > 1e-9) throw new SurfaceException("Las variantes de solo desmonte o terraplén necesitan una explanada de cota constante.");
            var segs = new List<Seg>();
            Action<IList<XYZ>, bool> add = (line, closed) =>
            {
                int n = line.Count;
                for (int i = 0; i + 1 < n; i++) segs.Add(new Seg { X1 = line[i].X, Y1 = line[i].Y, Z1 = line[i].Z, X2 = line[i + 1].X, Y2 = line[i + 1].Y, Z2 = line[i + 1].Z });
                if (closed && n > 2) segs.Add(new Seg { X1 = line[n - 1].X, Y1 = line[n - 1].Y, Z1 = line[n - 1].Z, X2 = line[0].X, Y2 = line[0].Y, Z2 = line[0].Z });
            };
            foreach (var l in OpenLines) add(l, false);
            foreach (var r in Rings) add(r, true);
            foreach (var cl in tin.Contour(c))
            {
                bool closedLine = cl.Count > 2 && Math.Abs(cl[0].X - cl[cl.Count - 1].X) < 1e-9 && Math.Abs(cl[0].Y - cl[cl.Count - 1].Y) < 1e-9;
                foreach (var piece in ClipToPolygon(cl, c, closedLine)) add(piece, false);
            }
            List<List<XYZ>> rings, opens;
            ChainLines(segs, out rings, out opens);
            if (opens.Count > 0) Warnings.Add("Hay " + opens.Count + " tramo(s) de la zona modificada que no cierran.");
            return rings;
        }

        /// <summary>Partes de la polilínea que quedan dentro de la poligonal (cortadas en sus cruces con los lados), con la cota dada.</summary>
        List<List<XYZ>> ClipToPolygon(IList<XYZ> line, double z, bool closedLine)
        {
            var res = new List<List<XYZ>>();
            List<XYZ> cur = null;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                XYZ a = line[i], b = line[i + 1];
                double dx = b.X - a.X, dy = b.Y - a.Y;
                var ts = new List<double> { 0, 1 };
                for (int k = 0; k < Poly.N; k++)
                {
                    int j = (k + 1) % Poly.N;
                    double ex = Poly.X[j] - Poly.X[k], ey = Poly.Y[j] - Poly.Y[k];
                    double den = dx * ey - dy * ex;
                    if (Math.Abs(den) < 1e-12) continue;
                    double t = ((Poly.X[k] - a.X) * ey - (Poly.Y[k] - a.Y) * ex) / den;
                    double u = ((Poly.X[k] - a.X) * dy - (Poly.Y[k] - a.Y) * dx) / den;
                    if (t > 1e-9 && t < 1 - 1e-9 && u >= -1e-9 && u <= 1 + 1e-9) ts.Add(t);
                }
                ts.Sort();
                for (int m = 0; m + 1 < ts.Count; m++)
                {
                    if (ts[m + 1] - ts[m] < 1e-12) continue;
                    var p = new XYZ(a.X + ts[m] * dx, a.Y + ts[m] * dy, z);
                    var q = new XYZ(a.X + ts[m + 1] * dx, a.Y + ts[m + 1] * dy, z);
                    bool inside = Poly.Contains((p.X + q.X) / 2, (p.Y + q.Y) / 2);
                    if (inside)
                    {
                        if (cur == null) { cur = new List<XYZ> { p }; }
                        cur.Add(q);
                    }
                    else if (cur != null) { res.Add(cur); cur = null; }
                }
            }
            if (cur != null) res.Add(cur);
            return res;
        }

        // ---------- encadenado de los segmentos en anillos ----------

        class Node { public double X, Y, Z; public List<int> Edges = new List<int>(); }

        internal static void ChainLines(List<Seg> segs, out List<List<XYZ>> rings, out List<List<XYZ>> opens)
        {
            rings = new List<List<XYZ>>(); opens = new List<List<XYZ>>();
            var nodes = new List<Node>();
            var grid = new Dictionary<long, List<int>>();
            const double snap = 1e-4, cell = 1e-3;
            Func<double, double, double, int> nodeAt = (x, y, z) =>
            {
                long cx = (long)Math.Floor(x / cell), cy = (long)Math.Floor(y / cell);
                for (long ix = cx - 1; ix <= cx + 1; ix++)
                    for (long iy = cy - 1; iy <= cy + 1; iy++)
                    {
                        List<int> l;
                        if (!grid.TryGetValue(ix * 73856093L ^ iy * 19349663L, out l)) continue;
                        foreach (int n in l) if (Math.Abs(nodes[n].X - x) < snap && Math.Abs(nodes[n].Y - y) < snap) return n;
                    }
                var nd = new Node { X = x, Y = y, Z = z };
                nodes.Add(nd);
                long key = cx * 73856093L ^ cy * 19349663L;
                List<int> li;
                if (!grid.TryGetValue(key, out li)) { li = new List<int>(); grid[key] = li; }
                li.Add(nodes.Count - 1);
                return nodes.Count - 1;
            };
            var ea = new List<int>(); var eb = new List<int>();
            foreach (var s in segs)
            {
                int a = nodeAt(s.X1, s.Y1, s.Z1), b = nodeAt(s.X2, s.Y2, s.Z2);
                if (a == b) continue;
                nodes[a].Edges.Add(ea.Count); nodes[b].Edges.Add(ea.Count);
                ea.Add(a); eb.Add(b);
            }
            var used = new bool[ea.Count];
            var lines = new List<List<int>>();
            // primero los tramos abiertos (empiezan en un nodo de grado 1), después los anillos
            for (int pass = 0; pass < 2; pass++)
                for (int n0 = 0; n0 < nodes.Count; n0++)
                {
                    if (pass == 0 && nodes[n0].Edges.Count != 1) continue;
                    foreach (int e0 in nodes[n0].Edges)
                    {
                        if (used[e0]) continue;
                        var line = new List<int> { n0 };
                        int cur = n0, e = e0;
                        while (true)
                        {
                            used[e] = true;
                            int nx = ea[e] == cur ? eb[e] : ea[e];
                            line.Add(nx);
                            cur = nx;
                            int next = -1;
                            foreach (int ee in nodes[cur].Edges) if (!used[ee]) { next = ee; break; }
                            if (next < 0) break;
                            e = next;
                        }
                        lines.Add(line);
                    }
                }
            foreach (var line in lines)
            {
                var pts = new List<XYZ>();
                foreach (int n in line) pts.Add(new XYZ(nodes[n].X, nodes[n].Y, nodes[n].Z));
                if (line.Count >= 4 && line[0] == line[line.Count - 1])
                {
                    pts.RemoveAt(pts.Count - 1);
                    double a2 = 0;
                    for (int i = 0; i < pts.Count; i++) { var p = pts[i]; var q = pts[(i + 1) % pts.Count]; a2 += p.X * q.Y - q.X * p.Y; }
                    if (a2 < 0) pts.Reverse();
                    rings.Add(pts);
                }
                else opens.Add(pts);
            }
        }

        void Chain(List<Seg> segs, Tin tin)
        {
            List<List<XYZ>> rings, opens;
            ChainLines(segs, out rings, out opens);
            Rings.AddRange(rings); OpenLines.AddRange(opens);
            int leaving = 0;
            foreach (var line in OpenLines)
                if (!NearPolygon(line[0]) || !NearPolygon(line[line.Count - 1])) leaving++;
            if (leaving > 0) Warnings.Add("El contacto sale de la superficie: hay " + leaving + " tramo(s) que no cierran.");
            // puntos de inflexión: vértices del contacto que no están sobre una arista del TIN
            var seen = new HashSet<string>();
            var all = new List<XYZ>();
            foreach (var r in Rings) all.AddRange(r);
            foreach (var r in OpenLines) all.AddRange(r);
            foreach (var p in all)
            {
                if (OnTinEdge(tin, p.X, p.Y)) continue;
                if (seen.Add(Math.Round(p.X, 3) + "," + Math.Round(p.Y, 3))) Inflexion.Add(p);
            }
        }

        /// <summary>Verdadero si el punto está a menos de 0,1 mm de un lado de la poligonal (los tramos de las variantes solo desmonte o terraplén acaban ahí).</summary>
        bool NearPolygon(XYZ p)
        {
            for (int i = 0; i < Poly.N; i++)
            {
                int j = (i + 1) % Poly.N;
                double dx = Poly.X[j] - Poly.X[i], dy = Poly.Y[j] - Poly.Y[i], l2 = dx * dx + dy * dy;
                double t = Math.Max(0, Math.Min(1, ((p.X - Poly.X[i]) * dx + (p.Y - Poly.Y[i]) * dy) / l2));
                double qx = Poly.X[i] + t * dx, qy = Poly.Y[i] + t * dy;
                if ((p.X - qx) * (p.X - qx) + (p.Y - qy) * (p.Y - qy) < 1e-8) return true;
            }
            return false;
        }

        /// <summary>Verdadero si el punto cae (a menos de 1 µm) sobre una arista del TIN.</summary>
        public static bool OnTinEdge(Tin tin, double x, double y) { return OnTinEdge(tin, x, y, 1e-6); }

        /// <summary>Verdadero si el punto cae a menos de <paramref name="tol"/> (m) de una arista del TIN.</summary>
        public static bool OnTinEdge(Tin tin, double x, double y, double tol)
        {
            var tris = new List<int>();
            tin.TrianglesInBox(x - tol, y - tol, x + tol, y + tol, tris);
            foreach (int t in tris)
                for (int k = 0; k < 3; k++)
                {
                    int a = tin.T[3 * t + k], b = tin.T[3 * t + (k + 1) % 3];
                    double dx = tin.X[b] - tin.X[a], dy = tin.Y[b] - tin.Y[a], l2 = dx * dx + dy * dy;
                    if (l2 <= 0) continue;
                    double s = ((x - tin.X[a]) * dx + (y - tin.Y[a]) * dy) / l2;
                    if (s < -1e-9 || s > 1 + 1e-9) continue;
                    double qx = tin.X[a] + s * dx, qy = tin.Y[a] + s * dy;
                    if ((x - qx) * (x - qx) + (y - qy) * (y - qy) < tol * tol) return true;
                }
            return false;
        }

        // ---------- poligonal de la explanada con los cruces ----------

        void BuildExplanada(Tin tin)
        {
            var p = Poly; int n = p.N;
            var contactPts = new List<XYZ>();
            foreach (var r in Rings) contactPts.AddRange(r);
            foreach (var r in OpenLines) contactPts.AddRange(r);
            var tris = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                double x1 = p.X[i], y1 = p.Y[i], x2 = p.X[j], y2 = p.Y[j];
                double dx = x2 - x1, dy = y2 - y1, l2 = dx * dx + dy * dy;
                var ts = new List<double>();
                // cruces con aristas del TIN
                tris.Clear();
                tin.TrianglesInBox(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2), tris);
                foreach (int t in tris)
                    for (int k = 0; k < 3; k++)
                    {
                        int a = tin.T[3 * t + k], b = tin.T[3 * t + (k + 1) % 3];
                        double ex = tin.X[b] - tin.X[a], ey = tin.Y[b] - tin.Y[a];
                        double den = dx * ey - dy * ex;
                        if (Math.Abs(den) < 1e-12) continue;
                        double s = ((tin.X[a] - x1) * ey - (tin.Y[a] - y1) * ex) / den;        // parámetro sobre el lado
                        double u = ((tin.X[a] - x1) * dy - (tin.Y[a] - y1) * dx) / den;        // parámetro sobre la arista
                        if (s > 1e-9 && s < 1 - 1e-9 && u >= -1e-9 && u <= 1 + 1e-9) ts.Add(s);
                    }
                // puntos donde el contacto toca el lado
                foreach (var c in contactPts)
                {
                    double s = ((c.X - x1) * dx + (c.Y - y1) * dy) / l2;
                    if (s <= 1e-9 || s >= 1 - 1e-9) continue;
                    double qx = x1 + s * dx, qy = y1 + s * dy;
                    if ((c.X - qx) * (c.X - qx) + (c.Y - qy) * (c.Y - qy) < 1e-8) ts.Add(s);
                }
                ts.Sort();
                Explanada.Add(new XYZ(x1, y1, p.Z[i]));
                double last = 0;
                foreach (double s in ts)
                {
                    if (s - last < 1e-9) continue;
                    Explanada.Add(new XYZ(x1 + s * dx, y1 + s * dy, p.Z[i] + s * (p.Z[j] - p.Z[i])));
                    last = s;
                }
            }
        }
    }
}
