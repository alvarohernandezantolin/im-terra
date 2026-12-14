using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Distancia de parada de la norma 3.1-IC, apartado 3.2.1, como la calcula el programa de referencia (spec 062d, RF-1; §80.1):
    /// <c>Dp = V·t/3,6 + V²/(254·(fl + i))</c>, con t = 2 s, i la inclinación de la rasante en tanto por uno (positiva en subida) y fl el coeficiente de
    /// rozamiento longitudinal de la velocidad. Los fl son los que reproducen las 204 filas de <c>Config\es\visibilidad\ES-Visibilidad.dat</c> de la
    /// instalación de el programa de referencia (40 a 150 km/h); entre dos velocidades se interpola (P-4).
    /// </summary>
    public static class StoppingDistance
    {
        /// <summary>Tiempo de percepción y reacción (s).</summary>
        public const double ReactionTime = 2.0;

        static readonly double[] Speeds = { 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150 };
        static readonly double[] Fls = { 0.432, 0.411, 0.390, 0.369, 0.348, 0.334, 0.320, 0.306, 0.291, 0.277, 0.263, 0.263 };

        /// <summary>Velocidades mínima y máxima de la tabla (km/h).</summary>
        public static double MinSpeed { get { return Speeds[0]; } }
        public static double MaxSpeed { get { return Speeds[Speeds.Length - 1]; } }

        /// <summary>fl de la velocidad (km/h): el de la tabla, interpolado entre dos velocidades, o el del extremo fuera de ella.</summary>
        public static double Fl(double speed) { bool o; return Fl(speed, out o); }

        /// <summary>Como <see cref="Fl(double)"/>; <paramref name="outOfRange"/> dice si la velocidad está fuera de la tabla.</summary>
        public static double Fl(double speed, out bool outOfRange)
        {
            outOfRange = !(speed >= Speeds[0] && speed <= Speeds[Speeds.Length - 1]);
            if (double.IsNaN(speed) || speed <= Speeds[0]) return Fls[0];
            if (speed >= Speeds[Speeds.Length - 1]) return Fls[Fls.Length - 1];
            int k = 0;
            while (Speeds[k + 1] < speed) k++;
            double t = (speed - Speeds[k]) / (Speeds[k + 1] - Speeds[k]);
            return Fls[k] + (Fls[k + 1] - Fls[k]) * t;
        }

        /// <summary>Distancia de parada (m) a <paramref name="speed"/> km/h con inclinación <paramref name="grade"/> (tanto por uno); NaN si fl + i ≤ 0.</summary>
        public static double Distance(double speed, double fl, double grade)
        {
            double den = fl + grade;
            if (!(den > 0)) return double.NaN;
            return speed * ReactionTime / 3.6 + speed * speed / (254.0 * den);
        }

        /// <summary>
        /// Velocidad (km/h) cuya distancia de parada es <paramref name="distance"/>, con el fl dado (el programa de referencia usa el de la velocidad de proyecto): bisección en
        /// [0, 400]. NaN si fl + i ≤ 0 o la distancia no es positiva.
        /// </summary>
        public static double SpeedFor(double distance, double fl, double grade)
        {
            if (!(distance > 0) || !(fl + grade > 0)) return double.NaN;
            double lo = 0, hi = 400;
            if (Distance(hi, fl, grade) < distance) return hi;
            for (int k = 0; k < 100; k++)
            {
                double mid = (lo + hi) / 2;
                if (Distance(mid, fl, grade) < distance) lo = mid; else hi = mid;
            }
            return (lo + hi) / 2;
        }
    }
}
