using System;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Ediciones del eje en planta que conservan la geometría: invertir, desplazar el PK inicial y recortar (spec 006a, RF-5). Devuelven un eje nuevo.</summary>
    public static class AxisEdit
    {
        /// <summary>Invierte el sentido del eje: el PK inicial se conserva, los azimuts giran 200 gon y los radios cambian de signo.</summary>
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
                        ? AxisElement.NewClothoid(pk, x, y, az, e.Length, e.ClothoidA, -e.Radius, !e.Entering)
                        : AxisElement.NewArc(pk, x, y, az, e.Length, -e.Radius));
                pk += e.Length;
            }
            if (axis.Alignments.Count > 0) r.Issues.Add(new AxisIssue { Message = "El eje tenía asociadas alineaciones fijas, móviles, etc.: se han eliminado al invertirlo (se conserva la geometría)" });
            return r;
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
                    if (a > e.Pk + tol || b < e.EndPk - tol)
                        throw new ArgumentException("no se puede recortar dentro de una clotoide (PK " + a.ToString("0.###", CultureInfo.InvariantCulture) + " a " + b.ToString("0.###", CultureInfo.InvariantCulture) + "): recorte en una recta, un arco o entre elementos");
                    r.Elements.Add(new AxisElement { Kind = e.Kind, Pk = e.Pk, X = e.X, Y = e.Y, Azimuth = e.Azimuth, Length = e.Length, Radius = e.Radius, ClothoidA = e.ClothoidA, Entering = e.Entering });
                    continue;
                }
                double x, y, az; e.PointAt(a - e.Pk, out x, out y, out az);
                r.Elements.Add(e.Kind == AxisKind.Line ? AxisElement.NewLine(a, x, y, az, b - a) : AxisElement.NewArc(a, x, y, az, b - a, e.Radius));
            }
            if (axis.Alignments.Count > 0) r.Issues.Add(new AxisIssue { Message = "El eje tenía asociadas alineaciones fijas, móviles, etc.: se han eliminado al recortarlo (se conserva la geometría)" });
            return r;
        }

        static void Require(PlanAxis axis)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
        }
    }
}
