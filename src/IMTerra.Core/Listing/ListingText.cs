using System;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Listado de texto de ancho fijo idéntico al «.txt» del motor de listados de el programa de referencia (spec 009, RF-9; observado el
    /// 21/11/2026 con el listado de 101 puntos y con el de <c>Eje1.LON</c>): línea de título con sangría
    /// <c>⌊(ancho − largo del título − 4)/2⌋</c>, cabecera, línea de guiones, filas, tres líneas vacías al final; cada columna
    /// mide el texto más largo de su cabecera y sus celdas, con un espacio de separación y otro al final de cada línea; la
    /// cabecera sigue la alineación de su columna. CRLF, UTF-8 sin BOM, sin fecha.
    /// </summary>
    public static class ListingText
    {
        public static string Render(ListingTable table, bool decimalComma)
        {
            int n = table.Columns.Count;
            var cells = table.Format(decimalComma);
            var width = new int[n];
            for (int c = 0; c < n; c++)
            {
                width[c] = (table.Columns[c].Header ?? "").Length;
                foreach (var row in cells) width[c] = Math.Max(width[c], row[c].Length);
            }
            int line = 0;
            for (int c = 0; c < n; c++) line += width[c] + 1;

            var sb = new StringBuilder();
            string title = table.Title ?? "";
            int indent = Math.Max(0, (int)Math.Floor((line - title.Length - 4) / 2.0));
            sb.Append(' ', indent).Append(title).Append("\r\n");
            for (int c = 0; c < n; c++) Pad(sb, table.Columns[c].Header ?? "", width[c], table.Columns[c].Align);
            sb.Append("\r\n");
            for (int c = 0; c < n; c++) sb.Append('-', width[c]).Append(' ');
            sb.Append("\r\n");
            foreach (var row in cells)
            {
                for (int c = 0; c < n; c++) Pad(sb, row[c], width[c], table.Columns[c].Align);
                sb.Append("\r\n");
            }
            sb.Append("\r\n\r\n\r\n");
            return sb.ToString();
        }

        /// <summary>Escribe el listado en UTF-8 sin BOM.</summary>
        public static void Write(string path, ListingTable table, bool decimalComma)
        {
            File.WriteAllText(path, Render(table, decimalComma), new UTF8Encoding(false));
        }

        static void Pad(StringBuilder sb, string text, int width, ListingAlign align)
        {
            int pad = width - text.Length;
            if (align == ListingAlign.Right) sb.Append(' ', pad).Append(text);
            else sb.Append(text).Append(' ', pad);
            sb.Append(' ');
        }
    }
}
