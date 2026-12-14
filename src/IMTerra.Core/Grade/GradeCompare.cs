using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Cuadro «Comparación de Rasantes» (valores por defecto de el programa de referencia: vértices e intervalo 10).</summary>
    public sealed class GradeCompareOptions
    {
        public double Start, End;
        public bool Vertices = true;
        /// <summary>Intervalo de los cortes; 0 = sin cortes a intervalo.</summary>
        public double Interval = 10;
        /// <summary>PK concretos (<i>Distancias</i>).</summary>
        public List<double> Distances = new List<double>();
    }

    public sealed class GradeCompareRow
    {
        public double Pk, Z1 = double.NaN, Z2 = double.NaN;
        /// <summary>Rasante 1 − rasante 2 (NaN si falta alguna).</summary>
        public double Diff = double.NaN;
    }

    /// <summary>
    /// Rasantes ▸ Utilidades ▸ <i>Comparar Rasantes</i> (spec 063, RF-2; §82): cortes en el inicio y el final, en los vértices de las dos rasantes, en los
    /// múltiplos del intervalo desde el PK inicial y en los PK dados; cota de cada rasante y diferencia 1 − 2.
    /// </summary>
    public static class GradeCompare
    {
        public static List<GradeCompareRow> Rows(GradeLine a, GradeLine b, GradeCompareOptions o)
        {
            if (o.Interval < 0) throw new ArgumentException("El intervalo no puede ser negativo.");
            if (o.End < o.Start) throw new ArgumentException("El PK final es menor que el inicial.");
            var cuts = new List<double> { o.Start, o.End };
            if (o.Vertices)
                foreach (var g in new[] { a, b })
                    cuts.AddRange(g.Vertices.Select(v => v.Pk).Where(p => p >= o.Start - 1e-9 && p <= o.End + 1e-9));
            if (o.Interval > 0)
                for (int k = 0; o.Start + k * o.Interval <= o.End + 1e-9; k++) cuts.Add(o.Start + k * o.Interval);
            if (o.Distances != null) cuts.AddRange(o.Distances.Where(p => p >= o.Start - 1e-9 && p <= o.End + 1e-9));
            cuts.Sort();
            var rows = new List<GradeCompareRow>();
            foreach (double pk in cuts)
            {
                if (rows.Count > 0 && pk - rows[rows.Count - 1].Pk < 1e-6) continue;
                var r = new GradeCompareRow { Pk = pk, Z1 = GradeQuery.ElevationAt(a, pk), Z2 = GradeQuery.ElevationAt(b, pk) };
                r.Diff = r.Z1 - r.Z2;
                rows.Add(r);
            }
            return rows;
        }

        /// <summary>El listado «Comparación de Rasantes»; el título lleva los nombres de las dos rasantes (el programa de referencia los pone al pie).</summary>
        public static ListingTable ToTable(List<GradeCompareRow> rows, string name1, string name2)
        {
            var t = new ListingTable("Comparación de Rasantes (1: " + name1 + "; 2: " + name2 + ")");
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Rasante 1", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Rasante 2", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Dif. Cota", ListingAlign.Right, 3));
            foreach (var r in rows) t.AddRow(r.Pk, r.Z1, r.Z2, r.Diff);
            return t;
        }
    }
}
