using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Cubicación exacta entre dos triangulaciones: cada triángulo de la primera se recorta con los de la segunda
    /// (polígonos convexos, Sutherland-Hodgman) y en cada pieza la diferencia de cotas es lineal, de modo que la parte
    /// positiva y la negativa se integran de forma analítica.
    /// </summary>
    internal static class TinVolume
    {
        internal sealed class Mesh
        {
            public double[] X, Y, Z;       // coordenadas relativas al origen común
            public int[] T;
            public double[] Gx, Gy, Z0;    // plano de cada triángulo: z = Z0 + Gx (x - x0) + Gy (y - y0)
            public bool[] Ok;              // false si el triángulo es degenerado
        }

        internal sealed class Grid
        {
            public double MinX, MinY, Cell;
            public int Nx, Ny;
            public int[] Start, Items;
        }

        public static VolumeResult Compute(Tin a, Tin b, VolumeOptions o, Func<double, bool> progress)
        {
            // Origen común: la esquina mínima de la zona común (evita perder cifras con coordenadas UTM)
            var ba = a.Bounds; var bb = b.Bounds;
            double ox = Math.Max(ba.MinX, bb.MinX), oy = Math.Max(ba.MinY, bb.MinY);
            double size = Math.Max(Math.Max(ba.Width, ba.Height), Math.Max(bb.Width, bb.Height));
            var ma = Build(a, ox, oy);
            var mb = Build(b, ox, oy);
            var grid = BuildGrid(mb, b.TriangleCount);

            double cut = 0, fill = 0, cutArea = 0, fillArea = 0, noneArea = 0;
            long pieces = 0;
            var stamp = new int[b.TriangleCount];
            int stampId = 0;
            var bufA = new double[16]; var bufB = new double[16];
            double minArea = 1e-13 * size * size;
            int nta = a.TriangleCount;
            for (int ta = 0; ta < nta; ta++)
            {
                if ((ta & 255) == 0 && progress != null && !progress((double)ta / Math.Max(1, nta)))
                    throw new VolumeException("Cálculo cancelado.", true);
                if (!ma.Ok[ta]) continue;
                int i0 = ma.T[3 * ta], i1 = ma.T[3 * ta + 1], i2 = ma.T[3 * ta + 2];
                double minX = Math.Min(ma.X[i0], Math.Min(ma.X[i1], ma.X[i2])), maxX = Math.Max(ma.X[i0], Math.Max(ma.X[i1], ma.X[i2]));
                double minY = Math.Min(ma.Y[i0], Math.Min(ma.Y[i1], ma.Y[i2])), maxY = Math.Max(ma.Y[i0], Math.Max(ma.Y[i1], ma.Y[i2]));
                int gx0 = Clamp((int)Math.Floor((minX - grid.MinX) / grid.Cell), grid.Nx), gx1 = Clamp((int)Math.Floor((maxX - grid.MinX) / grid.Cell), grid.Nx);
                int gy0 = Clamp((int)Math.Floor((minY - grid.MinY) / grid.Cell), grid.Ny), gy1 = Clamp((int)Math.Floor((maxY - grid.MinY) / grid.Cell), grid.Ny);
                stampId++;
                for (int gy = gy0; gy <= gy1; gy++)
                    for (int gx = gx0; gx <= gx1; gx++)
                    {
                        int cell = gy * grid.Nx + gx;
                        for (int k = grid.Start[cell]; k < grid.Start[cell + 1]; k++)
                        {
                            int tb = grid.Items[k];
                            if (stamp[tb] == stampId) continue;
                            stamp[tb] = stampId;
                            if (!mb.Ok[tb]) continue;
                            // Recorte del triángulo de A con el de B
                            int n = 3;
                            bufA[0] = ma.X[i0]; bufA[1] = ma.Y[i0]; bufA[2] = ma.X[i1]; bufA[3] = ma.Y[i1]; bufA[4] = ma.X[i2]; bufA[5] = ma.Y[i2];
                            var src = bufA; var dst = bufB;
                            for (int e = 0; e < 3 && n > 0; e++)
                            {
                                int p = mb.T[3 * tb + e], q = mb.T[3 * tb + (e + 1) % 3];
                                n = ClipHalfPlane(src, n, dst, mb.X[p], mb.Y[p], mb.X[q], mb.Y[q], 1e-12 * size);
                                var tmp = src; src = dst; dst = tmp;
                            }
                            if (n < 3) continue;
                            // Área del polígono y descomposición en abanico
                            double area2 = 0;
                            for (int v = 1; v < n - 1; v++) area2 += Cross(src[0], src[1], src[2 * v], src[2 * v + 1], src[2 * v + 2], src[2 * v + 3]);
                            if (area2 * 0.5 < minArea) continue;
                            pieces++;
                            for (int v = 1; v < n - 1; v++)
                            {
                                double x0 = src[0], y0 = src[1], x1 = src[2 * v], y1 = src[2 * v + 1], x2 = src[2 * v + 2], y2 = src[2 * v + 3];
                                double A = Cross(x0, y0, x1, y1, x2, y2) * 0.5;
                                if (A <= 0) continue;
                                double d0 = PlaneZ(ma, ta, x0, y0) - PlaneZ(mb, tb, x0, y0);
                                double d1 = PlaneZ(ma, ta, x1, y1) - PlaneZ(mb, tb, x1, y1);
                                double d2 = PlaneZ(ma, ta, x2, y2) - PlaneZ(mb, tb, x2, y2);
                                Piece(A, d0, d1, d2, ref cut, ref fill, ref cutArea, ref fillArea, ref noneArea);
                            }
                        }
                    }
            }
            if (progress != null && !progress(1.0)) throw new VolumeException("Cálculo cancelado.", true);
            return new VolumeResult
            {
                Method = VolumeMethod.ExactTin, CellSize = 0, Cut = cut, Fill = fill, CutArea = cutArea, FillArea = fillArea,
                NoVolumeArea = noneArea, CellsEvaluated = pieces
            };
        }

        internal static int Clamp(int v, int n) => v < 0 ? 0 : (v >= n ? n - 1 : v);

        internal static double Cross(double ax, double ay, double bx, double by, double cx, double cy)
            => (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);

        /// <summary>Cota del plano del triángulo <paramref name="t"/> en (x, y) (coordenadas relativas).</summary>
        static double PlaneZ(Mesh m, int t, double x, double y)
        {
            int v = m.T[3 * t];
            return m.Z0[t] + m.Gx[t] * (x - m.X[v]) + m.Gy[t] * (y - m.Y[v]);
        }

        /// <summary>
        /// Recorta el polígono (n puntos en <paramref name="src"/>) por el semiplano a la izquierda de p→q; devuelve los
        /// puntos del resultado en <paramref name="dst"/>.
        /// </summary>
        internal static int ClipHalfPlane(double[] src, int n, double[] dst, double px, double py, double qx, double qy, double eps)
        {
            double dx = qx - px, dy = qy - py, len = Math.Sqrt(dx * dx + dy * dy);
            double tol = eps * len;
            int m = 0;
            double ax = src[2 * (n - 1)], ay = src[2 * (n - 1) + 1];
            double sa = dx * (ay - py) - dy * (ax - px);
            for (int i = 0; i < n; i++)
            {
                double bx = src[2 * i], by = src[2 * i + 1];
                double sb = dx * (by - py) - dy * (bx - px);
                bool ina = sa >= -tol, inb = sb >= -tol;
                if (inb)
                {
                    if (!ina) { double t = sa / (sa - sb); dst[2 * m] = ax + t * (bx - ax); dst[2 * m + 1] = ay + t * (by - ay); m++; }
                    dst[2 * m] = bx; dst[2 * m + 1] = by; m++;
                }
                else if (ina)
                {
                    double t = sa / (sa - sb); dst[2 * m] = ax + t * (bx - ax); dst[2 * m + 1] = ay + t * (by - ay); m++;
                }
                ax = bx; ay = by; sa = sb;
            }
            return m;
        }

        /// <summary>Integra |Δ| sobre un triángulo de área <paramref name="area"/> con la diferencia lineal d0, d1, d2 en sus vértices.</summary>
        static void Piece(double area, double d0, double d1, double d2, ref double cut, ref double fill, ref double cutArea, ref double fillArea, ref double noneArea)
        {
            const double e = 1e-9;
            double mx = Math.Max(d0, Math.Max(d1, d2)), mn = Math.Min(d0, Math.Min(d1, d2));
            double sum = d0 + d1 + d2;
            if (mx <= e && mn >= -e) { noneArea += area; return; }
            if (mn >= -e) { cut += area * sum / 3.0; cutArea += area; return; }
            if (mx <= e) { fill += -area * sum / 3.0; fillArea += area; return; }
            // Mixto: el vértice cuyo signo es distinto del de los otros dos
            bool s0 = d0 > 0, s1 = d1 > 0, s2 = d2 > 0;
            double dp, dq, dr;
            if (s0 == s1) { dp = d2; dq = d0; dr = d1; }
            else if (s0 == s2) { dp = d1; dq = d0; dr = d2; }
            else { dp = d0; dq = d1; dr = d2; }
            double t1 = dp / (dp - dq), t2 = dp / (dp - dr);
            double small = area * t1 * t2, smallVol = small * dp / 3.0, restVol = area * sum / 3.0 - smallVol;
            if (dp > 0) { cut += smallVol; cutArea += small; fill += -restVol; fillArea += area - small; }
            else { fill += -smallVol; fillArea += small; cut += restVol; cutArea += area - small; }
        }

        internal static Mesh Build(Tin t, double ox, double oy)
        {
            int nv = t.VertexCount, nt = t.TriangleCount;
            var m = new Mesh { X = new double[nv], Y = new double[nv], Z = t.Z, T = t.T, Gx = new double[nt], Gy = new double[nt], Z0 = new double[nt], Ok = new bool[nt] };
            for (int i = 0; i < nv; i++) { m.X[i] = t.X[i] - ox; m.Y[i] = t.Y[i] - oy; }
            for (int k = 0; k < nt; k++)
            {
                int a = t.T[3 * k], b = t.T[3 * k + 1], c = t.T[3 * k + 2];
                double x1 = m.X[b] - m.X[a], y1 = m.Y[b] - m.Y[a], x2 = m.X[c] - m.X[a], y2 = m.Y[c] - m.Y[a];
                double det = x1 * y2 - x2 * y1;
                double z1 = t.Z[b] - t.Z[a], z2 = t.Z[c] - t.Z[a];
                if (!(Math.Abs(det) > 1e-14) || double.IsNaN(det)) continue;
                m.Gx[k] = (z1 * y2 - z2 * y1) / det;
                m.Gy[k] = (x1 * z2 - x2 * z1) / det;
                m.Z0[k] = t.Z[a];
                m.Ok[k] = true;
            }
            return m;
        }

        internal static Grid BuildGrid(Mesh m, int nt)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            for (int k = 0; k < nt; k++)
            {
                if (!m.Ok[k]) continue;
                for (int j = 0; j < 3; j++)
                {
                    int v = m.T[3 * k + j];
                    if (m.X[v] < minX) minX = m.X[v]; if (m.X[v] > maxX) maxX = m.X[v];
                    if (m.Y[v] < minY) minY = m.Y[v]; if (m.Y[v] > maxY) maxY = m.Y[v];
                }
            }
            if (minX > maxX) { minX = minY = 0; maxX = maxY = 1; }
            double w = Math.Max(maxX - minX, 1e-9), h = Math.Max(maxY - minY, 1e-9);
            double cell = Math.Sqrt(w * h / Math.Max(1, nt)) * 1.5;
            cell = Math.Max(cell, Math.Max(w, h) / 2000.0);
            var g = new Grid { MinX = minX, MinY = minY, Cell = cell, Nx = (int)Math.Floor(w / cell) + 1, Ny = (int)Math.Floor(h / cell) + 1 };
            var count = new int[g.Nx * g.Ny + 1];
            for (int pass = 0; pass < 2; pass++)
            {
                var fillPos = pass == 1 ? (int[])g.Start.Clone() : null;
                for (int k = 0; k < nt; k++)
                {
                    if (!m.Ok[k]) continue;
                    int a = m.T[3 * k], b = m.T[3 * k + 1], c = m.T[3 * k + 2];
                    double x0 = Math.Min(m.X[a], Math.Min(m.X[b], m.X[c])), x1 = Math.Max(m.X[a], Math.Max(m.X[b], m.X[c]));
                    double y0 = Math.Min(m.Y[a], Math.Min(m.Y[b], m.Y[c])), y1 = Math.Max(m.Y[a], Math.Max(m.Y[b], m.Y[c]));
                    int cx0 = Clamp((int)Math.Floor((x0 - minX) / cell), g.Nx), cx1 = Clamp((int)Math.Floor((x1 - minX) / cell), g.Nx);
                    int cy0 = Clamp((int)Math.Floor((y0 - minY) / cell), g.Ny), cy1 = Clamp((int)Math.Floor((y1 - minY) / cell), g.Ny);
                    for (int cy = cy0; cy <= cy1; cy++)
                        for (int cx = cx0; cx <= cx1; cx++)
                        {
                            int idx = cy * g.Nx + cx;
                            if (pass == 0) count[idx + 1]++; else g.Items[fillPos[idx]++] = k;
                        }
                }
                if (pass == 0)
                {
                    for (int i = 0; i < g.Nx * g.Ny; i++) count[i + 1] += count[i];
                    g.Start = count;
                    g.Items = new int[count[g.Nx * g.Ny]];
                }
            }
            return g;
        }
    }
}
