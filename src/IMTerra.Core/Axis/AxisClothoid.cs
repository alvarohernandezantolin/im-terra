using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Adaptar a clotoide y adaptar a recta (spec 006b, RF-3 a RF-5). Devuelven un eje nuevo y no tocan el original.</summary>
    public static class AxisClothoid
    {
        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static bool IsCurved(AxisElement e) { return e.Kind != AxisKind.Line; }
        static bool IsExit(AxisElement e) { return e.Kind == AxisKind.Clothoid && !e.Entering; }

        /// <summary>Índice (del elemento que termina en el vértice) del vértice entre dos rectas más cercano al punto; -1 si no hay ninguno.</summary>
        public static int NearestVertex(PlanAxis axis, double x, double y)
        {
            int best = -1; double bd = double.MaxValue;
            for (int i = 0; i + 1 < axis.Elements.Count; i++)
            {
                if (axis.Elements[i].Kind != AxisKind.Line || axis.Elements[i + 1].Kind != AxisKind.Line) continue;
                double vx, vy; axis.Elements[i].EndPoint(out vx, out vy);
                double d = (vx - x) * (vx - x) + (vy - y) * (vy - y);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Parámetro A de una clotoide de longitud <paramref name="length"/> y radio <paramref name="radius"/>: A = √(L·R).</summary>
        public static double ParameterFromLength(double length, double radius) { return Math.Sqrt(length * Math.Abs(radius)); }

        /// <summary>
        /// Encaja clotoide de entrada (parámetro <paramref name="a1"/>) + arco de radio <paramref name="radius"/> + clotoide de salida (<paramref name="a2"/>)
        /// en el vértice que une la recta <paramref name="line"/> con la siguiente. Las rectas se acortan lo justo y los PK posteriores se recalculan.
        /// </summary>
        /// <exception cref="ArgumentException">No puede adaptarse a clotoide: datos no válidos, el vértice no une dos rectas, ángulo del arco negativo
        /// o tangente mayor que la recta disponible (el mensaje da los valores).</exception>
        public static PlanAxis Insert(PlanAxis axis, int line, double radius, double a1, double a2)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            if (line < 0 || line + 1 >= axis.Elements.Count || axis.Elements[line].Kind != AxisKind.Line || axis.Elements[line + 1].Kind != AxisKind.Line)
                throw new ArgumentException("No puede adaptarse a clotoide: el vértice no une dos rectas");
            radius = Math.Abs(radius);
            // a1 = a2 = 0: curva circular sin clotoides (Adaptar a Curva, spec 060)
            if (!(radius > 0) || a1 < 0 || a2 < 0 || double.IsInfinity(radius + a1 + a2))
                throw new ArgumentException("No puede adaptarse a clotoide: el radio debe ser positivo y los parámetros A, positivos o cero");

            var l1 = axis.Elements[line]; var l2 = axis.Elements[line + 1];
            double vx, vy; l1.EndPoint(out vx, out vy);
            double az1 = AxisMath.GonToRad(l1.Azimuth), az2 = AxisMath.GonToRad(l2.Azimuth);
            double delta = AxisMath.DiffGon(l2.Azimuth, l1.Azimuth);
            double dAbs = Math.Abs(AxisMath.GonToRad(delta));
            if (dAbs < 1e-9) throw new ArgumentException("No puede adaptarse a clotoide: las dos rectas son colineales (giro nulo)");
            double side = delta > 0 ? 1 : -1;
            double sr = side * radius;

            double L1 = a1 * a1 / radius, L2 = a2 * a2 / radius;
            double tau1 = L1 / (2 * radius), tau2 = L2 / (2 * radius);
            double arcAngle = dAbs - tau1 - tau2;
            if (arcAngle < -1e-12)
                throw new ArgumentException("No puede adaptarse a clotoide: el ángulo del arco sería negativo (" + F(AxisMath.RadToGon(arcAngle)) + " gon): el giro del vértice ("
                    + F(AxisMath.RadToGon(dAbs)) + " gon) es menor que las dos clotoides (" + F(AxisMath.RadToGon(tau1 + tau2)) + " gon)");

            double x1, y1, x2, y2;
            x1 = y1 = x2 = y2 = 0;
            if (a1 > 0) ClothoidMath.Local(a1, L1, out x1, out y1);
            if (a2 > 0) ClothoidMath.Local(a2, L2, out x2, out y2);
            double m1 = a1 > 0 ? x1 - radius * Math.Sin(tau1) : 0, p1 = a1 > 0 ? y1 - radius * (1 - Math.Cos(tau1)) : 0;
            double m2 = a2 > 0 ? x2 - radius * Math.Sin(tau2) : 0, p2 = a2 > 0 ? y2 - radius * (1 - Math.Cos(tau2)) : 0;

            // centro del arco: a R+p1 de la recta de entrada y a R+p2 de la de salida, por el lado interior
            double n1x = side * Math.Cos(az1), n1y = -side * Math.Sin(az1), n2x = side * Math.Cos(az2), n2y = -side * Math.Sin(az2);
            double det = n1x * n2y - n1y * n2x;
            double b1 = radius + p1, b2 = radius + p2;
            double cx = (b1 * n2y - b2 * n1y) / det, cy = (n1x * b2 - n2x * b1) / det; // relativo a V
            double u1x = Math.Sin(az1), u1y = Math.Cos(az1), u2x = Math.Sin(az2), u2y = Math.Cos(az2);
            double T1 = -(cx * u1x + cy * u1y - m1);   // distancia de TS al vértice, hacia atrás
            double T2 = cx * u2x + cy * u2y + m2;      // distancia del vértice a ST
            if (T1 > l1.Length + 1e-9)
                throw new ArgumentException("No puede adaptarse a clotoide: la tangente de entrada (" + F(T1) + " m) supera la recta anterior (" + F(l1.Length) + " m)");
            if (T2 > l2.Length + 1e-9)
                throw new ArgumentException("No puede adaptarse a clotoide: la tangente de salida (" + F(T2) + " m) supera la recta posterior (" + F(l2.Length) + " m)");

            var res = new PlanAxis { Name = axis.Name, Category = axis.Category, Speed = axis.Speed };
            for (int i = 0; i < line; i++) res.Elements.Add(Copy(axis.Elements[i]));
            double newLen1 = l1.Length - T1;
            if (newLen1 > 1e-6) res.Elements.Add(AxisElement.NewLine(l1.Pk, l1.X, l1.Y, l1.Azimuth, newLen1));
            double tsx = vx - T1 * u1x, tsy = vy - T1 * u1y;
            double px = tsx, py = tsy, paz = l1.Azimuth;
            if (a1 > 0)
            {
                var c1 = AxisElement.NewClothoid(0, tsx, tsy, l1.Azimuth, L1, a1, sr, true); res.Elements.Add(c1);
                c1.EndPoint(out px, out py); paz = c1.EndAzimuth;
            }
            double arcLen = arcAngle * radius;
            if (arcLen > 1e-9)
            {
                var arc = AxisElement.NewArc(0, px, py, paz, arcLen, sr); res.Elements.Add(arc);
                arc.EndPoint(out px, out py); paz = arc.EndAzimuth;
            }
            double sx = px, sy = py;
            if (a2 > 0)
            {
                var c2 = AxisElement.NewClothoid(0, px, py, paz, L2, a2, sr, false); res.Elements.Add(c2);
                c2.EndPoint(out sx, out sy);
            }
            double newLen2 = l2.Length - T2;
            if (newLen2 > 1e-6) res.Elements.Add(AxisElement.NewLine(0, sx, sy, l2.Azimuth, newLen2));
            for (int i = line + 2; i < axis.Elements.Count; i++) res.Elements.Add(Copy(axis.Elements[i]));
            if (axis.Alignments.Count > 0) res.Issues.Add(new AxisIssue { Message = "El eje tenía asociadas alineaciones fijas, móviles, etc.: se han eliminado con esta edición (se conserva la geometría)" });
            Renumber(res, axis.StartPk);
            return res;
        }

        /// <summary>
        /// Sustituye el arco (o el grupo clotoide de entrada + arco + clotoide de salida) que contiene el elemento <paramref name="element"/> por las dos
        /// rectas que se cortan en su vértice. Las rectas vecinas se prolongan hasta la intersección y los PK posteriores se recalculan.
        /// </summary>
        /// <exception cref="ArgumentException">El elemento es una recta, la curva no está entre dos rectas o las rectas son paralelas.</exception>
        public static PlanAxis ToLine(PlanAxis axis, int element)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            var els = axis.Elements;
            if (element < 0 || element >= els.Count) throw new ArgumentException("elemento inexistente");
            if (!IsCurved(els[element])) throw new ArgumentException("El elemento designado es una recta: señale una curva o una clotoide");
            int s = element, e = element;
            while (s > 0 && IsCurved(els[s - 1]) && !IsExit(els[s - 1])) s--;
            while (e < els.Count - 1 && IsCurved(els[e + 1]) && !IsExit(els[e])) e++;
            if (s == 0 || e == els.Count - 1 || els[s - 1].Kind != AxisKind.Line || els[e + 1].Kind != AxisKind.Line)
                throw new ArgumentException("La curva no está entre dos rectas: no se puede adaptar a recta");
            var l1 = els[s - 1]; var l2 = els[e + 1];
            double a1 = AxisMath.GonToRad(l1.Azimuth), a2 = AxisMath.GonToRad(l2.Azimuth);
            double u1x = Math.Sin(a1), u1y = Math.Cos(a1), u2x = Math.Sin(a2), u2y = Math.Cos(a2);
            double den = u1x * u2y - u1y * u2x;
            if (Math.Abs(den) < 1e-12) throw new ArgumentException("Las rectas vecinas son paralelas: no se cortan");
            double dx = l2.X - l1.X, dy = l2.Y - l1.Y;
            double t = (dx * u2y - dy * u2x) / den;        // distancia de l1.inicio a V sobre l1
            double vx = l1.X + t * u1x, vy = l1.Y + t * u1y;
            double ex, ey; l2.EndPoint(out ex, out ey);
            double len2 = (ex - vx) * u2x + (ey - vy) * u2y; // de V al final de l2
            if (t <= 1e-6) throw new ArgumentException("El vértice cae antes del inicio de la recta anterior");
            if (len2 <= 1e-6) throw new ArgumentException("El vértice cae después del final de la recta posterior");

            var res = new PlanAxis { Name = axis.Name, Category = axis.Category, Speed = axis.Speed };
            for (int i = 0; i < s - 1; i++) res.Elements.Add(Copy(els[i]));
            res.Elements.Add(AxisElement.NewLine(l1.Pk, l1.X, l1.Y, l1.Azimuth, t));
            res.Elements.Add(AxisElement.NewLine(0, vx, vy, l2.Azimuth, len2));
            for (int i = e + 2; i < els.Count; i++) res.Elements.Add(Copy(els[i]));
            if (axis.Alignments.Count > 0) res.Issues.Add(new AxisIssue { Message = "El eje tenía asociadas alineaciones fijas, móviles, etc.: se han eliminado con esta edición (se conserva la geometría)" });
            Renumber(res, axis.StartPk);
            return res;
        }

        static AxisElement Copy(AxisElement e)
        {
            return e.Clone();
        }

        static void Renumber(PlanAxis axis, double pk0)
        {
            double pk = pk0;
            foreach (var e in axis.Elements) { e.Pk = pk; pk += e.Length; }
        }
    }
}
