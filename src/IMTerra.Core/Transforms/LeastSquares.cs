using System;

namespace IMTerra.Core
{
    /// <summary>Álgebra pequeña para los ajustes por mínimos cuadrados (matrices de hasta 8×8).</summary>
    public static class LeastSquares
    {
        /// <summary>Inversa por Gauss-Jordan con pivoteo parcial. <paramref name="singular"/> si el pivote es despreciable.</summary>
        public static double[,] Invert(double[,] a, out bool singular)
        {
            int n = a.GetLength(0);
            var m = new double[n, 2 * n];
            double big = 0;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++) { m[i, j] = a[i, j]; if (Math.Abs(a[i, j]) > big) big = Math.Abs(a[i, j]); }
            for (int i = 0; i < n; i++) m[i, n + i] = 1;
            singular = big == 0;
            if (singular) return null;
            for (int c = 0; c < n; c++)
            {
                int p = c;
                for (int r = c + 1; r < n; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[p, c])) p = r;
                if (Math.Abs(m[p, c]) < 1e-13 * big) { singular = true; return null; }
                if (p != c) for (int j = 0; j < 2 * n; j++) { double t = m[c, j]; m[c, j] = m[p, j]; m[p, j] = t; }
                double d = m[c, c];
                for (int j = 0; j < 2 * n; j++) m[c, j] /= d;
                for (int r = 0; r < n; r++)
                {
                    if (r == c) continue;
                    double f = m[r, c];
                    if (f == 0) continue;
                    for (int j = 0; j < 2 * n; j++) m[r, j] -= f * m[c, j];
                }
            }
            var inv = new double[n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) inv[i, j] = m[i, n + j];
            singular = false;
            return inv;
        }

        /// <summary>JᵀJ.</summary>
        public static double[,] Normal(double[,] j)
        {
            int m = j.GetLength(0), n = j.GetLength(1);
            var r = new double[n, n];
            for (int a = 0; a < n; a++)
                for (int b = a; b < n; b++)
                {
                    double s = 0;
                    for (int k = 0; k < m; k++) s += j[k, a] * j[k, b];
                    r[a, b] = s; r[b, a] = s;
                }
            return r;
        }

        /// <summary>Jᵀv.</summary>
        public static double[] NormalRhs(double[,] j, double[] v)
        {
            int m = j.GetLength(0), n = j.GetLength(1);
            var r = new double[n];
            for (int a = 0; a < n; a++)
            {
                double s = 0;
                for (int k = 0; k < m; k++) s += j[k, a] * v[k];
                r[a] = s;
            }
            return r;
        }

        /// <summary>Resuelve el sistema sobredeterminado J·x = v por ecuaciones normales. Devuelve la matriz de cofactores (JᵀJ)⁻¹ en <paramref name="q"/>; null si es singular.</summary>
        public static double[] Solve(double[,] j, double[] v, out double[,] q)
        {
            q = Invert(Normal(j), out bool sing);
            if (sing) return null;
            var b = NormalRhs(j, v);
            int n = b.Length;
            var x = new double[n];
            for (int a = 0; a < n; a++) { double s = 0; for (int c = 0; c < n; c++) s += q[a, c] * b[c]; x[a] = s; }
            return x;
        }

        public static double[,] Mul3(double[,] a, double[,] b)
        {
            var r = new double[3, 3];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { double s = 0; for (int k = 0; k < 3; k++) s += a[i, k] * b[k, j]; r[i, j] = s; }
            return r;
        }

        /// <summary>Autovalores y autovectores de una matriz simétrica por Jacobi (columnas de <paramref name="vec"/>).</summary>
        public static double[] EigenSymmetric(double[,] a0, out double[,] vec)
        {
            int n = a0.GetLength(0);
            var a = (double[,])a0.Clone();
            vec = new double[n, n];
            for (int i = 0; i < n; i++) vec[i, i] = 1;
            for (int sweep = 0; sweep < 60; sweep++)
            {
                double off = 0;
                for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) off += a[i, j] * a[i, j];
                if (off < 1e-30) break;
                for (int p = 0; p < n - 1; p++)
                    for (int q = p + 1; q < n; q++)
                    {
                        if (Math.Abs(a[p, q]) < 1e-300) continue;
                        double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                        double t = Math.Sign(theta == 0 ? 1 : theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                        double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                        for (int k = 0; k < n; k++)
                        {
                            double akp = a[k, p], akq = a[k, q];
                            a[k, p] = c * akp - s * akq; a[k, q] = s * akp + c * akq;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double apk = a[p, k], aqk = a[q, k];
                            a[p, k] = c * apk - s * aqk; a[q, k] = s * apk + c * aqk;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double vkp = vec[k, p], vkq = vec[k, q];
                            vec[k, p] = c * vkp - s * vkq; vec[k, q] = s * vkp + c * vkq;
                        }
                    }
            }
            var ev = new double[n];
            for (int i = 0; i < n; i++) ev[i] = a[i, i];
            return ev;
        }
    }
}
