using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones del informe de un segmento (spec 032a, RF-4).</summary>
    public sealed class SegmentReportOptions
    {
        public double PkStart, PkEnd;
        /// <summary>Intervalo entre filas (m); 0 = sin intervalo.</summary>
        public double Interval = 10;
        /// <summary>Incluye los puntos singulares (vértices del eje, de la rasante, del peralte y del sobreancho).</summary>
        public bool Singular = true;
    }

    /// <summary>Informe por rango de PK (spec 032a, RF-4): una tabla con la posición, la rasante, el peralte y el sobreancho.</summary>
    public static class SegmentReport
    {
        /// <summary>Mensaje de el programa de referencia cuando falta el eje [MSG §39].</summary>
        public const string NoAxis = "Para generar el informe debe importar el Eje en el Vial/Segmento";

        public static ListingTable Build(RoadSegment seg, string folder, SegmentReportOptions o)
        {
            var d = SegmentFiles.Load(seg, folder);
            if (d.Axis == null) throw new InvalidOperationException(NoAxis);
            if (!(o.PkEnd > o.PkStart)) throw new ArgumentException("El PK final debe ser mayor que el inicial.");
            if (o.Interval < 0) throw new ArgumentException("El intervalo no puede ser negativo.");
            if (o.Interval == 0 && !o.Singular) throw new ArgumentException("Elija un intervalo o los puntos singulares.");

            var pks = new List<double> { o.PkStart, o.PkEnd };
            if (o.Interval > 0)
                for (double p = Math.Ceiling(o.PkStart / o.Interval) * o.Interval; p < o.PkEnd; p += o.Interval) pks.Add(p);
            if (o.Singular)
            {
                foreach (var e in d.Axis.Elements) pks.Add(e.Pk);
                if (d.Grade != null) foreach (var v in d.Grade.Vertices) pks.Add(v.Pk);
                if (d.Per != null) foreach (var r in d.Per.Rows) pks.Add(r.Pk);
                if (d.Sob != null) foreach (var r in d.Sob.Rows) pks.Add(r.Pk);
            }
            pks.Sort();
            var list = new List<double>();
            foreach (double p in pks)
                if (p >= o.PkStart - 1e-9 && p <= o.PkEnd + 1e-9 && (list.Count == 0 || p - list[list.Count - 1] > 1e-6)) list.Add(p);

            var sp = new SectionParameters { Per = d.Per, Sob = d.Sob };
            var t = new ListingTable("Informe del segmento " + seg.Name);
            t.Columns.Add(new ListingColumn("PK", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("X", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Y", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Azimut", ListingAlign.Right, 4));
            t.Columns.Add(new ListingColumn("Radio", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Pend %", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Per izq", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Per der", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Sob izq", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Sob der", ListingAlign.Right, 3));
            foreach (double pk in list)
            {
                AxisPoint a = AxisQuery.PointAt(d.Axis, Math.Min(Math.Max(pk, d.Axis.StartPk), d.Axis.EndPk));
                double z = double.NaN, slope = double.NaN;
                if (d.Grade != null) GradeQuery.Eval(d.Grade, pk, out z, out slope);
                bool per = d.Per != null;
                t.AddRow(pk, a.X, a.Y, a.Azimuth, a.Radius, z, slope * 100,
                    per ? sp.LeftPercent(pk) : double.NaN, per ? sp.RightPercent(pk) : double.NaN,
                    d.Sob != null ? sp.LeftWidening(pk) : double.NaN, d.Sob != null ? sp.RightWidening(pk) : double.NaN);
            }
            return t;
        }
    }
}
