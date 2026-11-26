using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Tipo de alineación de la bocina [REF cap.13 p.7]: recta–curva–recta, clotoide–curva–clotoide o un eje ya dibujado.</summary>
    public enum JunctionType { LineCurveLine, ClothoidCurveClothoid, Designated }

    /// <summary>Un vial de la intersección (principal o secundario): su nombre, su eje en planta y su rasante (spec 032d, RF-1).</summary>
    public sealed class JunctionRoad
    {
        public string Name = "";
        public PlanAxis Axis;
        public GradeLine Grade;
    }

    /// <summary>Punto de enganche de la bocina en un vial: P.K. de tangencia y desplazamiento al eje (+ a la derecha, − a la izquierda; el «vector de enganche»).</summary>
    public sealed class JunctionHook
    {
        public double Pk, Offset;
        public JunctionHook() { }
        public JunctionHook(double pk, double offset) { Pk = pk; Offset = offset; }
    }

    /// <summary>Parámetros de la alineación de la bocina.</summary>
    public sealed class JunctionOptions
    {
        public JunctionType Type = JunctionType.LineCurveLine;
        /// <summary>Radio de la circular (m).</summary>
        public double Radius = 20;
        /// <summary>Parámetros A de las clotoides de entrada y salida (m).</summary>
        public double A1 = 10, A2 = 10;
        /// <summary>Eje ya dibujado (tipo «Designar»).</summary>
        public PlanAxis Designated;
        /// <summary>Nombre del eje (por defecto el del segmento).</summary>
        public string Name = "";
    }

    /// <summary>Resultado: el eje de la bocina y la construcción geométrica (enganches, PI y tangentes).</summary>
    public sealed class JunctionGeometry
    {
        public PlanAxis Axis;
        /// <summary>Punto de enganche en el principal (P0), punto de intersección de las tangentes (PI) y punto de enganche en el secundario (P1).</summary>
        public double X0, Y0, Xi, Yi, X1, Y1;
        /// <summary>Distancias P0–PI y PI–P1 (m) y ángulo de giro de la bocina (gon, + a derechas).</summary>
        public double T1, T2, DeltaGon;
        /// <summary>Longitud de cada tangente del arco (R·tan(Δ/2)) en los tipos con circular; 0 si no hay.</summary>
        public double Tangent;
    }

    /// <summary>
    /// Eje de la bocina de una intersección (spec 032d, RF-1 y RF-2): empieza en el punto de enganche del vial principal y termina en el del secundario, tangente a los dos
    /// viales. Las tangentes son las direcciones de los ejes en sus puntos con el sentido de marcha que da un PI por delante de P0 y de P1; la curva se inserta como en la 006.
    /// </summary>
    public static class JunctionAxis
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }

        /// <summary>Punto de enganche de un vial: el del eje en el P.K. desplazado (normal a la derecha) y el azimut del eje allí (gon).</summary>
        public static void Hook(PlanAxis axis, JunctionHook h, string what, out double x, out double y, out double azGon)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje " + what + " no tiene elementos.");
            if (h == null || double.IsNaN(h.Pk) || double.IsInfinity(h.Pk) || double.IsNaN(h.Offset) || double.IsInfinity(h.Offset)) throw new ArgumentException("Punto de tangencia no válido en el vial " + what + ".");
            if (h.Pk < axis.StartPk - 1e-6 || h.Pk > axis.EndPk + 1e-6) throw new ArgumentException("El punto de tangencia no proyecta en el eje " + what + " (P.K. " + F(h.Pk) + " fuera de " + F(axis.StartPk) + " a " + F(axis.EndPk) + ").");
            var p = AxisQuery.PointAt(axis, h.Pk);
            double a = AxisMath.GonToRad(p.Azimuth);
            x = p.X + h.Offset * Math.Cos(a);
            y = p.Y - h.Offset * Math.Sin(a);
            azGon = p.Azimuth;
        }

        static double Cross(double ax, double ay, double bx, double by) { return ax * by - ay * bx; }

        /// <summary>Calcula el eje de la bocina.</summary>
        /// <exception cref="ArgumentException">Datos no válidos, sin intersección, tangencia fuera del eje o curva que no cabe (con los valores).</exception>
        public static JunctionGeometry Build(JunctionRoad main, JunctionHook hookMain, JunctionRoad secondary, JunctionHook hookSecondary, JunctionOptions o)
        {
            if (main == null || secondary == null) throw new ArgumentException("Faltan el vial principal y el secundario.");
            o = o ?? new JunctionOptions();
            double x0, y0, az1, x1, y1, az2;
            Hook(main.Axis, hookMain, "principal", out x0, out y0, out az1);
            Hook(secondary.Axis, hookSecondary, "secundario", out x1, out y1, out az2);
            double d1x = Math.Sin(AxisMath.GonToRad(az1)), d1y = Math.Cos(AxisMath.GonToRad(az1));
            double d2x = Math.Sin(AxisMath.GonToRad(az2)), d2y = Math.Cos(AxisMath.GonToRad(az2));
            double wx = x1 - x0, wy = y1 - y0;
            double det = Cross(d1x, d1y, d2x, d2y);
            if (Math.Abs(det) < 1e-9) throw new ArgumentException("No existe intersección entre el eje principal y el secundario (son paralelos en los puntos de tangencia).");

            // t1 y t2 con las cuatro combinaciones de sentido; dos son positivas como mucho: se toma la de menor recorrido total
            double bestT1 = 0, bestT2 = 0, bestU1x = 0, bestU1y = 0, bestU2x = 0, bestU2y = 0; bool found = false;
            foreach (int s1 in new[] { 1, -1 })
                foreach (int s2 in new[] { 1, -1 })
                {
                    double u1x = s1 * d1x, u1y = s1 * d1y, u2x = s2 * d2x, u2y = s2 * d2y;
                    double dt = Cross(u1x, u1y, u2x, u2y);
                    double t1 = Cross(wx, wy, u2x, u2y) / dt, t2 = Cross(u1x, u1y, wx, wy) / dt;
                    if (t1 > 1e-6 && t2 > 1e-6 && (!found || t1 + t2 < bestT1 + bestT2)) { found = true; bestT1 = t1; bestT2 = t2; bestU1x = u1x; bestU1y = u1y; bestU2x = u2x; bestU2y = u2y; }
                }
            if (!found) throw new ArgumentException("No existe intersección entre el eje principal y el secundario (las tangentes no se cortan por delante de los puntos de tangencia).");

            var g = new JunctionGeometry { X0 = x0, Y0 = y0, X1 = x1, Y1 = y1, T1 = bestT1, T2 = bestT2 };
            g.Xi = x0 + bestT1 * bestU1x; g.Yi = y0 + bestT1 * bestU1y;
            double cross = Cross(bestU1x, bestU1y, bestU2x, bestU2y), dot = bestU1x * bestU2x + bestU1y * bestU2y;
            double delta = Math.Atan2(cross, dot); // + = giro a izquierdas
            g.DeltaGon = -AxisMath.RadToGon(delta); // + a derechas, como el radio de la 006

            PlanAxis axis;
            if (o.Type == JunctionType.Designated)
            {
                axis = CheckDesignated(o.Designated, g, bestU1x, bestU1y, bestU2x, bestU2y);
            }
            else
            {
                double R = Math.Abs(o.Radius);
                if (!(R > 0) || double.IsInfinity(R)) throw new ArgumentException("El radio de la bocina debe ser un número positivo.");
                if (o.Type == JunctionType.LineCurveLine)
                {
                    double dAbs = Math.Abs(delta);
                    if (dAbs < 1e-9) throw new ArgumentException("No existe intersección entre el eje principal y el secundario (giro nulo).");
                    double T = R * Math.Tan(dAbs / 2);
                    g.Tangent = T;
                    if (T > bestT1 + 1e-9 || T > bestT2 + 1e-9)
                        throw new ArgumentException("El radio " + F(R) + " no cabe entre las tangencias: la tangente del arco (" + F(T) + " m) supera los tramos disponibles (" + F(bestT1) + " m y " + F(bestT2) + " m).");
                    var xs = new List<double>(); var ys = new List<double>(); var bs = new List<double>();
                    double ax = g.Xi - T * bestU1x, ay = g.Yi - T * bestU1y, bx = g.Xi + T * bestU2x, by = g.Yi + T * bestU2y;
                    if (bestT1 - T > 1e-9) { xs.Add(x0); ys.Add(y0); bs.Add(0); }
                    xs.Add(ax); ys.Add(ay); bs.Add((delta > 0 ? 1 : -1) * Math.Tan(dAbs / 4));
                    xs.Add(bx); ys.Add(by); bs.Add(0);
                    if (bestT2 - T > 1e-9) { xs.Add(x1); ys.Add(y1); bs.Add(0); }
                    else bs[bs.Count - 1] = 0;
                    axis = AxisBuilder.FromVertices(xs, ys, bs, 0, false);
                }
                else
                {
                    if (!(o.A1 > 0) || !(o.A2 > 0)) throw new ArgumentException("Los parámetros de las clotoides deben ser positivos.");
                    var lines = AxisBuilder.FromVertices(new[] { x0, g.Xi, x1 }, new[] { y0, g.Yi, y1 }, null, 0, false);
                    axis = AxisClothoid.Insert(lines, 0, R, o.A1, o.A2);
                }
            }
            axis.Name = string.IsNullOrWhiteSpace(o.Name) ? axis.Name : o.Name.Trim();
            g.Axis = axis;
            return g;
        }

        static PlanAxis CheckDesignated(PlanAxis d, JunctionGeometry g, double u1x, double u1y, double u2x, double u2y)
        {
            if (d == null || d.Elements.Count == 0) throw new ArgumentException("No se ha designado ningún eje para la bocina.");
            var first = d.Elements[0];
            double ex, ey; d.EndPoint(out ex, out ey);
            double az0 = AxisMath.GonToRad(first.Azimuth), azEnd = AxisMath.GonToRad(d.Elements[d.Elements.Count - 1].EndAzimuth);
            const double tolPos = 0.05, tolAng = 0.01; // 5 cm y ≈ 0,6°
            bool startOk = Math.Abs(first.X - g.X0) < tolPos && Math.Abs(first.Y - g.Y0) < tolPos && Math.Abs(Cross(Math.Sin(az0), Math.Cos(az0), u1x, u1y)) < tolAng && Math.Sin(az0) * u1x + Math.Cos(az0) * u1y > 0;
            bool endOk = Math.Abs(ex - g.X1) < tolPos && Math.Abs(ey - g.Y1) < tolPos && Math.Abs(Cross(Math.Sin(azEnd), Math.Cos(azEnd), u2x, u2y)) < tolAng && Math.Sin(azEnd) * u2x + Math.Cos(azEnd) * u2y > 0;
            if (!startOk) throw new ArgumentException("El eje designado no empieza en el punto de tangencia del vial principal con su dirección.");
            if (!endOk) throw new ArgumentException("El eje designado no termina en el punto de tangencia del vial secundario con su dirección.");
            return d.Clone();
        }
    }
}
