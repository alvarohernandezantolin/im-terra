using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Fuerza segmentos como aristas de una triangulación de Delaunay ya construida (triangulación de Delaunay restringida):
    /// se buscan las aristas que corta el segmento, se eliminan por intercambios de diagonal y se restablece el criterio de Delaunay
    /// en las aristas nuevas. No añade vértices: un segmento que pasa por otros vértices se divide en ellos.
    /// </summary>
    public static class ConstrainedTriangulator
    {
        /// <summary>
        /// Convierte el segmento a–b en arista de la malla y le añade los indicadores <paramref name="flags"/> (por ejemplo
        /// <see cref="TriMesh.EdgeBreak"/>). Si pasa por otros vértices, cada tramo queda como arista. Si cruza una arista que ya tiene
        /// indicadores lanza <see cref="SurfaceException"/> y la malla queda sin cambios.
        /// </summary>
        public static void InsertSegment(TriMesh m, int a, int b, int flags, int layer = -1)
        {
            if (a == b) return;
            if (a < 0 || b < 0 || a >= m.VertexCount || b >= m.VertexCount) throw new SurfaceException("Segmento con un vértice que no existe.");
            int t, i;
            if (m.FindEdge(a, b, out t, out i) || m.FindEdge(b, a, out t, out i)) { m.AddEdgeFlags(a, b, flags); if (layer >= 0) m.SetEdgeLayer(a, b, layer); return; }

            // Recorrido desde a hasta b: lista de aristas cortadas o un vértice intermedio sobre el segmento
            var crossed = new List<int[]>();
            int through;
            Walk(m, a, b, crossed, out through);
            if (through >= 0)
            {
                InsertSegment(m, a, through, flags, layer);
                InsertSegment(m, through, b, flags, layer);
                return;
            }

            // Hay que cortar aristas: ninguna puede tener indicadores
            foreach (var e in crossed)
                if (m.GetEdgeFlags(e[0], e[1]) != 0)
                    throw new SurfaceException("Dos líneas (rotura, contorno o isla) se cruzan cerca de (" + Fmt(m.X[e[0]]) + "; " + Fmt(m.Y[e[0]]) + "). Divídalas en el cruce o corríjalas.");

            // Intercambio de diagonales hasta que desaparecen las aristas cortadas
            var queue = new Queue<int[]>(crossed);
            var created = new List<int[]>();
            int guard = 0, limit = 50 * crossed.Count + 1000;
            while (queue.Count > 0)
            {
                if (guard++ > limit) throw new SurfaceException("No se pudo forzar un segmento en la triangulación (caso degenerado).");
                int[] e = queue.Dequeue();
                if (!FindUndirected(m, e[0], e[1], out t, out i)) throw new SurfaceException("Triangulación inconsistente al forzar un segmento.");
                if (!m.CanFlip(t, i)) { queue.Enqueue(e); continue; }
                int s = m.N[3 * t + i];
                int u = m.V[3 * t + i], v = m.V[3 * t + (i + 1) % 3], w = m.V[3 * t + (i + 2) % 3];
                int j = m.IndexOf(s, v);
                int x = m.V[3 * s + (j + 2) % 3];
                m.Flip(t, i);
                int sw = GeomPredicates.Orient2D(m.X[a], m.Y[a], m.X[b], m.Y[b], m.X[w], m.Y[w]);
                int sx = GeomPredicates.Orient2D(m.X[a], m.Y[a], m.X[b], m.Y[b], m.X[x], m.Y[x]);
                var ne = new[] { w, x };
                if (sw * sx < 0) queue.Enqueue(ne); else created.Add(ne);
            }

            if (!(m.FindEdge(a, b, out t, out i) || m.FindEdge(b, a, out t, out i)))
                throw new SurfaceException("No se pudo forzar un segmento en la triangulación.");
            m.AddEdgeFlags(a, b, flags);
            if (layer >= 0) m.SetEdgeLayer(a, b, layer);

            // Restablecer el criterio de Delaunay en las aristas nuevas (las que tienen indicadores no se tocan)
            bool changed = true;
            int pass = 0;
            while (changed && pass++ < 100)
            {
                changed = false;
                for (int k = 0; k < created.Count; k++)
                {
                    int[] e = created[k];
                    if (!FindUndirected(m, e[0], e[1], out t, out i)) continue;
                    int s = m.N[3 * t + i];
                    if (s < 0 || m.GetEdgeFlags(e[0], e[1]) != 0) continue;
                    int u = m.V[3 * t + i], v = m.V[3 * t + (i + 1) % 3], w = m.V[3 * t + (i + 2) % 3];
                    int j = m.IndexOf(s, v);
                    int x = m.V[3 * s + (j + 2) % 3];
                    if (GeomPredicates.InCircle(m.X[u], m.Y[u], m.X[v], m.Y[v], m.X[w], m.Y[w], m.X[x], m.Y[x]) > 0 && m.CanFlip(t, i))
                    {
                        m.Flip(t, i);
                        created[k] = new[] { w, x };
                        changed = true;
                    }
                }
            }
        }

        /// <summary>
        /// Recorre los triángulos que atraviesa el segmento a→b. Rellena las aristas cortadas (pares de vértices) o, si el segmento pasa
        /// exactamente por un vértice, devuelve ese vértice en <paramref name="through"/> (−1 si no).
        /// </summary>
        static void Walk(TriMesh m, int a, int b, List<int[]> crossed, out int through)
        {
            through = -1;
            double ax = m.X[a], ay = m.Y[a], bx = m.X[b], by = m.Y[b];

            // Triángulo del abanico de a por cuyo ángulo sale el segmento
            int ct = -1, ce = -1, L = -1, R = -1;
            foreach (int t in m.TrianglesAround(a))
            {
                int i = m.IndexOf(t, a);
                int p = m.V[3 * t + (i + 1) % 3], q = m.V[3 * t + (i + 2) % 3];
                int op = GeomPredicates.Orient2D(ax, ay, m.X[p], m.Y[p], bx, by);
                int oq = GeomPredicates.Orient2D(ax, ay, m.X[q], m.Y[q], bx, by);
                if (op == 0 && Dot(ax, ay, m.X[p], m.Y[p], bx, by) > 0) { through = p; return; }
                if (oq == 0 && Dot(ax, ay, m.X[q], m.Y[q], bx, by) > 0) { through = q; return; }
                if (op > 0 && oq < 0) { ct = t; ce = (i + 1) % 3; R = p; L = q; break; }
            }
            if (ct < 0) throw new SurfaceException("El segmento sale de la superficie (un extremo queda fuera de la triangulación).");

            for (int guard = 0; guard <= 4 * m.TriangleCount + 8; guard++)
            {
                crossed.Add(new[] { L, R });
                int s = m.N[3 * ct + ce];
                if (s < 0) throw new SurfaceException("El segmento sale de la superficie.");
                // En s la arista es R→L ... (recorrida en sentido contrario); el tercer vértice es r
                int j = m.IndexOf(s, m.V[3 * ct + (ce + 1) % 3]);
                int r = m.V[3 * s + (j + 2) % 3];
                if (r == b) return;
                int o = GeomPredicates.Orient2D(ax, ay, bx, by, m.X[r], m.Y[r]);
                if (o == 0) { crossed.Clear(); through = r; return; }
                int other;
                if (o > 0) { other = R; L = r; } else { other = L; R = r; }
                // Arista r–other dentro de s
                int k = -1;
                for (int e = 0; e < 3; e++)
                {
                    int e0 = m.V[3 * s + e], e1 = m.V[3 * s + (e + 1) % 3];
                    if ((e0 == r && e1 == other) || (e0 == other && e1 == r)) { k = e; break; }
                }
                if (k < 0) throw new SurfaceException("Triangulación inconsistente al recorrer un segmento.");
                ct = s; ce = k;
            }
            throw new SurfaceException("No se pudo recorrer un segmento (caso degenerado).");
        }

        /// <summary>Producto escalar de (a→p) por (a→b).</summary>
        static double Dot(double ax, double ay, double px, double py, double bx, double by)
        {
            return (px - ax) * (bx - ax) + (py - ay) * (by - ay);
        }

        static bool FindUndirected(TriMesh m, int u, int v, out int t, out int i)
        {
            return m.FindEdge(u, v, out t, out i) || m.FindEdge(v, u, out t, out i);
        }

        static string Fmt(double d)
        {
            return d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
