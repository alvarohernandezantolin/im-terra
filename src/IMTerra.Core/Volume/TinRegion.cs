using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Zona común de dos triangulaciones (la parte del plano cubierta por las dos): calcula el área de la intersección
    /// de un rectángulo con esa zona, recortándolo con los triángulos de la primera y de la segunda.
    /// </summary>
    internal sealed class TinRegion
    {
        readonly TinVolume.Mesh _ma, _mb;
        readonly TinVolume.Grid _ga, _gb;
        readonly int[] _stampA, _stampB;
        int _idA, _idB;
        readonly double _ox, _oy, _eps;
        readonly double[] _r = new double[16], _p = new double[32], _q = new double[32], _t = new double[32], _s1 = new double[32], _s2 = new double[32];

        public TinRegion(Tin a, Tin b)
        {
            var ba = a.Bounds; var bb = b.Bounds;
            _ox = Math.Max(ba.MinX, bb.MinX); _oy = Math.Max(ba.MinY, bb.MinY);
            double size = Math.Max(Math.Max(ba.Width, ba.Height), Math.Max(bb.Width, bb.Height));
            _eps = 1e-12 * size;
            _ma = TinVolume.Build(a, _ox, _oy); _mb = TinVolume.Build(b, _ox, _oy);
            _ga = TinVolume.BuildGrid(_ma, a.TriangleCount); _gb = TinVolume.BuildGrid(_mb, b.TriangleCount);
            _stampA = new int[a.TriangleCount]; _stampB = new int[b.TriangleCount];
        }

        /// <summary>Área de la parte del rectángulo [x0, x1] x [y0, y1] (coordenadas absolutas) que cae en la zona común.</summary>
        public double Area(double x0, double y0, double x1, double y1)
        {
            x0 -= _ox; x1 -= _ox; y0 -= _oy; y1 -= _oy;
            _r[0] = x0; _r[1] = y0; _r[2] = x1; _r[3] = y0; _r[4] = x1; _r[5] = y1; _r[6] = x0; _r[7] = y1;
            double total = 0;
            _idA++;
            int gx0 = TinVolume.Clamp((int)Math.Floor((x0 - _ga.MinX) / _ga.Cell), _ga.Nx), gx1 = TinVolume.Clamp((int)Math.Floor((x1 - _ga.MinX) / _ga.Cell), _ga.Nx);
            int gy0 = TinVolume.Clamp((int)Math.Floor((y0 - _ga.MinY) / _ga.Cell), _ga.Ny), gy1 = TinVolume.Clamp((int)Math.Floor((y1 - _ga.MinY) / _ga.Cell), _ga.Ny);
            for (int gy = gy0; gy <= gy1; gy++)
                for (int gx = gx0; gx <= gx1; gx++)
                {
                    int cell = gy * _ga.Nx + gx;
                    for (int k = _ga.Start[cell]; k < _ga.Start[cell + 1]; k++)
                    {
                        int ta = _ga.Items[k];
                        if (_stampA[ta] == _idA) continue;
                        _stampA[ta] = _idA;
                        if (!_ma.Ok[ta]) continue;
                        int n = Clip(_r, 4, _p, _s1, _ma, ta);
                        if (n < 3) continue;
                        total += AgainstB(n);
                    }
                }
            return total;
        }

        /// <summary>
        /// Recorta el polígono <paramref name="src"/> (n puntos) con los tres lados del triángulo; el resultado queda en
        /// <paramref name="dst"/>. <paramref name="spare"/> es un buffer auxiliar distinto de los dos.
        /// </summary>
        int Clip(double[] src, int n, double[] dst, double[] spare, TinVolume.Mesh m, int tri)
        {
            double[] s = src, d = dst;
            for (int e = 0; e < 3 && n > 0; e++)
            {
                int u = m.T[3 * tri + e], v = m.T[3 * tri + (e + 1) % 3];
                n = TinVolume.ClipHalfPlane(s, n, d, m.X[u], m.Y[u], m.X[v], m.Y[v], _eps);
                // primer recorte: src -> dst; después se alterna entre dst y spare
                if (e == 0) { s = dst; d = spare; }
                else { var tmp = s; s = d; d = tmp; }
            }
            if (!ReferenceEquals(s, dst)) Array.Copy(s, dst, 2 * Math.Max(n, 0));
            return n;
        }

        double AgainstB(int n)
        {
            // Polígono resultante de recortar con A: en _p (n puntos); se recorta con cada triángulo de B cercano
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                double x = _p[2 * i], y = _p[2 * i + 1];
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
            }
            double total = 0;
            _idB++;
            int gx0 = TinVolume.Clamp((int)Math.Floor((minX - _gb.MinX) / _gb.Cell), _gb.Nx), gx1 = TinVolume.Clamp((int)Math.Floor((maxX - _gb.MinX) / _gb.Cell), _gb.Nx);
            int gy0 = TinVolume.Clamp((int)Math.Floor((minY - _gb.MinY) / _gb.Cell), _gb.Ny), gy1 = TinVolume.Clamp((int)Math.Floor((maxY - _gb.MinY) / _gb.Cell), _gb.Ny);
            for (int gy = gy0; gy <= gy1; gy++)
                for (int gx = gx0; gx <= gx1; gx++)
                {
                    int cell = gy * _gb.Nx + gx;
                    for (int k = _gb.Start[cell]; k < _gb.Start[cell + 1]; k++)
                    {
                        int tb = _gb.Items[k];
                        if (_stampB[tb] == _idB) continue;
                        _stampB[tb] = _idB;
                        if (!_mb.Ok[tb]) continue;
                        Array.Copy(_p, _t, 2 * n);
                        int m = Clip(_t, n, _q, _s2, _mb, tb);
                        if (m < 3) continue;
                        double a2 = 0;
                        for (int v = 1; v < m - 1; v++) a2 += TinVolume.Cross(_q[0], _q[1], _q[2 * v], _q[2 * v + 1], _q[2 * v + 2], _q[2 * v + 3]);
                        if (a2 > 0) total += a2 * 0.5;
                    }
                }
            return total;
        }
    }
}
