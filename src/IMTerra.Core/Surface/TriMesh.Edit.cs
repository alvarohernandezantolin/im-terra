using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Resultado de localizar un punto en la malla.</summary>
    public enum LocateKind
    {
        /// <summary>Dentro de un triángulo.</summary>
        Inside,
        /// <summary>Sobre una arista (<see cref="Location.Index"/> es la posición de la arista en el triángulo).</summary>
        OnEdge,
        /// <summary>Sobre un vértice (<see cref="Location.Index"/> es la posición del vértice en el triángulo).</summary>
        OnVertex,
        /// <summary>Fuera de la malla.</summary>
        Outside
    }

    /// <summary>Posición de un punto respecto de la malla.</summary>
    public struct Location
    {
        public LocateKind Kind;
        public int Triangle;
        public int Index;
    }

    /// <summary>Operaciones locales de edición de la malla: localizar, insertar puntos, borrar vértices y triángulos.</summary>
    public sealed partial class TriMesh
    {
        // ---------- capacidad ----------

        void EnsureTriangleCapacity(int n)
        {
            if (V.Length >= 3 * n && N.Length >= 3 * n) return;   // Link deja N justo aunque V tenga holgura
            int cap = Math.Max(3 * n, V.Length + V.Length / 2 + 12);
            Array.Resize(ref V, cap);
            Array.Resize(ref N, cap);
        }

        /// <summary>Añade un vértice sin triángulos y devuelve su índice.</summary>
        public int AddVertex(double x, double y, double z)
        {
            if (VertexCount >= X.Length)
            {
                int cap = Math.Max(VertexCount + 1, X.Length + X.Length / 2 + 8);
                Array.Resize(ref X, cap); Array.Resize(ref Y, cap); Array.Resize(ref Z, cap);
            }
            if (_vt.Length < X.Length) Array.Resize(ref _vt, X.Length);
            X[VertexCount] = x; Y[VertexCount] = y; Z[VertexCount] = z; _vt[VertexCount] = -1;
            return VertexCount++;
        }

        int NewTriangle(int a, int b, int c)
        {
            EnsureTriangleCapacity(TriangleCount + 1);
            int t = TriangleCount++;
            V[3 * t] = a; V[3 * t + 1] = b; V[3 * t + 2] = c;
            N[3 * t] = N[3 * t + 1] = N[3 * t + 2] = -1;
            return t;
        }

        void SetTri(int t, int a, int b, int c, int nab, int nbc, int nca)
        {
            V[3 * t] = a; V[3 * t + 1] = b; V[3 * t + 2] = c;
            N[3 * t] = nab; N[3 * t + 1] = nbc; N[3 * t + 2] = nca;
            _vt[a] = t; _vt[b] = t; _vt[c] = t;
        }

        // ---------- localizar ----------

        /// <summary>
        /// Localiza el punto (x, y): dentro de un triángulo, sobre una arista, sobre un vértice o fuera de la malla. Recorre la malla
        /// desde el triángulo <paramref name="hint"/> y, si sale por un borde, comprueba todos los triángulos (la malla puede ser cóncava).
        /// </summary>
        public Location Locate(double x, double y, int hint)
        {
            if (TriangleCount == 0) return new Location { Kind = LocateKind.Outside, Triangle = -1 };
            int t = hint >= 0 && hint < TriangleCount ? hint : 0;
            for (int step = 0; step <= TriangleCount + 5; step++)
            {
                int move = -1;
                var r = Classify(t, x, y, out move);
                if (r.Kind != LocateKind.Outside) return r;
                if (move < 0 || N[3 * t + move] < 0) break;
                t = N[3 * t + move];
            }
            for (int s = 0; s < TriangleCount; s++)
            {
                int move;
                var r = Classify(s, x, y, out move);
                if (r.Kind != LocateKind.Outside) return r;
            }
            return new Location { Kind = LocateKind.Outside, Triangle = -1 };
        }

        Location Classify(int t, double x, double y, out int moveEdge)
        {
            moveEdge = -1;
            int zeros = 0, zeroEdge = -1;
            for (int i = 0; i < 3; i++)
            {
                int a = V[3 * t + i], b = V[3 * t + (i + 1) % 3];
                int o = GeomPredicates.Orient2D(X[a], Y[a], X[b], Y[b], x, y);
                if (o < 0) { moveEdge = i; return new Location { Kind = LocateKind.Outside, Triangle = t }; }
                if (o == 0) { zeros++; zeroEdge = i; }
            }
            if (zeros == 0) return new Location { Kind = LocateKind.Inside, Triangle = t };
            if (zeros == 1) return new Location { Kind = LocateKind.OnEdge, Triangle = t, Index = zeroEdge };
            // sobre dos aristas: el vértice común (el final de la primera, si son consecutivas)
            for (int i = 0; i < 3; i++)
            {
                int a = V[3 * t + i];
                if (X[a] == x && Y[a] == y) return new Location { Kind = LocateKind.OnVertex, Triangle = t, Index = i };
            }
            return new Location { Kind = LocateKind.Inside, Triangle = t };
        }

        /// <summary>Cota de la superficie en (x, y) por interpolación en el triángulo que lo contiene. Falso si queda fuera.</summary>
        public bool TryGetZ(double x, double y, out double z)
        {
            z = 0;
            var loc = Locate(x, y, TriangleCount > 0 ? TriangleCount - 1 : 0);
            if (loc.Kind == LocateKind.Outside) return false;
            int a = V[3 * loc.Triangle], b = V[3 * loc.Triangle + 1], c = V[3 * loc.Triangle + 2];
            double x0 = X[a], y0 = Y[a];
            double d = (X[b] - x0) * (Y[c] - y0) - (Y[b] - y0) * (X[c] - x0);
            if (d == 0) { z = Z[a]; return true; }
            double u = ((x - x0) * (Y[c] - y0) - (y - y0) * (X[c] - x0)) / d;
            double v = ((X[b] - x0) * (y - y0) - (Y[b] - y0) * (x - x0)) / d;
            z = Z[a] + u * (Z[b] - Z[a]) + v * (Z[c] - Z[a]);
            return true;
        }

        // ---------- insertar un punto ----------

        /// <summary>
        /// Inserta el punto (x, y, z) sin reconstruir la malla: lo localiza, divide el triángulo o la arista en que cae (las aristas con
        /// indicadores se dividen conservándolos) o, si está fuera, une el punto al borde visible, y restablece el criterio de Delaunay.
        /// Si ya hay un vértice a menos de <paramref name="tolerance"/> devuelve ese vértice y <paramref name="existing"/> es verdadero. Con <paramref name="legalize"/> falso no se intercambia ninguna diagonal (los triángulos nuevos son partes de los antiguos, sin cambiar la superficie).
        /// Lanza <see cref="SurfaceException"/> si el punto no se puede incorporar (por ejemplo, cae dentro de un hueco).
        /// </summary>
        public int InsertPoint(double x, double y, double z, double tolerance, out bool existing, bool legalize = true)
        {
            existing = false;
            var loc = Locate(x, y, TriangleCount > 0 ? TriangleCount - 1 : 0);
            if (loc.Kind != LocateKind.Outside)
            {
                // ¿Coincide con un vértice del triángulo?
                for (int i = 0; i < 3; i++)
                {
                    int v = V[3 * loc.Triangle + i];
                    double dx = X[v] - x, dy = Y[v] - y;
                    if (dx * dx + dy * dy <= tolerance * tolerance) { existing = true; return v; }
                }
            }
            int p;
            switch (loc.Kind)
            {
                case LocateKind.OnVertex:
                    existing = true;
                    return V[3 * loc.Triangle + loc.Index];
                case LocateKind.Inside:
                    p = AddVertex(x, y, z);
                    SplitTriangle(loc.Triangle, p);
                    break;
                case LocateKind.OnEdge:
                    p = AddVertex(x, y, z);
                    SplitEdge(loc.Triangle, loc.Index, p);
                    break;
                default:
                    p = InsertOutside(x, y, z);
                    break;
            }
            if (legalize) LegalizeAround(p);
            return p;
        }

        void SplitTriangle(int t, int p)
        {
            int a = V[3 * t], b = V[3 * t + 1], c = V[3 * t + 2];
            int nab = N[3 * t], nbc = N[3 * t + 1], nca = N[3 * t + 2];
            int t1 = NewTriangle(b, c, p), t2 = NewTriangle(c, a, p);
            SetTri(t, a, b, p, nab, t1, t2);
            SetTri(t1, b, c, p, nbc, t2, t);
            SetTri(t2, c, a, p, nca, t, t1);
            SetNeighbor(nbc, b, c, t1);
            SetNeighbor(nca, c, a, t2);
        }

        void SplitEdge(int t, int i, int p)
        {
            int u = V[3 * t + i], v = V[3 * t + (i + 1) % 3], w = V[3 * t + (i + 2) % 3];
            int nvw = N[3 * t + (i + 1) % 3], nwu = N[3 * t + (i + 2) % 3];
            int s = N[3 * t + i];
            int flags = GetEdgeFlags(u, v), layer = GetEdgeLayer(u, v);
            if (flags != 0 || layer >= 0)
            {
                RemoveEdgeFlags(u, v, int.MaxValue);
                SetEdgeLayer(u, v, -1);
                AddEdgeFlags(u, p, flags); AddEdgeFlags(p, v, flags);
                if (layer >= 0) { SetEdgeLayer(u, p, layer); SetEdgeLayer(p, v, layer); }
            }
            if (s < 0)
            {
                int t1b = NewTriangle(p, v, w);
                SetTri(t, u, p, w, -1, t1b, nwu);
                SetTri(t1b, p, v, w, -1, nvw, t);
                SetNeighbor(nvw, v, w, t1b);
                return;
            }
            int j = IndexOf(s, v);
            int x = V[3 * s + (j + 2) % 3];
            int nux = N[3 * s + (j + 1) % 3], nxv = N[3 * s + (j + 2) % 3];
            int t2 = NewTriangle(p, v, w), s2 = NewTriangle(p, u, x);
            SetTri(t, u, p, w, s2, t2, nwu);
            SetTri(t2, p, v, w, s, nvw, t);
            SetTri(s, v, p, x, t2, s2, nxv);
            SetTri(s2, p, u, x, t, nux, s);
            SetNeighbor(nvw, v, w, t2);
            SetNeighbor(nux, u, x, s2);
        }

        /// <summary>Inserta un punto fuera de la malla uniéndolo a las aristas de borde que ve.</summary>
        int InsertOutside(double x, double y, double z)
        {
            var visible = new List<int>();   // semiaristas de borde (3·t + i) a las que el punto queda a la derecha
            var border = new List<int>();
            for (int t = 0; t < TriangleCount; t++)
                for (int i = 0; i < 3; i++)
                    if (N[3 * t + i] < 0)
                    {
                        border.Add(3 * t + i);
                        int a = V[3 * t + i], b = V[3 * t + (i + 1) % 3];
                        if (GeomPredicates.Orient2D(X[a], Y[a], X[b], Y[b], x, y) < 0) visible.Add(3 * t + i);
                    }
            if (visible.Count == 0) throw new SurfaceException("El punto cae dentro de un hueco de la superficie: no se puede incorporar.");
            // Las uniones del punto con los extremos de las aristas visibles no pueden cortar otras aristas de borde
            foreach (int h in visible)
            {
                int a = V[3 * (h / 3) + h % 3], b = V[3 * (h / 3) + (h % 3 + 1) % 3];
                foreach (int g in border)
                {
                    int c = V[3 * (g / 3) + g % 3], d = V[3 * (g / 3) + (g % 3 + 1) % 3];
                    if (g == h || c == a || c == b || d == a || d == b) continue;
                    if (ProperCross(x, y, X[a], Y[a], c, d) || ProperCross(x, y, X[b], Y[b], c, d))
                        throw new SurfaceException("El punto no se puede unir a la superficie desde fuera sin cruzar otras zonas.");
                }
            }
            int p = AddVertex(x, y, z);
            var created = new List<int>();
            foreach (int h in visible)
            {
                int t = h / 3, i = h % 3;
                int a = V[3 * t + i], b = V[3 * t + (i + 1) % 3];
                int nt = NewTriangle(b, a, p);          // arista b→a pareja de la de borde a→b
                N[3 * nt] = t; N[3 * t + i] = nt;
                _vt[p] = nt; _vt[a] = _vt[a] >= 0 ? _vt[a] : nt; _vt[b] = _vt[b] >= 0 ? _vt[b] : nt;
                created.Add(nt);
            }
            // Unir entre sí los triángulos nuevos: la arista a→p de uno es pareja de p→b' del otro (b' = a)
            foreach (int t1 in created)
                foreach (int t2 in created)
                {
                    if (t1 == t2) continue;
                    // t1 = (b, a, p): aristas a→p (idx 1) y p→b (idx 2)
                    if (V[3 * t1 + 1] == V[3 * t2 + 0]) { N[3 * t1 + 1] = t2; N[3 * t2 + 2] = t1; }
                }
            return p;
        }

        static bool ProperCross2(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
        {
            int o1 = GeomPredicates.Orient2D(cx, cy, dx, dy, ax, ay), o2 = GeomPredicates.Orient2D(cx, cy, dx, dy, bx, by);
            int o3 = GeomPredicates.Orient2D(ax, ay, bx, by, cx, cy), o4 = GeomPredicates.Orient2D(ax, ay, bx, by, dx, dy);
            return o1 * o2 < 0 && o3 * o4 < 0;
        }

        bool ProperCross(double px, double py, double qx, double qy, int c, int d)
        {
            return ProperCross2(px, py, qx, qy, X[c], Y[c], X[d], Y[d]);
        }

        // ---------- criterio de Delaunay ----------

        /// <summary>Restablece el criterio de Delaunay alrededor del vértice recién insertado.</summary>
        void LegalizeAround(int p)
        {
            LegalizeTriangles(TrianglesAround(p));
        }

        /// <summary>Intercambia las diagonales que no cumplen el criterio de Delaunay, empezando por las aristas de estos triángulos. Las aristas con indicadores no se tocan.</summary>
        public void LegalizeTriangles(IEnumerable<int> start)
        {
            var stack = new Stack<int>();
            foreach (int t in start) for (int i = 0; i < 3; i++) stack.Push(3 * t + i);
            int guard = 0, limit = 50 * (stack.Count + 100) + 4 * TriangleCount;
            while (stack.Count > 0)
            {
                if (guard++ > limit) break;
                int h = stack.Pop();
                int t = h / 3, i = h % 3;
                if (t >= TriangleCount) continue;
                int s = N[3 * t + i];
                if (s < 0) continue;
                int u = V[3 * t + i], v = V[3 * t + (i + 1) % 3], w = V[3 * t + (i + 2) % 3];
                if (GetEdgeFlags(u, v) != 0) continue;
                int j = IndexOf(s, v);
                if (j < 0) continue;
                int xv = V[3 * s + (j + 2) % 3];
                if (GeomPredicates.InCircle(X[u], Y[u], X[v], Y[v], X[w], Y[w], X[xv], Y[xv]) > 0 && Flip(t, i))
                {
                    // t = (u, x, w), s = (x, v, w): se revisan sus aristas exteriores
                    stack.Push(3 * t); stack.Push(3 * t + 2);
                    stack.Push(3 * s); stack.Push(3 * s + 1);
                }
            }
        }

        // ---------- borrar ----------

        /// <summary>Borra el triángulo t (la superficie debe seguir siendo una malla válida; lo comprueba quien llama).</summary>
        public void DeleteTriangle(int t)
        {
            RemoveTriangles(k => k == t);
            RemoveUnusedVertices();
            PruneEdgeData();
        }

        /// <summary>Borra los triángulos de uno y otro lado de la arista a–b. Falso si a–b no es arista.</summary>
        public bool DeleteEdgeTriangles(int a, int b)
        {
            int t, i;
            if (!(FindEdge(a, b, out t, out i) || FindEdge(b, a, out t, out i))) return false;
            int s = N[3 * t + i];
            RemoveTriangles(k => k == t || k == s);
            RemoveUnusedVertices();
            PruneEdgeData();
            return true;
        }

        /// <summary>
        /// Borra el vértice v y retriangula su entorno (triangulación de la cavidad por orejas y criterio de Delaunay). Si el vértice es del
        /// borde, la cavidad se cierra con el segmento que une sus dos vecinos del borde cuando eso es posible; si no, solo se quitan sus
        /// triángulos. Devuelve falso, sin cambios, si el vértice es extremo de una arista con indicadores.
        /// </summary>
        public bool DeleteVertex(int v, out string reason)
        {
            reason = null;
            if (IsPinch(v)) { reason = "El vértice une dos zonas de la superficie por un solo punto: no se puede borrar."; return false; }
            var fan = TrianglesAround(v);
            if (fan.Count == 0) { reason = "El vértice no pertenece a ningún triángulo."; return false; }
            var next = new Dictionary<int, int>();       // a → b: arista opuesta a v en el triángulo (v, a, b)
            var outside = new Dictionary<long, int>();   // (a, b) → triángulo vecino fuera del abanico
            foreach (int t in fan)
            {
                int i = IndexOf(t, v);
                int a = V[3 * t + (i + 1) % 3], b = V[3 * t + (i + 2) % 3];
                if (GetEdgeFlags(v, a) != 0 || GetEdgeFlags(v, b) != 0) { reason = "El vértice es extremo de una línea de rotura, contorno o isla: borre antes esa línea."; return false; }
                next[a] = b;
            }
            // Cadena de vértices del anillo: si algún vértice no es final de otro, el abanico está abierto
            var targets = new HashSet<int>(next.Values);
            int start = -1;
            foreach (int a in next.Keys) if (!targets.Contains(a)) { start = a; break; }
            bool open = start >= 0;
            if (!open) foreach (int a in next.Keys) { start = a; break; }
            var ring = new List<int>();
            int cur = start;
            for (int g = 0; g <= next.Count; g++)
            {
                ring.Add(cur);
                int nx;
                if (!next.TryGetValue(cur, out nx)) break;
                if (nx == start) break;
                cur = nx;
            }
            // Con el abanico abierto, el anillo termina en el último vecino (que no tiene arista siguiente): se añade su final
            if (open)
            {
                int last = ring[ring.Count - 1];
                int endv;
                if (next.TryGetValue(last, out endv)) ring.Add(endv);
            }
            if (ring.Count < 3) { reason = "El entorno del vértice no se puede retriangular."; return false; }

            var cavity = TriangulatePolygon(ring);
            var inFan = new HashSet<int>(fan);
            int before = TriangleCount;
            if (cavity != null)
                foreach (var tri in cavity) NewTriangle(tri[0], tri[1], tri[2]);
            RemoveTriangles(k => k < before && inFan.Contains(k));
            RemoveUnusedVertices();   // quita el vértice borrado: los índices mayores bajan una posición
            PruneEdgeData();
            var touch = new HashSet<int>();
            foreach (int r in ring)
            {
                int r2 = r > v ? r - 1 : r;
                foreach (int t in TrianglesAround(r2)) touch.Add(t);
            }
            LegalizeTriangles(touch);
            return true;
        }

        /// <summary>Triangula un polígono simple en sentido antihorario por recorte de orejas, eligiendo la oreja mejor formada. Null si no se puede.</summary>
        List<int[]> TriangulatePolygon(List<int> poly)
        {
            var p = new List<int>(poly);
            var res = new List<int[]>();
            int guard = 0;
            while (p.Count > 3 && guard++ < 10000)
            {
                int best = -1; double bestQ = -1;
                for (int i = 0; i < p.Count; i++)
                {
                    int a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                    if (GeomPredicates.Orient2D(X[a], Y[a], X[b], Y[b], X[c], Y[c]) <= 0) continue;
                    bool ok = true;
                    for (int k = 0; k < p.Count && ok; k++)
                    {
                        int q = p[k];
                        if (q == a || q == b || q == c) continue;
                        if (InTriangle(a, b, c, q)) ok = false;
                    }
                    if (!ok) continue;
                    double qual = Quality(a, b, c);
                    if (qual > bestQ) { bestQ = qual; best = i; }
                }
                if (best < 0) return null;
                int pa = p[(best + p.Count - 1) % p.Count], pb = p[best], pc = p[(best + 1) % p.Count];
                res.Add(new[] { pa, pb, pc });
                p.RemoveAt(best);
            }
            if (p.Count == 3)
            {
                if (GeomPredicates.Orient2D(X[p[0]], Y[p[0]], X[p[1]], Y[p[1]], X[p[2]], Y[p[2]]) <= 0) return null;
                res.Add(new[] { p[0], p[1], p[2] });
            }
            return res;
        }

        /// <summary>El punto q está dentro o sobre el borde del triángulo (a, b, c) antihorario.</summary>
        bool InTriangle(int a, int b, int c, int q)
        {
            return GeomPredicates.Orient2D(X[a], Y[a], X[b], Y[b], X[q], Y[q]) >= 0 &&
                   GeomPredicates.Orient2D(X[b], Y[b], X[c], Y[c], X[q], Y[q]) >= 0 &&
                   GeomPredicates.Orient2D(X[c], Y[c], X[a], Y[a], X[q], Y[q]) >= 0;
        }

        /// <summary>Calidad de un triángulo: 4·√3·área / suma de los cuadrados de los lados (1 = equilátero).</summary>
        double Quality(int a, int b, int c)
        {
            double ab = D2(a, b), bc = D2(b, c), ca = D2(c, a);
            double area2 = Math.Abs((X[b] - X[a]) * (Y[c] - Y[a]) - (Y[b] - Y[a]) * (X[c] - X[a]));
            return 2 * Math.Sqrt(3) * area2 / (ab + bc + ca);
        }

        double D2(int a, int b)
        {
            double dx = X[a] - X[b], dy = Y[a] - Y[b];
            return dx * dx + dy * dy;
        }
    }
}
