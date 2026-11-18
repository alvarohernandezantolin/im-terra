using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Triangulación de Delaunay por barrido radial (adaptación a C# del algoritmo
    /// "Delaunator" de Mapbox, licencia ISC). O(n log n).
    /// </summary>
    public sealed class Delaunator
    {
        static readonly double EPSILON = Math.Pow(2, -52);

        public int[] Triangles;
        public int[] Halfedges;
        public int[] Hull;

        readonly double[] _c;
        readonly int[] _hullPrev, _hullNext, _hullTri, _hullHash;
        readonly int _hashSize;
        readonly int[] _edgeStack = new int[1024];
        double _cx, _cy;
        int _trianglesLen, _hullStart;
        readonly int[] _tri, _half;

        /// <param name="coords">x0, y0, x1, y1, ... (conviene trasladar al origen para mejorar precisión)</param>
        public Delaunator(double[] coords)
        {
            _c = coords;
            int n = coords.Length >> 1;
            if (n < 3) throw new ArgumentException("Se necesitan al menos 3 puntos para triangular.");
            int maxTriangles = Math.Max(2 * n - 5, 0);
            _tri = new int[maxTriangles * 3];
            _half = new int[maxTriangles * 3];
            _hashSize = (int)Math.Ceiling(Math.Sqrt(n));
            _hullPrev = new int[n];
            _hullNext = new int[n];
            _hullTri = new int[n];
            _hullHash = new int[_hashSize];
            Run(n);
        }

        void Run(int n)
        {
            var coords = _c;
            var ids = new int[n];
            var dists = new double[n];

            double minX = double.PositiveInfinity, minY = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                double x = coords[2 * i], y = coords[2 * i + 1];
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
                ids[i] = i;
            }
            double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;

            double minDist = double.PositiveInfinity;
            int i0 = 0, i1 = -1, i2 = -1;
            for (int i = 0; i < n; i++)
            {
                double d = Dist(cx, cy, coords[2 * i], coords[2 * i + 1]);
                if (d < minDist) { i0 = i; minDist = d; }
            }
            double i0x = coords[2 * i0], i0y = coords[2 * i0 + 1];

            minDist = double.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (i == i0) continue;
                double d = Dist(i0x, i0y, coords[2 * i], coords[2 * i + 1]);
                if (d < minDist && d > 0) { i1 = i; minDist = d; }
            }
            if (i1 < 0) throw new InvalidOperationException("Todos los puntos son coincidentes.");
            double i1x = coords[2 * i1], i1y = coords[2 * i1 + 1];

            double minRadius = double.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (i == i0 || i == i1) continue;
                double r = Circumradius(i0x, i0y, i1x, i1y, coords[2 * i], coords[2 * i + 1]);
                if (r < minRadius) { i2 = i; minRadius = r; }
            }
            if (i2 < 0 || double.IsInfinity(minRadius) || double.IsNaN(minRadius))
                throw new InvalidOperationException("Los puntos son colineales; no se puede triangular.");
            double i2x = coords[2 * i2], i2y = coords[2 * i2 + 1];

            if (Orient(i0x, i0y, i1x, i1y, i2x, i2y))
            {
                int it = i1; double xt = i1x, yt = i1y;
                i1 = i2; i1x = i2x; i1y = i2y;
                i2 = it; i2x = xt; i2y = yt;
            }

            Circumcenter(i0x, i0y, i1x, i1y, i2x, i2y, out _cx, out _cy);

            for (int i = 0; i < n; i++)
                dists[i] = Dist(coords[2 * i], coords[2 * i + 1], _cx, _cy);

            Array.Sort(dists, ids);

            _hullStart = i0;
            int hullSize = 3;

            _hullNext[i0] = _hullPrev[i2] = i1;
            _hullNext[i1] = _hullPrev[i0] = i2;
            _hullNext[i2] = _hullPrev[i1] = i0;

            _hullTri[i0] = 0;
            _hullTri[i1] = 1;
            _hullTri[i2] = 2;

            for (int i = 0; i < _hashSize; i++) _hullHash[i] = -1;
            _hullHash[HashKey(i0x, i0y)] = i0;
            _hullHash[HashKey(i1x, i1y)] = i1;
            _hullHash[HashKey(i2x, i2y)] = i2;

            _trianglesLen = 0;
            AddTriangle(i0, i1, i2, -1, -1, -1);

            double xp = 0, yp = 0;
            for (int k = 0; k < ids.Length; k++)
            {
                int i = ids[k];
                double x = coords[2 * i], y = coords[2 * i + 1];

                if (k > 0 && Math.Abs(x - xp) <= EPSILON && Math.Abs(y - yp) <= EPSILON) continue;
                xp = x; yp = y;

                if (i == i0 || i == i1 || i == i2) continue;

                int start = 0;
                for (int j = 0, key = HashKey(x, y); j < _hashSize; j++)
                {
                    start = _hullHash[(key + j) % _hashSize];
                    if (start != -1 && start != _hullNext[start]) break;
                }

                start = _hullPrev[start];
                int e = start, q;
                while (true)
                {
                    q = _hullNext[e];
                    if (Orient(x, y, coords[2 * e], coords[2 * e + 1], coords[2 * q], coords[2 * q + 1])) break;
                    e = q;
                    if (e == start) { e = -1; break; }
                }
                if (e == -1) continue;

                int t = AddTriangle(e, i, _hullNext[e], -1, -1, _hullTri[e]);

                _hullTri[i] = Legalize(t + 2);
                _hullTri[e] = t;
                hullSize++;

                int nn = _hullNext[e];
                while (true)
                {
                    q = _hullNext[nn];
                    if (!Orient(x, y, coords[2 * nn], coords[2 * nn + 1], coords[2 * q], coords[2 * q + 1])) break;
                    t = AddTriangle(nn, i, q, _hullTri[i], -1, _hullTri[nn]);
                    _hullTri[i] = Legalize(t + 2);
                    _hullNext[nn] = nn;
                    hullSize--;
                    nn = q;
                }

                if (e == start)
                {
                    while (true)
                    {
                        q = _hullPrev[e];
                        if (!Orient(x, y, coords[2 * q], coords[2 * q + 1], coords[2 * e], coords[2 * e + 1])) break;
                        t = AddTriangle(q, i, e, -1, _hullTri[e], _hullTri[q]);
                        Legalize(t + 2);
                        _hullTri[q] = t;
                        _hullNext[e] = e;
                        hullSize--;
                        e = q;
                    }
                }

                _hullStart = _hullPrev[i] = e;
                _hullNext[e] = _hullPrev[nn] = i;
                _hullNext[i] = nn;

                _hullHash[HashKey(x, y)] = i;
                _hullHash[HashKey(coords[2 * e], coords[2 * e + 1])] = e;
            }

            Hull = new int[hullSize];
            for (int i = 0, e = _hullStart; i < hullSize; i++)
            {
                Hull[i] = e;
                e = _hullNext[e];
            }

            Triangles = new int[_trianglesLen];
            Halfedges = new int[_trianglesLen];
            Array.Copy(_tri, Triangles, _trianglesLen);
            Array.Copy(_half, Halfedges, _trianglesLen);
        }

        int HashKey(double x, double y)
        {
            int k = (int)Math.Floor(PseudoAngle(x - _cx, y - _cy) * _hashSize) % _hashSize;
            return k < 0 ? k + _hashSize : k;
        }

        int Legalize(int a)
        {
            int i = 0;
            int ar;
            while (true)
            {
                int b = _half[a];
                int a0 = a - a % 3;
                ar = a0 + (a + 2) % 3;

                if (b == -1)
                {
                    if (i == 0) break;
                    a = _edgeStack[--i];
                    continue;
                }

                int b0 = b - b % 3;
                int al = a0 + (a + 1) % 3;
                int bl = b0 + (b + 2) % 3;

                int p0 = _tri[ar];
                int pr = _tri[a];
                int pl = _tri[al];
                int p1 = _tri[bl];

                bool illegal = InCircle(
                    _c[2 * p0], _c[2 * p0 + 1],
                    _c[2 * pr], _c[2 * pr + 1],
                    _c[2 * pl], _c[2 * pl + 1],
                    _c[2 * p1], _c[2 * p1 + 1]);

                if (illegal)
                {
                    _tri[a] = p1;
                    _tri[b] = p0;

                    int hbl = _half[bl];
                    if (hbl == -1)
                    {
                        int e = _hullStart;
                        do
                        {
                            if (_hullTri[e] == bl) { _hullTri[e] = a; break; }
                            e = _hullPrev[e];
                        } while (e != _hullStart);
                    }
                    Link(a, hbl);
                    Link(b, _half[ar]);
                    Link(ar, bl);

                    int br = b0 + (b + 1) % 3;
                    if (i < _edgeStack.Length) _edgeStack[i++] = br;
                }
                else
                {
                    if (i == 0) break;
                    a = _edgeStack[--i];
                }
            }
            return ar;
        }

        void Link(int a, int b)
        {
            _half[a] = b;
            if (b != -1) _half[b] = a;
        }

        int AddTriangle(int i0, int i1, int i2, int a, int b, int c)
        {
            int t = _trianglesLen;
            _tri[t] = i0;
            _tri[t + 1] = i1;
            _tri[t + 2] = i2;
            Link(t, a);
            Link(t + 1, b);
            Link(t + 2, c);
            _trianglesLen += 3;
            return t;
        }

        static double PseudoAngle(double dx, double dy)
        {
            double p = dx / (Math.Abs(dx) + Math.Abs(dy));
            return (dy > 0 ? 3 - p : 1 + p) / 4;
        }

        static double Dist(double ax, double ay, double bx, double by)
        {
            double dx = ax - bx, dy = ay - by;
            return dx * dx + dy * dy;
        }

        static double OrientIfSure(double px, double py, double rx, double ry, double qx, double qy)
        {
            double l = (ry - py) * (qx - px);
            double r = (rx - px) * (qy - py);
            return Math.Abs(l - r) >= 3.3306690738754716e-16 * Math.Abs(l + r) ? l - r : 0;
        }

        static bool Orient(double rx, double ry, double qx, double qy, double px, double py)
        {
            double v = OrientIfSure(px, py, rx, ry, qx, qy);
            if (v == 0) v = OrientIfSure(rx, ry, qx, qy, px, py);
            if (v == 0) v = OrientIfSure(qx, qy, px, py, rx, ry);
            return v < 0;
        }

        static bool InCircle(double ax, double ay, double bx, double by, double cx, double cy, double px, double py)
        {
            double dx = ax - px, dy = ay - py;
            double ex = bx - px, ey = by - py;
            double fx = cx - px, fy = cy - py;
            double ap = dx * dx + dy * dy;
            double bp = ex * ex + ey * ey;
            double cp = fx * fx + fy * fy;
            return dx * (ey * cp - bp * fy) - dy * (ex * cp - bp * fx) + ap * (ex * fy - ey * fx) < 0;
        }

        static double Circumradius(double ax, double ay, double bx, double by, double cx, double cy)
        {
            double dx = bx - ax, dy = by - ay;
            double ex = cx - ax, ey = cy - ay;
            double bl = dx * dx + dy * dy;
            double cl = ex * ex + ey * ey;
            double d = 0.5 / (dx * ey - dy * ex);
            double x = (ey * bl - dy * cl) * d;
            double y = (dx * cl - ex * bl) * d;
            return x * x + y * y;
        }

        static void Circumcenter(double ax, double ay, double bx, double by, double cx, double cy, out double ox, out double oy)
        {
            double dx = bx - ax, dy = by - ay;
            double ex = cx - ax, ey = cy - ay;
            double bl = dx * dx + dy * dy;
            double cl = ex * ex + ey * ey;
            double d = 0.5 / (dx * ey - dy * ex);
            ox = ax + (ey * bl - dy * cl) * d;
            oy = ay + (dx * cl - ex * bl) * d;
        }
    }
}
