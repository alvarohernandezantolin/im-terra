using System;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Ángulos en sexagesimal (°′″) para los parámetros de las transformaciones (spec 024, RF-4).</summary>
    public static class AngleFormat
    {
        public static double RadToDeg(double rad) { return rad * 180.0 / Math.PI; }
        public static double DegToRad(double deg) { return deg * Math.PI / 180.0; }

        /// <summary>Radianes → texto «-135°27′12.345″».</summary>
        public static string ToDms(double rad, int decimals = 3)
        {
            double deg = RadToDeg(rad);
            bool neg = deg < 0; deg = Math.Abs(deg);
            int d = (int)Math.Floor(deg);
            double mm = (deg - d) * 60;
            int m = (int)Math.Floor(mm);
            double s = Math.Round((mm - m) * 60, decimals);
            if (s >= 60) { s -= 60; m++; }
            if (m >= 60) { m -= 60; d++; }
            return (neg ? "-" : "") + d.ToString(CultureInfo.InvariantCulture) + "°" + m.ToString("00", CultureInfo.InvariantCulture) + "′" + s.ToString("00." + new string('0', decimals), CultureInfo.InvariantCulture) + "″";
        }

        /// <summary>Texto → radianes. Admite grados decimales («-2.5»), «g m s» con espacios, «g°m′s″» y «g:m:s»; el signo del primer número vale para todo el ángulo.</summary>
        public static bool TryParseDms(string text, out double rad)
        {
            rad = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = new System.Collections.Generic.List<double>();
            var sb = new StringBuilder();
            bool neg = false, any = false;
            Action flush = () => { if (sb.Length > 0) { if (!double.TryParse(sb.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) throw new FormatException(); parts.Add(v); sb.Clear(); } };
            try
            {
                foreach (char c in text.Trim().Replace(',', '.'))
                {
                    if ((c >= '0' && c <= '9') || c == '.') { sb.Append(c); any = true; }
                    else if (c == '-' || c == '+')
                    {
                        if (sb.Length == 0 && parts.Count == 0 && !any) { neg = c == '-'; any = true; sb.Clear(); }
                        else flush();
                    }
                    else flush();
                }
                flush();
            }
            catch (FormatException) { return false; }
            if (parts.Count == 0 || parts.Count > 3) return false;
            double deg = parts[0] + (parts.Count > 1 ? parts[1] / 60 : 0) + (parts.Count > 2 ? parts[2] / 3600 : 0);
            rad = DegToRad(neg ? -deg : deg);
            return true;
        }
    }
}
