using System;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Listados de unidades de obra (spec 032c, RF-7 a RF-9) con las columnas del manual [REF cap.16 pp.35-37]: informe, consumos y emisiones y presupuesto de ejecución material.
    /// Devuelven un <see cref="ListingTable"/> (pantalla, texto y CSV con las rutinas comunes de listados).
    /// </summary>
    public static class WorkUnitListings
    {
        static ListingColumn L(string h) { return new ListingColumn(h, ListingAlign.Left); }
        static ListingColumn R(string h, int d) { return new ListingColumn(h, ListingAlign.Right, d); }

        /// <summary>Informe de Unidades de Obra: una fila por unidad aplicada a un elemento y una de totales por código al final.</summary>
        public static ListingTable Report(WorkUnitResult r)
        {
            var t = new ListingTable("Mediciones - Unidades de Obra");
            foreach (var c in new[] { L("Capítulo"), L("Unidad Obra"), L("Código"), L("Descripción"), R("Med. Geométrica", 3), L("Ud.Medición"), R("Densidad", 3), R("Dotación", 3), R("Total", 3), L("Unidad") }) t.Columns.Add(c);
            foreach (var row in r.Rows)
                t.AddRow(row.Chapter, row.Name, row.Code, row.Description, row.Geometric, row.MeasureUnit, row.Density, row.Dotation, row.Total, row.Unit);
            return t;
        }

        /// <summary>Informe de Consumos y Emisiones: las filas con ACV (Total × factor) y una fila de totales.</summary>
        public static ListingTable Consumption(WorkUnitResult r)
        {
            var t = new ListingTable("Mediciones - Consumos y Emisiones");
            foreach (var c in new[] { L("Unidad Obra"), L("Código"), L("Descripción"), R("Medición", 3), L("Unidad"), R("Emisiones CO2 (kg)", 3), R("Consumo Comb. (l)", 3), R("Consumo Agua (l)", 3), R("Consumo Energía (MJ)", 3), R("Consumo Energía (kWh)", 3), R("Residuos (t)", 3) }) t.Columns.Add(c);
            var rows = r.ConsumptionRows;
            foreach (var row in rows)
                t.AddRow(row.Name, row.Code, row.Description, row.Total, row.Unit, row.Co2, row.Fuel, row.Water, row.EnergyMJ, row.EnergyKWh, row.Waste);
            if (rows.Count > 0)
                t.AddRow("TOTAL", "", "", null, "", rows.Sum(x => x.Co2), rows.Sum(x => x.Fuel), rows.Sum(x => x.Water), rows.Sum(x => x.EnergyMJ), rows.Sum(x => x.EnergyKWh), rows.Sum(x => x.Waste));
            return t;
        }

        /// <summary>Presupuesto de Ejecución Material: líneas por capítulo con su subtotal y el total general.</summary>
        public static ListingTable BudgetTable(Budget b)
        {
            var t = new ListingTable("Mediciones - Presupuesto de Ejecución Material");
            foreach (var c in new[] { L("Capítulo"), L("Unidad Obra"), L("Código"), L("Descripción"), R("Medición", 3), L("Unidad"), R("Precio/Ud.", 2), R("Total", 2) }) t.Columns.Add(c);
            foreach (var ch in b.Chapters)
            {
                foreach (var l in ch.Lines)
                    t.AddRow(l.Chapter, l.Source, l.Code, l.Description, l.Quantity, l.Unit, l.Price, l.Amount);
                t.AddRow("Subtotal " + ch.Code, "", "", ch.Name, null, "", null, ch.Subtotal);
            }
            t.AddRow("TOTAL", "", "", "PRESUPUESTO DE EJECUCIÓN MATERIAL", null, "", null, b.Total);
            return t;
        }

        public static string Text(ListingTable t) { return ListingText.Render(t, false); }

        /// <summary>CSV con punto y coma y cabecera.</summary>
        public static string Csv(ListingTable t) { return ListingCsv.ToText(t, FieldSeparator.PuntoYComa, false, true); }
    }
}
