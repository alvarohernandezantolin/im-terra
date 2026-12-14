using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una marca de error ya dibujada: su clase (por la capa), su posición y cuándo se creó (el número del <i>handle</i>).</summary>
    public sealed class RotMarkRef
    {
        public RotErrorKind Kind;
        public double X, Y, Z;
        public long Order;
    }

    /// <summary>Las capas de errores y el recorrido de las marcas con «Siguiente error» (spec 051 RF-9 a RF-11).</summary>
    public static class RotMarks
    {
        public const string LayerVertices = "SUP-ERROR-VERTICES";
        public const string LayerPoints = "PUNTOS-ERROR";
        public const string LayerCrossings = "SUP-ERROR-CRUCES";
        public const string LayerSegments = "SUP-ERROR-LINEAS";
        public const string LayerElevations = "SUP-ERROR-COTAS";

        /// <summary>Margen de localización por defecto de el programa de referencia.</summary>
        public const double DefaultMargin = 20;

        public static string LayerOf(RotErrorKind kind)
        {
            switch (kind)
            {
                case RotErrorKind.LooseVertex: return LayerVertices;
                case RotErrorKind.PointOnLine: return LayerPoints;
                case RotErrorKind.Crossing: return LayerCrossings;
                case RotErrorKind.Segment: return LayerSegments;
                default: return LayerElevations;
            }
        }

        public static IList<string> AllLayers
        {
            get { return new[] { LayerVertices, LayerPoints, LayerCrossings, LayerSegments, LayerElevations }; }
        }

        public static bool TryKind(string layer, out RotErrorKind kind)
        {
            foreach (RotErrorKind k in Enum.GetValues(typeof(RotErrorKind)))
                if (string.Equals(LayerOf(k), layer, StringComparison.OrdinalIgnoreCase)) { kind = k; return true; }
            kind = RotErrorKind.LooseVertex;
            return false;
        }

        /// <summary>Nombre corto de la clase, para los avisos y la opción de «Siguiente error».</summary>
        public static string Describe(RotErrorKind kind)
        {
            switch (kind)
            {
                case RotErrorKind.LooseVertex: return "vértice suelto";
                case RotErrorKind.PointOnLine: return "punto en línea";
                case RotErrorKind.Crossing: return "cruce";
                case RotErrorKind.Segment: return "segmento sin incluir en la superficie";
                default: return "cota distinta";
            }
        }

        /// <summary>La marca a la que va «Siguiente error»: la última creada de las clases pedidas (null sin marcas). Repite la misma mientras exista.</summary>
        public static RotMarkRef Next(IEnumerable<RotMarkRef> marks, ISet<RotErrorKind> kinds)
        {
            RotMarkRef best = null;
            foreach (var m in marks)
            {
                if (kinds != null && !kinds.Contains(m.Kind)) continue;
                if (best == null || m.Order > best.Order) best = m;
            }
            return best;
        }

        /// <summary>
        /// La vista de «Siguiente error»: centrada en la marca y con una altura de <c>2 × margen</c>, como el programa de referencia (el margen es la mitad de la altura).
        /// </summary>
        public static void Frame(RotMarkRef mark, double margin, out double centerX, out double centerY, out double height)
        {
            centerX = mark.X;
            centerY = mark.Y;
            height = 2 * Math.Max(margin, 1e-6);
        }
    }
}
