using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Listados de obra ejecutada con el formato de los textos que exporta el programa de referencia (§55): texto, CSV y tabla (spec 040, RF-6).</summary>
    public static class ExecutedListing
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const string Eol = "\r\n";

        static string N(double v, int decimals) { return v.ToString("F" + decimals, Inv); }

        /// <summary>Columnas visibles: un tipo que no aparece en ninguna fila no se lista (spec 040, RF-4).</summary>
        static void Kinds(ExecutedTable t, out bool cut, out bool fill)
        {
            cut = t.Rows.Any(r => r.HasCut); fill = t.Rows.Any(r => r.HasFill);
            if (!cut && !fill) { cut = true; fill = true; }
        }

        /// <summary>Celdas de una fila (vacías en un tipo ausente de la fila).</summary>
        static string[] Cells(ExecutedTableRow r, bool cut, bool fill, int dec)
        {
            var c = new List<string> { N(r.Pk, 3), N(r.Percent, 2) };
            if (cut) c.AddRange(r.HasCut ? new[] { N(r.CutTotal, dec), N(r.CutDone, dec), N(r.CutMissing, dec) } : new[] { "", "", "" });
            if (fill) c.AddRange(r.HasFill ? new[] { N(r.FillTotal, dec), N(r.FillDone, dec), N(r.FillMissing, dec) } : new[] { "", "", "" });
            return c.ToArray();
        }

        static string[] Headers(bool cut, bool fill)
        {
            var h = new List<string> { "P.K.", "Porcent (%)" };
            if (cut) h.AddRange(new[] { "Total", "Ejecutada", "Falta Ej." });
            if (fill) h.AddRange(new[] { "Total", "Ejecutada", "Falta Ej." });
            return h.ToArray();
        }

        /// <summary>Texto del listado: cada columna al ancho de su contenido (con el mínimo de su cabecera, 7 el PK), pie con ejecutado, por ejecutar y porcentaje.</summary>
        public static string Text(ExecutedTable t, int decimals)
        {
            if (t == null) throw new ArgumentNullException("t");
            bool cut, fill; Kinds(t, out cut, out fill);
            string[] headers = Headers(cut, fill);
            var lines = t.Rows.Select(r => Cells(r, cut, fill, decimals)).ToList();
            int[] w = headers.Select((h, i) => Math.Max(i == 0 ? 7 : h.Length, lines.Count == 0 ? 0 : lines.Max(l => l[i].Length))).ToArray();
            var sb = new StringBuilder();
            sb.Append(new string(' ', 14)).Append(t.Volumes ? "Obra Ejecutada - Listado de Volúmenes" : "Obra Ejecutada - Listado de Superficies").Append(Eol);
            Action<string[]> line = cells => { for (int i = 0; i < cells.Length; i++) sb.Append(cells[i].PadLeft(w[i])).Append(' '); sb.Append(Eol); };
            line(headers);
            line(w.Select(x => new string('-', x)).ToArray());
            foreach (var l in lines) line(l);
            sb.Append(Eol);
            var foot = new[]
            {
                Tuple.Create("Desmonte. Ejecutado", t.CutDone), Tuple.Create("Desmonte. Por Ejecutar", t.CutMissing), Tuple.Create("Porcentaje Desmonte Ejecutado", t.CutPercent),
                Tuple.Create("Terraplén. Ejecutado", t.FillDone), Tuple.Create("Terraplén. Por Ejecutar", t.FillMissing), Tuple.Create("Porcentaje Terraplén Ejecutado", t.FillPercent),
                Tuple.Create("Total Ejecutado", t.Done), Tuple.Create("Total por Ejecutar", t.Missing), Tuple.Create("Porcentaje total Ejecutado", t.Percent)
            };
            const int nameW = 30;
            int vw = Math.Max("Volumen".Length, foot.Max(f => N(f.Item2, decimals).Length));
            string pad = new string(' ', Math.Max(0, 14 - 2 * (vw - 8))); // sangría deducida de los listados de superficies (8 de ancho) y de volúmenes (9)
            sb.Append(pad).Append("TOTALES".PadRight(nameW)).Append(' ').Append("Volumen".PadLeft(vw)).Append(' ').Append(Eol);
            sb.Append(pad).Append(new string('-', nameW)).Append(' ').Append(new string('-', vw)).Append(' ').Append(Eol);
            foreach (var f in foot) sb.Append(pad).Append(f.Item1.PadRight(nameW)).Append(' ').Append(N(f.Item2, decimals).PadLeft(vw)).Append(' ').Append(Eol);
            sb.Append(Eol).Append(Eol).Append(Eol);
            return sb.ToString();
        }

        /// <summary>CSV (punto y coma): cabecera, una fila por PK y los totales del pie.</summary>
        public static string Csv(ExecutedTable t, int decimals)
        {
            if (t == null) throw new ArgumentNullException("t");
            bool cut, fill; Kinds(t, out cut, out fill);
            var sb = new StringBuilder();
            sb.Append(string.Join(";", Headers(cut, fill))).Append(Eol);
            foreach (var r in t.Rows) sb.Append(string.Join(";", Cells(r, cut, fill, decimals))).Append(Eol);
            sb.Append("Desmonte. Ejecutado;").Append(N(t.CutDone, decimals)).Append(Eol);
            sb.Append("Desmonte. Por Ejecutar;").Append(N(t.CutMissing, decimals)).Append(Eol);
            sb.Append("Porcentaje Desmonte Ejecutado;").Append(N(t.CutPercent, decimals)).Append(Eol);
            sb.Append("Terraplén. Ejecutado;").Append(N(t.FillDone, decimals)).Append(Eol);
            sb.Append("Terraplén. Por Ejecutar;").Append(N(t.FillMissing, decimals)).Append(Eol);
            sb.Append("Porcentaje Terraplén Ejecutado;").Append(N(t.FillPercent, decimals)).Append(Eol);
            sb.Append("Total Ejecutado;").Append(N(t.Done, decimals)).Append(Eol);
            sb.Append("Total por Ejecutar;").Append(N(t.Missing, decimals)).Append(Eol);
            sb.Append("Porcentaje total Ejecutado;").Append(N(t.Percent, decimals)).Append(Eol);
            return sb.ToString();
        }

        /// <summary>Tabla para las rutinas comunes de listados (ventana, tabla del dibujo); las celdas de un tipo ausente de la fila quedan vacías.</summary>
        public static ListingTable Table(ExecutedTable t, int decimals)
        {
            if (t == null) throw new ArgumentNullException("t");
            bool cut, fill; Kinds(t, out cut, out fill);
            var table = new ListingTable(t.Volumes ? "Obra Ejecutada - Listado de Volúmenes" : "Obra Ejecutada - Listado de Superficies");
            string[] h = Headers(cut, fill);
            table.Columns.Add(new ListingColumn(h[0], ListingAlign.Right, 3));
            table.Columns.Add(new ListingColumn(h[1], ListingAlign.Right, 2));
            for (int i = 2; i < h.Length; i++) table.Columns.Add(new ListingColumn(h[i], ListingAlign.Right, decimals));
            foreach (var r in t.Rows)
            {
                var v = new List<object> { r.Pk, r.Percent };
                if (cut) v.AddRange(r.HasCut ? new object[] { r.CutTotal, r.CutDone, r.CutMissing } : new object[] { null, null, null });
                if (fill) v.AddRange(r.HasFill ? new object[] { r.FillTotal, r.FillDone, r.FillMissing } : new object[] { null, null, null });
                table.AddRow(v.ToArray());
            }
            return table;
        }
    }
}
