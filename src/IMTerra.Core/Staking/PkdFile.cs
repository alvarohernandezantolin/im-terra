using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Pareja PK y desplazamiento (con signo: izquierda negativo, derecha positivo).</summary>
    public sealed class StakePkOffset
    {
        public double Pk, Offset;
    }

    /// <summary>
    /// Fichero `.PKD` de el programa de referencia (spec 027a, RF-8): dos columnas, PK y desplazamiento, separadas por uno o más espacios o tabuladores
    /// (no hace falta que estén encolumnadas) [REF cap. 16 p. 500, APP §57].
    /// </summary>
    public static class PkdFile
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static List<StakePkOffset> Read(string path, List<string> warnings)
        {
            byte[] bytes = File.ReadAllBytes(path);
            string text;
            try { text = new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { text = Encoding.GetEncoding("iso-8859-1").GetString(bytes); }
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);
            return Parse(text, warnings);
        }

        /// <summary>Lee las parejas; se saltan las líneas vacías o que empiezan por <c>*</c>, <c>;</c> o <c>#</c> y se avisa de las ilegibles. Los campos de más se ignoran.</summary>
        public static List<StakePkOffset> Parse(string text, List<string> warnings)
        {
            var res = new List<StakePkOffset>();
            if (text == null) return res;
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '*' || line[0] == ';' || line[0] == '#') continue;
                var f = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                double pk, off;
                if (f.Length < 2 || !Num(f[0], out pk) || !Num(f[1], out off))
                {
                    if (warnings != null) warnings.Add("Línea " + (i + 1) + " («" + line + "»): se esperaba «PK desplazamiento».");
                    continue;
                }
                res.Add(new StakePkOffset { Pk = pk, Offset = off });
            }
            return res;
        }

        public static string Format(IEnumerable<StakePkOffset> pairs)
        {
            var sb = new StringBuilder();
            foreach (var p in pairs) sb.Append(p.Pk.ToString("0.000", Inv)).Append(' ').Append(p.Offset.ToString("0.000", Inv)).Append("\r\n");
            return sb.ToString();
        }

        static bool Num(string s, out double v)
        {
            if (double.TryParse(s, NumberStyles.Float, Inv, out v)) return !double.IsNaN(v) && !double.IsInfinity(v);
            return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, Inv, out v) && !double.IsNaN(v) && !double.IsInfinity(v);
        }
    }
}
