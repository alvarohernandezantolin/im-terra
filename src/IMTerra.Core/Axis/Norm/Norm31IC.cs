using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Parámetros y reglas de la norma 3.1-IC (2016) para la comprobación en planta (spec 062b, RF-2). Las tablas son las de la norma (radio
    /// mínimo por grupo, recta dependiente); la búsqueda y las reglas de coordinación y de clotoides reproducen a el programa de referencia
    /// (Funciones_probadas.md §79). Funciones puras.
    /// </summary>
    public static class Norm31IC
    {
        // Vp (km/h) → valor, de mayor a menor Vp (3.1-IC, tablas 4.3 y 4.4)
        static readonly double[] RminG1 = { 140, 1050, 130, 850 };
        static readonly double[] RminG2 = { 120, 700, 110, 550, 100, 450, 90, 350, 80, 250 };
        static readonly double[] RminG3 = { 90, 350, 80, 265, 70, 190, 60, 130, 50, 85, 40, 50 };
        static readonly double[] Lmaxdep = { 140, 400, 130, 400, 120, 400, 110, 400, 100, 400, 90, 300, 80, 230, 70, 175 };

        /// <summary>
        /// Búsqueda en una tabla por Vp (§79.1): el valor del mayor Vp de la tabla ≤ Vp; por debajo de la tabla, el del menor Vp
        /// (<paramref name="belowIsZero"/>: 0, como el programa de referencia con el radio mínimo del grupo 1).
        /// </summary>
        static double Lookup(double[] t, double vp, bool belowIsZero)
        {
            for (int i = 0; i < t.Length; i += 2) if (t[i] <= vp + 1e-9) return t[i + 1];
            return belowIsZero ? 0 : t[t.Length - 1];
        }

        static void CheckGroup(int group) { if (group < 1 || group > 3) throw new ArgumentException("El grupo de carreteras debe ser 1, 2 o 3"); }

        /// <summary>Radio mínimo en función de la velocidad de proyecto (4.3.2).</summary>
        public static double MinRadius(int group, double vp)
        {
            CheckGroup(group);
            return group == 1 ? Lookup(RminG1, vp, true) : group == 2 ? Lookup(RminG2, vp, false) : Lookup(RminG3, vp, false);
        }

        /// <summary>Longitud máxima de recta dependiente (4.5): por debajo se coordinan las curvas de sus extremos.</summary>
        public static double DependentStraight(double vp) { return Lookup(Lmaxdep, vp, false); }

        /// <summary>Longitud máxima de recta (4.2.1): 16,70·Vp.</summary>
        public static double MaxStraight(double vp) { return 16.70 * vp; }
        /// <summary>Longitud mínima de recta en S (4.2.1): 1,39·Vp.</summary>
        public static double MinStraightS(double vp) { return 1.39 * vp; }
        /// <summary>Longitud mínima de recta en C (4.2.1): 2,78·Vp.</summary>
        public static double MinStraightC(double vp) { return 2.78 * vp; }

        /// <summary>Radio por debajo del cual la curva no entra en la relación de radios consecutivos (4.5): 50 m.</summary>
        public const double CoordMinRadius = 50;

        /// <summary>Radio mínimo de la curva contigua a una de radio R tras una recta dependiente (§79.3): 50/77·R + 7,8 hasta 450, 8/27·R + 166,7 después, hasta 700.</summary>
        public static double CoordMin(double r)
        {
            double f = r < 450 ? 50.0 / 77.0 * r + 7.8 : 8.0 / 27.0 * r + 166.7;
            return Math.Min(700, f);
        }

        /// <summary>Radio máximo de la curva contigua a una de radio R (§79.3): 1,5875·R − 14,4 hasta 450, 4,4·R − 1280 hasta 700; sin límite desde 700.</summary>
        public static double CoordMax(double r)
        {
            if (r >= 700) return double.PositiveInfinity;
            return r < 450 ? 1.5875 * r - 14.4 : 4.4 * r - 1280;
        }

        /// <summary>Radio mínimo de las curvas en los extremos de una recta independiente (§79.3): grupo 1, no se comprueba (0); grupo 2, 700; grupo 3, 2·Rmin(Vp) (hipótesis, D-5).</summary>
        public static double IndependentRadius(int group, double vp)
        {
            CheckGroup(group);
            return group == 1 ? 0 : group == 2 ? 700 : 2 * MinRadius(3, vp);
        }

        /// <summary>Longitud mínima de clotoide de los criterios III.2 (√(12·R), R &lt; 972) y III.1 (R/9) (§79.3).</summary>
        public static double MinClothoidLength(double r) { return r < 972 ? Math.Sqrt(12 * r) : r / 9; }

        /// <summary>Parámetro máximo de clotoide (4.4.4): √(1,5 · Lmin · R).</summary>
        public static double MaxClothoidA(double r) { return Math.Sqrt(1.5 * MinClothoidLength(r) * r); }

        /// <summary>Criterio III.1 (4.4.3.3): A ≥ R/3.</summary>
        public static double MinAIII1(double r) { return r / 3; }
        /// <summary>Criterio III.2 (4.4.3.3): A ≥ (12·R³)^¼ (solo con R &lt; 972).</summary>
        public static double MinAIII2(double r) { return Math.Pow(12 * r * r * r, 0.25); }
        /// <summary>Criterio III.3 (4.4.3.3): A ≥ R·√(π·Ω/500), Ω en gon (deflexión total de la curva).</summary>
        public static double MinAIII3(double r, double omegaGon) { return r * Math.Sqrt(Math.PI * omegaGon / 500); }

        /// <summary>Tolerancias del parámetro y de la longitud (0,001) y umbral del uso sistemático del radio mínimo (50 %).</summary>
        public const double TolParameter = 0.001, SystematicPercent = 50;
    }
}
