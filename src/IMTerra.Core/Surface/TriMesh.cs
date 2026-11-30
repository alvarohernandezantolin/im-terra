using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Error de la creación, lectura, escritura o edición de superficies triangulares (mensaje en castellano; sin resultado parcial).</summary>
    public class SurfaceException : Exception
    {
        /// <summary>Verdadero si el usuario canceló el proceso (no es un fallo).</summary>
        public bool Cancelled { get; private set; }

        public SurfaceException(string message) : base(message) { }

        public SurfaceException(string message, bool cancelled) : base(message) { Cancelled = cancelled; }
    }

    /// <summary>Capa de líneas de rotura (nombre y color AutoCAD) de la tabla de capas del .SUP.</summary>
    public class BreakLayer
    {
        public string Name;
        public int Color = 7;
    }

    /// <summary>
    /// Malla triangular con topología: vértices, triángulos <b>antihorarios</b> y el triángulo vecino a través de cada arista, más
    /// indicadores por arista (rotura, contorno, isla). Es la estructura común de la creación con roturas, la edición y la escritura del
    /// <c>.SUP</c> (spec 005). Sin dependencias de CAD.
    /// </summary>
    /// <remarks>
    /// Los triángulos son tripletas <c>V[3t], V[3t+1], V[3t+2]</c>; <c>N[3t+i]</c> es el triángulo al otro lado de la arista
    /// <c>V[3t+i] → V[3t+(i+1)%3]</c> (−1 si es borde de la malla).
    /// </remarks>
    public sealed partial class TriMesh
    {
        /// <summary>Arista de línea de rotura.</summary>
        public const int EdgeBreak = 1;
        /// <summary>Arista del contorno de la superficie.</summary>
        public const int EdgeContour = 2;
        /// <summary>Arista de una isla (hueco interior).</summary>
        public const int EdgeIsland = 4;

        public double[] X, Y, Z;
        public int VertexCount;
        public int[] V;
        public int[] N;
        public int TriangleCount;

        int[] _vt; // un triángulo incidente en cada vértice (−1 si no tiene)
        HashSet<int> _pinch = new HashSet<int>(); // vértices que unen dos zonas por un solo punto (varios abanicos); los calcula Link
        Dictionary<long, int> _flags = new Dictionary<long, int>(LongKeyComparer.Instance);
        Dictionary<long, int> _layerOf = new Dictionary<long, int>(LongKeyComparer.Instance);

        /// <summary>Vértices con la cota bloqueada: «cambiar cotas» no los modifica.</summary>
        public HashSet<int> LockedZ = new HashSet<int>();

        /// <summary>Capas de rotura (nombre y color) a las que se refieren las aristas de rotura.</summary>
        public List<BreakLayer> Layers = new List<BreakLayer>();

        TriMesh() { }

        // ---------- construcción ----------

        /// <summary>Crea la malla a partir de coordenadas y triángulos (se copian). Los triángulos horarios se reorientan.</summary>
        public static TriMesh FromTriangles(double[] x, double[] y, double[] z, int[] tris)
        {
            if (x == null || y == null || z == null || tris == null || x.Length != y.Length || x.Length != z.Length)
                throw new SurfaceException("Datos de la malla incoherentes.");
            if (tris.Length % 3 != 0) throw new SurfaceException("La lista de triángulos no es múltiplo de 3.");
            var m = new TriMesh();
            m.VertexCount = x.Length;
            m.X = (double[])x.Clone(); m.Y = (double[])y.Clone(); m.Z = (double[])z.Clone();
            m.V = (int[])tris.Clone();
            m.TriangleCount = tris.Length / 3;
            for (int i = 0; i < m.V.Length; i++)
                if (m.V[i] < 0 || m.V[i] >= m.VertexCount) throw new SurfaceException("Un triángulo usa un vértice que no existe.");
            for (int t = 0; t < m.TriangleCount; t++)
            {
                int a = m.V[3 * t], b = m.V[3 * t + 1], c = m.V[3 * t + 2];
                if (GeomPredicates.Orient2D(m.X[a], m.Y[a], m.X[b], m.Y[b], m.X[c], m.Y[c]) < 0) { m.V[3 * t + 1] = c; m.V[3 * t + 2] = b; }
            }
            m.Link();
            return m;
        }

        /// <summary>Crea la malla a partir de una superficie TIN.</summary>
        public static TriMesh FromTin(Tin tin)
        {
            if (tin == null) throw new SurfaceException("No hay superficie.");
            return FromTriangles(tin.X, tin.Y, tin.Z, tin.T);
        }

        /// <summary>Convierte la malla en una superficie TIN (copia).</summary>
        public Tin ToTin()
        {
            var x = new double[VertexCount]; var y = new double[VertexCount]; var z = new double[VertexCount];
            Array.Copy(X, x, VertexCount); Array.Copy(Y, y, VertexCount); Array.Copy(Z, z, VertexCount);
            var t = new int[3 * TriangleCount];
            Array.Copy(V, t, t.Length);
            return new Tin(x, y, z, t);
        }

        /// <summary>Copia independiente (para instantáneas de «deshacer»).</summary>
        public TriMesh Clone()
        {
            var m = new TriMesh();
            m.VertexCount = VertexCount; m.TriangleCount = TriangleCount;
            m.X = (double[])X.Clone(); m.Y = (double[])Y.Clone(); m.Z = (double[])Z.Clone();
            m.V = (int[])V.Clone(); m.N = (int[])N.Clone(); m._vt = (int[])_vt.Clone();
            m._flags = new Dictionary<long, int>(_flags, LongKeyComparer.Instance);
            m._layerOf = new Dictionary<long, int>(_layerOf, LongKeyComparer.Instance);
            m.LockedZ = new HashSet<int>(LockedZ);
            m._pinch = new HashSet<int>(_pinch);
            foreach (var l in Layers) m.Layers.Add(new BreakLayer { Name = l.Name, Color = l.Color });
            return m;
        }

        /// <summary>Recalcula los vecinos de todos los triángulos a partir de sus vértices.</summary>
        public void Link()
        {
            N = new int[3 * TriangleCount];
            _vt = new int[VertexCount];
            for (int i = 0; i < _vt.Length; i++) _vt[i] = -1;
            var dir = new Dictionary<long, int>(3 * TriangleCount, LongKeyComparer.Instance);
            for (int t = 0; t < TriangleCount; t++)
                for (int i = 0; i < 3; i++)
                {
                    int a = V[3 * t + i], b = V[3 * t + (i + 1) % 3];
                    if (a == b) throw new SurfaceException("Un triángulo tiene un vértice repetido.");
                    long key = DirKey(a, b);
                    if (dir.ContainsKey(key)) throw new SurfaceException("Dos triángulos recorren la misma arista en el mismo sentido (malla no válida).");
                    dir[key] = 3 * t + i;
                    _vt[a] = t;
                }
            for (int h = 0; h < 3 * TriangleCount; h++)
            {
                int t = h / 3, i = h % 3;
                int a = V[3 * t + i], b = V[3 * t + (i + 1) % 3];
                int other;
                N[h] = dir.TryGetValue(DirKey(b, a), out other) ? other / 3 : -1;
            }
            // Un vértice del borde con un solo abanico tiene una única arista de borde que sale de él
            _pinch = new HashSet<int>();
            var outgoing = new HashSet<int>();
            for (int h = 0; h < 3 * TriangleCount; h++)
                if (N[h] < 0 && !outgoing.Add(V[h])) _pinch.Add(V[h]);
        }

        static long DirKey(int a, int b) { return ((long)a << 32) | (uint)b; }
        static long EdgeKey(int a, int b) { return a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; }

        /// <summary>Añade triángulos antihorarios entre vértices que ya existen y recalcula los vecinos.</summary>
        public void AddTriangles(IList<int[]> tris)
        {
            if (tris == null || tris.Count == 0) return;
            EnsureTriangleCapacity(TriangleCount + tris.Count);
            foreach (var t in tris) NewTriangle(t[0], t[1], t[2]);
            Link();
        }

        // ---------- eliminación ----------

        /// <summary>Elimina los triángulos para los que <paramref name="remove"/> devuelve verdadero y recalcula los vecinos. Devuelve cuántos quitó.</summary>
        public int RemoveTriangles(Func<int, bool> remove)
        {
            var keep = new List<int>(V.Length);
            int removed = 0;
            for (int t = 0; t < TriangleCount; t++)
            {
                if (remove(t)) { removed++; continue; }
                keep.Add(V[3 * t]); keep.Add(V[3 * t + 1]); keep.Add(V[3 * t + 2]);
            }
            if (removed == 0) return 0;
            V = keep.ToArray();
            TriangleCount = V.Length / 3;
            Link();
            return removed;
        }

        /// <summary>Quita los vértices que ningún triángulo usa (renumera los demás y los indicadores de arista). Devuelve cuántos quitó.</summary>
        public int RemoveUnusedVertices()
        {
            var map = new int[VertexCount];
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            for (int i = 0; i < 3 * TriangleCount; i++) map[V[i]] = 0;
            int n = 0;
            for (int i = 0; i < VertexCount; i++) if (map[i] == 0) map[i] = n++;
            int removed = VertexCount - n;
            if (removed == 0) return 0;
            var x = new double[n]; var y = new double[n]; var z = new double[n];
            for (int i = 0; i < VertexCount; i++)
                if (map[i] >= 0) { x[map[i]] = X[i]; y[map[i]] = Y[i]; z[map[i]] = Z[i]; }
            for (int i = 0; i < 3 * TriangleCount; i++) V[i] = map[V[i]];
            var flags = new Dictionary<long, int>();
            foreach (var kv in _flags)
            {
                int a = map[(int)(kv.Key >> 32)], b = map[(int)(kv.Key & 0xFFFFFFFFL)];
                if (a >= 0 && b >= 0) flags[EdgeKey(a, b)] = kv.Value;
            }
            _flags = flags;
            var layers = new Dictionary<long, int>();
            foreach (var kv in _layerOf)
            {
                int a = map[(int)(kv.Key >> 32)], b = map[(int)(kv.Key & 0xFFFFFFFFL)];
                if (a >= 0 && b >= 0) layers[EdgeKey(a, b)] = kv.Value;
            }
            _layerOf = layers;
            var locked = new HashSet<int>();
            foreach (int lv in LockedZ) if (lv < map.Length && map[lv] >= 0) locked.Add(map[lv]);
            LockedZ = locked;
            X = x; Y = y; Z = z; VertexCount = n;
            Link();
            return removed;
        }

        // ---------- indicadores de arista ----------

        /// <summary>Indicadores de la arista a–b (0 si no tiene).</summary>
        public int GetEdgeFlags(int a, int b)
        {
            int f;
            return _flags.TryGetValue(EdgeKey(a, b), out f) ? f : 0;
        }

        /// <summary>Añade indicadores a la arista a–b.</summary>
        public void AddEdgeFlags(int a, int b, int flags)
        {
            long k = EdgeKey(a, b);
            int f;
            _flags.TryGetValue(k, out f);
            _flags[k] = f | flags;
        }

        /// <summary>Quita indicadores de la arista a–b.</summary>
        public void RemoveEdgeFlags(int a, int b, int flags)
        {
            long k = EdgeKey(a, b);
            int f;
            if (!_flags.TryGetValue(k, out f)) return;
            f &= ~flags;
            if (f == 0) _flags.Remove(k); else _flags[k] = f;
        }

        /// <summary>Índice (en <see cref="Layers"/>) de la capa de rotura de la arista a–b, o −1 si no tiene.</summary>
        public int GetEdgeLayer(int a, int b)
        {
            int l;
            return _layerOf.TryGetValue(EdgeKey(a, b), out l) ? l : -1;
        }

        /// <summary>Asigna la capa de rotura de la arista a–b (−1 la quita).</summary>
        public void SetEdgeLayer(int a, int b, int layer)
        {
            if (layer < 0) _layerOf.Remove(EdgeKey(a, b)); else _layerOf[EdgeKey(a, b)] = layer;
        }

        /// <summary>Devuelve el índice de la capa con ese nombre, añadiéndola si no existe.</summary>
        public int LayerIndex(string name, int color)
        {
            for (int i = 0; i < Layers.Count; i++) if (string.Equals(Layers[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
            Layers.Add(new BreakLayer { Name = name, Color = color });
            return Layers.Count - 1;
        }

        /// <summary>Quita de todas las aristas los bits de indicador de <paramref name="mask"/> (las que se quedan sin indicadores se borran).</summary>
        public void ClearEdgeFlagBits(int mask)
        {
            var keys = new List<long>(_flags.Keys);
            foreach (var k in keys)
            {
                int f = _flags[k] & ~mask;
                if (f == 0) _flags.Remove(k); else _flags[k] = f;
            }
        }

        /// <summary>Quita los indicadores y capas de aristas que ya no existen en la malla (tras eliminar triángulos).</summary>
        public void PruneEdgeData()
        {
            var exist = new HashSet<long>();
            for (int t = 0; t < TriangleCount; t++)
                for (int i = 0; i < 3; i++) exist.Add(EdgeKey(V[3 * t + i], V[3 * t + (i + 1) % 3]));
            var dead = new List<long>();
            foreach (var k in _flags.Keys) if (!exist.Contains(k)) dead.Add(k);
            foreach (var k in dead) _flags.Remove(k);
            dead.Clear();
            foreach (var k in _layerOf.Keys) if (!exist.Contains(k)) dead.Add(k);
            foreach (var k in dead) _layerOf.Remove(k);
        }

        /// <summary>Número de aristas con algún indicador.</summary>
        public int FlaggedEdgeCount { get { return _flags.Count; } }

        /// <summary>Aristas con algún indicador: pares (a, b) con a &lt; b y su valor.</summary>
        public List<int[]> FlaggedEdges()
        {
            var l = new List<int[]>(_flags.Count);
            foreach (var kv in _flags) l.Add(new[] { (int)(kv.Key >> 32), (int)(kv.Key & 0xFFFFFFFFL), kv.Value });
            l.Sort((p, q) => p[0] != q[0] ? p[0].CompareTo(q[0]) : p[1].CompareTo(q[1]));
            return l;
        }

        // ---------- consultas ----------

        /// <summary>Un triángulo que contiene el vértice v, o −1.</summary>
        public int TriangleOfVertex(int v) { return _vt[v]; }

        /// <summary>
        /// El vértice une dos zonas de la malla por un solo punto (tiene varios abanicos de triángulos): dos huecos, o un hueco y el borde,
        /// que se tocan. el programa de referencia genera superficies así al triangular mallas con zonas sin dato (spec 046, RF-7).
        /// </summary>
        public bool IsPinch(int v) { return _pinch.Contains(v); }

        /// <summary>Número de vértices que unen dos zonas por un solo punto.</summary>
        public int PinchCount { get { return _pinch.Count; } }

        /// <summary>Posición (0-2) del vértice v en el triángulo t, o −1.</summary>
        public int IndexOf(int t, int v)
        {
            for (int i = 0; i < 3; i++) if (V[3 * t + i] == v) return i;
            return -1;
        }

        /// <summary>Busca la arista a–b: triángulo y posición donde se recorre a → b. Falso si no es arista de la malla.</summary>
        public bool FindEdge(int a, int b, out int tri, out int index)
        {
            if (FindEdgeInFan(a, b, out tri, out index)) return true;
            if (!_pinch.Contains(a)) return false;
            // La pinza tiene otros abanicos a los que no se llega girando: se miran todos los triángulos
            for (int t = 0; t < TriangleCount; t++)
            {
                int i = IndexOf(t, a);
                if (i >= 0 && V[3 * t + (i + 1) % 3] == b) { tri = t; index = i; return true; }
            }
            return false;
        }

        bool FindEdgeInFan(int a, int b, out int tri, out int index)
        {
            tri = -1; index = -1;
            int t0 = _vt[a];
            if (t0 < 0) return false;
            // Se gira alrededor de a en los dos sentidos
            int t = t0;
            for (int guard = 0; guard <= TriangleCount; guard++)
            {
                int i = IndexOf(t, a);
                if (V[3 * t + (i + 1) % 3] == b) { tri = t; index = i; return true; }
                if (V[3 * t + (i + 2) % 3] == b)
                {
                    // la arista b → a está en t: su pareja es a → b
                    int s = N[3 * t + (i + 2) % 3];
                    if (s < 0) { return false; }
                    tri = s; index = IndexOf(s, a); return true;
                }
                int nb = N[3 * t + i];
                if (nb < 0) break;
                t = nb;
                if (t == t0) return false;
            }
            // sentido contrario
            t = t0;
            for (int guard = 0; guard <= TriangleCount; guard++)
            {
                int i = IndexOf(t, a);
                int nb = N[3 * t + (i + 2) % 3];
                if (nb < 0) return false;
                t = nb;
                int j = IndexOf(t, a);
                if (V[3 * t + (j + 1) % 3] == b) { tri = t; index = j; return true; }
                if (V[3 * t + (j + 2) % 3] == b)
                {
                    int s = N[3 * t + (j + 2) % 3];
                    if (s < 0) return false;
                    tri = s; index = IndexOf(s, a); return true;
                }
                if (t == t0) return false;
            }
            return false;
        }

        /// <summary>Triángulos que rodean el vértice v (en orden antihorario cuando el abanico es abierto; cualquier orden si no).</summary>
        public List<int> TrianglesAround(int v)
        {
            var res = new List<int>();
            if (_pinch.Contains(v))
            {
                for (int k = 0; k < TriangleCount; k++) if (IndexOf(k, v) >= 0) res.Add(k);
                return res;
            }
            int t0 = _vt[v];
            if (t0 < 0) return res;
            res.Add(t0);
            int t = t0;
            bool closed = false;
            for (int g = 0; g <= TriangleCount; g++)
            {
                int i = IndexOf(t, v);
                int nb = N[3 * t + i]; // a través de la arista v → siguiente
                if (nb < 0) break;
                if (nb == t0) { closed = true; break; }
                res.Add(nb);
                t = nb;
            }
            if (closed) return res;
            t = t0;
            for (int g = 0; g <= TriangleCount; g++)
            {
                int i = IndexOf(t, v);
                int nb = N[3 * t + (i + 2) % 3]; // a través de la arista anterior → v
                if (nb < 0 || nb == t0) break;
                res.Add(nb);
                t = nb;
            }
            return res;
        }

        /// <summary>Número de aristas distintas.</summary>
        public int EdgeCount()
        {
            int border = 0;
            for (int h = 0; h < 3 * TriangleCount; h++) if (N[h] < 0) border++;
            return (3 * TriangleCount + border) / 2;
        }

        // ---------- intercambio de diagonal ----------

        /// <summary>
        /// Indica si se puede intercambiar la arista i del triángulo t: tiene triángulo vecino, el cuadrilátero es estrictamente convexo
        /// y la arista no tiene indicadores (rotura, contorno o isla).
        /// </summary>
        public bool CanFlip(int t, int i)
        {
            int s = N[3 * t + i];
            if (s < 0) return false;
            int u = V[3 * t + i], v = V[3 * t + (i + 1) % 3], w = V[3 * t + (i + 2) % 3];
            if (GetEdgeFlags(u, v) != 0) return false;
            int j = IndexOf(s, v);
            int x = V[3 * s + (j + 2) % 3];
            return GeomPredicates.Orient2D(X[u], Y[u], X[x], Y[x], X[w], Y[w]) > 0 &&
                   GeomPredicates.Orient2D(X[x], Y[x], X[v], Y[v], X[w], Y[w]) > 0;
        }

        /// <summary>
        /// Intercambia la diagonal i del triángulo t (arista u–v por w–x). Devuelve falso, sin cambios, si no se puede (<see cref="CanFlip"/>).
        /// Tras el intercambio el triángulo <paramref name="t"/> es (u, x, w) y el vecino es (x, v, w).
        /// </summary>
        public bool Flip(int t, int i)
        {
            if (!CanFlip(t, i)) return false;
            int s = N[3 * t + i];
            int u = V[3 * t + i], v = V[3 * t + (i + 1) % 3], w = V[3 * t + (i + 2) % 3];
            int j = IndexOf(s, v);
            int x = V[3 * s + (j + 2) % 3];
            int nvw = N[3 * t + (i + 1) % 3], nwu = N[3 * t + (i + 2) % 3];
            int nux = N[3 * s + (j + 1) % 3], nxv = N[3 * s + (j + 2) % 3];
            // t = (u, x, w); s = (x, v, w)
            V[3 * t] = u; V[3 * t + 1] = x; V[3 * t + 2] = w;
            N[3 * t] = nux; N[3 * t + 1] = s; N[3 * t + 2] = nwu;
            V[3 * s] = x; V[3 * s + 1] = v; V[3 * s + 2] = w;
            N[3 * s] = nxv; N[3 * s + 1] = nvw; N[3 * s + 2] = t;
            SetNeighbor(nux, u, x, t);   // la arista x → u de ese vecino ahora da a t
            SetNeighbor(nvw, v, w, s);   // la arista w → v de ese vecino ahora da a s
            _vt[u] = t; _vt[x] = t; _vt[w] = t; _vt[v] = s;
            return true;
        }

        /// <summary>En el triángulo n, la arista que recorre b → a pasa a tener como vecino a nuevo.</summary>
        void SetNeighbor(int n, int a, int b, int nuevo)
        {
            if (n < 0) return;
            for (int k = 0; k < 3; k++)
                if (V[3 * n + k] == b && V[3 * n + (k + 1) % 3] == a) { N[3 * n + k] = nuevo; return; }
        }

        // ---------- validación ----------

        /// <summary>
        /// Comprueba la malla y devuelve la lista de problemas (vacía si es válida): índices, orientación antihoraria, vecinos
        /// recíprocos, vértices sin usar, vértices compartidos por dos zonas y relación de Euler
        /// (vértices − aristas + triángulos = 2·componentes − contornos; con un único contorno, aristas = vértices + triángulos − 1).
        /// </summary>
        public List<string> Validate(bool allowUnusedVertices = false, bool allowPinches = false)
        {
            var err = new List<string>();
            if (VertexCount < 0 || X == null || X.Length < VertexCount || Y.Length < VertexCount || Z.Length < VertexCount) { err.Add("Vectores de vértices incoherentes."); return err; }
            if (V == null || N == null || V.Length < 3 * TriangleCount || N.Length < 3 * TriangleCount) { err.Add("Vectores de triángulos incoherentes."); return err; }
            var dir = new Dictionary<long, int>(3 * TriangleCount, LongKeyComparer.Instance);
            var used = new bool[VertexCount];
            for (int t = 0; t < TriangleCount; t++)
            {
                bool ok = true;
                for (int i = 0; i < 3; i++)
                {
                    int a = V[3 * t + i];
                    if (a < 0 || a >= VertexCount) { err.Add("El triángulo " + t + " usa un vértice fuera de rango."); ok = false; break; }
                }
                if (!ok) continue;
                int p = V[3 * t], q = V[3 * t + 1], r = V[3 * t + 2];
                if (p == q || q == r || r == p) { err.Add("El triángulo " + t + " repite un vértice."); continue; }
                used[p] = used[q] = used[r] = true;
                if (GeomPredicates.Orient2D(X[p], Y[p], X[q], Y[q], X[r], Y[r]) <= 0)
                    err.Add("El triángulo " + t + " no es antihorario (orientación incorrecta o área nula).");
                for (int i = 0; i < 3; i++)
                {
                    long key = DirKey(V[3 * t + i], V[3 * t + (i + 1) % 3]);
                    if (dir.ContainsKey(key)) err.Add("La arista " + V[3 * t + i] + "→" + V[3 * t + (i + 1) % 3] + " se recorre dos veces en el mismo sentido.");
                    else dir[key] = t;
                }
                if (err.Count > 20) return err;
            }
            if (err.Count > 0) return err;
            for (int t = 0; t < TriangleCount; t++)
                for (int i = 0; i < 3; i++)
                {
                    int a = V[3 * t + i], b = V[3 * t + (i + 1) % 3];
                    int other;
                    bool has = dir.TryGetValue(DirKey(b, a), out other);
                    int n = N[3 * t + i];
                    if (has && n != other) err.Add("Vecino incorrecto del triángulo " + t + " en la arista " + a + "–" + b + " (es " + n + " y debería ser " + other + ").");
                    else if (!has && n != -1) err.Add("El triángulo " + t + " tiene vecino " + n + " en la arista " + a + "–" + b + " que es de borde.");
                    if (err.Count > 20) return err;
                }
            if (!allowUnusedVertices)
                for (int v = 0; v < VertexCount; v++)
                    if (!used[v]) { err.Add("El vértice " + v + " no pertenece a ningún triángulo."); if (err.Count > 20) return err; }
            if (err.Count > 0) return err;
            if (TriangleCount == 0) return err;

            // Euler
            int border = 0;
            var outgoing = new int[VertexCount];
            for (int t = 0; t < TriangleCount; t++)
                for (int i = 0; i < 3; i++)
                    if (N[3 * t + i] < 0) { border++; outgoing[V[3 * t + i]]++; }
            // Cada abanico de un vértice del borde tiene una sola arista de borde que sale de él: la relación de Euler se
            // comprueba contando una vez por abanico los vértices que unen varios
            int extraFans = 0;
            for (int v = 0; v < VertexCount; v++)
            {
                if (outgoing[v] <= 1) continue;
                if (!allowPinches) { err.Add("El vértice " + v + " une dos zonas de la malla por un solo punto."); return err; }
                extraFans += outgoing[v] - 1;
            }
            int loops = CountBoundaryLoops();
            int comps = CountComponents();
            int vused = 0;
            for (int v = 0; v < VertexCount; v++) if (used[v]) vused++;
            vused += extraFans;
            int edges = (3 * TriangleCount + border) / 2;
            if (vused - edges + TriangleCount != 2 * comps - loops)
                err.Add("No se cumple la relación de Euler: vértices " + vused + ", aristas " + edges + ", triángulos " + TriangleCount + ", zonas " + comps + ", contornos " + loops + ".");
            return err;
        }

        /// <summary>Número de contornos (curvas cerradas de aristas de borde), exteriores y huecos.</summary>
        public int CountBoundaryLoops()
        {
            int total = 3 * TriangleCount;
            var visited = new bool[total];
            int loops = 0;
            for (int h = 0; h < total; h++)
            {
                if (N[h] >= 0 || visited[h]) continue;
                loops++;
                int cur = h, guard = 0;
                while (cur >= 0 && !visited[cur] && guard++ <= total)
                {
                    visited[cur] = true;
                    cur = NextBoundary(cur);
                }
            }
            return loops;
        }

        /// <summary>
        /// Curvas cerradas que forman las aristas de borde de la malla, como listas de índices de vértice recorridos con el interior de la
        /// malla a la izquierda: el contorno exterior sale en sentido antihorario y los huecos en sentido horario. Cada curva empieza
        /// en su vértice de menor índice.
        /// </summary>
        public List<int[]> BoundaryLoops()
        {
            int total = 3 * TriangleCount;
            var visited = new bool[total];
            var res = new List<int[]>();
            for (int h = 0; h < total; h++)
            {
                if (N[h] >= 0 || visited[h]) continue;
                var vs = new List<int>();
                int cur = h, guard = 0;
                while (cur >= 0 && !visited[cur] && guard++ <= total)
                {
                    visited[cur] = true;
                    vs.Add(V[3 * (cur / 3) + cur % 3]);
                    cur = NextBoundary(cur);
                }
                // empezar por el vértice de menor índice
                int best = 0;
                for (int i = 1; i < vs.Count; i++) if (vs[i] < vs[best]) best = i;
                var arr = new int[vs.Count];
                for (int i = 0; i < vs.Count; i++) arr[i] = vs[(best + i) % vs.Count];
                res.Add(arr);
            }
            return res;
        }

        /// <summary>
        /// Como <see cref="BoundaryLoops"/>, pero partiendo en los vértices que unen dos zonas los contornos que pasan dos veces por ellos:
        /// cada contorno devuelto no repite vértice. Así un hueco que toca el borde u otro hueco en un punto sale por separado (horario).
        /// </summary>
        public List<int[]> SimpleBoundaryLoops()
        {
            var res = new List<int[]>();
            foreach (int[] loop in BoundaryLoops())
            {
                var path = new List<int>();
                var at = new Dictionary<int, int>();
                foreach (int v in loop)
                {
                    int p;
                    if (at.TryGetValue(v, out p))
                    {
                        // el tramo desde la visita anterior es un contorno cerrado
                        res.Add(FromLowest(path.GetRange(p, path.Count - p)));
                        for (int k = p + 1; k < path.Count; k++) at.Remove(path[k]);
                        path.RemoveRange(p + 1, path.Count - p - 1);
                    }
                    else { at[v] = path.Count; path.Add(v); }
                }
                if (path.Count > 0) res.Add(FromLowest(path));
            }
            return res;
        }

        static int[] FromLowest(List<int> vs)
        {
            int best = 0;
            for (int i = 1; i < vs.Count; i++) if (vs[i] < vs[best]) best = i;
            var arr = new int[vs.Count];
            for (int i = 0; i < vs.Count; i++) arr[i] = vs[(best + i) % vs.Count];
            return arr;
        }

        /// <summary>Siguiente semiarista de borde tras la dada (la que sale de su vértice final, girando por el abanico).</summary>
        int NextBoundary(int h)
        {
            int t = h / 3, i = h % 3;
            int ct = t, ci = (i + 1) % 3;
            for (int g = 0; g <= TriangleCount; g++)
            {
                int nb = N[3 * ct + ci];
                if (nb < 0) return 3 * ct + ci;
                int w = V[3 * ct + (ci + 1) % 3];
                int j = IndexOf(nb, w);
                if (j < 0) return -1;
                ci = (j + 1) % 3;
                ct = nb;
            }
            return -1;
        }

        /// <summary>Número de zonas conexas (triángulos unidos por aristas).</summary>
        public int CountComponents()
        {
            var seen = new bool[TriangleCount];
            var stack = new Stack<int>();
            int comps = 0;
            for (int t0 = 0; t0 < TriangleCount; t0++)
            {
                if (seen[t0]) continue;
                comps++;
                seen[t0] = true; stack.Push(t0);
                while (stack.Count > 0)
                {
                    int t = stack.Pop();
                    for (int i = 0; i < 3; i++)
                    {
                        int n = N[3 * t + i];
                        if (n >= 0 && !seen[n]) { seen[n] = true; stack.Push(n); }
                    }
                }
            }
            return comps;
        }
    }
}
