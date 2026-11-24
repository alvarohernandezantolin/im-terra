using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Fichero de sección tipo <c>.ITSEC</c> (spec 032a, RF-1 y RF-2): texto «clave=valor» con los mismos textos que la 007
    /// (<see cref="SectionText"/>), de modo que el segmento puede tener una sección propia.
    /// </summary>
    public static class SectionFile
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.######", Inv); }

        public static string ToText(TypicalSection s)
        {
            var sb = new StringBuilder();
            sb.Append("# Seccion tipo de IM-Terra\r\n");
            sb.Append("izquierda=").Append(SectionText.FormatVectors(s.Left)).Append("\r\n");
            sb.Append("derecha=").Append(SectionText.FormatVectors(s.Right)).Append("\r\n");
            sb.Append("firme=").Append(F(s.FirmThickness)).Append("\r\n");
            sb.Append("subrasante=").Append(F(s.SubgradePercent)).Append("\r\n");
            sb.Append("talud_firme=").Append(F(s.FirmRatio)).Append("\r\n");
            sb.Append("desmonte=").Append(SectionText.FormatSlopes(s.Cut)).Append("\r\n");
            sb.Append("terraplen=").Append(SectionText.FormatSlopes(s.Fill)).Append("\r\n");
            sb.Append("distancia_maxima=").Append(F(s.MaxDistance)).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>Interpreta el texto de un .ITSEC.</summary>
        /// <exception cref="FormatException">Línea o valor no válido (con el número de línea).</exception>
        public static TypicalSection Parse(string text)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int ln = 0;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                ln++;
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) throw new FormatException("Línea " + ln + " no válida en la sección tipo: «" + line + "».");
                d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            Func<string, string> get = k => { string v; if (!d.TryGetValue(k, out v)) throw new FormatException("Falta «" + k + "» en la sección tipo."); return v; };
            Func<string, double> num = k =>
            {
                double v;
                if (!double.TryParse(get(k).Replace(',', '.'), NumberStyles.Float, Inv, out v) || double.IsNaN(v) || double.IsInfinity(v))
                    throw new FormatException("Valor no válido en «" + k + "».");
                return v;
            };
            return SectionText.Build(get("izquierda"), get("derecha"), num("firme"), num("subrasante"), num("talud_firme"), get("desmonte"), get("terraplen"), num("distancia_maxima"));
        }

        public static TypicalSection Read(string path) { return Parse(File.ReadAllText(path, Encoding.UTF8)); }
        public static void Write(string path, TypicalSection s) { File.WriteAllText(path, ToText(s), new UTF8Encoding(false)); }
    }
}
