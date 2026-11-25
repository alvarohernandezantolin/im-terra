using System;
using System.Numerics;

namespace IMTerra.Core
{
    /// <summary>
    /// Predicados geométricos robustos de la triangulación: orientación de tres puntos y «punto dentro de la circunferencia».
    /// Se evalúan en <c>double</c> con una cota de error; si el resultado queda dentro de la cota se repite el cálculo de forma
    /// exacta (enteros grandes), de modo que el signo devuelto es siempre el correcto para los valores dados.
    /// </summary>
    public static class GeomPredicates
    {
        // Cotas de error de Shewchuk («Adaptive Precision Floating-Point Arithmetic and Fast Robust Geometric Predicates»).
        const double CcwErrBound = 3.3306690738754716e-16;
        const double IccErrBound = 1.2e-15;

        /// <summary>+1 si a, b, c giran en sentido antihorario, −1 si horario, 0 si son colineales.</summary>
        public static int Orient2D(double ax, double ay, double bx, double by, double cx, double cy)
        {
            if (!IsFinite(ax, ay, bx, by, cx, cy)) return 0;
            double l = (ax - cx) * (by - cy), r = (ay - cy) * (bx - cx);
            double det = l - r;
            double err = CcwErrBound * (Math.Abs(l) + Math.Abs(r));
            if (det > err) return 1;
            if (-det > err) return -1;
            return Orient2DExact(ax, ay, bx, by, cx, cy);
        }

        /// <summary>
        /// +1 si d está dentro de la circunferencia que pasa por a, b, c (dados en sentido antihorario), −1 si está fuera y 0 si está sobre ella.
        /// </summary>
        public static int InCircle(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
        {
            if (!IsFinite(ax, ay, bx, by, cx, cy) || !IsFinite(dx, dy)) return 0;
            double adx = ax - dx, ady = ay - dy, bdx = bx - dx, bdy = by - dy, cdx = cx - dx, cdy = cy - dy;
            double bdxcdy = bdx * cdy, cdxbdy = cdx * bdy, alift = adx * adx + ady * ady;
            double cdxady = cdx * ady, adxcdy = adx * cdy, blift = bdx * bdx + bdy * bdy;
            double adxbdy = adx * bdy, bdxady = bdx * ady, clift = cdx * cdx + cdy * cdy;
            double det = alift * (bdxcdy - cdxbdy) + blift * (cdxady - adxcdy) + clift * (adxbdy - bdxady);
            double permanent = (Math.Abs(bdxcdy) + Math.Abs(cdxbdy)) * alift + (Math.Abs(cdxady) + Math.Abs(adxcdy)) * blift +
                               (Math.Abs(adxbdy) + Math.Abs(bdxady)) * clift;
            double err = IccErrBound * permanent;
            if (det > err) return 1;
            if (-det > err) return -1;
            return InCircleExact(ax, ay, bx, by, cx, cy, dx, dy);
        }

        /// <summary>Orientación calculada siempre de forma exacta (más lenta; la usan las pruebas y el respaldo de <see cref="Orient2D"/>).</summary>
        public static int Orient2DExact(double ax, double ay, double bx, double by, double cx, double cy)
        {
            if (!IsFinite(ax, ay, bx, by, cx, cy)) return 0;
            BigInteger[] v = Scale(ax, ay, bx, by, cx, cy);
            BigInteger det = (v[0] - v[4]) * (v[3] - v[5]) - (v[1] - v[5]) * (v[2] - v[4]);
            return det.Sign;
        }

        /// <summary>Posición respecto de la circunferencia calculada siempre de forma exacta.</summary>
        public static int InCircleExact(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
        {
            if (!IsFinite(ax, ay, bx, by, cx, cy) || !IsFinite(dx, dy)) return 0;
            BigInteger[] v = Scale(ax, ay, bx, by, cx, cy, dx, dy);
            BigInteger adx = v[0] - v[6], ady = v[1] - v[7], bdx = v[2] - v[6], bdy = v[3] - v[7], cdx = v[4] - v[6], cdy = v[5] - v[7];
            BigInteger al = adx * adx + ady * ady, bl = bdx * bdx + bdy * bdy, cl = cdx * cdx + cdy * cdy;
            BigInteger det = al * (bdx * cdy - cdx * bdy) + bl * (cdx * ady - adx * cdy) + cl * (adx * bdy - bdx * ady);
            return det.Sign;
        }

        static bool IsFinite(double a, double b, double c, double d, double e, double f)
        {
            return IsFinite(a, b) && IsFinite(c, d) && IsFinite(e, f);
        }

        static bool IsFinite(double a, double b)
        {
            return !(double.IsNaN(a) || double.IsInfinity(a) || double.IsNaN(b) || double.IsInfinity(b));
        }

        /// <summary>Convierte varios <c>double</c> en enteros grandes con un mismo factor de escala (potencia de 2), sin pérdida.</summary>
        static BigInteger[] Scale(params double[] v)
        {
            var m = new long[v.Length];
            var e = new int[v.Length];
            int minE = int.MaxValue;
            for (int i = 0; i < v.Length; i++)
            {
                Decompose(v[i], out m[i], out e[i]);
                if (m[i] != 0 && e[i] < minE) minE = e[i];
            }
            var r = new BigInteger[v.Length];
            for (int i = 0; i < v.Length; i++)
                r[i] = m[i] == 0 ? BigInteger.Zero : new BigInteger(m[i]) << (e[i] - minE);
            return r;
        }

        /// <summary>d = m · 2^e con m entero.</summary>
        static void Decompose(double d, out long m, out int e)
        {
            long bits = BitConverter.DoubleToInt64Bits(d);
            bool neg = bits < 0;
            int ex = (int)((bits >> 52) & 0x7FF);
            long man = bits & 0xFFFFFFFFFFFFFL;
            if (ex == 0) ex = 1; else man |= 1L << 52;
            e = ex - 1075;
            while (man != 0 && (man & 1) == 0) { man >>= 1; e++; }
            m = neg ? -man : man;
        }
    }
}
