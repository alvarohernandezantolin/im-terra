using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Construcción de un eje en planta a partir de los vértices de una polilínea con bulge (spec 006a, RF-1 a RF-3).</summary>
    public static class AxisBuilder
    {
        /// <summary>Tolerancia de tangencia entre elementos consecutivos (gon), la de el programa de referencia.</summary>
        public const double TangentToleranceGon = 0.0001;
        /// <summary>Distancia mínima entre vértices para no tratarlos como coincidentes (m).</summary>
        public const double CoincidentTolerance = 1e-9;

        /// <summary>
        /// Eje de la polilínea de vértices (x[i], y[i]) con <c>bulge[i]</c> en el segmento que parte del vértice i (bulge &gt; 0 = antihorario = giro a izquierdas).
        /// Avisos en <see cref="PlanAxis.Issues"/>: vértices coincidentes (se omiten), arcos degenerados, quiebros (no tangentes, D-C),
        /// polilínea cerrada y ejes que se cortan a sí mismos. Se calcula igualmente aunque haya avisos.
        /// </summary>
        /// <exception cref="ArgumentException">Menos de dos vértices distintos o datos no finitos.</exception>
        public static PlanAxis FromVertices(IList<double> x, IList<double> y, IList<double> bulge, double startPk, bool closed)
        {
            if (x == null || y == null || x.Count != y.Count) throw new ArgumentException("vértices incoherentes");
            int n = x.Count;
            if (n < 2) throw new ArgumentException("el eje necesita al menos dos vértices");
            for (int i = 0; i < n; i++)
                if (!Finite(x[i]) || !Finite(y[i]) || (bulge != null && i < bulge.Count && !Finite(bulge[i])))
                    throw new ArgumentException("valor no finito en el vértice " + (i + 1));

            var axis = new PlanAxis();
            int segs = closed ? n : n - 1;
            if (closed) axis.Issues.Add(new AxisIssue { X = x[0], Y = y[0], Message = "polilínea cerrada: se añade el segmento de cierre como último elemento del eje" });
            double pk = startPk;
            for (int i = 0; i < segs; i++)
            {
                int j = (i + 1) % n;
                double dx = x[j] - x[i], dy = y[j] - y[i];
                double c = Math.Sqrt(dx * dx + dy * dy);
                if (c <= CoincidentTolerance)
                {
                    axis.Issues.Add(new AxisIssue { Vertex = i, Pk = pk, X = x[i], Y = y[i], Message = "vértices coincidentes en " + (i + 1) + " y " + (j + 1) + ": se omite el tramo" });
                    continue;
                }
                double b = bulge != null && i < bulge.Count ? bulge[i] : 0;
                double chordAz = AxisMath.AzimuthGon(dx, dy);
                if (Math.Abs(b) < 1e-12)
                {
                    axis.Elements.Add(AxisElement.NewLine(pk, x[i], y[i], chordAz, c));
                    pk += c;
                    continue;
                }
                double theta = 4 * Math.Atan(b); // con signo, + = izquierda
                double r = c / (2 * Math.Abs(Math.Sin(theta / 2)));
                double az0 = chordAz + AxisMath.RadToGon(theta / 2);
                double len = r * Math.Abs(theta);
                axis.Elements.Add(AxisElement.NewArc(pk, x[i], y[i], az0, len, theta > 0 ? -r : r));
                pk += len;
            }
            if (axis.Elements.Count == 0) throw new ArgumentException("todos los vértices coinciden");
            CheckTangents(axis);
            CheckSelfIntersection(axis);
            return axis;
        }

        static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        /// <summary>Avisa de cada unión cuya diferencia de azimut supera la tolerancia (D-C: es un quiebro; el eje se mantiene).</summary>
        public static void CheckTangents(PlanAxis axis)
        {
            for (int i = 0; i + 1 < axis.Elements.Count; i++)
            {
                var a = axis.Elements[i]; var b = axis.Elements[i + 1];
                double d = AxisMath.DiffGon(b.Azimuth, a.EndAzimuth);
                if (Math.Abs(d) > TangentToleranceGon)
                    axis.Issues.Add(new AxisIssue
                    {
                        Vertex = i + 1, Pk = b.Pk, X = b.X, Y = b.Y,
                        Message = "no hay tangencia en el PK " + b.Pk.ToString("0.###", CultureInfo.InvariantCulture)
                            + ": diferencia de azimut " + Math.Abs(d).ToString("0.####", CultureInfo.InvariantCulture) + " gon (quiebro)"
                    });
            }
        }

        /// <summary>Avisa si dos elementos no contiguos se cortan (comprobación con las cuerdas; aproximada en arcos).</summary>
        static void CheckSelfIntersection(PlanAxis axis)
        {
            int n = axis.Elements.Count;
            if (n < 3 || n > 2000) return; // O(n²): solo ejes de tamaño razonable
            var sx = new double[n]; var sy = new double[n]; var ex = new double[n]; var ey = new double[n];
            for (int i = 0; i < n; i++) { sx[i] = axis.Elements[i].X; sy[i] = axis.Elements[i].Y; axis.Elements[i].EndPoint(out ex[i], out ey[i]); }
            for (int i = 0; i < n; i++)
                for (int j = i + 2; j < n; j++)
                {
                    if (SegmentsCross(sx[i], sy[i], ex[i], ey[i], sx[j], sy[j], ex[j], ey[j]))
                    {
                        axis.Issues.Add(new AxisIssue { Vertex = j, Pk = axis.Elements[j].Pk, X = sx[j], Y = sy[j], Message = "el eje se corta a sí mismo cerca del PK " + axis.Elements[j].Pk.ToString("0.###", CultureInfo.InvariantCulture) });
                        return; // un aviso basta
                    }
                }
        }

        static bool SegmentsCross(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
        {
            double d1 = Cross(cx, cy, dx, dy, ax, ay), d2 = Cross(cx, cy, dx, dy, bx, by);
            double d3 = Cross(ax, ay, bx, by, cx, cy), d4 = Cross(ax, ay, bx, by, dx, dy);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        static double Cross(double ax, double ay, double bx, double by, double px, double py)
        {
            return (bx - ax) * (py - ay) - (by - ay) * (px - ax);
        }

        /// <summary>
        /// Sustituye cada vértice interior entre dos rectas por un arco tangente de radio <paramref name="radius"/> (T = R·tan(Δ/2)) y devuelve
        /// los nuevos vértices (un vértice por recta o curva, el arco como bulge en su vértice de inicio). Los vértices colineales no se tocan;
        /// donde T supera la mitad de algún tramo adyacente no se inserta y se avisa (spec 006a RF-3).
        /// </summary>
        public static void InsertCurves(IList<double> x, IList<double> y, IList<double> bulge, double radius,
            out List<double> ox, out List<double> oy, out List<double> ob, out List<AxisIssue> issues, out int inserted)
        {
            if (!(radius > 0) || double.IsInfinity(radius)) throw new ArgumentException("el radio debe ser un número positivo");
            int n = x.Count;
            ox = new List<double>(); oy = new List<double>(); ob = new List<double>(); issues = new List<AxisIssue>(); inserted = 0;
            Func<int, double> bu = i => bulge != null && i < bulge.Count ? bulge[i] : 0;
            for (int i = 0; i < n; i++)
            {
                bool interior = i > 0 && i < n - 1;
                if (!interior || Math.Abs(bu(i - 1)) > 1e-12 || Math.Abs(bu(i)) > 1e-12)
                {
                    ox.Add(x[i]); oy.Add(y[i]); ob.Add(i < n - 1 ? bu(i) : 0);
                    continue;
                }
                double ux = x[i] - x[i - 1], uy = y[i] - y[i - 1], l1 = Math.Sqrt(ux * ux + uy * uy);
                double vx = x[i + 1] - x[i], vy = y[i + 1] - y[i], l2 = Math.Sqrt(vx * vx + vy * vy);
                if (l1 <= CoincidentTolerance || l2 <= CoincidentTolerance) { ox.Add(x[i]); oy.Add(y[i]); ob.Add(bu(i)); continue; }
                ux /= l1; uy /= l1; vx /= l2; vy /= l2;
                double cross = ux * vy - uy * vx, dot = ux * vx + uy * vy;
                double delta = Math.Atan2(cross, dot); // + = giro a izquierdas
                if (Math.Abs(delta) < 1e-9) { ox.Add(x[i]); oy.Add(y[i]); ob.Add(bu(i)); continue; }
                double t = radius * Math.Tan(Math.Abs(delta) / 2);
                if (t > l1 / 2 + 1e-9 || t > l2 / 2 + 1e-9)
                {
                    issues.Add(new AxisIssue
                    {
                        Vertex = i, X = x[i], Y = y[i],
                        Message = "el radio " + radius.ToString("0.###", CultureInfo.InvariantCulture) + " no cabe en el vértice " + (i + 1)
                            + " (tangente " + t.ToString("0.###", CultureInfo.InvariantCulture) + " m): no se inserta la curva"
                    });
                    ox.Add(x[i]); oy.Add(y[i]); ob.Add(bu(i));
                    continue;
                }
                ox.Add(x[i] - ux * t); oy.Add(y[i] - uy * t); ob.Add(Math.Tan(delta / 4));
                ox.Add(x[i] + vx * t); oy.Add(y[i] + vy * t); ob.Add(0);
                inserted++;
            }
        }
    }
}
