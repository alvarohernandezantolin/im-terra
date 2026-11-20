using System;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Utilidades de texto comunes a los ficheros del vial de el programa de referencia (.EJE, .LON, .TRA, .RAS, .PER, .SOB...).
    /// Sin referencias de CAD. Todo es independiente de la cultura del equipo: punto decimal siempre.
    /// </summary>
    public static class RoadText
    {
        /// <summary>
        /// Da formato a un número como <c>printf("%{width}.{decimals}f")</c>: ancho mínimo con relleno de espacios a la izquierda
        /// (el ancho no trunca), redondeo de la mitad hacia fuera y <b>signo del cero</b> (<c>-0.000</c> se conserva, como en los
        /// ficheros de el programa de referencia). El resultado es idéntico en .NET Framework y en .NET 8, que formatean <c>F3</c> de forma distinta
        /// (en el primero <c>-0.0</c> sale <c>0.000</c> y en el segundo <c>-0.000</c>; y los empates binarios se redondean distinto).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Si el valor no es finito o <paramref name="decimals"/> es negativo.</exception>
        public static string FormatFixed(double value, int width, int decimals)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException("value", "El valor debe ser finito.");
            if (decimals < 0 || decimals > 20)
                throw new ArgumentOutOfRangeException("decimals", "El número de decimales debe estar entre 0 y 20.");

            bool negative = BitConverter.DoubleToInt64Bits(value) < 0; // también el cero negativo
            string g = Math.Abs(value).ToString("G17", CultureInfo.InvariantCulture);

            // G17 da hasta 17 cifras significativas, con o sin exponente. Se separa en cifras y posición de la coma.
            int exp = 0;
            int e = g.IndexOfAny(new[] { 'E', 'e' });
            string mant = g;
            if (e >= 0)
            {
                exp = int.Parse(g.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                mant = g.Substring(0, e);
            }
            int dot = mant.IndexOf('.');
            string digits = dot >= 0 ? mant.Remove(dot, 1) : mant;
            int intLen = (dot >= 0 ? dot : mant.Length) + exp;

            string intPart, fracPart;
            if (intLen <= 0) { intPart = "0"; fracPart = new string('0', -intLen) + digits; }
            else if (intLen >= digits.Length) { intPart = digits + new string('0', intLen - digits.Length); fracPart = ""; }
            else { intPart = digits.Substring(0, intLen); fracPart = digits.Substring(intLen); }

            bool roundUp = fracPart.Length > decimals && fracPart[decimals] >= '5';
            fracPart = fracPart.Length >= decimals ? fracPart.Substring(0, decimals) : fracPart + new string('0', decimals - fracPart.Length);

            char[] all = (intPart + fracPart).ToCharArray();
            if (roundUp)
            {
                int i = all.Length - 1;
                while (i >= 0)
                {
                    if (all[i] == '9') { all[i] = '0'; i--; }
                    else { all[i]++; break; }
                }
                if (i < 0) all = ("1" + new string(all)).ToCharArray();
            }

            string s = new string(all);
            int ip = s.Length - decimals;
            var sb = new StringBuilder();
            if (negative) sb.Append('-');
            sb.Append(s, 0, ip);
            if (decimals > 0) sb.Append('.').Append(s, ip, decimals);
            string r = sb.ToString();
            return r.Length >= width ? r : new string(' ', width - r.Length) + r;
        }
    }
}
