using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Listado y totales de la cubicación por perfiles (spec 036, RF-8) con las columnas de «Volúmen por Transversales» de el programa de referencia [APP §47].</summary>
    public static class CrossVolumeReport
    {
        /// <summary>
        /// Listado por P.K.: P.K., Sup.Des., Sup.Ter., Sup.Veg., Vol.Des., Vol.Ter., Vol.Veg. (volúmenes acumulados, como el listado «Normal» observado en el programa de referencia). Con
        /// <paramref name="perInterval"/> se añaden Dist.P. (distancia al P.K. anterior) y el volumen de cada intervalo (el listado «Acumulado» de el programa de referencia no se observó).
        /// </summary>
        public static ListingTable Table(CrossVolumeResult r, int decimals = 3, bool perInterval = false)
        {
            var t = new ListingTable("Listado de Cubicación");
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, decimals));
            if (perInterval) t.Columns.Add(new ListingColumn("Dist.P.", ListingAlign.Right, decimals));
            foreach (string h in new[] { "Sup.Des.", "Sup.Ter.", "Sup.Veg." }) t.Columns.Add(new ListingColumn(h, ListingAlign.Right, decimals));
            foreach (string h in new[] { "Vol.Des.", "Vol.Ter.", "Vol.Veg." }) t.Columns.Add(new ListingColumn(h, ListingAlign.Right, decimals));
            if (perInterval) foreach (string h in new[] { "Parc.Des.", "Parc.Ter.", "Parc.Veg." }) t.Columns.Add(new ListingColumn(h, ListingAlign.Right, decimals));
            for (int i = 0; i < r.Rows.Count; i++)
            {
                var a = r.Rows[i]; var p = i > 0 ? r.Rows[i - 1] : null;
                var vals = new List<object> { a.Pk };
                if (perInterval) vals.Add(p == null ? 0.0 : a.Pk - p.Pk);
                vals.AddRange(new object[] { a.SupCut, a.SupFill, a.SupVeg, a.VolCut, a.VolFill, a.VolVeg });
                if (perInterval) vals.AddRange(new object[] { p == null ? 0.0 : a.VolCut - p.VolCut, p == null ? 0.0 : a.VolFill - p.VolFill, p == null ? 0.0 : a.VolVeg - p.VolVeg });
                t.AddRow(vals.ToArray());
            }
            return t;
        }

        /// <summary>Totales como pestaña «TOTALES» de el programa de referencia: desmonte, terraplén, tierra vegetal, neto (desmonte − terraplén) y superficie de desbroce.</summary>
        public static ListingTable Totals(CrossVolumeResult r, int decimals = 3)
        {
            var t = new ListingTable("TOTALES");
            t.Columns.Add(new ListingColumn("TOTALES", ListingAlign.Left));
            t.Columns.Add(new ListingColumn("Valor", ListingAlign.Right, decimals));
            t.AddRow("Volumen Desmonte", r.TotalCut);
            t.AddRow("Volumen Terraplén", r.TotalFill);
            t.AddRow("Volumen Tierra Vegetal", r.TotalVeg);
            t.AddRow("Volumen Neto (Desmonte - Terraplén)", r.Net);
            t.AddRow("Superficie Desbroce", r.ClearedArea);
            return t;
        }

        /// <summary>Texto completo para el informe: listado, totales y avisos.</summary>
        public static string Text(CrossVolumeResult r, bool decimalComma = true, bool perInterval = false)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(ListingText.Render(Table(r, 3, perInterval), decimalComma));
            sb.AppendLine(ListingText.Render(Totals(r), decimalComma));
            foreach (string w in r.Warnings) sb.AppendLine("Aviso: " + w);
            return sb.ToString();
        }
    }
}
