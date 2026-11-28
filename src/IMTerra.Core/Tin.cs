using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>
    /// Red de triángulos irregulares (TIN) con índice espacial en rejilla para consultas rápidas.
    /// </summary>
    public sealed class Tin : ISurface
    {
        public readonly double[] X, Y, Z;
        /// <summary>Índices de vértice, 3 por triángulo, orientados en sentido antihorario.</summary>
        public readonly int[] T;

        public string Name { get; set; }
        public string SourcePath { get; set; }
        public Bounds2 Bounds { get; private set; }
        public double MinZ { get; private set; }
        public double MaxZ { get; private set; }

        public int VertexCount => X.Length;
        public int TriangleCount => T.Length / 3;

        // Índice espacial: celdas regulares con lista de triángulos que las solapan
        double _cell;
        int _nx, _ny;
        int[] _cellStart, _cellItems;
        int[] _stamp;
        int _stampId;

        public Tin(double[] x, double[] y, double[] z, int[] tris)
        {
            X = x; Y = y; Z = z; T = tris;
            OrientCcw();
            ComputeBounds();
            BuildIndex();
        }

        void OrientCcw()
        {
            for (int t = 0; t < T.Length; t += 3)
            {
                int a = T[t], b = T[t + 1], c = T[t + 2];
                double cross = (X[b] - X[a]) * (Y[c] - Y[a]) - (Y[b] - Y[a]) * (X[c] - X[a]);
                if (cross < 0) { T[t + 1] = c; T[t + 2] = b; }
            }
        }

        void ComputeBounds()
        {
            var b = Bounds2.Empty;
            double zmin = double.MaxValue, zmax = double.MinValue;
            // Sólo vértices usados por triángulos
            var used = new bool[X.Length];
            foreach (int i in T) used[i] = true;
            for (int i = 0; i < X.Length; i++)
            {
                if (!used[i]) continue;
                b.Add(X[i], Y[i]);
                if (Z[i] < zmin) zmin = Z[i];
                if (Z[i] > zmax) zmax = Z[i];
            }
            Bounds = b;
            MinZ = zmin; MaxZ = zmax;
        }

        void BuildIndex()
        {
            int nt = TriangleCount;
            var b = Bounds;
            if (nt == 0 || b.IsEmpty)
            {
                _cell = 1; _nx = _ny = 1; _cellStart = new int[2]; _cellItems = new int[0]; _stamp = new int[0];
                return;
            }
            double w = Math.Max(b.Width, 1e-6), h = Math.Max(b.Height, 1e-6);
            _cell = Math.Sqrt(w * h / nt) * 1.5;
            if (_cell <= 0) _cell = Math.Max(w, h);
            while ((w / _cell + 1) * (h / _cell + 1) > 4e6) _cell *= 1.5;
            _nx = (int)(w / _cell) + 1;
            _ny = (int)(h / _cell) + 1;

            var count = new int[_nx * _ny + 1];
            for (int t = 0; t < nt; t++)
            {
                TriCells(t, out int cx0, out int cy0, out int cx1, out int cy1);
                for (int cy = cy0; cy <= cy1; cy++)
                    for (int cx = cx0; cx <= cx1; cx++)
                        count[cy * _nx + cx + 1]++;
            }
            for (int i = 1; i < count.Length; i++) count[i] += count[i - 1];
            _cellStart = (int[])count.Clone();
            _cellItems = new int[count[count.Length - 1]];
            var fill = count; // reutilizado como cursor
            for (int t = 0; t < nt; t++)
            {
                TriCells(t, out int cx0, out int cy0, out int cx1, out int cy1);
                for (int cy = cy0; cy <= cy1; cy++)
                    for (int cx = cx0; cx <= cx1; cx++)
                        _cellItems[fill[cy * _nx + cx]++] = t;
            }
            _stamp = new int[nt];
        }

        void TriCells(int t, out int cx0, out int cy0, out int cx1, out int cy1)
        {
            int a = T[3 * t], b = T[3 * t + 1], c = T[3 * t + 2];
            double minx = Math.Min(X[a], Math.Min(X[b], X[c]));
            double maxx = Math.Max(X[a], Math.Max(X[b], X[c]));
            double miny = Math.Min(Y[a], Math.Min(Y[b], Y[c]));
            double maxy = Math.Max(Y[a], Math.Max(Y[b], Y[c]));
            cx0 = CellX(minx); cx1 = CellX(maxx);
            cy0 = CellY(miny); cy1 = CellY(maxy);
        }

        int CellX(double x)
        {
            int i = (int)Math.Floor((x - Bounds.MinX) / _cell);
            return i < 0 ? 0 : (i >= _nx ? _nx - 1 : i);
        }

        int CellY(double y)
        {
            int i = (int)Math.Floor((y - Bounds.MinY) / _cell);
            return i < 0 ? 0 : (i >= _ny ? _ny - 1 : i);
        }

        public bool TryGetZ(double x, double y, out double z)
        {
            z = double.NaN;
            if (TriangleCount == 0 || !Bounds.Contains(x, y, 1e-6)) return false;
            int c = CellY(y) * _nx + CellX(x);
            for (int k = _cellStart[c]; k < _cellStart[c + 1]; k++)
                if (TriInterp(_cellItems[k], x, y, out z)) return true;
            return false;
        }

        /// <summary>Añade a <paramref name="into"/> los triángulos cuya caja envolvente puede solapar la caja dada (sin repetir; el llamante filtra).</summary>
        public void TrianglesInBox(double minx, double miny, double maxx, double maxy, List<int> into)
        {
            if (TriangleCount == 0 || Bounds.IsEmpty) return;
            if (maxx < Bounds.MinX || minx > Bounds.MaxX || maxy < Bounds.MinY || miny > Bounds.MaxY) return;
            if (++_stampId == int.MaxValue) { Array.Clear(_stamp, 0, _stamp.Length); _stampId = 1; }
            int cx0 = CellX(minx), cx1 = CellX(maxx), cy0 = CellY(miny), cy1 = CellY(maxy);
            for (int cy = cy0; cy <= cy1; cy++)
                for (int cx = cx0; cx <= cx1; cx++)
                {
                    int c = cy * _nx + cx;
                    for (int k = _cellStart[c]; k < _cellStart[c + 1]; k++)
                    {
                        int t = _cellItems[k];
                        if (_stamp[t] == _stampId) continue;
                        _stamp[t] = _stampId;
                        into.Add(t);
                    }
                }
        }

        /// <summary>Busca el triángulo que contiene el punto. -1 si no hay.</summary>
        public int FindTriangle(double x, double y)
        {
            if (TriangleCount == 0 || !Bounds.Contains(x, y, 1e-6)) return -1;
            int c = CellY(y) * _nx + CellX(x);
            for (int k = _cellStart[c]; k < _cellStart[c + 1]; k++)
                if (TriInterp(_cellItems[k], x, y, out _)) return _cellItems[k];
            return -1;
        }

        bool TriInterp(int t, double x, double y, out double z)
        {
            int a = T[3 * t], b = T[3 * t + 1], c = T[3 * t + 2];
            double x1 = X[a], y1 = Y[a], x2 = X[b], y2 = Y[b], x3 = X[c], y3 = Y[c];
            double d = (y2 - y3) * (x1 - x3) + (x3 - x2) * (y1 - y3);
            z = double.NaN;
            if (Math.Abs(d) < 1e-14) return false;
            double l1 = ((y2 - y3) * (x - x3) + (x3 - x2) * (y - y3)) / d;
            double l2 = ((y3 - y1) * (x - x3) + (x1 - x3) * (y - y3)) / d;
            double l3 = 1 - l1 - l2;
            const double e = -1e-9;
            if (l1 < e || l2 < e || l3 < e) return false;
            z = l1 * Z[a] + l2 * Z[b] + l3 * Z[c];
            return true;
        }

        public void AddBreaks(double x1, double y1, double x2, double y2, List<double> ts)
        {
            if (TriangleCount == 0) return;
            if (++_stampId == int.MaxValue) { Array.Clear(_stamp, 0, _stamp.Length); _stampId = 1; }
            int cx0 = CellX(Math.Min(x1, x2)), cx1 = CellX(Math.Max(x1, x2));
            int cy0 = CellY(Math.Min(y1, y2)), cy1 = CellY(Math.Max(y1, y2));
            double dx = x2 - x1, dy = y2 - y1;
            var b = Bounds;
            for (int cy = cy0; cy <= cy1; cy++)
            {
                for (int cx = cx0; cx <= cx1; cx++)
                {
                    // ¿Corta el segmento la celda? (prueba de lado de las 4 esquinas)
                    double rx0 = b.MinX + cx * _cell, ry0 = b.MinY + cy * _cell;
                    double rx1 = rx0 + _cell, ry1 = ry0 + _cell;
                    double s1 = dx * (ry0 - y1) - dy * (rx0 - x1);
                    double s2 = dx * (ry0 - y1) - dy * (rx1 - x1);
                    double s3 = dx * (ry1 - y1) - dy * (rx0 - x1);
                    double s4 = dx * (ry1 - y1) - dy * (rx1 - x1);
                    if ((s1 > 0 && s2 > 0 && s3 > 0 && s4 > 0) || (s1 < 0 && s2 < 0 && s3 < 0 && s4 < 0)) continue;

                    int c = cy * _nx + cx;
                    for (int k = _cellStart[c]; k < _cellStart[c + 1]; k++)
                    {
                        int t = _cellItems[k];
                        if (_stamp[t] == _stampId) continue;
                        _stamp[t] = _stampId;
                        for (int e = 0; e < 3; e++)
                        {
                            int va = T[3 * t + e], vb = T[3 * t + (e + 1) % 3];
                            double tt = GeomUtil.SegmentIntersectT(x1, y1, x2, y2, X[va], Y[va], X[vb], Y[vb]);
                            if (!double.IsNaN(tt) && tt > 0 && tt < 1) ts.Add(tt);
                        }
                    }
                }
            }
        }

        public List<List<XYZ>> Contour(double level)
        {
            var segs = new List<long[]>();
            var pts = new Dictionary<long, XYZ>();
            long n = X.Length;
            for (int t = 0; t < T.Length; t += 3)
            {
                int a = T[t], b = T[t + 1], c = T[t + 2];
                bool ha = Z[a] >= level, hb = Z[b] >= level, hc = Z[c] >= level;
                if (ha == hb && hb == hc) continue;
                long k1 = -1, k2 = -1;
                AddCross(a, b, ha, hb, level, n, pts, ref k1, ref k2);
                AddCross(b, c, hb, hc, level, n, pts, ref k1, ref k2);
                AddCross(c, a, hc, ha, level, n, pts, ref k1, ref k2);
                if (k1 >= 0 && k2 >= 0) segs.Add(new[] { k1, k2 });
            }
            return ContourChainer.Chain(segs, pts);
        }

        void AddCross(int i, int j, bool hi, bool hj, double level, long n, Dictionary<long, XYZ> pts, ref long k1, ref long k2)
        {
            if (hi == hj) return;
            int a = Math.Min(i, j), b = Math.Max(i, j);
            long key = a * n + b;
            if (!pts.ContainsKey(key))
            {
                double t = (level - Z[a]) / (Z[b] - Z[a]);
                pts[key] = new XYZ(X[a] + t * (X[b] - X[a]), Y[a] + t * (Y[b] - Y[a]), level);
            }
            if (k1 < 0) k1 = key; else k2 = key;
        }

        public string Describe()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "TIN '{0}': {1} vértices, {2} triángulos\n  {3}\n  Z[{4:F3} .. {5:F3}]",
                Name, VertexCount, TriangleCount, Bounds, MinZ, MaxZ);
        }

        /// <summary>Contorno exterior (aristas con un solo triángulo), como lista de segmentos por índice.</summary>
        public List<int[]> BoundaryEdges()
        {
            var count = new Dictionary<long, int>();
            long n = X.Length;
            for (int t = 0; t < T.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = T[t + e], b = T[t + (e + 1) % 3];
                    long k = Math.Min(a, b) * n + Math.Max(a, b);
                    count.TryGetValue(k, out int c);
                    count[k] = c + 1;
                }
            var res = new List<int[]>();
            for (int t = 0; t < T.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = T[t + e], b = T[t + (e + 1) % 3];
                    long k = Math.Min(a, b) * n + Math.Max(a, b);
                    if (count[k] == 1) res.Add(new[] { a, b });
                }
            return res;
        }
    }

    /// <summary>Encadena segmentos de curva de nivel compartiendo claves de arista.</summary>
    internal static class ContourChainer
    {
        public static List<List<XYZ>> Chain(List<long[]> segs, Dictionary<long, XYZ> pts)
        {
            var byKey = new Dictionary<long, List<int>>();
            for (int i = 0; i < segs.Count; i++)
                foreach (long k in segs[i])
                {
                    if (!byKey.TryGetValue(k, out var l)) byKey[k] = l = new List<int>(2);
                    l.Add(i);
                }

            var used = new bool[segs.Count];
            var result = new List<List<XYZ>>();

            // Primero las abiertas (extremo con un solo segmento), luego las cerradas
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < segs.Count; i++)
                {
                    if (used[i]) continue;
                    long start;
                    if (pass == 0)
                    {
                        if (byKey[segs[i][0]].Count == 1) start = segs[i][0];
                        else if (byKey[segs[i][1]].Count == 1) start = segs[i][1];
                        else continue;
                    }
                    else start = segs[i][0];

                    var keys = new List<long> { start };
                    int cur = i;
                    long curKey = start;
                    while (true)
                    {
                        used[cur] = true;
                        long other = segs[cur][0] == curKey ? segs[cur][1] : segs[cur][0];
                        keys.Add(other);
                        curKey = other;
                        int next = -1;
                        foreach (int s in byKey[curKey]) if (!used[s]) { next = s; break; }
                        if (next < 0) break;
                        cur = next;
                    }

                    var line = new List<XYZ>(keys.Count);
                    foreach (long k in keys)
                    {
                        var p = pts[k];
                        if (line.Count > 0)
                        {
                            var q = line[line.Count - 1];
                            if (Math.Abs(p.X - q.X) < 1e-9 && Math.Abs(p.Y - q.Y) < 1e-9) continue;
                        }
                        line.Add(p);
                    }
                    if (line.Count >= 2) result.Add(line);
                }
            }
            return result;
        }
    }
}
