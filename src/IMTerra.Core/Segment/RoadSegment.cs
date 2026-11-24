using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Componentes de un segmento de vial propio (spec 032a, RF-1).</summary>
    public enum SegmentComponentKind { Eje, Longitudinal, Transversales, Rasante, Peraltes, Sobreanchos, Seccion, Bloques }

    /// <summary>Referencia a un fichero componente: ruta relativa a la carpeta del segmento, fecha guardada y rango de PK.</summary>
    public sealed class SegmentComponent
    {
        public SegmentComponentKind Kind;
        /// <summary>Ruta relativa a la carpeta del .ITSEG (RF-2).</summary>
        public string RelativePath;
        /// <summary>Fecha de modificación del fichero al guardar el segmento (UTC); sirve para detectar un segmento obsoleto.</summary>
        public DateTime SavedUtc;
        public double PkStart;
        public double PkEnd;
    }

    /// <summary>Segmento de vial propio de IM-Terra: agrupa por referencia los ficheros de un vial (spec 032a).</summary>
    public sealed class RoadSegment
    {
        public string Name;
        public readonly List<SegmentComponent> Components = new List<SegmentComponent>();

        public SegmentComponent Find(SegmentComponentKind kind)
        {
            foreach (var c in Components) if (c.Kind == kind) return c;
            return null;
        }

        /// <summary>Eje y longitudinal son obligatorios (RF-1).</summary>
        public bool IsValid(out string why)
        {
            if (string.IsNullOrWhiteSpace(Name)) { why = "El segmento no tiene nombre."; return false; }
            if (Find(SegmentComponentKind.Eje) == null) { why = "El segmento no tiene eje."; return false; }
            if (Find(SegmentComponentKind.Longitudinal) == null) { why = "El segmento no tiene longitudinal."; return false; }
            why = null;
            return true;
        }
    }
}
