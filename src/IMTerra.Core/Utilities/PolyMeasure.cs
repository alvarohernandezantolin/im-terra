using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    public struct Lengths
    {
        public double L2, L3;
    }

    /// <summary>Longitudes 2D y 3D de polilíneas, pendiente y los textos de los rótulos (spec 029b, RF-2, RF-5 y RF-6).</summary>
    public static class PolyMeasure
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>
        /// Longitud 2D (con el desarrollo de los tramos con bulge) y 3D (cada tramo: √(desarrollo² + desnivel²)). <paramref name="z"/> puede ser null (cota 0).
        /// </summary>
        public static Lengths Of(IList<PolyVertex> v, IList<double> z, bool closed)
        {
            var res = new Lengths();
            int n = v.Count;
            if (n < 2) return res;
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int j = (i + 1) % n;
                double dx = v[j].X - v[i].X, dy = v[j].Y - v[i].Y;
                double chord = Math.Sqrt(dx * dx + dy * dy);
                double d2 = chord;
                if (Math.Abs(v[i].Bulge) > 1e-12 && chord > 1e-12)
                {
                    double theta = 4 * Math.Atan(Math.Abs(v[i].Bulge));
                    d2 = chord * theta / (2 * Math.Sin(theta / 2));
                }
                double dz = z != null && i < z.Count && j < z.Count ? z[j] - z[i] : 0;
                res.L2 += d2;
                res.L3 += Math.Sqrt(d2 * d2 + dz * dz);
            }
            return res;
        }

        /// <summary>Pendiente en % entre dos cotas separadas por una distancia en planta; NaN si la distancia es nula.</summary>
        public static double Slope(double z0, double z1, double d2)
        {
            return d2 <= 1e-12 ? double.NaN : (z1 - z0) / d2 * 100.0;
        }

        /// <summary>Texto de la pendiente: un decimal y «%» («-297.4%») [APP §37].</summary>
        public static string Percent(double p)
        {
            double r = Math.Round(p, 1, MidpointRounding.AwayFromZero) + 0.0;
            return r.ToString("0.0", Inv) + "%";
        }

        /// <summary>Texto del rótulo de longitud de el programa de referencia: «Pol n», «Dist 2D:67.678», «Dist 3D:116.878» (líneas separadas por salto de línea) [APP §37].</summary>
        public static string LengthText(string name, double l2, double l3, bool show2D, bool show3D, bool showName)
        {
            var sb = new StringBuilder();
            if (showName) sb.Append(name);
            if (show2D) { if (sb.Length > 0) sb.Append('\n'); sb.Append("Dist 2D:").Append(l2.ToString("0.000", Inv)); }
            if (show3D) { if (sb.Length > 0) sb.Append('\n'); sb.Append("Dist 3D:").Append(l3.ToString("0.000", Inv)); }
            return sb.ToString();
        }
    }
}
