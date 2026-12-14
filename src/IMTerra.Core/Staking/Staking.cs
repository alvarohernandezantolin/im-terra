using System;

namespace IMTerra.Core
{
    /// <summary>Unidad en que se muestran los azimut (D-3): gon (centesimal, la de el programa de referencia) o grados decimales.</summary>
    public enum AngleUnit { Gon, Degrees }

    /// <summary>
    /// Cálculo de replanteo (spec 027a, RF-3): azimut centesimal (gon) desde el norte en sentido horario y distancia entre dos puntos de planta [APP §57].
    /// </summary>
    public static class Staking
    {
        /// <summary>Azimut de (x1, y1) a (x2, y2) en gon, en [0, 400): <c>atan2(dX, dY)</c>; 0 si los puntos coinciden.</summary>
        public static double Azimuth(double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1, dy = y2 - y1;
            if (dx == 0 && dy == 0) return 0;
            return Normalize(Math.Atan2(dx, dy) * 200.0 / Math.PI);
        }

        public static double Distance(double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1, dy = y2 - y1;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Lleva un ángulo en gon a [0, 400).</summary>
        public static double Normalize(double gon)
        {
            double r = gon % 400.0;
            if (r < 0) r += 400.0;
            return r >= 400.0 ? 0 : r;
        }

        /// <summary>Convierte gon a la unidad pedida.</summary>
        public static double Convert(double gon, AngleUnit unit) { return unit == AngleUnit.Degrees ? gon * 0.9 : gon; }

        /// <summary>Convierte un ángulo de la unidad dada a gon.</summary>
        public static double FromUnit(double value, AngleUnit unit) { return unit == AngleUnit.Degrees ? value / 0.9 : value; }

        public static string UnitSymbol(AngleUnit unit) { return unit == AngleUnit.Degrees ? "°" : "g"; }
    }
}
