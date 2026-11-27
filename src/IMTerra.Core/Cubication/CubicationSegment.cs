using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de la cubicación de un segmento (spec 039, RF-6): intervalo de PK y opciones del cálculo.</summary>
    public sealed class CubicationSegmentOptions
    {
        /// <summary>P.K. inicial y final (0 o menor en el final = el final del eje), intervalo (m) y puntos singulares, como en las mediciones de áreas.</summary>
        public double PkStart, PkEnd;
        public double Interval = 5;
        public bool Singular = true;
        public CubicationOptions Cubication = new CubicationOptions();
    }

    /// <summary>Cubicación de un segmento propio: eje, rasante, sección tipo (<c>.ITSEC</c>) y transversales del terreno (<c>.TRA</c>) (spec 039, RF-6).</summary>
    public static class CubicationSegment
    {
        static AreasSegmentOptions Segment(CubicationSegmentOptions o)
        {
            return new AreasSegmentOptions { PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular, Area = o.Cubication.Area };
        }

        /// <summary>Listado de Cubicación del segmento; el espesor de tierra vegetal y la geología salen de su sección tipo.</summary>
        public static CubicationResult Cubicate(SegmentData d, CubicationSegmentOptions o, out AreasProfiles info)
        {
            o = o ?? new CubicationSegmentOptions();
            info = AreasSegment.Build(d, Segment(o), true);
            if (info.Pks.Count < 2) throw new ArgumentException("Hacen falta al menos dos P.K.; amplíe el intervalo.");
            var s = d.Section;
            return CubicationCalc.Build(info.Pks, info.Profiles, o.Cubication, s.EarthThickness, s.TransitThickness, s.TopsoilThickness);
        }

        /// <summary>Listado de Volúmenes del segmento.</summary>
        public static VolumesTable Volumes(SegmentData d, CubicationSegmentOptions o, out AreasProfiles info)
        {
            return CubicationTables.Volumes(Cubicate(d, o, out info));
        }
    }
}
