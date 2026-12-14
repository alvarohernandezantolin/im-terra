using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>De dónde sale la cota de un trozo de la superficie del talud.</summary>
    public enum SlopeZone
    {
        /// <summary>La superficie límite.</summary>
        Limit,
        /// <summary>El talud descendente.</summary>
        Down,
        /// <summary>El talud ascendente.</summary>
        Up,
        /// <summary>El techo descendente queda por encima del ascendente: la media de los dos.</summary>
        Conflict
    }

    public sealed class SlopeOverlayResult
    {
        public TriMesh Mesh;
        /// <summary>La zona de cada triángulo de <see cref="Mesh"/>.</summary>
        public List<SlopeZone> Zones = new List<SlopeZone>();
        public List<string> Warnings = new List<string>();
        /// <summary>El mayor escalón de los techos que ha habido que resolver con una cara inclinada (m).</summary>
        public double Step;
    }

    /// <summary>
    /// La superficie <b>exacta</b> «cota de la límite, sin bajar del techo descendente ni subir del ascendente» (spec 047). Las tres son planas
    /// a trozos: cada triángulo de la límite se parte por las caras de los dos techos y por las rectas donde la límite los cruza; en cada trozo
    /// la cota es un plano. Después se sueldan los vértices y se añaden a cada lado los que caen sobre él, para que ningún vértice quede a media
    /// arista del vecino.
    /// </summary>
    public static class SurfaceOverlay
    {
        /// <summary>Distancia en planta a la que dos vértices son el mismo.</summary>
        const double Weld = 5e-6;

        /// <summary>Clave sin colisiones de la casilla (i, j), también con índices negativos.</summary>
        static long CellKey(long i, long j) { return (i << 32) ^ (j & 0xffffffffL); }

        sealed class Plane
        {
            public double A, B, C;   // z = A·x + B·y + C, con x e y relativos al origen del cálculo
            public double At(double x, double y) { return A * x + B * y + C; }
        }

        sealed class Face
        {
            public List<HalfPlane> Edges = new List<HalfPlane>();
            public Plane Z;
            public double MinX = double.MaxValue, MaxX = double.MinValue, MinY = double.MaxValue, MaxY = double.MinValue;
        }

        sealed class Piece { public List<int> V; public SlopeZone Zone; }

        /// <summary>Caras de un techo con la caja de cada una, en coordenadas relativas, y un índice por casillas para no cruzarlas todas.</summary>
        sealed class FaceIndex
        {
            readonly List<Face> _all = new List<Face>();
            readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
            readonly double _size;

            public FaceIndex(SlopeRoof roof, double ox, double oy, double size)
            {
                _size = size;
                foreach (var f in roof.Facets)
                {
                    int n = f.X.Length;
                    var face = new Face { Z = new Plane { A = f.A, B = f.B, C = f.ZAt(ox, oy) } };
                    var p = new List<double[]>();
                    for (int i = 0; i < n; i++) p.Add(new[] { f.X[i] - ox, f.Y[i] - oy });
                    if (ConvexClip.Area(p) < 0) p.Reverse();
                    for (int i = 0; i < n; i++)
                    {
                        var a = p[i]; var b = p[(i + 1) % n];
                        double dx = b[0] - a[0], dy = b[1] - a[1], len = Math.Sqrt(dx * dx + dy * dy);
                        if (len < 1e-9) continue;
                        // a la izquierda del lado (faceta antihoraria): −dy·x + dx·y + c ≥ 0
                        face.Edges.Add(new HalfPlane(-dy / len, dx / len, (dy * a[0] - dx * a[1]) / len));
                        face.MinX = Math.Min(face.MinX, a[0]); face.MaxX = Math.Max(face.MaxX, a[0]);
                        face.MinY = Math.Min(face.MinY, a[1]); face.MaxY = Math.Max(face.MaxY, a[1]);
                    }
                    if (face.Edges.Count < 3) continue;
                    _all.Add(face);
                }
            }

            public IEnumerable<Face> Near(List<double[]> poly)
            {
                double x0 = poly.Min(p => p[0]), x1 = poly.Max(p => p[0]), y0 = poly.Min(p => p[1]), y1 = poly.Max(p => p[1]);
                var seen = new HashSet<int>();
                for (long i = (long)Math.Floor(x0 / _size); i <= (long)Math.Floor(x1 / _size); i++)
                    for (long j = (long)Math.Floor(y0 / _size); j <= (long)Math.Floor(y1 / _size); j++)
                        foreach (int k in Cell(i, j))
                        {
                            var f = _all[k];
                            if (f.MaxX < x0 || f.MinX > x1 || f.MaxY < y0 || f.MinY > y1) continue;
                            if (seen.Add(k)) yield return f;
                        }
            }

            List<int> Cell(long i, long j)
            {
                long key = CellKey(i, j);
                List<int> l;
                if (_cells.TryGetValue(key, out l)) return l;
                l = new List<int>();
                double ax = i * _size, ay = j * _size, bx = ax + _size, by = ay + _size;
                for (int k = 0; k < _all.Count; k++)
                    if (!(_all[k].MaxX < ax || _all[k].MinX > bx || _all[k].MaxY < ay || _all[k].MinY > by)) l.Add(k);
                _cells[key] = l;
                return l;
            }
        }

        static List<double[]> ClipFace(List<double[]> poly, Face f)
        {
            foreach (var h in f.Edges)
            {
                poly = ConvexClip.Clip(poly, h);
                if (poly == null) return null;
            }
            return poly;
        }

        /// <summary>Vértices soldados, con búsqueda por casillas.</summary>
        internal sealed class Points
        {
            public readonly List<double> X = new List<double>(), Y = new List<double>(), Z = new List<double>();
            readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
            readonly double _size;
            public double WorstJump;

            public Points(double size) { _size = size; }

            /// <summary>El vértice que hay en (x, y), o -1.</summary>
            public int Find(double x, double y, double tol = Weld)
            {
                foreach (int k in In(x - tol, y - tol, x + tol, y + tol))
                    if (Math.Abs(X[k] - x) <= tol && Math.Abs(Y[k] - y) <= tol) return k;
                return -1;
            }

            public int Add(double x, double y, double z)
            {
                int same = Find(x, y);
                if (same >= 0)
                {
                    if (!double.IsNaN(z)) { if (double.IsNaN(Z[same])) Z[same] = z; else WorstJump = Math.Max(WorstJump, Math.Abs(Z[same] - z)); }
                    return same;
                }
                int v = X.Count;
                X.Add(x); Y.Add(y); Z.Add(z);
                long key = CellKey((long)Math.Floor(x / _size), (long)Math.Floor(y / _size));
                List<int> l;
                if (!_cells.TryGetValue(key, out l)) _cells[key] = l = new List<int>();
                l.Add(v);
                return v;
            }

            public IEnumerable<int> In(double x0, double y0, double x1, double y1)
            {
                var seen = new HashSet<long>();
                for (long i = (long)Math.Floor(x0 / _size); i <= (long)Math.Floor(x1 / _size); i++)
                    for (long j = (long)Math.Floor(y0 / _size); j <= (long)Math.Floor(y1 / _size); j++)
                    {
                        long key = CellKey(i, j);
                        List<int> l;
                        if (!seen.Add(key) || !_cells.TryGetValue(key, out l)) continue;
                        foreach (int k in l) yield return k;
                    }
            }
        }

        /// <summary>La superficie sobre los triángulos de <paramref name="domain"/> (la límite recortada a la zona).</summary>
        public static SlopeOverlayResult Build(TriMesh domain, SlopeRoof down, SlopeRoof up)
        {
            if (domain == null || domain.TriangleCount == 0) throw new SurfaceException("No hay zona que calcular.");
            var res = new SlopeOverlayResult();
            double ox = domain.X[0], oy = domain.Y[0];
            double mean = 0;
            for (int t = 0; t < domain.TriangleCount; t++)
            {
                int a = domain.V[3 * t], b = domain.V[3 * t + 1];
                mean += Math.Abs(domain.X[a] - domain.X[b]) + Math.Abs(domain.Y[a] - domain.Y[b]);
            }
            double size = Math.Max(1, mean / domain.TriangleCount);
            var downFaces = new FaceIndex(down, ox, oy, size);
            var upFaces = new FaceIndex(up, ox, oy, size);
            var points = new Points(size);
            var pieces = new List<Piece>();
            bool conflict = false;
            double lost = 0, total = 0;

            for (int t = 0; t < domain.TriangleCount; t++)
            {
                var tri = new List<double[]>(3);
                var v = new[] { domain.V[3 * t], domain.V[3 * t + 1], domain.V[3 * t + 2] };
                foreach (int k in v) tri.Add(new[] { domain.X[k] - ox, domain.Y[k] - oy });
                double x1 = tri[1][0] - tri[0][0], y1 = tri[1][1] - tri[0][1], x2 = tri[2][0] - tri[0][0], y2 = tri[2][1] - tri[0][1];
                double det = x1 * y2 - x2 * y1;
                if (det <= 0) continue;
                double z0 = domain.Z[v[0]], z1 = domain.Z[v[1]] - z0, z2 = domain.Z[v[2]] - z0;
                var limit = new Plane { A = (z1 * y2 - z2 * y1) / det, B = (x1 * z2 - x2 * z1) / det };
                limit.C = z0 - limit.A * tri[0][0] - limit.B * tri[0][1];
                total += det / 2;
                double covered = 0;

                foreach (var fd in downFaces.Near(tri))
                {
                    var a = ClipFace(tri, fd);
                    if (a == null) continue;
                    foreach (var fu in upFaces.Near(a))
                    {
                        var b = ClipFace(a, fu);
                        if (b == null) continue;
                        covered += ConvexClip.Area(b);
                        double cx = b.Average(p => p[0]), cy = b.Average(p => p[1]);
                        if (fd.Z.At(cx, cy) > fu.Z.At(cx, cy) + 1e-4)
                        {
                            conflict = true;
                            var mid = new Plane { A = (fd.Z.A + fu.Z.A) / 2, B = (fd.Z.B + fu.Z.B) / 2, C = (fd.Z.C + fu.Z.C) / 2 };
                            Add(pieces, points, b, mid, SlopeZone.Conflict, ox, oy);
                            continue;
                        }
                        // por debajo del descendente manda el descendente; por encima del ascendente, el ascendente; entre los dos, la límite
                        var underDown = Diff(fd.Z, limit);
                        var below = ConvexClip.Clip(b, underDown);
                        if (below != null) Add(pieces, points, below, fd.Z, SlopeZone.Down, ox, oy);
                        var rest = below == null ? b : ConvexClip.Clip(b, underDown.Neg());
                        if (rest == null) continue;
                        var overUp = Diff(limit, fu.Z);
                        var above = ConvexClip.Clip(rest, overUp);
                        if (above != null) Add(pieces, points, above, fu.Z, SlopeZone.Up, ox, oy);
                        var between = above == null ? rest : ConvexClip.Clip(rest, overUp.Neg());
                        if (between != null) Add(pieces, points, between, limit, SlopeZone.Limit, ox, oy);
                    }
                }
                lost += Math.Abs(det / 2 - covered);
            }
            if (pieces.Count == 0) throw new SurfaceException("Los taludes no cubren la zona.");
            if (lost > 1e-6 * total + 1e-4)
                throw new SurfaceException("Los taludes de ese contorno no cubren la zona sin solaparse (" + lost.ToString("0.###", CultureInfo.InvariantCulture) + " m²): simplifique el contorno.");
            // en esquinas entrantes los taludes de dos lados pueden no encajar: el vértice se queda con una de las dos cotas
            res.Step = points.WorstJump;
            if (res.Step > 0.01)
                res.Warnings.Add("En alguna esquina del contorno los taludes de dos lados no encajan: queda un escalón de hasta " + res.Step.ToString("0.00", CultureInfo.InvariantCulture) + " m, resuelto con una cara inclinada.");
            if (conflict) res.Warnings.Add("Bajo parte del contorno el terreno es más empinado que los taludes: donde se contradicen se ha tomado la media.");

            var tris = new List<int>();
            foreach (var piece in pieces)
            {
                var ring = Conform(points, piece.V);
                if (ring.Count < 3) continue;
                foreach (var t in Triangulate(points, ring))
                {
                    tris.Add(t[0]); tris.Add(t[1]); tris.Add(t[2]);
                    res.Zones.Add(piece.Zone);
                }
            }

            double built = 0;
            for (int k = 0; k < tris.Count; k += 3)
            {
                int a = tris[k], b = tris[k + 1], c = tris[k + 2];
                built += ((points.X[b] - points.X[a]) * (points.Y[c] - points.Y[a]) - (points.Y[b] - points.Y[a]) * (points.X[c] - points.X[a])) / 2;
            }
            if (Math.Abs(built - total) > 1e-6 * total + 0.01)
                throw new SurfaceException("No se ha podido triangular la zona de los taludes (" + Math.Abs(built - total).ToString("0.###", CultureInfo.InvariantCulture) + " m² de diferencia): simplifique el contorno.");

            // solo los vértices que se usan
            var map = new int[points.X.Count];
            for (int k = 0; k < map.Length; k++) map[k] = -1;
            var x = new List<double>(); var y = new List<double>(); var z = new List<double>();
            for (int k = 0; k < tris.Count; k++)
            {
                int v = tris[k];
                if (map[v] < 0)
                {
                    map[v] = x.Count;
                    x.Add(points.X[v] + ox); y.Add(points.Y[v] + oy);
                    z.Add(points.Z[v]);
                }
                tris[k] = map[v];
            }
            res.Mesh = TriMesh.FromTriangles(x.ToArray(), y.ToArray(), z.ToArray(), tris.ToArray());
            var errs = res.Mesh.Validate(false, true);
            if (errs.Count > 0) throw new SurfaceException("La superficie de los taludes no es consistente: " + errs[0]);
            if (z.Any(double.IsNaN)) throw new SurfaceException("La superficie de los taludes tiene un vértice sin cota.");
            return res;
        }

        /// <summary>Semiplano donde <paramref name="a"/> queda por encima de <paramref name="b"/>.</summary>
        static HalfPlane Diff(Plane a, Plane b)
        {
            double da = a.A - b.A, db = a.B - b.B, dc = a.C - b.C;
            double len = Math.Sqrt(da * da + db * db);
            if (len < 1e-12) return new HalfPlane(0, 0, dc > 1e-9 ? 1 : -1);   // paralelos: todo o nada (iguales cuenta como «no por encima»)
            return new HalfPlane(da / len, db / len, dc / len);
        }

        static void Add(List<Piece> pieces, Points points, List<double[]> poly, Plane z, SlopeZone zone, double ox, double oy)
        {
            var v = new List<int>(poly.Count);
            foreach (var p in poly)
            {
                int k = points.Add(p[0], p[1], z.At(p[0], p[1]));
                if (v.Count == 0 || (v[v.Count - 1] != k && v[0] != k)) v.Add(k);
            }
            if (v.Count >= 3) pieces.Add(new Piece { V = v, Zone = zone });
        }

        /// <summary>El contorno del trozo con los vértices que caen sobre sus lados.</summary>
        internal static List<int> Conform(Points points, List<int> ring)
        {
            var res = new List<int>();
            for (int i = 0; i < ring.Count; i++)
            {
                int a = ring[i], b = ring[(i + 1) % ring.Count];
                res.Add(a);
                double ax = points.X[a], ay = points.Y[a], dx = points.X[b] - ax, dy = points.Y[b] - ay, l2 = dx * dx + dy * dy;
                if (l2 <= 0) continue;
                var on = new List<KeyValuePair<double, int>>();
                foreach (int k in points.In(Math.Min(ax, ax + dx) - Weld, Math.Min(ay, ay + dy) - Weld, Math.Max(ax, ax + dx) + Weld, Math.Max(ay, ay + dy) + Weld))
                {
                    if (k == a || k == b) continue;
                    double s = ((points.X[k] - ax) * dx + (points.Y[k] - ay) * dy) / l2;
                    if (s <= 0 || s >= 1) continue;
                    double ex = ax + s * dx - points.X[k], ey = ay + s * dy - points.Y[k];
                    if (ex * ex + ey * ey <= 4 * Weld * Weld) on.Add(new KeyValuePair<double, int>(s, k));
                }
                foreach (var p in on.OrderBy(p => p.Key))
                {
                    if (res.Contains(p.Value) || ring.Contains(p.Value)) continue;
                    res.Add(p.Value);
                }
            }
            return res;
        }

        /// <summary>
        /// Triángulos de un trozo convexo que puede tener vértices alineados en sus lados, por recorte de orejas. Solo valen las orejas con
        /// altura (tres vértices alineados no la tienen) que dejan un resto con superficie: así ningún vértice queda a media arista. Un trozo
        /// sin superficie no da triángulos; sus vecinos ya tienen sus vértices.
        /// </summary>
        internal static List<int[]> Triangulate(Points points, List<int> ring)
        {
            // alineados: la altura sobre el lado mayor no pasa de la tolerancia de soldadura
            Func<int, int, int, double> doubleArea = (a, b, c) => (points.X[b] - points.X[a]) * (points.Y[c] - points.Y[a]) - (points.Y[b] - points.Y[a]) * (points.X[c] - points.X[a]);
            Func<int, int, int, bool> thick = (a, b, c) =>
                doubleArea(a, b, c) > 2 * Weld * Math.Sqrt(Math.Max(Sq(points, a, b), Math.Max(Sq(points, b, c), Sq(points, c, a))));
            Func<List<int>, bool> hasArea = q =>
            {
                for (int i = 1; i < q.Count; i++)
                    for (int j = i + 1; j < q.Count; j++)
                        if (thick(q[0], q[i], q[j])) return true;
                return false;
            };
            Func<int, int, int, int> orient = (a, b, c) => GeomPredicates.Orient2D(points.X[a], points.Y[a], points.X[b], points.Y[b], points.X[c], points.Y[c]);
            var p = new List<int>(ring);
            var res = new List<int[]>();
            while (p.Count > 3)
            {
                int best = -1; double bestQ = 0;
                for (int i = 0; i < p.Count; i++)
                {
                    int a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                    if (!thick(a, b, c)) continue;
                    double q = doubleArea(a, b, c) / (Sq(points, a, b) + Sq(points, b, c) + Sq(points, c, a));
                    if (q <= bestQ) continue;
                    bool free = true;
                    foreach (int w in p)
                        if (w != a && w != b && w != c && orient(a, b, w) >= 0 && orient(b, c, w) >= 0 && orient(c, a, w) >= 0) { free = false; break; }
                    if (!free || !hasArea(p.Where((w, k) => k != i).ToList())) continue;
                    bestQ = q; best = i;
                }
                if (best < 0) return res;
                res.Add(new[] { p[(best + p.Count - 1) % p.Count], p[best], p[(best + 1) % p.Count] });
                p.RemoveAt(best);
            }
            if (p.Count == 3 && thick(p[0], p[1], p[2])) res.Add(new[] { p[0], p[1], p[2] });
            return res;
        }

        static double Sq(Points p, int a, int b) { return (p.X[a] - p.X[b]) * (p.X[a] - p.X[b]) + (p.Y[a] - p.Y[b]) * (p.Y[a] - p.Y[b]); }
    }
}
