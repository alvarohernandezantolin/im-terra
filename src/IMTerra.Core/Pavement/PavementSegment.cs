using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de la medición de las capas de un segmento (spec 032b1, RF-6 y RF-9).</summary>
    public sealed class PavementSegmentOptions
    {
        /// <summary>P.K. inicial; si es menor que el del eje se toma el del eje.</summary>
        public double PkStart;
        /// <summary>P.K. final; 0 o menor = el final del eje.</summary>
        public double PkEnd;
        /// <summary>Intervalo entre P.K. (m); 0 = sin intervalo (solo los singulares).</summary>
        public double Interval = 5;
        /// <summary>Incluye los P.K. singulares: elementos del eje y filas del peralte y del sobreancho (el programa de referencia no añade los vértices de la rasante: Ejemplo10, §49).</summary>
        public bool Singular = true;
        public PavementMeasureOptions Measure = new PavementMeasureOptions();
        /// <summary>Factor de volumen de «Mediciones de Firmes» (spec 032b2, D-5); 1 = sin factor; con 0,9 coincide con el programa de referencia en Ejemplo10.</summary>
        public double VolumeFactor = 1;
    }

    /// <summary>Medición de capas de un segmento propio: eje, rasante, peralte y sobreancho del segmento y las capas de su sección tipo (<c>.ITSEC</c>).</summary>
    public static class PavementSegment
    {
        public const string NoLayers = "La sección tipo del segmento no tiene capas de firme (use ITFIRMECAPAS).";

        /// <summary>Lista de P.K. de un segmento: inicio, fin, intervalo y singulares, sin repetir (1 mm).</summary>
        public static List<double> Pks(SegmentData d, PavementSegmentOptions o)
        {
            if (d.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);
            double p0 = Math.Max(o.PkStart, d.Axis.StartPk), p1 = o.PkEnd > 0 ? Math.Min(o.PkEnd, d.Axis.EndPk) : d.Axis.EndPk;
            if (!(p1 > p0)) throw new ArgumentException("El P.K. final debe ser mayor que el inicial.");
            if (o.Interval < 0) throw new ArgumentException("El intervalo no puede ser negativo.");
            if (o.Interval == 0 && !o.Singular) throw new ArgumentException("Elija un intervalo o los puntos singulares.");
            var singulars = new List<double>();
            if (o.Singular)
            {
                foreach (var e in d.Axis.Elements) singulars.Add(e.Pk);
                if (d.Per != null) foreach (var r in d.Per.Rows) singulars.Add(r.Pk);
                if (d.Sob != null) foreach (var r in d.Sob.Rows) singulars.Add(r.Pk);
            }
            return PavementMeasure.PkList(p0, p1, o.Interval > 0 ? o.Interval : (p1 - p0) * 2, singulars);
        }

        /// <summary>Mide las capas del segmento (eje, rasante y sección tipo con capas son obligatorios).</summary>
        public static PavementMeasurement Measure(RoadSegment seg, string folder, PavementSegmentOptions o, out List<double> pks)
        {
            var d = SegmentFiles.Load(seg, folder);
            return Measure(d, o, out pks);
        }

        /// <summary>
        /// Líneas de separación de capas de un P.K. del segmento para el dibujo de transversales (spec 032b2, RF-6): desplazamiento al eje y cota absoluta de cada extremo.
        /// Vacío si el P.K. no está en el eje, no hay rasante o la sección no tiene capas.
        /// </summary>
        public static List<LayerSegment> LayerLinesAt(SegmentData d, double pk)
        {
            var none = new List<LayerSegment>();
            if (d == null || d.Axis == null || d.Grade == null || d.Section == null) return none;
            if (pk < d.Axis.StartPk - 1e-6 || pk > d.Axis.EndPk + 1e-6) return none;
            double z = GradeQuery.ElevationAt(d.Grade, pk);
            if (double.IsNaN(z)) return none;
            var sp = new SectionParameters { Per = d.Per, Sob = d.Sob };
            return PavementGeometry.Build(d.Section, pk, z, sp.LeftPercent(pk), sp.RightPercent(pk), sp.LeftWidening(pk), sp.RightWidening(pk)).Boundaries;
        }

        /// <summary>«Mediciones de Firmes» del segmento (spec 032b2): eje, rasante y sección tipo obligatorios; sin capas el volumen es el del firme completo.</summary>
        public static MedicionesResult Mediciones(RoadSegment seg, string folder, PavementSegmentOptions o, out List<double> pks)
        {
            return Mediciones(SegmentFiles.Load(seg, folder), o, out pks);
        }

        public static MedicionesResult Mediciones(SegmentData d, PavementSegmentOptions o, out List<double> pks)
        {
            o = o ?? new PavementSegmentOptions();
            if (d.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);
            if (d.Grade == null) throw new InvalidOperationException("El segmento no tiene rasante.");
            if (d.Section == null) throw new InvalidOperationException("El segmento no tiene sección tipo (.ITSEC).");
            pks = Pks(d, o);
            var sp = new SectionParameters { Per = d.Per, Sob = d.Sob };
            var sec = d.Section; var grade = d.Grade;
            return PavementMediciones.Build(pks, pk =>
            {
                double z = GradeQuery.ElevationAt(grade, pk);
                if (double.IsNaN(z)) throw new InvalidOperationException("La rasante no cubre el P.K. " + pk.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ".");
                return PavementMediciones.Section(sec, pk, z, sp.LeftPercent(pk), sp.RightPercent(pk), sp.LeftWidening(pk), sp.RightWidening(pk));
            }, o.VolumeFactor);
        }

        public static PavementMeasurement Measure(SegmentData d, PavementSegmentOptions o, out List<double> pks)
        {
            o = o ?? new PavementSegmentOptions();
            if (d.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);
            if (d.Grade == null) throw new InvalidOperationException("El segmento no tiene rasante.");
            if (d.Section == null) throw new InvalidOperationException("El segmento no tiene sección tipo (.ITSEC).");
            if (!d.Section.Left.Concat(d.Section.Right).Any(v => v.Layers.Count > 0)) throw new InvalidOperationException(NoLayers);
            pks = Pks(d, o);
            var sp = new SectionParameters { Per = d.Per, Sob = d.Sob };
            var sec = d.Section;
            var grade = d.Grade;
            return PavementMeasure.Measure(pks, pk =>
            {
                double z = GradeQuery.ElevationAt(grade, pk);
                if (double.IsNaN(z)) throw new InvalidOperationException("La rasante no cubre el P.K. " + pk.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ".");
                return PavementGeometry.Build(sec, pk, z, sp.LeftPercent(pk), sp.RightPercent(pk), sp.LeftWidening(pk), sp.RightWidening(pk));
            }, o.Measure);
        }
    }
}
