using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Tipo de alineación del eje (spec 006d): códigos 10, 30 y 20 del bloque del .EJE de el programa de referencia.</summary>
    public enum AlignmentKind { Fixed, Rotating, Mobile }

    /// <summary>
    /// Alineación tipada de un eje. Fija 2P1R (código 10): <c>X1 Y1 X2 Y2 Radio A1 A2 Retranqueo</c>; giratoria (30): <c>X Y Radio A1 A2 Distancia</c>
    /// con el punto de paso en (X1, Y1); móvil (20): <c>Radio A1 A2</c>.
    /// </summary>
    public sealed class AxisAlignment
    {
        public AlignmentKind Kind;
        public double X1, Y1, X2, Y2;
        /// <summary>Radio con signo (positivo = derechas); 0 = recta (solo fijas).</summary>
        public double Radius;
        public double A1, A2;
        /// <summary>Retranqueo de una fija o distancia al punto de paso de una giratoria.</summary>
        public double Offset;
        /// <summary>Línea original del bloque si se leyó de un fichero ("" si no).</summary>
        public string RawLine = "";

        public AxisAlignment Clone() { return (AxisAlignment)MemberwiseClone(); }
    }

    /// <summary>Conversión de las alineaciones a y desde las líneas del bloque del .EJE (códigos 10, 30 y 20; tabuladores y 6 decimales).</summary>
    public static class AlignmentLines
    {
        public static List<AxisAlignment> Parse(IList<EjeAlignment> lines) { throw new NotImplementedException(); }
        public static List<EjeAlignment> ToLines(IList<AxisAlignment> alignments) { throw new NotImplementedException(); }
    }
}
