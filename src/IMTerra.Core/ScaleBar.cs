using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace IMTerra.Core
{
    /// <summary>
    /// Textos de la escala del cajetín (bloque AE_ESCALAS, port de AUTOESC.lsp v11): escala numérica y los seis
    /// rótulos de la regleta, cuya geometría es fija para todas las escalas.
    /// </summary>
    public static class ScaleBar
    {
        public static readonly string[] Tags = { "ESC_NUM", "M1", "M2", "M3", "M4", "M5", "M6" };

        /// <summary>Entero con punto de miles: 10000 → 10.000.</summary>
        public static string Thousands(long n)
            => (n < 0 ? "-" : "") + Math.Abs(n).ToString("#,0", CultureInfo.InvariantCulture).Replace(",", ".");

        /// <summary>Rótulo de la regleta: entero sin decimales (y sin miles); si no, hasta 2 decimales con coma.</summary>
        public static string Mark(double v)
        {
            if (Math.Abs(v - Math.Truncate(v)) < 1e-6) return ((long)Math.Truncate(v)).ToString(CultureInfo.InvariantCulture);
            return v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
        }

        /// <summary>Valor de cada atributo para la escala 1:E.</summary>
        public static Dictionary<string, string> Values(long e)
        {
            double m2 = e / 200.0, m3 = e / 100.0;
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["ESC_NUM"] = "1:" + Thousands(e),
                ["M1"] = "0",
                ["M2"] = Mark(m2),
                ["M3"] = Mark(m3),
                ["M4"] = Mark(m3 + m2),
                ["M5"] = Mark(m3 + 2 * m2),
                ["M6"] = Mark(m3 + 3 * m2) + "m",
            };
        }

        static readonly Regex ThousandsDots = new Regex(@"^\d{1,3}(\.\d{3})+$");

        /// <summary>
        /// Escala tecleada: 50000, 50.000 (punto de miles), 50 000, 1:50.000 o 1/50000. Se redondea al entero.
        /// Devuelve 0 si no es válida.
        /// </summary>
        public static long Parse(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            s = s.Trim().Replace(" ", "").Replace(" ", "");
            int k = s.IndexOfAny(new[] { ':', '/' });
            if (k >= 0)
            {
                if (s.Substring(0, k) != "1") return 0;
                s = s.Substring(k + 1);
            }
            if (ThousandsDots.IsMatch(s)) s = s.Replace(".", "");
            else if (s.Contains(",") && !s.Contains(".")) s = s.Replace(',', '.');
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || !(v > 0) || v > 1e12) return 0;
            return (long)Math.Floor(v + 0.5);
        }
    }
}
