using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Punto 3D simple, independiente de AutoCAD.</summary>
    public struct XYZ
    {
        public double X, Y, Z;
        public XYZ(double x, double y, double z) { X = x; Y = y; Z = z; }
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0:F3},{1:F3},{2:F3}", X, Y, Z);
    }

    /// <summary>Rectángulo envolvente 2D.</summary>
    public struct Bounds2
    {
        public double MinX, MinY, MaxX, MaxY;

        public static Bounds2 Empty => new Bounds2
        {
            MinX = double.MaxValue, MinY = double.MaxValue,
            MaxX = double.MinValue, MaxY = double.MinValue
        };

        /// <summary>Extensión de un conjunto de puntos.</summary>
        public static Bounds2 Of(IEnumerable<XYZ> pts)
        {
            var b = Empty;
            foreach (var p in pts) b.Add(p.X, p.Y);
            return b;
        }

        public bool IsEmpty => MinX > MaxX;
        public double Width => MaxX - MinX;
        public double Height => MaxY - MinY;

        public void Add(double x, double y)
        {
            if (x < MinX) MinX = x;
            if (x > MaxX) MaxX = x;
            if (y < MinY) MinY = y;
            if (y > MaxY) MaxY = y;
        }

        public bool Contains(double x, double y, double tol = 0)
            => x >= MinX - tol && x <= MaxX + tol && y >= MinY - tol && y <= MaxY + tol;

        public override string ToString()
            => string.Format(CultureInfo.InvariantCulture, "X[{0:F2} .. {1:F2}]  Y[{2:F2} .. {3:F2}]", MinX, MaxX, MinY, MaxY);
    }

    public static class GeomUtil
    {
        public const double Eps = 1e-9;

        /// <summary>
        /// Intersección de los segmentos P1-P2 y Q1-Q2. Devuelve el parámetro t sobre P (0..1)
        /// o NaN si no se cortan.
        /// </summary>
        public static double SegmentIntersectT(double p1x, double p1y, double p2x, double p2y,
                                               double q1x, double q1y, double q2x, double q2y)
        {
            double rx = p2x - p1x, ry = p2y - p1y;
            double sx = q2x - q1x, sy = q2y - q1y;
            double den = rx * sy - ry * sx;
            if (Math.Abs(den) < 1e-15) return double.NaN;
            double qpx = q1x - p1x, qpy = q1y - p1y;
            double t = (qpx * sy - qpy * sx) / den;
            double u = (qpx * ry - qpy * rx) / den;
            if (t < -Eps || t > 1 + Eps || u < -Eps || u > 1 + Eps) return double.NaN;
            return t;
        }

        /// <summary>Ordena y elimina valores casi repetidos.</summary>
        public static void SortUnique(List<double> v, double tol)
        {
            v.Sort();
            int w = 0;
            for (int i = 0; i < v.Count; i++)
            {
                if (w > 0 && Math.Abs(v[i] - v[w - 1]) <= tol) continue;
                v[w++] = v[i];
            }
            v.RemoveRange(w, v.Count - w);
        }

        /// <summary>Formato de PK tipo 1+234.56</summary>
        public static string FormatPk(double d, int decimals = 2)
        {
            string sign = d < 0 ? "-" : "";
            d = Math.Abs(d);
            double km = Math.Floor(d / 1000.0 + 1e-12);
            double m = d - km * 1000.0;
            if (m < 0) m = 0;
            string fmt = decimals > 0 ? "000." + new string('0', decimals) : "000";
            string ms = m.ToString(fmt, CultureInfo.InvariantCulture);
            // Redondeo que llega a 1000
            if (ms.StartsWith("1000")) { km += 1; ms = 0.0.ToString(fmt, CultureInfo.InvariantCulture); }
            return sign + km.ToString("0", CultureInfo.InvariantCulture) + "+" + ms;
        }

        public static string Fmt(double v, int decimals, bool decimalComma = false)
        {
            string s = v.ToString("F" + Math.Max(0, decimals), CultureInfo.InvariantCulture);
            return decimalComma ? s.Replace('.', ',') : s;
        }

        public static bool TryParseDouble(string s, bool decimalComma, out double v)
        {
            if (s == null) { v = 0; return false; }
            s = s.Trim();
            if (decimalComma) s = s.Replace(',', '.');
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }
    }
}
