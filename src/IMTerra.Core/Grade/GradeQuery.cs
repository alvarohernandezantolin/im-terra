using System;

namespace IMTerra.Core
{
    /// <summary>Cota y pendiente de la rasante en un PK (spec 006c, RF-3).</summary>
    public static class GradeQuery
    {
        /// <summary>Cota de la rasante en el PK; NaN fuera de [StartPk, EndPk].</summary>
        public static double ElevationAt(GradeLine line, double pk)
        {
            double z, s;
            return Eval(line, pk, out z, out s) ? z : double.NaN;
        }

        /// <summary>Pendiente (tanto por uno) en el PK; NaN fuera del rango.</summary>
        public static double SlopeAt(GradeLine line, double pk)
        {
            double z, s;
            return Eval(line, pk, out z, out s) ? s : double.NaN;
        }

        /// <summary>Cota y pendiente a la vez. El acuerdo (parabólico, o circular como parábola de parámetro R) se evalúa
        /// con el parámetro y la tangente de entrada a ambos lados del vértice, como el listado de el programa de referencia.</summary>
        public static bool Eval(GradeLine line, double pk, out double z, out double slope)
        {
            z = double.NaN; slope = double.NaN;
            var vs = line.Vertices;
            int n = vs.Count;
            if (n < 2 || double.IsNaN(pk) || pk < vs[0].Pk || pk > vs[n - 1].Pk) return false;

            // j = último vértice con Pk <= pk, dentro de [0, n-2]
            int lo = 0, hi = n - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (vs[mid].Pk <= pk) lo = mid; else hi = mid - 1;
            }
            int j = lo;
            int k = -1;
            if (HasCurve(vs, j, n) && pk <= vs[j].Pk + vs[j].Tangent) k = j;
            else if (HasCurve(vs, j + 1, n) && pk >= vs[j + 1].Pk - vs[j + 1].Tangent) k = j + 1;

            if (k < 0)
            {
                double g = line.SegmentSlope(j);
                z = vs[j].Elevation + g * (pk - vs[j].Pk);
                slope = g;
                return true;
            }
            var v = vs[k];
            double g1 = line.SlopeIn(k), g2 = line.SlopeOut(k);
            double sgn = g2 > g1 ? 1 : -1;
            double d = pk - (v.Pk - v.Tangent);
            double ys = v.Elevation - g1 * v.Tangent;
            double p = Math.Abs(v.Parameter);
            z = ys + g1 * d + sgn * d * d / (2 * p);
            slope = g1 + sgn * d / p;
            return true;
        }

        static bool HasCurve(System.Collections.Generic.List<GradeVertex> vs, int i, int n)
        {
            return i > 0 && i < n - 1 && vs[i].Curve != GradeCurve.None && vs[i].Parameter != 0;
        }
    }
}
