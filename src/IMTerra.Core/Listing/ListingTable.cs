using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Alineación del texto de una columna en el listado de texto y en la ventana.</summary>
    public enum ListingAlign { Left, Right }

    /// <summary>Columna de un listado: cabecera, alineación y decimales (&lt; 0 = texto o número sin formato fijo).</summary>
    public sealed class ListingColumn
    {
        public string Header;
        public ListingAlign Align;
        public int Decimals;

        public ListingColumn(string header, ListingAlign align = ListingAlign.Left, int decimals = -1)
        {
            Header = header; Align = align; Decimals = decimals;
        }
    }

    /// <summary>Listado (spec 009): título, columnas y filas de valores. <see cref="Format"/> da el texto de cada celda.</summary>
    public sealed class ListingTable
    {
        public string Title;
        public readonly List<ListingColumn> Columns = new List<ListingColumn>();
        public readonly List<object[]> Rows = new List<object[]>();

        public ListingTable(string title) { Title = title; }

        public void AddRow(params object[] values) { Rows.Add(values); }

        /// <summary>Texto de todas las celdas de datos (sin la cabecera), con una sola regla de decimales y coma o punto.</summary>
        public string[][] Format(bool decimalComma)
        {
            var res = new string[Rows.Count][];
            for (int r = 0; r < Rows.Count; r++)
            {
                var row = Rows[r];
                var cells = new string[Columns.Count];
                for (int c = 0; c < Columns.Count; c++)
                    cells[c] = Cell(c < row.Length ? row[c] : null, Columns[c].Decimals, decimalComma);
                res[r] = cells;
            }
            return res;
        }

        /// <summary>Texto de un valor: vacío para null, NaN o infinito; texto tal cual; números con los decimales de la columna.</summary>
        public static string Cell(object value, int decimals, bool decimalComma)
        {
            if (value == null) return "";
            var s = value as string;
            if (s != null) return s;
            double v;
            try { v = Convert.ToDouble(value, CultureInfo.InvariantCulture); }
            catch (Exception) { return Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""; }
            if (double.IsNaN(v) || double.IsInfinity(v)) return "";
            string text;
            if (decimals < 0) text = v.ToString("0.############", CultureInfo.InvariantCulture);
            else
            {
                int d = Math.Min(decimals, 12);
                // La mitad se redondea alejándose del cero y nunca sale «-0.000»; con decimal el resultado es el mismo en net46 y net8
                decimal m;
                if (Math.Abs(v) < 7.9e27) m = Math.Round((decimal)v, d, MidpointRounding.AwayFromZero);
                else m = 0;
                text = m.ToString("F" + d, CultureInfo.InvariantCulture);
                if (m == 0 && text.StartsWith("-", StringComparison.Ordinal)) text = text.Substring(1);
            }
            return decimalComma ? text.Replace('.', ',') : text;
        }
    }
}
