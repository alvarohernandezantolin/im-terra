using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Longitudinales ▸ Utilidades ▸ <i>Comparación de Perfiles</i> (spec 064a, RF-4; §84): los cortes de <see cref="GradeCompare"/> (inicio, final, vértices de los
    /// dos perfiles, múltiplos del intervalo desde el PK inicial y PK dados) con la cota de cada perfil interpolada y la diferencia 1 − 2. Fuera del tramo de un
    /// perfil su cota queda en blanco (P-5).
    /// </summary>
    public static class LonCompare
    {
        public static List<GradeCompareRow> Rows(LonDocument a, LonDocument b, GradeCompareOptions o)
        {
            if (a == null || a.Points.Count == 0 || b == null || b.Points.Count == 0) throw new ArgumentException("Los dos perfiles deben tener vértices.");
            if (o.Interval < 0) throw new ArgumentException("El intervalo no puede ser negativo.");
            if (o.End < o.Start) throw new ArgumentException("El PK final es menor que el inicial.");
            var cuts = new List<double> { o.Start, o.End };
            if (o.Vertices)
                foreach (var d in new[] { a, b })
                    cuts.AddRange(d.Points.Select(v => v.Pk).Where(p => p >= o.Start - 1e-9 && p <= o.End + 1e-9));
            if (o.Interval > 0)
                for (int k = 0; o.Start + k * o.Interval <= o.End + 1e-9; k++) cuts.Add(o.Start + k * o.Interval);
            if (o.Distances != null) cuts.AddRange(o.Distances.Where(p => p >= o.Start - 1e-9 && p <= o.End + 1e-9));
            cuts.Sort();
            var rows = new List<GradeCompareRow>();
            foreach (double pk in cuts)
            {
                if (rows.Count > 0 && pk - rows[rows.Count - 1].Pk < 1e-6) continue;
                var r = new GradeCompareRow { Pk = pk, Z1 = ElevationAt(a.Points, pk), Z2 = ElevationAt(b.Points, pk) };
                r.Diff = r.Z1 - r.Z2;
                rows.Add(r);
            }
            return rows;
        }

        /// <summary>Cota del perfil en un PK, lineal entre vértices; en un PK repetido, la del primero; NaN fuera del perfil.</summary>
        public static double ElevationAt(IList<LonPoint> pts, double pk)
        {
            if (pts.Count == 0) return double.NaN;
            if (pk < pts[0].Pk - 1e-9 || pk > pts[pts.Count - 1].Pk + 1e-9) return double.NaN;
            for (int i = 0; i < pts.Count; i++)
                if (Math.Abs(pts[i].Pk - pk) <= 1e-9) return pts[i].Elevation;
            for (int i = 1; i < pts.Count; i++)
                if (pk < pts[i].Pk)
                {
                    double dp = pts[i].Pk - pts[i - 1].Pk;
                    if (dp < 1e-12) return pts[i].Elevation;
                    return pts[i - 1].Elevation + (pts[i].Elevation - pts[i - 1].Elevation) * (pk - pts[i - 1].Pk) / dp;
                }
            return pts[pts.Count - 1].Elevation;
        }

        /// <summary>El listado «Comparación de Longitudinales»; el título lleva los nombres de los dos perfiles (el programa de referencia los pone al pie).</summary>
        public static ListingTable ToTable(List<GradeCompareRow> rows, string name1, string name2)
        {
            var t = new ListingTable("Comparación de Longitudinales (1: " + name1 + "; 2: " + name2 + ")");
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Perfil 1", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Perfil 2", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Dif. Cota", ListingAlign.Right, 3));
            foreach (var r in rows) t.AddRow(r.Pk, r.Z1, r.Z2, r.Diff);
            return t;
        }
    }
}
