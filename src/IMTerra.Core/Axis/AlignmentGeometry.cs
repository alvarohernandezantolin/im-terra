using System;

namespace IMTerra.Core
{
    /// <summary>Lugar geométrico de una alineación: una recta (punto y azimut) o una circunferencia (centro, radio y sentido).</summary>
    public sealed class Locus
    {
        public bool IsLine;
        /// <summary>Punto de la recta o centro de la circunferencia.</summary>
        public double Px, Py;
        /// <summary>Azimut de la recta (rad, desde el Norte en sentido horario).</summary>
        public double Az;
        /// <summary>Radio (positivo) de la circunferencia.</summary>
        public double R;
        /// <summary>+1 si se recorre a derechas (sentido horario), −1 a izquierdas.</summary>
        public int Side;
        /// <summary>Radio con signo (circunferencias).</summary>
        public double SignedRadius { get { return Side * R; } }
        /// <summary>Admite un arco de casi una vuelta (móvil especial, acopladas; spec 059, P-3): no se toma como solape.</summary>
        public bool Long;
    }

    /// <summary>Lugares geométricos y tangencias de las alineaciones (spec 006d, RF-2 a RF-4). Ángulos en radianes salvo que se diga otra cosa.</summary>
    public static class AlignmentGeometry
    {
        /// <summary>Azimut (rad, desde el Norte en sentido horario) de la dirección (dx, dy).</summary>
        public static double Azimuth(double dx, double dy) { return Math.Atan2(dx, dy); }

        /// <summary>Lleva un ángulo a [0, 2π).</summary>
        public static double Wrap(double a)
        {
            double t = a % (2 * Math.PI);
            if (t < 0) t += 2 * Math.PI;
            return t;
        }

        /// <summary>Centro de la circunferencia de radio |radius| que pasa por P1 y P2, a la derecha (radio positivo) o a la izquierda (negativo) del sentido P1→P2.</summary>
        /// <exception cref="ArgumentException">Los puntos coinciden o la cuerda es mayor que el diámetro.</exception>
        public static void CircleThrough(double x1, double y1, double x2, double y2, double radius, out double cx, out double cy)
        {
            double r = Math.Abs(radius);
            double dx = x2 - x1, dy = y2 - y1, c = Math.Sqrt(dx * dx + dy * dy);
            if (c < 1e-9) throw new ArgumentException("los dos puntos coinciden");
            if (c / 2 > r + 1e-9) throw new ArgumentException("El radio es demasiado pequeño. Valor minimo " + (c / 2).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
            double h = Math.Sqrt(Math.Max(0, r * r - c * c / 4));
            double mx = (x1 + x2) / 2, my = (y1 + y2) / 2;
            double rx = dy / c, ry = -dx / c; // normal a la derecha del sentido P1→P2
            double s = radius > 0 ? 1 : -1;
            cx = mx + s * h * rx; cy = my + s * h * ry;
        }

        /// <summary>Lugar geométrico de una alineación fija: la recta por P1 y P2 (radio 0) o la circunferencia por P1 y P2 con el radio dado.</summary>
        public static Locus FixedLocus(AxisAlignment a)
        {
            var l = new Locus();
            if (a.Radius == 0)
            {
                if (Math.Abs(a.X2 - a.X1) + Math.Abs(a.Y2 - a.Y1) < 1e-9) throw new ArgumentException("los dos puntos coinciden");
                l.IsLine = true; l.Px = a.X1; l.Py = a.Y1; l.Az = Azimuth(a.X2 - a.X1, a.Y2 - a.Y1);
                return l;
            }
            double cx, cy; CircleThrough(a.X1, a.Y1, a.X2, a.Y2, a.Radius, out cx, out cy);
            l.Px = cx; l.Py = cy; l.R = Math.Abs(a.Radius); l.Side = a.Radius > 0 ? 1 : -1;
            return l;
        }

        /// <summary>Rumbo (rad) de una circunferencia recorrida con el sentido <paramref name="side"/> en el punto de azimut radial <paramref name="radialAz"/> (del centro al punto).</summary>
        public static double HeadingAt(double radialAz, int side) { return radialAz + side * Math.PI / 2; }

        /// <summary>Azimut radial (rad) de un rumbo sobre una circunferencia recorrida con el sentido <paramref name="side"/>.</summary>
        public static double RadialOf(double heading, int side) { return heading - side * Math.PI / 2; }

        /// <summary>Datos de una clotoide de unión recta ↔ circunferencia de radio R y parámetro A: longitud, ángulo τ, abscisa m y desplazamiento p.</summary>
        public static void ClothoidJoin(double a, double radius, out double length, out double tau, out double m, out double p, out double lx, out double ly)
        {
            double r = Math.Abs(radius);
            length = a * a / r; tau = length / (2 * r);
            ClothoidMath.Local(a, length, out lx, out ly);
            m = lx - r * Math.Sin(tau); p = ly - r * (1 - Math.Cos(tau));
        }
    }
}
