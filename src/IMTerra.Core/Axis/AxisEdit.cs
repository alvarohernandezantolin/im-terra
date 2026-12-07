using System;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Ediciones del eje en planta que conservan la geometría: invertir, desplazar el PK inicial y recortar (spec 006a, RF-5). Devuelven un eje nuevo.</summary>
    public static class AxisEdit
    {
        /// <summary>Invierte el sentido del eje: el PK inicial se conserva, los azimuts giran 200 gon y los radios cambian de signo. Las alineaciones se invierten con él (spec 060, D-4).</summary>
        public static PlanAxis Reverse(PlanAxis axis)
        {
            Require(axis);
            var r = new PlanAxis { Name = axis.Name, Category = axis.Category, Speed = axis.Speed };
            double pk = axis.StartPk;
            for (int i = axis.Elements.Count - 1; i >= 0; i--)
            {
                var e = axis.Elements[i];
                double x, y; e.EndPoint(out x, out y);
                double az = e.EndAzimuth + 200.0;
                r.Elements.Add(e.Kind == AxisKind.Line
                    ? AxisElement.NewLine(pk, x, y, az, e.Length)
                    : e.Kind == AxisKind.Clothoid
                        ? AxisElement.NewClothoid(pk, x, y, az, e.Length, e.ClothoidA, -e.Radius, !e.Entering, -e.Radius2)
                        : AxisElement.NewArc(pk, x, y, az, e.Length, -e.Radius));
                pk += e.Length;
            }
            ReverseAlignments(axis, r);
            return r;
        }

        /// <summary>
        /// Alineaciones del eje invertido (spec 060, D-4): en orden inverso; en las fijas P1 ↔ P2; el signo del radio cambia y A1 ↔ A2 se intercambian
        /// (el programa de referencia no los intercambia, §76.7); la Giratoria pasa a Retrogiratoria y al revés. Los tipos sin oráculo (acopladas, enlace y los
        /// desconocidos) hacen que se descarten todas, con aviso.
        /// </summary>
        static void ReverseAlignments(PlanAxis from, PlanAxis to)
        {
            if (from.Alignments.Count == 0) return;
            var list = new System.Collections.Generic.List<AxisAlignment>();
            for (int i = from.Alignments.Count - 1; i >= 0; i--)
            {
                var a = from.Alignments[i].Clone();
                switch (a.Kind)
                {
                    case AlignmentKind.Fixed:
                    case AlignmentKind.Fixed3P:
                        { double x = a.X1, y = a.Y1; a.X1 = a.X2; a.Y1 = a.Y2; a.X2 = x; a.Y2 = y; break; }
                    case AlignmentKind.Rotating: a.Kind = AlignmentKind.RetroRotating; break;
                    case AlignmentKind.RetroRotating: a.Kind = AlignmentKind.Rotating; break;
                    case AlignmentKind.Mobile:
                    case AlignmentKind.MobileSpecial: break;
                    default:
                        to.Issues.Add(new AxisIssue { Message = "El eje tenía alineaciones de un tipo que no se puede invertir (acopladas, enlace…): se han eliminado todas al invertirlo (se conserva la geometría)" });
                        return;
                }
                if (!double.IsNaN(a.Radius)) a.Radius = -a.Radius;
                double t = a.A1; a.A1 = a.A2; a.A2 = t;
                a.RawLine = "";
                list.Add(a);
            }
            to.Alignments.AddRange(list);
        }

        /// <summary>Suma <paramref name="delta"/> al PK de todos los elementos (cambia el PK inicial; la geometría no se mueve).</summary>
        public static PlanAxis ShiftPk(PlanAxis axis, double delta)
        {
            Require(axis);
            if (double.IsNaN(delta) || double.IsInfinity(delta)) throw new ArgumentException("desplazamiento no finito");
            var r = axis.Clone();
            r.Issues.Clear();
            foreach (var e in r.Elements) e.Pk += delta;
            return r;
        }

        /// <summary>Recorta el eje al intervalo [pk1, pk2] conservando la geometría y los PK originales.</summary>
        /// <exception cref="ArgumentException">Intervalo fuera del eje o de longitud nula.</exception>
        public static PlanAxis Trim(PlanAxis axis, double pk1, double pk2)
        {
            Require(axis);
            if (pk2 < pk1) { double t = pk1; pk1 = pk2; pk2 = t; }
            const double tol = 1e-9;
            if (pk1 < axis.StartPk - tol || pk2 > axis.EndPk + tol)
                throw new ArgumentException("el intervalo [" + pk1.ToString("0.###", CultureInfo.InvariantCulture) + ", " + pk2.ToString("0.###", CultureInfo.InvariantCulture)
                    + "] sale del eje [" + axis.StartPk.ToString("0.###", CultureInfo.InvariantCulture) + ", " + axis.EndPk.ToString("0.###", CultureInfo.InvariantCulture) + "]");
            if (pk2 - pk1 <= tol) throw new ArgumentException("el intervalo de recorte tiene longitud nula");
            var r = new PlanAxis { Name = axis.Name, Category = axis.Category, Speed = axis.Speed };
            foreach (var e in axis.Elements)
            {
                double a = Math.Max(pk1, e.Pk), b = Math.Min(pk2, e.EndPk);
                if (b - a <= tol) continue;
                if (e.Kind == AxisKind.Clothoid)
                {
                    r.Elements.Add(a > e.Pk + tol || b < e.EndPk - tol ? CutClothoid(e, a, b) : e.Clone());
                    continue;
                }
                double x, y, az; e.PointAt(a - e.Pk, out x, out y, out az);
                r.Elements.Add(e.Kind == AxisKind.Line ? AxisElement.NewLine(a, x, y, az, b - a) : AxisElement.NewArc(a, x, y, az, b - a, e.Radius));
            }
            if (axis.Alignments.Count > 0) r.Issues.Add(new AxisIssue { Message = "El eje tenía asociadas alineaciones fijas, móviles, etc.: se han eliminado al recortarlo (se conserva la geometría)" });
            return r;
        }

        /// <summary>
        /// Tramo [a, b] (PK) de una clotoide (spec 060, D-5): la misma A con la curvatura que tiene en cada extremo, es decir, una clotoide entre dos
        /// radios. Si se corta por el final, guarda la A y el radio de la original para el nodo final del .EJE (§76.7).
        /// </summary>
        static AxisElement CutClothoid(AxisElement e, double a, double b)
        {
            double s0 = a - e.Pk, s1 = b - e.Pk;
            double ra = e.RadiusAt(s0), rb = e.RadiusAt(s1);
            double k0 = ra == 0 ? 0 : 1 / Math.Abs(ra), k1 = rb == 0 ? 0 : 1 / Math.Abs(rb);
            int sign = e.Radius >= 0 ? 1 : -1;
            double kmax = Math.Max(k0, k1), kmin = Math.Min(k0, k1);
            double x, y, az; e.PointAt(s0, out x, out y, out az);
            var c = AxisElement.NewClothoid(a, x, y, az, b - a, e.ClothoidA, sign / kmax, k1 > k0, kmin == 0 ? 0 : sign / kmin);
            if (b < e.EndPk - 1e-9) { c.EndNodeA = e.ClothoidA; c.EndNodeRadius = e.Radius; }
            return c;
        }

        static void Require(PlanAxis axis)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
        }
    }
}
