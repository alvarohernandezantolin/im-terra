using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Campos posibles de una columna de un fichero de puntos.</summary>
    public enum PointField
    {
        Ignorar,
        Nombre,
        X,
        Y,
        Z,
        Codigo
    }

    public enum FieldSeparator
    {
        Espacios,
        Tabulador,
        Coma,
        PuntoYComa
    }

    public class PointRecord
    {
        public string Name;
        public double X, Y, Z = double.NaN;
        public string Code;
        public bool HasZ => !double.IsNaN(Z);
    }

    /// <summary>Descripción del formato de un fichero de puntos de texto (importación o exportación).</summary>
    public class PointFormat
    {
        public List<PointField> Fields = new List<PointField> { PointField.Nombre, PointField.X, PointField.Y, PointField.Z, PointField.Codigo };
        public FieldSeparator Separator = FieldSeparator.Espacios;
        public bool DecimalComma;
        public int SkipLines;
        public string CommentPrefix = "#";
        /// <summary>Si el código es el último campo, toma el resto de la línea (códigos con espacios).</summary>
        public bool CodeTakesRest = true;

        // Exportación
        public int DecimalsXY = 3;
        public int DecimalsZ = 3;
        public bool WriteHeader;

        public char SeparatorChar
        {
            get
            {
                switch (Separator)
                {
                    case FieldSeparator.Tabulador: return '\t';
                    case FieldSeparator.Coma: return ',';
                    case FieldSeparator.PuntoYComa: return ';';
                    default: return ' ';
                }
            }
        }

        public static string FieldCode(PointField f)
        {
            switch (f)
            {
                case PointField.Nombre: return "N";
                case PointField.X: return "X";
                case PointField.Y: return "Y";
                case PointField.Z: return "Z";
                case PointField.Codigo: return "C";
                default: return "-";
            }
        }

        /// <summary>Formato abreviado tipo "NXYZC".</summary>
        public string FieldsString => string.Concat(Fields.Select(FieldCode));

        public static List<PointField> ParseFields(string s)
        {
            var l = new List<PointField>();
            foreach (char ch in (s ?? "").ToUpperInvariant())
            {
                switch (ch)
                {
                    case 'N': l.Add(PointField.Nombre); break;
                    case 'X': l.Add(PointField.X); break;
                    case 'Y': l.Add(PointField.Y); break;
                    case 'Z': l.Add(PointField.Z); break;
                    case 'C': l.Add(PointField.Codigo); break;
                    case '-': l.Add(PointField.Ignorar); break;
                }
            }
            return l;
        }
    }

    public static class PointFile
    {
        public const string Filter = "Ficheros de puntos (*.txt;*.csv;*.pun;*.xyz;*.dat)|*.txt;*.csv;*.pun;*.xyz;*.dat|Todos (*.*)|*.*";

        public static string[] ReadLines(string path, int max = int.MaxValue)
        {
            var res = new List<string>();
            using (var sr = new StreamReader(path, Encoding.Default, true))
            {
                string line;
                while (res.Count < max && (line = sr.ReadLine()) != null) res.Add(line);
            }
            return res.ToArray();
        }

        public static List<string> Split(string line, FieldSeparator sep)
        {
            var res = new List<string>();
            if (sep == FieldSeparator.Espacios)
            {
                foreach (var p in line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)) res.Add(p);
                return res;
            }
            char c = sep == FieldSeparator.Tabulador ? '\t' : sep == FieldSeparator.Coma ? ',' : ';';
            // CSV simple con comillas
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (ch == '"')
                {
                    if (q && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else q = !q;
                }
                else if (ch == c && !q) { res.Add(sb.ToString().Trim()); sb.Clear(); }
                else sb.Append(ch);
            }
            res.Add(sb.ToString().Trim());
            return res;
        }

        /// <summary>Intenta adivinar separador y campos a partir de las primeras líneas.</summary>
        public static PointFormat Guess(string[] lines)
        {
            var f = new PointFormat();
            var sample = lines.Where(l => l.Trim().Length > 0).Take(30).ToList();
            if (sample.Count == 0) return f;
            int semi = sample.Count(l => l.Contains(';'));
            int tabs = sample.Count(l => l.Contains('\t'));
            int commas = sample.Count(l => l.Contains(','));
            if (semi >= sample.Count / 2 && semi > 0) { f.Separator = FieldSeparator.PuntoYComa; f.DecimalComma = sample.Any(l => l.Contains(',')); }
            else if (tabs >= sample.Count / 2 && tabs > 0) f.Separator = FieldSeparator.Tabulador;
            else if (commas >= sample.Count / 2 && commas > 0 && !sample.Any(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"\d,\d+\s"))) f.Separator = FieldSeparator.Coma;
            else f.Separator = FieldSeparator.Espacios;

            // Cabecera: primera línea sin números
            var first = Split(sample[0], f.Separator);
            if (first.All(t => !GeomUtil.TryParseDouble(t, f.DecimalComma, out _))) f.SkipLines = 1;

            // Fila con más columnas (algunas líneas pueden no llevar código)
            var rows = sample.Skip(f.SkipLines).Select(l => Split(l, f.Separator)).ToList();
            if (rows.Count == 0) return f;
            var row = rows.OrderByDescending(r => r.Count).First();
            var isNum = row.Select(t => GeomUtil.TryParseDouble(t, f.DecimalComma, out _)).ToList();
            f.Fields.Clear();
            if (row.Count <= 3 && isNum.All(b => b))
            {
                // X Y [Z]
                f.Fields.Add(PointField.X);
                f.Fields.Add(PointField.Y);
                if (row.Count == 3) f.Fields.Add(PointField.Z);
                return f;
            }
            // Formato por defecto de MDT: N X Y Z [Código]
            var order = new[] { PointField.Nombre, PointField.X, PointField.Y, PointField.Z };
            bool codeDone = false;
            for (int i = 0; i < row.Count; i++)
            {
                if (i < order.Length) f.Fields.Add(order[i]);
                else if (!codeDone && !isNum[i])
                {
                    f.Fields.Add(PointField.Codigo);
                    codeDone = true;
                    // Con espacios el código es el último campo y admite espacios internos
                    if (f.Separator == FieldSeparator.Espacios) break;
                }
                else f.Fields.Add(PointField.Ignorar);
            }
            return f;
        }

        public static List<PointRecord> Read(string path, PointFormat fmt, List<string> errors)
        {
            return Parse(ReadLines(path), fmt, errors);
        }

        public static List<PointRecord> Parse(IList<string> lines, PointFormat fmt, List<string> errors)
        {
            var res = new List<PointRecord>();
            int lastCode = fmt.Fields.LastIndexOf(PointField.Codigo);
            bool codeIsLast = lastCode >= 0 && lastCode == fmt.Fields.Count - 1;
            for (int li = fmt.SkipLines; li < lines.Count; li++)
            {
                string line = lines[li];
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (!string.IsNullOrEmpty(fmt.CommentPrefix) && line.TrimStart().StartsWith(fmt.CommentPrefix)) continue;
                var parts = Split(line, fmt.Separator);
                var p = new PointRecord();
                bool hasX = false, hasY = false, bad = false;
                for (int i = 0; i < fmt.Fields.Count && i < parts.Count; i++)
                {
                    string s = parts[i];
                    switch (fmt.Fields[i])
                    {
                        case PointField.Nombre: p.Name = s; break;
                        case PointField.X: hasX = GeomUtil.TryParseDouble(s, fmt.DecimalComma, out p.X); bad |= !hasX; break;
                        case PointField.Y: hasY = GeomUtil.TryParseDouble(s, fmt.DecimalComma, out p.Y); bad |= !hasY; break;
                        case PointField.Z:
                            if (!GeomUtil.TryParseDouble(s, fmt.DecimalComma, out p.Z)) p.Z = double.NaN;
                            break;
                        case PointField.Codigo:
                            if (codeIsLast && fmt.CodeTakesRest && i == lastCode && parts.Count > i + 1)
                                p.Code = string.Join(fmt.Separator == FieldSeparator.Espacios ? " " : fmt.SeparatorChar.ToString(), parts.Skip(i));
                            else p.Code = s;
                            break;
                    }
                }
                if (bad || !hasX || !hasY)
                {
                    errors?.Add(string.Format("Línea {0}: no se puede leer \"{1}\"", li + 1, line.Length > 80 ? line.Substring(0, 80) + "..." : line));
                    continue;
                }
                res.Add(p);
            }
            return res;
        }

        public static void Write(string path, IEnumerable<PointRecord> points, PointFormat fmt)
        {
            string sep = fmt.Separator == FieldSeparator.Espacios ? " " : fmt.SeparatorChar.ToString();
            using (var w = new StreamWriter(path, false, new UTF8Encoding(false)))
            {
                if (fmt.WriteHeader)
                    w.WriteLine(string.Join(sep, fmt.Fields.Where(f => f != PointField.Ignorar).Select(HeaderName)));
                var sb = new StringBuilder();
                foreach (var p in points)
                {
                    sb.Clear();
                    bool first = true;
                    foreach (var f in fmt.Fields)
                    {
                        if (f == PointField.Ignorar) continue;
                        if (!first) sb.Append(sep);
                        first = false;
                        switch (f)
                        {
                            case PointField.Nombre: sb.Append(Quote(p.Name ?? "", fmt)); break;
                            case PointField.X: sb.Append(GeomUtil.Fmt(p.X, fmt.DecimalsXY, fmt.DecimalComma)); break;
                            case PointField.Y: sb.Append(GeomUtil.Fmt(p.Y, fmt.DecimalsXY, fmt.DecimalComma)); break;
                            case PointField.Z: sb.Append(p.HasZ ? GeomUtil.Fmt(p.Z, fmt.DecimalsZ, fmt.DecimalComma) : GeomUtil.Fmt(0, fmt.DecimalsZ, fmt.DecimalComma)); break;
                            case PointField.Codigo: sb.Append(Quote(p.Code ?? "", fmt)); break;
                        }
                    }
                    w.WriteLine(sb.ToString());
                }
            }
        }

        static string HeaderName(PointField f)
        {
            switch (f)
            {
                case PointField.Nombre: return "Nombre";
                case PointField.Codigo: return "Codigo";
                default: return f.ToString();
            }
        }

        static string Quote(string s, PointFormat fmt)
        {
            if (fmt.Separator == FieldSeparator.Espacios) return s; // con espacios, el código va al final y admite espacios
            char c = fmt.SeparatorChar;
            if (s.IndexOf(c) >= 0 || s.IndexOf('"') >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }
    }
}
