using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Áreas y volúmenes entre la superficie de referencia y una comparada.</summary>
    public sealed class ComparePair
    {
        public string Reference, Compared;
        /// <summary>Desmonte = lo que la comparada tiene por debajo de la referencia; terraplén = por encima (regla de la spec 036).</summary>
        public CrossVolumeResult Result;
    }

    public sealed class SurfaceComparison
    {
        public readonly List<ComparePair> Pairs = new List<ComparePair>();
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Áreas entre superficies (spec 042, RF-4 y RF-5): cada superficie se compara con la de referencia con <see cref="CrossVolumeCalc"/> (la regla de «Diferencia de Perfiles»,
    /// reproducida en la spec 036): superficies de desmonte y terraplén por PK y volúmenes acumulados por áreas medias o prismatoide.
    /// </summary>
    public static class CompareAreas
    {
        public static SurfaceComparison Compute(CompareSample s, int referenceIndex, CrossVolumeOptions o)
        {
            if (s == null || s.Surfaces.Count < 2) throw new ArgumentException("Hacen falta al menos dos superficies para compararlas.");
            if (referenceIndex < 0 || referenceIndex >= s.Surfaces.Count) throw new ArgumentException("La superficie de referencia no existe.");
            var res = new SurfaceComparison();
            var re = s.Surfaces[referenceIndex];
            for (int i = 0; i < s.Surfaces.Count; i++)
            {
                if (i == referenceIndex) continue;
                var cm = s.Surfaces[i];
                var opt = Clone(o ?? new CrossVolumeOptions());
                if (opt.Axis == null) opt.Axis = s.Axis;
                var r = CrossVolumeCalc.Run(re.Doc, cm.Doc, opt);
                foreach (string w in r.Warnings) res.Warnings.Add("«" + cm.Name + "»: " + w);
                res.Pairs.Add(new ComparePair { Reference = re.Name, Compared = cm.Name, Result = r });
            }
            return res;
        }

        static CrossVolumeOptions Clone(CrossVolumeOptions o)
        {
            var c = (CrossVolumeOptions)typeof(CrossVolumeOptions).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(o, null);
            c.ExcludedPks = new HashSet<double>(o.ExcludedPks);
            return c;
        }
    }

    /// <summary>Listados de una comparación (spec 042, RF-9): tabla por PK con las áreas y los volúmenes acumulados de cada par, totales y CSV.</summary>
    public static class CompareTables
    {
        /// <summary>Una fila por PK con, para cada superficie comparada, el desmonte y el terraplén en m² y los volúmenes acumulados en m³.</summary>
        public static ListingTable Table(SurfaceComparison r, int decimals = 3)
        {
            if (r == null || r.Pairs.Count == 0) throw new ArgumentException("No hay ninguna comparación.");
            var t = new ListingTable("Comparación de superficies: " + r.Pairs[0].Reference + " frente a " + string.Join(", ", r.Pairs.Select(p => p.Compared)));
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            foreach (var p in r.Pairs)
            {
                t.Columns.Add(new ListingColumn(p.Compared + " · Desmonte m²", ListingAlign.Right, decimals));
                t.Columns.Add(new ListingColumn(p.Compared + " · Terraplén m²", ListingAlign.Right, decimals));
                t.Columns.Add(new ListingColumn(p.Compared + " · Vol. desmonte m³", ListingAlign.Right, decimals));
                t.Columns.Add(new ListingColumn(p.Compared + " · Vol. terraplén m³", ListingAlign.Right, decimals));
            }
            var pks = new SortedSet<long>();
            foreach (var p in r.Pairs) foreach (var row in p.Result.Rows) pks.Add((long)Math.Round(row.Pk * 1000));
            foreach (long k in pks)
            {
                var v = new List<object> { k / 1000.0 };
                foreach (var p in r.Pairs)
                {
                    var row = p.Result.Rows.FirstOrDefault(x => (long)Math.Round(x.Pk * 1000) == k);
                    if (row == null) v.AddRange(new object[4]);
                    else v.AddRange(new object[] { row.SupCut, row.SupFill, row.VolCut, row.VolFill });
                }
                t.AddRow(v.ToArray());
            }
            return t;
        }

        /// <summary>Totales por comparación: volumen de desmonte, de terraplén y neto (desmonte − terraplén).</summary>
        public static ListingTable Totals(SurfaceComparison r, int decimals = 3)
        {
            if (r == null || r.Pairs.Count == 0) throw new ArgumentException("No hay ninguna comparación.");
            var t = new ListingTable("Totales de la comparación");
            t.Columns.Add(new ListingColumn("Superficie"));
            t.Columns.Add(new ListingColumn("Contra"));
            t.Columns.Add(new ListingColumn("Desmonte m³", ListingAlign.Right, decimals));
            t.Columns.Add(new ListingColumn("Terraplén m³", ListingAlign.Right, decimals));
            t.Columns.Add(new ListingColumn("Neto m³", ListingAlign.Right, decimals));
            foreach (var p in r.Pairs) t.AddRow(p.Compared, p.Reference, p.Result.TotalCut, p.Result.TotalFill, p.Result.Net);
            return t;
        }

        /// <summary>CSV con «;»: la tabla por PK y debajo los totales.</summary>
        public static string Csv(SurfaceComparison r, int decimals = 3)
        {
            var sb = new StringBuilder();
            var tab = Table(r, decimals);
            sb.Append(string.Join(";", tab.Columns.Select(c => c.Header))).Append("\r\n");
            foreach (var row in tab.Format(false)) sb.Append(string.Join(";", row)).Append("\r\n");
            var tot = Totals(r, decimals);
            sb.Append("\r\n").Append(string.Join(";", tot.Columns.Select(c => c.Header))).Append("\r\n");
            foreach (var row in tot.Format(false)) sb.Append(string.Join(";", row)).Append("\r\n");
            return sb.ToString();
        }
    }
}
