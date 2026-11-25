using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Lectura y escritura de paletas de el programa de referencia (spec 023, RF-1): <c>.plm</c>, <c>colores*.dat</c> y <c>paletas.dat</c>.</summary>
    public static class PaletteIO
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Lee el texto de un <c>.plm</c>: un entero y filas <c>color,mín,máx,rótulo</c> (las líneas en blanco se ignoran).</summary>
        public static Palette ParsePlm(string text)
        {
            var p = new Palette();
            bool first = true;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string l = raw.Trim();
                if (l.Length == 0) continue;
                if (first)
                {
                    first = false;
                    if (l.IndexOf(',') < 0 && int.TryParse(l, NumberStyles.Integer, Inv, out int h)) { p.PlmHeader = h; continue; }
                }
                string[] f = l.Split(new[] { ',' }, 4);
                if (f.Length < 3 || !int.TryParse(f[0], NumberStyles.Integer, Inv, out int c)
                    || !double.TryParse(f[1], NumberStyles.Float, Inv, out double a) || !double.TryParse(f[2], NumberStyles.Float, Inv, out double b))
                    throw new FormatException("Fila de paleta no válida: «" + l + "».");
                p.Add(a, b, c, f.Length > 3 ? f[3] : "");
            }
            return p;
        }

        public static Palette ReadPlm(string path) => ParsePlm(File.ReadAllText(path, Encoding.GetEncoding(1252)));

        /// <summary>Texto de un <c>.plm</c> en el formato de el programa de referencia (3 decimales, CR+LF, sin líneas en blanco).</summary>
        public static string ToPlmText(Palette p)
        {
            var sb = new StringBuilder();
            sb.Append((p.PlmHeader >= 0 ? p.PlmHeader : p.Count).ToString(Inv)).Append("\r\n");
            foreach (var i in p.Intervals)
                sb.Append(i.Color.ToString(Inv)).Append(',').Append(i.Min.ToString("0.000", Inv)).Append(',')
                  .Append(i.Max.ToString("0.000", Inv)).Append(',').Append(i.Label).Append("\r\n");
            return sb.ToString();
        }

        public static void WritePlm(string path, Palette p) => File.WriteAllText(path, ToPlmText(p), Encoding.GetEncoding(1252));

        /// <summary>
        /// Lee un <c>colores*.dat</c> de el programa de referencia: <c>mín⇥máx⇥índice_CAD⇥$BBGGRR⇥leyenda</c>. El número hexadecimal <c>BBGGRR</c> es ya el
        /// entero <c>R + 256·G + 65536·B</c>. Los <c>…Porcentaje.dat</c> no traen color RGB: el color queda en −1.
        /// </summary>
        public static Palette ParseColorsDat(string text)
        {
            var p = new Palette();
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                if (raw.Trim().Length == 0) continue;
                string[] f = raw.Split('\t');
                if (f.Length < 3 || !double.TryParse(f[0].Trim(), NumberStyles.Float, Inv, out double a) || !double.TryParse(f[1].Trim(), NumberStyles.Float, Inv, out double b))
                    throw new FormatException("Fila de colores no válida: «" + raw + "».");
                int color = -1;
                if (f.Length > 3 && f[3].Trim().StartsWith("$") && int.TryParse(f[3].Trim().Substring(1), NumberStyles.HexNumber, Inv, out int bgr))
                    color = bgr;
                p.Add(a, b, color, f.Length > 4 ? f[4].Trim() : "");
            }
            return p;
        }

        public static Palette ReadColorsDat(string path) => ParseColorsDat(File.ReadAllText(path, Encoding.GetEncoding(1252)));

        /// <summary>
        /// Lee <c>paletas.dat</c>: una paleta por línea, <c>NOMBRE:⇥…⇥R,G,B / R,G,B / …</c> (rojo, verde, azul). Comprobado: SPECTRE empieza por 152,000,198
        /// y es el color de los sectores «N» de <c>coloresDirPendientes.dat</c> (<c>$c60098</c>, es decir azul 198 y rojo 152).
        /// </summary>
        public static Dictionary<string, List<int>> ParsePaletteLibrary(string text)
        {
            var d = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                int k = raw.IndexOf(':');
                if (k <= 0) continue;
                string name = raw.Substring(0, k).Trim();
                var colors = new List<int>();
                foreach (string item in raw.Substring(k + 1).Split('/'))
                {
                    string[] f = item.Trim().Split(',');
                    if (f.Length != 3) continue;
                    if (int.TryParse(f[0], NumberStyles.Integer, Inv, out int r) && int.TryParse(f[1], NumberStyles.Integer, Inv, out int g) && int.TryParse(f[2], NumberStyles.Integer, Inv, out int b))
                        colors.Add(Palette.Rgb(r, g, b));
                }
                if (colors.Count > 0) d[name] = colors;
            }
            return d;
        }
    }
}
