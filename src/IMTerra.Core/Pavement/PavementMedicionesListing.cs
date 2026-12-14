using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Listado de «Mediciones de Firmes» (spec 032b2, RF-5) con el formato del texto que exporta el programa de referencia (§50): dos filas por tramo (tramo y acumulado) y tabla de TOTALES.</summary>
    public static class PavementMedicionesListing
    {
        static readonly int[] Widths = { 7, 8, 8, 8, 8, 9, 10, 10, 9 };
        public static readonly string[] TotalNames =
        {
            "Longitud Banda Interior Izquierda", "Longitud Banda Interior Derecha", "Longitud Banda Exterior Izquierda", "Longitud Banda Exterior Derecha",
            "Superficie de Calzada", "Superficie Arcén Izquierdo", "Superficie Arcén Derecho", "Volumen de Firme"
        };

        static string N(double v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }

        static string Cell(string s, int w) { return s.PadLeft(w); }

        static void Line(StringBuilder sb, string[] cells)
        {
            for (int i = 0; i < cells.Length; i++) sb.Append(Cell(cells[i], Widths[i])).Append(' ');
            sb.Append("\r\n");
        }

        /// <summary>Texto del listado: cabecera, filas de tramo y acumulado y totales. Las celdas vacías (último tramo) quedan en blanco.</summary>
        public static string Text(MedicionesResult r)
        {
            var sb = new StringBuilder();
            sb.Append("                       Listado de Mediciones de Firmes\r\n");
            Line(sb, new[] { "PK" }.Concat(PavementMediciones.ColumnNames).ToArray());
            Line(sb, Widths.Select(w => new string('-', w)).ToArray());
            foreach (var row in r.Rows)
            {
                Line(sb, new[] { N(row.Pk) }.Concat(row.Tramo.Select(v => double.IsNaN(v) ? "" : N(v))).ToArray());
                Line(sb, new[] { "" }.Concat(row.Acc.Select(N)).ToArray());
            }
            sb.Append("\r\n");
            sb.Append("                 ").Append("TOTALES".PadRight(33)).Append(' ').Append("Valor".PadLeft(9)).Append(" \r\n");
            sb.Append("                 ").Append(new string('-', 33)).Append(' ').Append(new string('-', 9)).Append(" \r\n");
            for (int i = 0; i < 8; i++)
                sb.Append("                 ").Append(TotalNames[i].PadRight(33)).Append(' ').Append(N(r.Totals[i]).PadLeft(9)).Append(" \r\n");
            return sb.ToString();
        }

        /// <summary>CSV (punto y coma): una fila por tramo con el tramo y su acumulado (columnas «… acum.»), y una última con los totales.</summary>
        public static string Csv(MedicionesResult r)
        {
            var sb = new StringBuilder();
            sb.Append("PK;").Append(string.Join(";", PavementMediciones.ColumnNames)).Append(';').Append(string.Join(";", PavementMediciones.ColumnNames.Select(c => c + " acum."))).Append("\r\n");
            foreach (var row in r.Rows)
                sb.Append(N(row.Pk)).Append(';').Append(string.Join(";", row.Tramo.Select(v => double.IsNaN(v) ? "" : N(v)))).Append(';').Append(string.Join(";", row.Acc.Select(N))).Append("\r\n");
            sb.Append("TOTALES;").Append(string.Join(";", Enumerable.Repeat("", 8))).Append(';').Append(string.Join(";", r.Totals.Select(N))).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>Tabla del listado para las rutinas comunes de listados (una fila por tramo, con tramo y acumulado).</summary>
        public static ListingTable Table(MedicionesResult r)
        {
            var t = new ListingTable("Mediciones de Firmes");
            t.Columns.Add(new ListingColumn("PK", ListingAlign.Right, 3));
            foreach (string c in PavementMediciones.ColumnNames) t.Columns.Add(new ListingColumn(c, ListingAlign.Right, 3));
            foreach (string c in PavementMediciones.ColumnNames) t.Columns.Add(new ListingColumn(c + " acum.", ListingAlign.Right, 3));
            foreach (var row in r.Rows)
            {
                var cells = new object[17];
                cells[0] = row.Pk;
                for (int i = 0; i < 8; i++) { cells[1 + i] = row.Tramo[i]; cells[9 + i] = row.Acc[i]; }
                t.AddRow(cells);
            }
            return t;
        }
    }
}
