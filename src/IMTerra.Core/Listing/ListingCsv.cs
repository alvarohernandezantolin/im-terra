using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// CSV de un listado (spec 009, RF-8): separador y coma o punto decimal elegidos, cabecera opcional, filas con CRLF y
    /// escape de comillas y separadores dentro del texto. El fichero se escribe en UTF-8 con BOM (Excel en español muestra así
    /// bien los acentos).
    /// </summary>
    public static class ListingCsv
    {
        /// <summary>Con coma decimal y separador «coma» las cifras se partirían: se usa punto y coma (<paramref name="changed"/> avisa).</summary>
        public static FieldSeparator Resolve(FieldSeparator sep, bool decimalComma, out bool changed)
        {
            changed = decimalComma && sep == FieldSeparator.Coma;
            return changed ? FieldSeparator.PuntoYComa : sep;
        }

        public static string ToText(ListingTable table, FieldSeparator sep, bool decimalComma, bool header)
        {
            bool changed;
            sep = Resolve(sep, decimalComma, out changed);
            char c = Char(sep);
            var sb = new StringBuilder();
            if (header)
            {
                for (int i = 0; i < table.Columns.Count; i++)
                {
                    if (i > 0) sb.Append(c);
                    sb.Append(Escape(table.Columns[i].Header, c));
                }
                sb.Append("\r\n");
            }
            foreach (var row in table.Format(decimalComma))
            {
                for (int i = 0; i < row.Length; i++)
                {
                    if (i > 0) sb.Append(c);
                    sb.Append(Escape(row[i], c));
                }
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Escribe el CSV en UTF-8 con BOM.</summary>
        public static void Write(string path, ListingTable table, FieldSeparator sep, bool decimalComma, bool header)
        {
            File.WriteAllText(path, ToText(table, sep, decimalComma, header), new UTF8Encoding(true));
        }

        static char Char(FieldSeparator sep)
        {
            switch (sep)
            {
                case FieldSeparator.Tabulador: return '\t';
                case FieldSeparator.Coma: return ',';
                case FieldSeparator.PuntoYComa: return ';';
                default: return ' ';
            }
        }

        static string Escape(string s, char sep)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOf(sep) < 0 && s.IndexOf('"') < 0 && s.IndexOf('\r') < 0 && s.IndexOf('\n') < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}
