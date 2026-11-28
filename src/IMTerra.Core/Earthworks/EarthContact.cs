using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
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
        /// <summary>Segmentos de contacto obtenidos con el techo de desmonte y con el de terraplén.</summary>
        public int CutSegments, FillSegments;
        public readonly List<string> Warnings = new List<string>();

        class Seg { public double X1, Y1, Z1, X2, Y2, Z2; }

        /// <summary>
        /// Contacto «por cota de explanada»: la poligonal es la explanada y los taludes salen hacia fuera.
        /// <paramref name="useCut"/> y <paramref name="useFill"/> limitan el movimiento a los tramos de desmonte o de terraplén.
        /// Lanza <see cref="SurfaceException"/> si los taludes no cortan el terreno.
        /// </summary>
        public static EarthContact ByExplanada(Tin tin, EarthPolygon poly, bool useCut, bool useFill)
        {
            if (tin == null || tin.TriangleCount == 0) throw new SurfaceException("No hay superficie.");
            if (poly == null) throw new SurfaceException("No hay polilínea.");
            if (!useCut && !useFill) throw new SurfaceException("Hay que elegir desmonte, terraplén o ambos.");
            var res = new EarthContact { Poly = poly };
            var area = tin.Bounds;
            if (useCut) res.CutRoof = SlopeRoof.Build(poly, true, area);
            if (useFill) res.FillRoof = SlopeRoof.Build(poly, false, area);

            var segs = new List<Seg>();
            if (res.CutRoof != null) res.CutSegments = res.Collect(tin, res.CutRoof, segs);
            if (res.FillRoof != null) res.FillSegments = res.Collect(tin, res.FillRoof, segs);
            if (segs.Count == 0) throw new SurfaceException("La explanada debe intersectar con la cota: los taludes no llegan a cortar el terreno.");
            res.Chain(segs, tin);
            res.BuildExplanada(tin);
            return res;
        }

        // ---------- intersección de las facetas con los triángulos ----------

        int Collect(Tin tin, SlopeRoof roof, List<Seg> segs)
        {
            int count = 0;
            var tris = new List<int>();
            foreach (var f in roof.Facets)
            {
                double fminx = double.MaxValue, fminy = double.MaxValue, fmaxx = double.MinValue, fmaxy = double.MinValue;
                for (int k = 0; k < f.X.Length; k++) { fminx = Math.Min(fminx, f.X[k]); fmaxx = Math.Max(fmaxx, f.X[k]); fminy = Math.Min(fminy, f.Y[k]); fmaxy = Math.Max(fmaxy, f.Y[k]); }
                // semiplanos de la faceta (antihoraria: dentro = izquierda)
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
                    if (!Poly.IsConvex && Poly.Contains((p1[0] + p2[0]) / 2, (p1[1] + p2[1]) / 2)) continue;   // tramos bajo la poligonal cóncava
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

        // ---------- encadenado de los segmentos en anillos ----------

        class Node { public double X, Y, Z; public List<int> Edges = new List<int>(); }

        void Chain(List<Seg> segs, Tin tin)
        {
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
                    Rings.Add(pts);
                }
                else OpenLines.Add(pts);
            }
            if (OpenLines.Count > 0) Warnings.Add("El contacto sale de la superficie: hay " + OpenLines.Count + " tramo(s) que no cierran.");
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

        /// <summary>Verdadero si el punto cae (a menos de 1 µm) sobre una arista del TIN.</summary>
        public static bool OnTinEdge(Tin tin, double x, double y)
        {
            var tris = new List<int>();
            tin.TrianglesInBox(x - 1e-6, y - 1e-6, x + 1e-6, y + 1e-6, tris);
            foreach (int t in tris)
                for (int k = 0; k < 3; k++)
                {
                    int a = tin.T[3 * t + k], b = tin.T[3 * t + (k + 1) % 3];
                    double dx = tin.X[b] - tin.X[a], dy = tin.Y[b] - tin.Y[a], l2 = dx * dx + dy * dy;
                    if (l2 <= 0) continue;
                    double s = ((x - tin.X[a]) * dx + (y - tin.Y[a]) * dy) / l2;
                    if (s < -1e-9 || s > 1 + 1e-9) continue;
                    double qx = tin.X[a] + s * dx, qy = tin.Y[a] + s * dy;
                    if ((x - qx) * (x - qx) + (y - qy) * (y - qy) < 1e-12) return true;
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
