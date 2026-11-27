using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Variantes del Listado de Cubicación (spec 039, RF-3 y RF-4): normal, acumulado (con la fila de tramo entre PK) y por lados.</summary>
    public enum CubicationLayout { Normal, Accumulated, BySides }

    /// <summary>Listados de cubicación con el formato de los textos que exporta el programa de referencia (§54): texto, CSV y tabla (spec 039, RF-7).</summary>
    public static class CubicationListing
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string N(double v, int decimals) { return v.ToString("F" + decimals, Inv); }

        static void Line(StringBuilder sb, string[] cells, int[] widths)
        {
            for (int i = 0; i < cells.Length; i++) sb.Append(cells[i].PadLeft(widths[i])).Append(' ');
            sb.Append("\r\n");
        }

        static string[] NormalHeaders = { "P.K.", "Sup.Des.", "Sup.Ter.", "Sup.Veg.", "Vol.Des.", "Vol.Ter.", "Vol.Veg." };
        static string[] SidesHeaders =
        {
            "P.K.", "Sup.Des. Izq", "Sup.Des. Der", "Sup.Ter. Izq", "Sup.Ter. Der", "Sup.Veg. Izq", "Sup.Veg. Der",
            "Vol.Des. Izq", "Vol.Des. Der", "Vol.Ter. Izq", "Vol.Ter. Der", "Vol.Veg. Izq", "Vol.Veg. Der"
        };

        static string[] Headers(CubicationLayout l) { return l == CubicationLayout.BySides ? SidesHeaders : NormalHeaders; }

        /// <summary>Celdas de una fila de PK: PK, superficies y volumen acumulado.</summary>
        static string[] PkCells(CubicationRow r, CubicationLayout l, int dec)
        {
            if (l == CubicationLayout.BySides)
                return new[]
                {
                    N(r.Pk, 3), N(r.SupCut.Left, dec), N(r.SupCut.Right, dec), N(r.SupFill.Left, dec), N(r.SupFill.Right, dec), N(r.SupVeg.Left, dec), N(r.SupVeg.Right, dec),
                    N(r.AccCut.Left, dec), N(r.AccCut.Right, dec), N(r.AccFill.Left, dec), N(r.AccFill.Right, dec), N(r.AccVeg.Left, dec), N(r.AccVeg.Right, dec)
                };
            return new[] { N(r.Pk, 3), N(r.SupCut.Total, dec), N(r.SupFill.Total, dec), N(r.SupVeg.Total, dec), N(r.AccCut.Total, dec), N(r.AccFill.Total, dec), N(r.AccVeg.Total, dec) };
        }

        /// <summary>Celdas de la fila de tramo (sin PK ni superficies): volumen del tramo anterior.</summary>
        static string[] TramoCells(CubicationRow r, CubicationLayout l, int dec)
        {
            if (l == CubicationLayout.BySides)
                return new[]
                {
                    "", "", "", "", "", "", "",
                    N(r.VolCut.Left, dec), N(r.VolCut.Right, dec), N(r.VolFill.Left, dec), N(r.VolFill.Right, dec), N(r.VolVeg.Left, dec), N(r.VolVeg.Right, dec)
                };
            return new[] { "", "", "", "", N(r.VolCut.Total, dec), N(r.VolFill.Total, dec), N(r.VolVeg.Total, dec) };
        }

        /// <summary>Texto del Listado de Cubicación de un segmento; <paramref name="title"/> es el nombre del fichero del segmento (p. ej. «firme.SEG»).</summary>
        public static string Text(CubicationResult r, string title, CubicationLayout layout, int decimals)
        {
            var sb = new StringBuilder();
            string[] headers = Headers(layout);
            var lines = new System.Collections.Generic.List<string[]>();
            for (int i = 0; i < r.Rows.Count; i++)
            {
                if (i > 0 && layout != CubicationLayout.Normal) lines.Add(TramoCells(r.Rows[i], layout, decimals));
                lines.Add(PkCells(r.Rows[i], layout, decimals));
            }
            int[] w = headers.Select((h, i) => Math.Max(i == 0 ? 7 : h.Length, lines.Max(l => l[i].Length))).ToArray(); // cada columna al ancho de su contenido
            int total = w.Sum() + w.Length;
            string head = "Listado de Cubicación - (" + title + ")";
            sb.Append(new string(' ', Math.Max(0, (total - head.Length) / 2))).Append(head).Append("\r\n");
            Line(sb, headers, w);
            Line(sb, w.Select(x => new string('-', x)).ToArray(), w);
            foreach (var l in lines) Line(sb, l, w);
            sb.Append("\r\n");
            bool sides = layout == CubicationLayout.BySides;
            var names = new[] { "Volumen Desmonte", "Volumen Terraplén", "Volumen Tierra Vegetal", "Volumen Neto (Desmonte - Terraplén)", "Superficie Desbroce" };
            var vals = new[]
            {
                new[] { r.TotalCut.Left, r.TotalCut.Right, r.TotalCut.Total }, new[] { r.TotalFill.Left, r.TotalFill.Right, r.TotalFill.Total },
                new[] { r.TotalVeg.Left, r.TotalVeg.Right, r.TotalVeg.Total }, new[] { r.NetLeft, r.NetRight, r.Net }, new[] { r.ClearingLeft, r.ClearingRight, r.Clearing }
            };
            int nameW = 35;
            string[] cols = sides ? new[] { "Izquierda", "Derecha", "Total" } : new[] { "Valor" };
            int[] vw = cols.Select((c, k) => Math.Max(c.Length, vals.Max(v => N(v[sides ? k : 2], decimals).Length))).ToArray(); // cada columna al ancho de su contenido
            string pad = new string(' ', sides ? 45 : 6);
            sb.Append(pad).Append("TOTALES".PadRight(nameW));
            for (int k = 0; k < cols.Length; k++) sb.Append(' ').Append(cols[k].PadLeft(vw[k]));
            sb.Append(" \r\n").Append(pad).Append(new string('-', nameW));
            for (int k = 0; k < cols.Length; k++) sb.Append(' ').Append(new string('-', vw[k]));
            sb.Append(" \r\n");
            for (int i = 0; i < names.Length; i++)
            {
                sb.Append(pad).Append(names[i].PadRight(nameW));
                for (int k = 0; k < cols.Length; k++) sb.Append(' ').Append(N(vals[i][sides ? k : 2], decimals).PadLeft(vw[k]));
                sb.Append(" \r\n");
            }
            return sb.ToString();
        }

        /// <summary>CSV (punto y coma) del Listado de Cubicación: una fila por PK con superficies y volumen acumulado y, salvo en el normal, la fila de tramo.</summary>
        public static string Csv(CubicationResult r, CubicationLayout layout, int decimals)
        {
            var sb = new StringBuilder();
            sb.Append(string.Join(";", Headers(layout))).Append("\r\n");
            for (int i = 0; i < r.Rows.Count; i++)
            {
                if (i > 0 && layout != CubicationLayout.Normal) sb.Append(string.Join(";", TramoCells(r.Rows[i], layout, decimals))).Append("\r\n");
                sb.Append(string.Join(";", PkCells(r.Rows[i], layout, decimals))).Append("\r\n");
            }
            sb.Append("Volumen Desmonte;").Append(N(r.TotalCut.Total, decimals)).Append("\r\n");
            sb.Append("Volumen Terraplén;").Append(N(r.TotalFill.Total, decimals)).Append("\r\n");
            sb.Append("Volumen Tierra Vegetal;").Append(N(r.TotalVeg.Total, decimals)).Append("\r\n");
            sb.Append("Volumen Neto (Desmonte - Terraplén);").Append(N(r.Net, decimals)).Append("\r\n");
            sb.Append("Superficie Desbroce;").Append(N(r.Clearing, decimals)).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>Tabla del Listado de Cubicación para las rutinas comunes de listados (una fila por PK; en acumulado y por lados, también las de tramo).</summary>
        public static ListingTable Table(CubicationResult r, CubicationLayout layout, int decimals)
        {
            var t = new ListingTable("Listado de Cubicación");
            string[] h = Headers(layout);
            t.Columns.Add(new ListingColumn(h[0], ListingAlign.Right, 3));
            for (int i = 1; i < h.Length; i++) t.Columns.Add(new ListingColumn(h[i], ListingAlign.Right, decimals));
            for (int i = 0; i < r.Rows.Count; i++)
            {
                var row = r.Rows[i];
                if (i > 0 && layout != CubicationLayout.Normal) t.AddRow(TramoValues(row, layout));
                t.AddRow(PkValues(row, layout));
            }
            return t;
        }

        static object[] PkValues(CubicationRow r, CubicationLayout l)
        {
            if (l == CubicationLayout.BySides)
                return new object[] { r.Pk, r.SupCut.Left, r.SupCut.Right, r.SupFill.Left, r.SupFill.Right, r.SupVeg.Left, r.SupVeg.Right, r.AccCut.Left, r.AccCut.Right, r.AccFill.Left, r.AccFill.Right, r.AccVeg.Left, r.AccVeg.Right };
            return new object[] { r.Pk, r.SupCut.Total, r.SupFill.Total, r.SupVeg.Total, r.AccCut.Total, r.AccFill.Total, r.AccVeg.Total };
        }

        static object[] TramoValues(CubicationRow r, CubicationLayout l)
        {
            if (l == CubicationLayout.BySides)
                return new object[] { null, null, null, null, null, null, null, r.VolCut.Left, r.VolCut.Right, r.VolFill.Left, r.VolFill.Right, r.VolVeg.Left, r.VolVeg.Right };
            return new object[] { null, null, null, null, r.VolCut.Total, r.VolFill.Total, r.VolVeg.Total };
        }

        // ---- Listado de Volúmenes ----

        /// <summary>Texto del Listado de Volúmenes: una fila por PK (volumen del tramo) y pie de totales.</summary>
        public static string Text(VolumesTable t, int decimals)
        {
            var sb = new StringBuilder();
            string[] headers = new[] { "PK" }.Concat(CubicationTables.VolumesColumns).ToArray();
            int[] w = headers.Select((h, i) => i == 0 ? 7 : Math.Max(h.Length, t.Rows.Count == 0 ? 0 : t.Rows.Max(x => N(new[] { 0.0, x.Fill, x.Cut, x.Topsoil, x.TopsoilCut, x.TopsoilFill, x.Boxing }[i], decimals).Length))).ToArray();
            sb.Append("                Listado de Volúmenes\r\n");
            Line(sb, headers, w);
            Line(sb, w.Select(x => new string('-', x)).ToArray(), w);
            foreach (var r in t.Rows)
                Line(sb, new[] { N(r.Pk, 3), N(r.Fill, decimals), N(r.Cut, decimals), N(r.Topsoil, decimals), N(r.TopsoilCut, decimals), N(r.TopsoilFill, decimals), N(r.Boxing, decimals) }, w);
            sb.Append("\r\n");
            int nameW = 22, vw = Math.Max(9, decimals + 6);
            string pad = "          ";
            sb.Append(pad).Append("TOTALES".PadRight(nameW)).Append(' ').Append("Valor".PadLeft(vw)).Append(" \r\n");
            sb.Append(pad).Append(new string('-', nameW)).Append(' ').Append(new string('-', vw)).Append(" \r\n");
            Action<string, double> row = (name, v) => sb.Append(pad).Append(name.PadRight(nameW)).Append(' ').Append(N(v, decimals).PadLeft(vw)).Append(" \r\n");
            row("Volumen Terraplén", t.TotalFill);
            row("Volumen Desmonte", t.TotalCut);
            row("Volumen Vegetal", t.TotalTopsoil);
            row("-            Desmonte", t.TotalTopsoilCut);
            row("-            Terraplén", t.TotalTopsoilFill);
            row("Volumen Cajeo", t.TotalBoxing);
            row("Superficie Desbroce", t.Clearing);
            row("-            Desmonte", t.ClearingCut);
            row("-            Terraplén", t.ClearingFill);
            return sb.ToString();
        }

        public static string Csv(VolumesTable t, int decimals)
        {
            var sb = new StringBuilder();
            sb.Append("PK;").Append(string.Join(";", CubicationTables.VolumesColumns)).Append("\r\n");
            foreach (var r in t.Rows)
                sb.Append(N(r.Pk, 3)).Append(';').Append(string.Join(";", new[] { r.Fill, r.Cut, r.Topsoil, r.TopsoilCut, r.TopsoilFill, r.Boxing }.Select(v => N(v, decimals)))).Append("\r\n");
            sb.Append("Volumen Terraplén;").Append(N(t.TotalFill, decimals)).Append("\r\n");
            sb.Append("Volumen Desmonte;").Append(N(t.TotalCut, decimals)).Append("\r\n");
            sb.Append("Volumen Vegetal;").Append(N(t.TotalTopsoil, decimals)).Append("\r\n");
            sb.Append("Volumen Cajeo;").Append(N(t.TotalBoxing, decimals)).Append("\r\n");
            sb.Append("Superficie Desbroce;").Append(N(t.Clearing, decimals)).Append("\r\n");
            return sb.ToString();
        }

        public static ListingTable Table(VolumesTable t, int decimals)
        {
            var lt = new ListingTable("Listado de Volúmenes");
            lt.Columns.Add(new ListingColumn("PK", ListingAlign.Right, 3));
            foreach (string c in CubicationTables.VolumesColumns) lt.Columns.Add(new ListingColumn(c, ListingAlign.Right, decimals));
            foreach (var r in t.Rows) lt.AddRow(new object[] { r.Pk, r.Fill, r.Cut, r.Topsoil, r.TopsoilCut, r.TopsoilFill, r.Boxing });
            return lt;
        }
    }
}
