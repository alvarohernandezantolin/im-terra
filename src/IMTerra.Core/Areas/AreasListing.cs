using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Listados de «Mediciones ▸ Áreas» (spec 038, RF-11) con el formato de los textos que exporta el programa de referencia (§53): cabecera, filas y pie de totales; texto, CSV y tabla.</summary>
    public static class AreasListing
    {
        static string N(double v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }

        static void Line(StringBuilder sb, string[] cells, int[] widths)
        {
            for (int i = 0; i < cells.Length; i++) sb.Append(cells[i].PadLeft(widths[i])).Append(' ');
            sb.Append("\r\n");
        }

        static int[] WidthsFor(string[] headers) { return headers.Select(h => Math.Max(h.Length, 9)).ToArray(); }

        // ---- Listado de Áreas ----
        public static string Text(AreasResult r)
        {
            var sb = new StringBuilder();
            string[] headers = new[] { "PK" }.Concat(AreasTables.AreasColumns).ToArray();
            int[] w = WidthsFor(headers); w[0] = 7;
            sb.Append("                                  Listado de áreas\r\n");
            Line(sb, headers, w);
            Line(sb, w.Select(x => new string('-', x)).ToArray(), w);
            foreach (var row in r.Rows)
                Line(sb, new[] { N(row.Pk), N(row.TopSoil), N(row.Fill), N(row.Earth), N(row.Transit), N(row.Rock), N(row.Occupation), N(row.Settlement) }, w);
            sb.Append("\r\n");
            sb.Append("                           ").Append("TOTALES".PadRight(20)).Append(' ').Append("Area".PadLeft(9)).Append(" \r\n");
            sb.Append("                           ").Append(new string('-', 20)).Append(' ').Append(new string('-', 9)).Append(" \r\n");
            sb.Append("                           ").Append("Superficie Ocupación".PadRight(20)).Append(' ').Append(N(r.OccupationTotal).PadLeft(9)).Append(" \r\n");
            sb.Append("                           ").Append("Asiento de Terraplén".PadRight(20)).Append(' ').Append(N(r.SettlementTotal).PadLeft(9)).Append(" \r\n");
            return sb.ToString();
        }

        public static string Csv(AreasResult r)
        {
            var sb = new StringBuilder();
            sb.Append("PK;").Append(string.Join(";", AreasTables.AreasColumns)).Append("\r\n");
            foreach (var row in r.Rows)
                sb.Append(N(row.Pk)).Append(';').Append(string.Join(";", new[] { row.TopSoil, row.Fill, row.Earth, row.Transit, row.Rock, row.Occupation, row.Settlement }.Select(N))).Append("\r\n");
            sb.Append("TOTALES;;;;;;").Append(N(r.OccupationTotal)).Append(';').Append(N(r.SettlementTotal)).Append("\r\n");
            return sb.ToString();
        }

        public static ListingTable Table(AreasResult r)
        {
            var t = new ListingTable("Listado de áreas");
            t.Columns.Add(new ListingColumn("PK", ListingAlign.Right, 3));
            foreach (string c in AreasTables.AreasColumns) t.Columns.Add(new ListingColumn(c, ListingAlign.Right, 3));
            foreach (var row in r.Rows) t.AddRow(new object[] { row.Pk, row.TopSoil, row.Fill, row.Earth, row.Transit, row.Rock, row.Occupation, row.Settlement });
            return t;
        }

        // ---- Tablas de tramos ----
        public static string Text(TramoTable t)
        {
            var sb = new StringBuilder();
            string[] headers = new[] { "PK" }.Concat(t.Columns).ToArray();
            int[] w = WidthsFor(headers); w[0] = 7;
            sb.Append("   ").Append(t.Title).Append("\r\n");
            Line(sb, headers, w);
            Line(sb, w.Select(x => new string('-', x)).ToArray(), w);
            foreach (var row in t.Rows)
            {
                Line(sb, new[] { N(row.Pk) }.Concat(row.Tramo.Select(N)).ToArray(), w);
                Line(sb, new[] { "" }.Concat(row.Acc.Select(N)).ToArray(), w);
            }
            sb.Append("\r\n");
            int nameW = Math.Max(t.TotalsHeader.Length, Math.Max(t.TotalNames.Concat(t.Extras.Select(e => e.Key)).DefaultIfEmpty("").Max(s => s.Length), 7));
            sb.Append("                 ").Append(t.TotalsHeader.PadRight(nameW)).Append(' ').Append(t.ValueHeader.PadLeft(10)).Append(" \r\n");
            sb.Append("                 ").Append(new string('-', nameW)).Append(' ').Append(new string('-', 10)).Append(" \r\n");
            for (int i = 0; i < t.Totals.Length; i++)
                sb.Append("                 ").Append((i < t.TotalNames.Length ? t.TotalNames[i] : t.Columns[i]).PadRight(nameW)).Append(' ').Append(N(t.Totals[i]).PadLeft(10)).Append(" \r\n");
            foreach (var e in t.Extras)
                sb.Append("                 ").Append(e.Key.PadRight(nameW)).Append(' ').Append(N(e.Value).PadLeft(10)).Append(" \r\n");
            return sb.ToString();
        }

        /// <summary>CSV (punto y coma): una fila por tramo con el tramo y su acumulado (columnas «… acum.») y una última con los totales.</summary>
        public static string Csv(TramoTable t)
        {
            var sb = new StringBuilder();
            sb.Append("PK;").Append(string.Join(";", t.Columns)).Append(';').Append(string.Join(";", t.Columns.Select(c => c + " acum."))).Append("\r\n");
            foreach (var row in t.Rows)
                sb.Append(N(row.Pk)).Append(';').Append(string.Join(";", row.Tramo.Select(N))).Append(';').Append(string.Join(";", row.Acc.Select(N))).Append("\r\n");
            sb.Append("TOTALES;").Append(string.Join(";", Enumerable.Repeat("", t.Columns.Length))).Append(';').Append(string.Join(";", t.Totals.Select(N))).Append("\r\n");
            foreach (var e in t.Extras) sb.Append(e.Key).Append(';').Append(N(e.Value)).Append("\r\n");
            return sb.ToString();
        }

        public static ListingTable Table(TramoTable t)
        {
            var lt = new ListingTable(t.Title);
            lt.Columns.Add(new ListingColumn("PK", ListingAlign.Right, 3));
            foreach (string c in t.Columns) lt.Columns.Add(new ListingColumn(c, ListingAlign.Right, 3));
            foreach (string c in t.Columns) lt.Columns.Add(new ListingColumn(c + " acum.", ListingAlign.Right, 3));
            foreach (var row in t.Rows)
            {
                var cells = new object[1 + 2 * t.Columns.Length];
                cells[0] = row.Pk;
                for (int i = 0; i < t.Columns.Length; i++) { cells[1 + i] = row.Tramo[i]; cells[1 + t.Columns.Length + i] = row.Acc[i]; }
                lt.AddRow(cells);
            }
            return lt;
        }
    }
}
