using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Fichero de bases `.BSE` de el programa de referencia (spec 027a, RF-2): una línea por base, <c>nombre X Y Z anamorfosis código</c>, separados por espacios,
    /// con X, Y y Z a tres decimales, la anamorfosis a ocho, fin de línea CRLF y sin cabecera [APP §57].
    /// </summary>
    public static class BaseFile
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Texto del fichero de <paramref name="bases"/> en el orden dado; lanza <see cref="ArgumentException"/> si alguna no es válida.</summary>
        public static string Format(IEnumerable<StakeBase> bases)
        {
            var sb = new StringBuilder();
            foreach (var b in bases)
            {
                string err = b.Validate();
                if (err != null) throw new ArgumentException(err);
                sb.Append(b.Name).Append(' ').Append(b.X.ToString("0.000", Inv)).Append(' ').Append(b.Y.ToString("0.000", Inv)).Append(' ').Append(b.Z.ToString("0.000", Inv)).Append(' ').Append(b.Scale.ToString("0.00000000", Inv));
                if (!string.IsNullOrEmpty(b.Code)) sb.Append(' ').Append(b.Code);
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        public static void Write(string path, IEnumerable<StakeBase> bases)
        {
            string text = Format(bases);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        public static List<StakeBase> Read(string path, List<string> warnings)
        {
            byte[] bytes = File.ReadAllBytes(path);
            string text;
            try { text = new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { text = Encoding.GetEncoding("iso-8859-1").GetString(bytes); }
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);
            return Parse(text, warnings);
        }

        /// <summary>Lee las bases de un texto; las líneas vacías o que empiezan por <c>*</c> o <c>;</c> se saltan y las ilegibles o inválidas se omiten con un aviso.</summary>
        public static List<StakeBase> Parse(string text, List<string> warnings)
        {
            var res = new List<StakeBase>();
            if (text == null) return res;
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '*' || line[0] == ';') continue;
                var f = Split(line, 6);
                string where = "Línea " + (i + 1) + " («" + f[0] + "»): ";
                if (f.Count < 4) { Warn(warnings, where + "faltan campos (nombre X Y Z)."); continue; }
                double x, y, z, scale = 1;
                if (!Num(f[1], out x) || !Num(f[2], out y) || !Num(f[3], out z)) { Warn(warnings, where + "coordenadas ilegibles."); continue; }
                if (f.Count > 4 && !Num(f[4], out scale)) { Warn(warnings, where + "anamorfosis ilegible."); continue; }
                var b = new StakeBase { Name = f[0], X = x, Y = y, Z = z, Scale = scale, Code = f.Count > 5 ? f[5] : "" };
                string err = b.Validate();
                if (err != null) { Warn(warnings, where + err); continue; }
                res.Add(b);
            }
            return res;
        }

        static void Warn(List<string> w, string m) { if (w != null) w.Add(m); }

        static bool Num(string s, out double v)
        {
            if (double.TryParse(s, NumberStyles.Float, Inv, out v)) return true;
            return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, Inv, out v);
        }

        /// <summary>Parte la línea en hasta <paramref name="max"/> campos separados por espacios o tabuladores; el último recoge el resto de la línea.</summary>
        static List<string> Split(string line, int max)
        {
            var res = new List<string>();
            int i = 0, n = line.Length;
            while (i < n && res.Count < max)
            {
                while (i < n && (line[i] == ' ' || line[i] == '\t')) i++;
                if (i >= n) break;
                if (res.Count == max - 1) { res.Add(line.Substring(i).Trim()); break; }
                int j = i;
                while (j < n && line[j] != ' ' && line[j] != '\t') j++;
                res.Add(line.Substring(i, j - i));
                i = j;
            }
            return res;
        }
    }
}
