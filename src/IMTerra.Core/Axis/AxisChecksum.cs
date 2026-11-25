using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Suma de control de los vértices de un eje (spec 006a, RF-10): detecta que la polilínea guardada se ha deformado respecto de sus datos.</summary>
    public static class AxisChecksum
    {
        /// <summary>FNV-1a de 64 bits sobre X e Y (redondeadas a 1e-6) y el bulge (a 1e-9) de cada vértice, en hexadecimal.</summary>
        public static string Compute(IList<double> x, IList<double> y, IList<double> bulge)
        {
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < x.Count; i++)
            {
                h = Mix(h, Math.Round(x[i] * 1e6));
                h = Mix(h, Math.Round(y[i] * 1e6));
                h = Mix(h, Math.Round((bulge != null && i < bulge.Count ? bulge[i] : 0) * 1e9));
            }
            return h.ToString("x16", CultureInfo.InvariantCulture);
        }

        static ulong Mix(ulong h, double v)
        {
            long l = (long)v;
            if (l == 0) l = 0; // -0 → 0
            ulong u = unchecked((ulong)l);
            for (int b = 0; b < 8; b++)
            {
                h ^= (u >> (8 * b)) & 0xFF;
                h = unchecked(h * 1099511628211UL);
            }
            return h;
        }
    }
}
