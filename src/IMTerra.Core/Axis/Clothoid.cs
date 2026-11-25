using System;

namespace IMTerra.Core
{
    /// <summary>Matemática de la clotoide (spec 006b, RF-1): coordenadas locales por serie de potencias, sin integración numérica.</summary>
    public static class ClothoidMath
    {
        /// <summary>Ángulo girado desde el extremo de curvatura 0 a la distancia s: θ = s²/(2A²) (rad).</summary>
        public static double Theta(double a, double s) { return s * s / (2 * a * a); }

        /// <summary>
        /// Coordenadas locales a la distancia s del extremo de curvatura 0: x a lo largo de la tangente de ese extremo e y hacia el centro.
        /// x = s·Σ (−1)ⁿ θ²ⁿ/((4n+1)(2n)!) ; y = s·Σ (−1)ⁿ θ²ⁿ⁺¹/((4n+3)(2n+1)!), con θ = s²/(2A²).
        /// </summary>
        public static void Local(double a, double s, out double x, out double y)
        {
            double th = Theta(a, s), th2 = th * th;
            double tx = 1.0, ty = th; // términos sin los divisores (4n+1), (4n+3)
            double sx = 1.0, sy = th / 3.0;
            // t_n = (−1)ⁿ θ²ⁿ/(2n)! ; u_n = (−1)ⁿ θ²ⁿ⁺¹/(2n+1)!
            for (int n = 1; n < 40; n++)
            {
                tx *= -th2 / ((2.0 * n - 1) * (2.0 * n));
                ty *= -th2 / ((2.0 * n) * (2.0 * n + 1));
                double dx = tx / (4.0 * n + 1), dy = ty / (4.0 * n + 3);
                sx += dx; sy += dy;
                if (Math.Abs(dx) < 1e-18 && Math.Abs(dy) < 1e-18) break;
            }
            x = s * sx; y = s * sy;
        }
    }
}
