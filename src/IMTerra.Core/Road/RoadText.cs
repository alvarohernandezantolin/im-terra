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
        /// Codificación con la que se leen y escriben estos ficheros: ISO-8859-1, que asigna un carácter a cada byte, de modo que
        /// el texto (incluidas rutas con ANSI y UTF-8 mezclados dentro de un mismo fichero, como hace el programa de referencia) vuelve a escribirse
        /// con exactamente los mismos bytes. No requiere registrar páginas de código en .NET 8.
        /// </summary>
        public static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        /// <summary>Lee un fichero entero como texto Latin-1 (un carácter por byte, sin interpretar BOM ni fines de línea).</summary>
        public static string ReadAllText(string path)
        {
            return Latin1.GetString(System.IO.File.ReadAllBytes(path));
        }

        private static readonly Encoding Latin1Strict =
            Encoding.GetEncoding(28591, new EncoderExceptionFallback(), new DecoderExceptionFallback());

        /// <summary>Escribe texto Latin-1 tal cual (sin BOM). Un carácter por encima de 0xFF lanza <see cref="ArgumentException"/>, no se sustituye en silencio.</summary>
        public static void WriteAllText(string path, string text)
        {
            System.IO.File.WriteAllBytes(path, Latin1Strict.GetBytes(text));
        }

        /// <summary>
        /// Escribe un fichero de texto Latin-1 de forma atómica (spec 020, RF-15): si el destino existe y no se pide sobrescribir
        /// lanza <see cref="System.IO.IOException"/> sin tocarlo; el contenido se escribe antes en un fichero temporal de la misma
        /// carpeta y solo entonces se mueve (o se reemplaza el existente), de modo que un fallo no deja ficheros a medias ni temporales.
        /// </summary>
        public static void WriteNew(string path, string text, bool overwrite)
        {
            byte[] bytes = Latin1Strict.GetBytes(text); // antes de tocar el disco
            if (!overwrite && (System.IO.File.Exists(path) || System.IO.Directory.Exists(path)))
                throw new System.IO.IOException("El fichero ya existe y no se ha pedido sobrescribirlo: " + path);
            string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
            string tmp = System.IO.Path.Combine(dir, "~" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                System.IO.File.WriteAllBytes(tmp, bytes);
                if (System.IO.File.Exists(path))
                {
                    if (!overwrite) throw new System.IO.IOException("El fichero ya existe y no se ha pedido sobrescribirlo: " + path);
                    System.IO.File.Replace(tmp, path, null);
                }
                else System.IO.File.Move(tmp, path);
                tmp = null;
            }
            finally
            {
                if (tmp != null)
                {
                    try { System.IO.File.Delete(tmp); } catch (System.IO.IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
        }

        /// <summary>
        /// Divide el texto en líneas sin sus terminadores. Acepta CRLF y LF (incluso mezclados). El salto final no genera una línea
        /// vacía; una línea en blanco real al final sí se conserva. Un texto vacío no tiene líneas.
        /// </summary>
        public static System.Collections.Generic.List<string> SplitLines(string text)
        {
            var lines = new System.Collections.Generic.List<string>();
            if (string.IsNullOrEmpty(text)) return lines;
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '\n') continue;
                int end = i > start && text[i - 1] == '\r' ? i - 1 : i;
                lines.Add(text.Substring(start, end - start));
                start = i + 1;
            }
            if (start < text.Length) lines.Add(text.Substring(start));
            return lines;
        }

        /// <summary>Texto «fichero, línea N» (o solo el fichero si la línea es 0, o «(texto)» si no hay fichero) para avisos y errores.</summary>
        internal static string Where(string file, int line)
        {
            string name = string.IsNullOrEmpty(file) ? "(texto)" : System.IO.Path.GetFileName(file);
            if (name.Length == 0) name = file;
            return line > 0 ? name + ", línea " + line.ToString(CultureInfo.InvariantCulture) : name;
        }

        /// <summary>Convierte un campo numérico obligatorio; si no lo es, lanza un error de estructura con fichero, línea y nombre del campo.</summary>
        /// <exception cref="RoadFormatException"/>
        public static double ParseNumber(string token, string file, int line, string field)
        {
            double v;
            if (!TryParseNumber(token, out v))
                throw new RoadFormatException(file, line, "valor no numérico en " + field + ": '" + token + "'");
            return v;
        }

        /// <summary>Lanza un error si el fichero no tiene ninguna línea.</summary>
        /// <exception cref="RoadFormatException"/>
        public static void RequireLines(System.Collections.Generic.IList<string> lines, string file)
        {
            if (lines == null || lines.Count == 0) throw new RoadFormatException(file, 0, "el fichero está vacío");
        }

        /// <summary>Separa una línea en campos por espacios y tabuladores, descartando los vacíos.</summary>
        public static string[] Tokenize(string line)
        {
            return line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>
        /// Convierte un campo numérico con punto decimal (cultura invariante). Acepta signo y exponente, conserva el signo del cero
        /// y rechaza coma decimal, separadores de millares, NaN e infinitos.
        /// </summary>
        public static bool TryParseNumber(string token, out double value)
        {
            value = 0;
            if (string.IsNullOrEmpty(token)) return false;
            if (!double.TryParse(token, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
                                 CultureInfo.InvariantCulture, out value)) return false;
            if (double.IsNaN(value) || double.IsInfinity(value)) { value = 0; return false; }
            // En .NET Framework, "-0.000" se convierte en +0: se restituye el signo.
            if (value == 0 && token.TrimStart().StartsWith("-", StringComparison.Ordinal) && BitConverter.DoubleToInt64Bits(value) >= 0)
                value = -0.0;
            return true;
        }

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
