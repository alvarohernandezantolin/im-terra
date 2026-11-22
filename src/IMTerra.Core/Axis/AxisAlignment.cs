using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Tipo de alineación del eje (spec 006d): códigos 10, 30 y 20 del bloque del .EJE de el programa de referencia; Unknown conserva una línea de otro código sin interpretar.</summary>
    public enum AlignmentKind { Fixed, Rotating, Mobile, Unknown }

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
        /// <summary>Alineaciones del bloque de un .EJE: fijas (10), giratorias (30) y móviles (20); las demás líneas se conservan como <see cref="AlignmentKind.Unknown"/> con su texto.</summary>
        public static List<AxisAlignment> Parse(IList<EjeAlignment> lines)
        {
            var res = new List<AxisAlignment>();
            foreach (var l in lines)
            {
                var f = l as EjeFixedAlignment; var r = l as EjeRotatingAlignment; var m = l as EjeMovableAlignment;
                if (f != null) res.Add(new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = f.X1, Y1 = f.Y1, X2 = f.X2, Y2 = f.Y2, Radius = f.Radius, A1 = f.A1, A2 = f.A2, Offset = f.Offset, RawLine = l.RawLine ?? "" });
                else if (r != null) res.Add(new AxisAlignment { Kind = AlignmentKind.Rotating, X1 = r.X, Y1 = r.Y, Radius = r.Radius, A1 = r.A1, A2 = r.A2, Offset = r.Distance, RawLine = l.RawLine ?? "" });
                else if (m != null) res.Add(new AxisAlignment { Kind = AlignmentKind.Mobile, Radius = m.Radius, A1 = m.A1, A2 = m.A2, RawLine = l.RawLine ?? "" });
                else res.Add(new AxisAlignment { Kind = AlignmentKind.Unknown, RawLine = l.RawLine ?? "" });
            }
            return res;
        }

        /// <summary>Líneas del bloque para escribir en un .EJE (las desconocidas, tal cual).</summary>
        public static List<EjeAlignment> ToLines(IList<AxisAlignment> alignments)
        {
            var res = new List<EjeAlignment>();
            foreach (var a in alignments)
            {
                switch (a.Kind)
                {
                    case AlignmentKind.Fixed: res.Add(new EjeFixedAlignment { X1 = a.X1, Y1 = a.Y1, X2 = a.X2, Y2 = a.Y2, Radius = a.Radius, A1 = a.A1, A2 = a.A2, Offset = a.Offset }); break;
                    case AlignmentKind.Rotating: res.Add(new EjeRotatingAlignment { X = a.X1, Y = a.Y1, Radius = a.Radius, A1 = a.A1, A2 = a.A2, Distance = a.Offset }); break;
                    case AlignmentKind.Mobile: res.Add(new EjeMovableAlignment { Radius = a.Radius, A1 = a.A1, A2 = a.A2 }); break;
                    default: res.Add(new EjeAlignment { RawLine = a.RawLine }); break;
                }
            }
            return res;
        }
    }
}
