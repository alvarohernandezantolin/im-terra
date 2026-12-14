using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Un hueco de la superficie: una zona interior sin triángulos.</summary>
    public sealed class SurfaceHole
    {
        /// <summary>Vértices de su contorno, en sentido horario.</summary>
        public int[] Loop;
        /// <summary>Área en planta (m²).</summary>
        public double Area;
        /// <summary>El contorno está marcado como isla, o coincide con una polilínea de isla (spec 046, RF-16).</summary>
        public bool IsIsland;
        public Bounds2 Bounds;
    }

    /// <summary>Resultado de rellenar huecos.</summary>
    public sealed class HoleFillResult
    {
        public int Filled;
        public int NewTriangles;
        /// <summary>Huecos que no se pudieron rellenar, con su motivo.</summary>
        public List<string> Failed = new List<string>();
    }

    /// <summary>
    /// Rellenar huecos como el programa de referencia (§62): un hueco es un contorno interior sin triángulos (el borde exterior y sus muescas no lo son) y se
    /// triangula solo con los vértices de su contorno, sin tocar los triángulos que había.
    /// </summary>
    public static class HoleFiller
    {
        /// <summary>Distancia en planta a la que una polilínea de isla coincide con el contorno de un hueco.</summary>
        public const double IslandTolerance = 0.001;

        /// <summary>
        /// Los huecos de la malla, en orden de su primer vértice. <paramref name="islandOutlines"/> son las polilíneas cerradas de las capas de
        /// islas del dibujo (el .SUP no conserva qué hueco es una isla).
        /// </summary>
        public static List<SurfaceHole> Find(TriMesh m, IList<IList<XYZ>> islandOutlines = null)
        {
            if (m == null || m.TriangleCount == 0) throw new SurfaceException("La superficie no tiene triángulos.");
            var res = new List<SurfaceHole>();
            foreach (int[] loop in m.SimpleBoundaryLoops())
            {
                double area = SignedArea(m, loop);
                if (area >= 0) continue;   // antihorario: contorno exterior de una zona
                var h = new SurfaceHole { Loop = loop, Area = -area, Bounds = new Bounds2 { MinX = double.MaxValue, MinY = double.MaxValue, MaxX = double.MinValue, MaxY = double.MinValue } };
                foreach (int v in loop)
                {
                    h.Bounds.MinX = Math.Min(h.Bounds.MinX, m.X[v]); h.Bounds.MaxX = Math.Max(h.Bounds.MaxX, m.X[v]);
                    h.Bounds.MinY = Math.Min(h.Bounds.MinY, m.Y[v]); h.Bounds.MaxY = Math.Max(h.Bounds.MaxY, m.Y[v]);
                }
                for (int i = 0; i < loop.Length && !h.IsIsland; i++)
                    if ((m.GetEdgeFlags(loop[i], loop[(i + 1) % loop.Length]) & TriMesh.EdgeIsland) != 0) h.IsIsland = true;
                if (!h.IsIsland && islandOutlines != null)
                {
                    var contour = loop.Select(v => new XYZ(m.X[v], m.Y[v], 0)).ToList();
                    h.IsIsland = islandOutlines.Any(o => o != null && o.Count >= 3 && OnOutline(contour, o) && OnOutline(o, contour));
                }
                res.Add(h);
            }
            return res;
        }

        /// <summary>Todos los puntos de <paramref name="points"/> están sobre el contorno cerrado <paramref name="ring"/>.</summary>
        static bool OnOutline(IList<XYZ> points, IList<XYZ> ring)
        {
            foreach (var p in points)
                if (DistanceToRing(ring, p.X, p.Y) > IslandTolerance) return false;
            return true;
        }

        static double DistanceToRing(IList<XYZ> ring, double x, double y)
        {
            double best = double.MaxValue;
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % ring.Count];
                double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
                double f = l2 == 0 ? 0 : Math.Max(0, Math.Min(1, ((x - a.X) * dx + (y - a.Y) * dy) / l2));
                double ex = a.X + f * dx - x, ey = a.Y + f * dy - y;
                best = Math.Min(best, ex * ex + ey * ey);
            }
            return Math.Sqrt(best);
        }

        /// <summary>El hueco que contiene el punto o, si ninguno, el de contorno más cercano. Null si no hay huecos.</summary>
        public static SurfaceHole Nearest(TriMesh m, IList<SurfaceHole> holes, double x, double y)
        {
            SurfaceHole best = null; double bestD = double.MaxValue;
            foreach (var h in holes)
            {
                var ring = h.Loop.Select(v => new XYZ(m.X[v], m.Y[v], 0)).ToList();
                double d = SpotPlanner.PointInPolygon(ring, x, y) ? 0 : DistanceToRing(ring, x, y);
                if (d < bestD || d == bestD && best != null && h.Area < best.Area) { bestD = d; best = h; }
            }
            return best;
        }

        /// <summary>Rellena los huecos indicados (de <see cref="Find"/> sobre esa misma malla). La malla se modifica.</summary>
        public static HoleFillResult Fill(TriMesh m, IList<SurfaceHole> holes)
        {
            var res = new HoleFillResult();
            if (holes == null) return res;
            foreach (var h in holes)
            {
                string at = string.Format(System.Globalization.CultureInfo.InvariantCulture, "hueco junto a ({0:0.###}; {1:0.###})", m.X[h.Loop[0]], m.Y[h.Loop[0]]);
                if (HasZoneInside(m, h)) { res.Failed.Add("El " + at + " tiene dentro una zona de la superficie: no se rellena."); continue; }
                var polygon = h.Loop.Reverse().ToList();   // antihorario
                var tris = Ears(m, polygon);
                if (tris == null) { res.Failed.Add("No se pudo triangular el " + at + "."); continue; }
                int first = m.TriangleCount;
                m.AddTriangles(tris);
                ImproveNew(m, first);
                // el contorno deja de ser una isla
                for (int i = 0; i < h.Loop.Length; i++) m.RemoveEdgeFlags(h.Loop[i], h.Loop[(i + 1) % h.Loop.Length], TriMesh.EdgeIsland);
                res.Filled++;
                res.NewTriangles += tris.Count;
            }
            return res;
        }

        /// <summary>Hay vértices de la superficie estrictamente dentro del hueco (una zona de terreno rodeada por él).</summary>
        static bool HasZoneInside(TriMesh m, SurfaceHole h)
        {
            var ring = h.Loop.Select(v => new XYZ(m.X[v], m.Y[v], 0)).ToList();
            var own = new HashSet<int>(h.Loop);
            for (int v = 0; v < m.VertexCount; v++)
            {
                if (own.Contains(v) || m.TriangleOfVertex(v) < 0) continue;
                if (m.X[v] <= h.Bounds.MinX || m.X[v] >= h.Bounds.MaxX || m.Y[v] <= h.Bounds.MinY || m.Y[v] >= h.Bounds.MaxY) continue;
                if (SpotPlanner.PointInPolygon(ring, m.X[v], m.Y[v]) && DistanceToRing(ring, m.X[v], m.Y[v]) > 1e-9) return true;
            }
            return false;
        }

        /// <summary>Triangulación de un polígono simple antihorario por recorte de orejas, la mejor formada primero. Null si no se puede.</summary>
        static List<int[]> Ears(TriMesh m, List<int> polygon)
        {
            var p = new List<int>(polygon);
            var res = new List<int[]>();
            Func<int, int, int, int> orient = (a, b, c) => GeomPredicates.Orient2D(m.X[a], m.Y[a], m.X[b], m.Y[b], m.X[c], m.Y[c]);
            while (p.Count > 3)
            {
                int best = -1; double bestQ = -1;
                for (int i = 0; i < p.Count; i++)
                {
                    int a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                    if (orient(a, b, c) <= 0) continue;
                    bool free = true;
                    foreach (int q in p)
                        if (q != a && q != b && q != c && orient(a, b, q) >= 0 && orient(b, c, q) >= 0 && orient(c, a, q) >= 0) { free = false; break; }
                    if (!free) continue;
                    // lo que queda tiene que seguir teniendo área: no todos sus vértices alineados
                    var rest = p.Where((v, k) => k != i).ToList();
                    if (!rest.Skip(2).Any(v => orient(rest[0], rest[1], v) != 0)) continue;
                    double quality = Quality(m, a, b, c);
                    if (quality > bestQ) { bestQ = quality; best = i; }
                }
                if (best < 0) return null;
                res.Add(new[] { p[(best + p.Count - 1) % p.Count], p[best], p[(best + 1) % p.Count] });
                p.RemoveAt(best);
            }
            if (p.Count != 3 || orient(p[0], p[1], p[2]) <= 0) return null;
            res.Add(new[] { p[0], p[1], p[2] });
            return res;
        }

        static double Quality(TriMesh m, int a, int b, int c)
        {
            Func<int, int, double> d2 = (u, v) => (m.X[u] - m.X[v]) * (m.X[u] - m.X[v]) + (m.Y[u] - m.Y[v]) * (m.Y[u] - m.Y[v]);
            double area2 = Math.Abs((m.X[b] - m.X[a]) * (m.Y[c] - m.Y[a]) - (m.Y[b] - m.Y[a]) * (m.X[c] - m.X[a]));
            return area2 / (d2(a, b) + d2(b, c) + d2(c, a));
        }

        /// <summary>Criterio de Delaunay solo en las diagonales entre dos triángulos nuevos (desde <paramref name="first"/>): los que había no se tocan.</summary>
        static void ImproveNew(TriMesh m, int first)
        {
            bool changed = true;
            for (int pass = 0; changed && pass < 100; pass++)
            {
                changed = false;
                for (int t = first; t < m.TriangleCount; t++)
                    for (int i = 0; i < 3; i++)
                    {
                        int s = m.N[3 * t + i];
                        if (s < first || !m.CanFlip(t, i)) continue;
                        int u = m.V[3 * t + i], v = m.V[3 * t + (i + 1) % 3], w = m.V[3 * t + (i + 2) % 3];
                        int x = m.V[3 * s + (m.IndexOf(s, v) + 2) % 3];
                        if (GeomPredicates.InCircle(m.X[u], m.Y[u], m.X[v], m.Y[v], m.X[w], m.Y[w], m.X[x], m.Y[x]) <= 0) continue;
                        m.Flip(t, i);
                        changed = true;
                    }
            }
        }

        static double SignedArea(TriMesh m, int[] loop)
        {
            double a = 0, x0 = m.X[loop[0]], y0 = m.Y[loop[0]];
            for (int i = 0; i < loop.Length; i++)
            {
                int p = loop[i], q = loop[(i + 1) % loop.Length];
                a += (m.X[p] - x0) * (m.Y[q] - y0) - (m.X[q] - x0) * (m.Y[p] - y0);
            }
            return a / 2;
        }
    }
}
