using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Hacia dónde salen los taludes de una polilínea: en una abierta, a su izquierda, a su derecha o a los dos lados; en una cerrada, hacia fuera o hacia dentro.</summary>
    public enum ContactSide { Left, Right, Both, Outside, Inside }

    /// <summary>Datos de <see cref="SlopeContact.Calculate"/> (spec 052).</summary>
    public sealed class ContactOptions
    {
        /// <summary>Vértices de la polilínea (X, Y y la cota de partida de cada uno); las rectas ya vienen discretizadas.</summary>
        public IList<XYZ> Points;
        /// <summary>Verdadero si la polilínea es cerrada (sin repetir el primer vértice al final).</summary>
        public bool Closed;
        public ContactSide Side = ContactSide.Left;
        /// <summary>Talud (horizontal/vertical) de cada tramo o lado en el ascendente y en el descendente; con un solo valor sirve para todos.</summary>
        public double[] CutSlopes = { 0.667 }, FillSlopes = { 1.5 };
        /// <summary>Calcular el talud ascendente (terreno por encima de la cota) y el descendente (por debajo).</summary>
        public bool UseCut = true, UseFill = true;
        /// <summary>Vértices a redondear (uno por vértice de <see cref="Points"/>; null = ninguno): la esquina convexa pasa a ser un cono (RF-5).</summary>
        public bool[] Round;
    }

    /// <summary>Un techo (ascendente o descendente, de un lado) usado en el cálculo, para poder buscar la faceta de cada punto.</summary>
    public sealed class SlopeRoofRef
    {
        public bool Rising;
        public IList<RoofFacet> Facets;
        /// <summary>Verdadero si el techo es el de una polilínea abierta: <see cref="RoofFacet.Edge"/> sigue la numeración de <see cref="OpenSlopeRoof"/>.</summary>
        public bool Open;
        public bool Contains(double x, double y, double tol, out RoofFacet facet)
        {
            foreach (var f in Facets) if (f.Contains(x, y, tol)) { facet = f; return true; }
            facet = null;
            return false;
        }
    }

    /// <summary>Resultado de <see cref="SlopeContact.Calculate"/>.</summary>
    public sealed class SlopeContactResult
    {
        /// <summary>Cadenas de contacto con el terreno (a la cota del terreno): las cerradas y las abiertas, cada una continua aunque pase de ascendente a descendente.</summary>
        public readonly List<List<XYZ>> Chains = new List<List<XYZ>>();
        /// <summary>Verdadero en cada cadena de <see cref="Chains"/> que cierra sobre sí misma (sin repetir el primer punto).</summary>
        public readonly List<bool> Closed = new List<bool>();
        public readonly List<SlopeRoofRef> Roofs = new List<SlopeRoofRef>();
        public readonly List<string> Warnings = new List<string>();
        /// <summary>Líneas de rotura (RF-3): de cada vértice de contacto con distancia &gt; 0 al punto de la polilínea que lo gobierna, a la cota de la polilínea [APP §68].</summary>
        public readonly List<XYZ[]> Roturas = new List<XYZ[]>();
        /// <summary>Segmentos de contacto antes de encadenar.</summary>
        public int Segments;
        internal EarthPolygon Poly;
        internal XYZ[] OpenPts;
    }

    /// <summary>
    /// Calcular Talud (spec 052, RF-2): el contacto de los taludes de una polilínea con la superficie. Las cerradas usan el techo de la
    /// explanada de la 047 (<see cref="SlopeRoof"/>); las abiertas, <see cref="OpenSlopeRoof"/>. El contacto es la intersección del techo
    /// con cada triángulo del TIN [APP §68]; todas las cadenas, continuas (D-2).
    /// </summary>
    public static class SlopeContact
    {
        public static SlopeContactResult Calculate(Tin tin, ContactOptions o)
        {
            if (tin == null || tin.TriangleCount == 0) throw new SurfaceException("No hay superficie.");
            if (o == null || o.Points == null) throw new SurfaceException("No hay polilínea.");
            if (!o.UseCut && !o.UseFill) throw new SurfaceException("Hay que elegir el talud ascendente, el descendente o ambos.");
            var res = new SlopeContactResult();
            var segs = new List<EarthContact.Seg>();
            if (o.Closed) CollectClosed(tin, o, res, segs);
            else CollectOpen(tin, o, res, segs);
            res.Segments = segs.Count;
            if (segs.Count == 0) { res.Warnings.Add("No hay taludes que calcular: los taludes no llegan a cortar el terreno."); return res; }
            List<List<XYZ>> rings, opens;
            EarthContact.ChainLines(segs, out rings, out opens);
            foreach (var r in rings) { res.Chains.Add(r); res.Closed.Add(true); }
            foreach (var r in opens) { res.Chains.Add(r); res.Closed.Add(false); }
            BuildLines(res, tin);
            return res;
        }

        static XYZ[] DedupOpen(IList<XYZ> pts)
        {
            var l = new List<XYZ>();
            foreach (var p in pts) if (l.Count == 0 || Math.Abs(l[l.Count - 1].X - p.X) > 1e-9 || Math.Abs(l[l.Count - 1].Y - p.Y) > 1e-9) l.Add(p);
            return l.ToArray();
        }

        /// <summary>El redondeo por vértice de la polilínea tal como la ve <see cref="OpenSlopeRoof"/> (sin vértices repetidos seguidos).</summary>
        static bool[] DedupRound(IList<XYZ> pts, bool[] round)
        {
            if (round == null) return null;
            var l = new List<bool>();
            for (int i = 0; i < pts.Count; i++)
                if (i == 0 || Math.Abs(pts[i].X - pts[i - 1].X) > 1e-9 || Math.Abs(pts[i].Y - pts[i - 1].Y) > 1e-9) l.Add(i < round.Length && round[i]);
            return l.ToArray();
        }

        static void RoundClosed(SlopeRoof roof, EarthPolygon poly, bool[] round, bool rising)
        {
            int n = poly.N;
            for (int i = 0; i < n; i++)
            {
                int k = poly.Reversed ? n - 1 - i : i;                      // vértice de entrada
                if (k >= round.Length || !round[k] || !poly.ConvexVertex[i]) continue;
                int a = (i + n - 1) % n;
                var slopes = rising ? poly.CutSlope : poly.FillSlope;
                SlopeCorners.Apply(roof.Facets, a, i, poly.X[i], poly.Y[i], poly.Z[i], poly.Nx[a], poly.Ny[a], poly.Nx[i], poly.Ny[i], slopes[a], rising, roof.Box);
            }
        }

        static double[] Pad(double[] s, int n)
        {
            var r = new double[n];
            for (int i = 0; i < n; i++) r[i] = s != null && s.Length > 0 ? s[i < s.Length ? i : s.Length - 1] : 1;
            return r;
        }

        static void CollectOpen(Tin tin, ContactOptions o, SlopeContactResult res, List<EarthContact.Seg> segs)
        {
            if (o.Side == ContactSide.Outside || o.Side == ContactSide.Inside) throw new SurfaceException("Una polilínea abierta solo admite izquierda, derecha o ambos lados.");
            int n = o.Points.Count - 1;
            var cut = Pad(o.CutSlopes, n); var fill = Pad(o.FillSlopes, n);
            res.OpenPts = DedupOpen(o.Points);
            var sides = new List<bool>();
            if (o.Side != ContactSide.Right) sides.Add(true);
            if (o.Side != ContactSide.Left) sides.Add(false);
            foreach (bool left in sides)
                foreach (bool rising in new[] { true, false })
                {
                    if (rising && !o.UseCut) continue;
                    if (!rising && !o.UseFill) continue;
                    var roof = OpenSlopeRoof.Build(o.Points, left, rising, rising ? cut : fill, tin.Bounds, DedupRound(o.Points, o.Round));
                    res.Roofs.Add(new SlopeRoofRef { Rising = rising, Facets = roof.Facets, Open = true });
                    EarthContact.CollectFacets(tin, roof.Facets, rising, null, segs);
                }
        }

        static void CollectClosed(Tin tin, ContactOptions o, SlopeContactResult res, List<EarthContact.Seg> segs)
        {
            if (o.Side == ContactSide.Left || o.Side == ContactSide.Right || o.Side == ContactSide.Both) throw new SurfaceException("Una polilínea cerrada solo admite taludes hacia fuera o hacia dentro.");
            bool inward = o.Side == ContactSide.Inside;
            int n = o.Points.Count;
            var cut = Pad(o.CutSlopes, n); var fill = Pad(o.FillSlopes, n);
            var per = new List<SlopePair>();
            for (int i = 0; i < n; i++) per.Add(new SlopePair(cut[i], fill[i]));
            var poly = EarthPolygon.CreateWithZ(o.Points, SlopePair.Default, per, inward);
            res.Poly = poly;
            foreach (bool rising in new[] { true, false })
            {
                if (rising && !o.UseCut) continue;
                if (!rising && !o.UseFill) continue;
                var roof = SlopeRoof.Build(poly, rising, tin.Bounds);
                if (o.Round != null) RoundClosed(roof, poly, o.Round, rising);
                res.Roofs.Add(new SlopeRoofRef { Rising = rising, Facets = roof.Facets });
                Func<double, double, bool> skip = null;
                if (!inward && !poly.IsConvex) skip = (x, y) => poly.Contains(x, y);
                EarthContact.CollectFacets(tin, roof.Facets, rising, skip, segs);
            }
        }

        // ---------- líneas de rotura ----------

        /// <summary>Punto de la polilínea (con su cota) que gobierna el vértice de contacto: el pie de la perpendicular a su tramo o lado, o el vértice del extremo en los tapones.</summary>
        static bool Origin(SlopeContactResult res, XYZ v, out XYZ origin, out bool ridge)
        {
            origin = default(XYZ); ridge = false;
            foreach (var r in res.Roofs)
            {
                var hit = new List<RoofFacet>();
                foreach (var f in r.Facets)
                    if (f.Contains(v.X, v.Y, 1e-6) && Math.Abs(f.ZAt(v.X, v.Y) - v.Z) <= 1e-3) hit.Add(f);      // el techo pasa por este vértice
                if (hit.Count == 0) continue;
                var first = hit[0];
                if (first.Cone) { origin = new XYZ(first.CX, first.CY, first.Z0); return true; }          // abanico del vértice redondeado
                // en la línea de inglete entre dos facetas contiguas, el origen es el vértice de la polilínea que comparten (abanico)
                foreach (var other in hit)
                {
                    if (other.Edge == first.Edge) continue;
                    int a = Math.Min(first.Edge, other.Edge), b = Math.Max(first.Edge, other.Edge);
                    if (r.Open)
                    {
                        if (b == a + 1) { origin = res.OpenPts[a]; ridge = true; return true; }
                    }
                    else
                    {
                        int nn = res.Poly.N;
                        int vi = b == a + 1 ? b % nn : (a == 0 && b == nn - 1 ? 0 : -1);
                        if (vi >= 0) { origin = new XYZ(res.Poly.X[vi], res.Poly.Y[vi], res.Poly.Z[vi]); ridge = true; return true; }
                    }
                }
                if (r.Open)
                {
                    var P = res.OpenPts; int n = P.Length - 1;
                    if (first.Edge == 0) { origin = P[0]; return true; }
                    if (first.Edge == n + 1) { origin = P[n]; return true; }
                    int i = first.Edge - 1;
                    origin = Foot(P[i], P[i + 1], v);
                    return true;
                }
                var q = res.Poly;
                int e = first.Edge, j = (e + 1) % q.N;
                origin = Foot(new XYZ(q.X[e], q.Y[e], q.Z[e]), new XYZ(q.X[j], q.Y[j], q.Z[j]), v);
                return true;
            }
            return false;
        }

        /// <summary>Pie de la perpendicular de <paramref name="v"/> al segmento A–B (el extremo más cercano si cae fuera), con la cota interpolada.</summary>
        static XYZ Foot(XYZ a, XYZ b, XYZ v)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            double t = ((v.X - a.X) * dx + (v.Y - a.Y) * dy) / l2;
            t = Math.Max(0, Math.Min(1, t));                              // en las esquinas, el vértice de la polilínea (abanico)
            return new XYZ(a.X + t * dx, a.Y + t * dy, a.Z + t * (b.Z - a.Z));
        }

        static void BuildLines(SlopeContactResult res, Tin tin)
        {
            foreach (var chain in res.Chains)
                foreach (var v in chain)
                {
                    XYZ o; bool ridge;
                    if (!Origin(res, v, out o, out ridge)) continue;
                    double d = Math.Sqrt((v.X - o.X) * (v.X - o.X) + (v.Y - o.Y) * (v.Y - o.Y));
                    if (d < 1e-6) continue;                                      // el contacto toca la polilínea: sin línea
                    res.Roturas.Add(new[] { o, v });
                }
        }
    }
}
