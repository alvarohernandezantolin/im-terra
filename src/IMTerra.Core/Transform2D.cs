using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    public enum TransformType
    {
        Helmert,
        Afin
    }

    /// <summary>
    /// Transformación plana: x' = A*x + B*y + C ; y' = D*x + E*y + F
    /// Ajustada por mínimos cuadrados (Helmert 2D con ≥2 pares, afín con ≥3).
    /// </summary>
    public sealed class Transform2D
    {
        public double A = 1, B, C, D, E = 1, F;
        public double Rms;
        public double MaxResidual;
        public double[] Residuals = new double[0];

        public void Apply(double x, double y, out double xo, out double yo)
        {
            xo = A * x + B * y + C;
            yo = D * x + E * y + F;
        }

        /// <summary>Aplica sólo la parte lineal (para vectores).</summary>
        public void ApplyVector(double x, double y, out double xo, out double yo)
        {
            xo = A * x + B * y;
            yo = D * x + E * y;
        }

        public double ScaleX => Math.Sqrt(A * A + D * D);
        public double ScaleY => Math.Sqrt(B * B + E * E);
        public double RotationDeg => Math.Atan2(D, A) * 180 / Math.PI;

        public static Transform2D Fit(IList<XYZ> src, IList<XYZ> dst, TransformType type)
        {
            int n = src.Count;
            if (n != dst.Count) throw new ArgumentException("Número de pares distinto.");
            if (type == TransformType.Helmert && n < 2) throw new ArgumentException("Helmert necesita al menos 2 pares de puntos.");
            if (type == TransformType.Afin && n < 3) throw new ArgumentException("La transformación afín necesita al menos 3 pares de puntos.");

            double sx = 0, sy = 0, tx = 0, ty = 0;
            for (int i = 0; i < n; i++) { sx += src[i].X; sy += src[i].Y; tx += dst[i].X; ty += dst[i].Y; }
            sx /= n; sy /= n; tx /= n; ty /= n;

            var t = new Transform2D();
            if (type == TransformType.Helmert)
            {
                double num1 = 0, num2 = 0, den = 0;
                for (int i = 0; i < n; i++)
                {
                    double x = src[i].X - sx, y = src[i].Y - sy, X = dst[i].X - tx, Y = dst[i].Y - ty;
                    num1 += x * X + y * Y;
                    num2 += x * Y - y * X;
                    den += x * x + y * y;
                }
                if (den <= 0) throw new InvalidOperationException("Los puntos origen son coincidentes.");
                double a = num1 / den, b = num2 / den;
                t.A = a; t.B = -b; t.D = b; t.E = a;
            }
            else
            {
                double sxx = 0, sxy = 0, syy = 0, sxX = 0, syX = 0, sxY = 0, syY = 0;
                for (int i = 0; i < n; i++)
                {
                    double x = src[i].X - sx, y = src[i].Y - sy, X = dst[i].X - tx, Y = dst[i].Y - ty;
                    sxx += x * x; sxy += x * y; syy += y * y;
                    sxX += x * X; syX += y * X; sxY += x * Y; syY += y * Y;
                }
                double det = sxx * syy - sxy * sxy;
                if (Math.Abs(det) < 1e-12) throw new InvalidOperationException("Los puntos origen están alineados; use Helmert.");
                t.A = (sxX * syy - syX * sxy) / det;
                t.B = (syX * sxx - sxX * sxy) / det;
                t.D = (sxY * syy - syY * sxy) / det;
                t.E = (syY * sxx - sxY * sxy) / det;
            }
            t.C = tx - (t.A * sx + t.B * sy);
            t.F = ty - (t.D * sx + t.E * sy);

            t.Residuals = new double[n];
            double sum = 0, max = 0;
            for (int i = 0; i < n; i++)
            {
                t.Apply(src[i].X, src[i].Y, out double xo, out double yo);
                double r = Math.Sqrt((xo - dst[i].X) * (xo - dst[i].X) + (yo - dst[i].Y) * (yo - dst[i].Y));
                t.Residuals[i] = r;
                sum += r * r;
                if (r > max) max = r;
            }
            t.Rms = Math.Sqrt(sum / n);
            t.MaxResidual = max;
            return t;
        }
    }
}
