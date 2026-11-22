using System;

namespace IMTerra.Core
{
    /// <summary>Matemática de la clotoide (spec 006b, RF-1): coordenadas locales por serie de potencias, sin integración numérica.</summary>
    public static class ClothoidMath
    {
        /// <summary>Ángulo girado desde el extremo de curvatura 0 a la distancia s: θ = s²/(2A²) (rad).</summary>
        public static double Theta(double a, double s) { throw new NotImplementedException(); }

        /// <summary>Coordenadas locales (x a lo largo de la tangente del extremo de curvatura 0, y hacia el centro) a la distancia s de ese extremo.</summary>
        public static void Local(double a, double s, out double x, out double y) { throw new NotImplementedException(); }
    }
}
