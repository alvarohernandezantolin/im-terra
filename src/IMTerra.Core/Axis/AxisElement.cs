using System;

namespace IMTerra.Core
{
    /// <summary>Tipo de elemento de un eje en planta: recta, arco o clotoide (006b).</summary>
    public enum AxisKind { Line, Arc, Clothoid }

    /// <summary>
    /// Un elemento recta o arco del eje en planta (spec 006a). Azimut en gon (grados centesimales) desde el Norte en sentido horario,
    /// en [0, 400). El radio lleva signo: positivo = giro a derechas, negativo = giro a izquierdas, 0 = recta.
    /// </summary>
    public sealed class AxisElement
    {
        public AxisKind Kind;
        /// <summary>Distancia al origen del eje, con el PK inicial incluido, al comienzo del elemento (m).</summary>
        public double Pk;
        public double X, Y;
        /// <summary>Azimut al inicio (gon).</summary>
        public double Azimuth;
        /// <summary>Longitud del elemento (m).</summary>
        public double Length;
        /// <summary>Radio con signo (m); 0 en las rectas.</summary>
        public double Radius;
        /// <summary>Parámetro A de la clotoide (m; 0 si el elemento no es una clotoide). La longitud es A²/|Radius|.</summary>
        public double ClothoidA;
        /// <summary>Clotoide de entrada (curvatura 0 → 1/Radius) si true; de salida (1/Radius → 0) si false. Solo para las clotoides.</summary>
        public bool Entering;

        public double EndPk { get { return Pk + Length; } }
        /// <summary>Azimut al final (gon, en [0, 400)).</summary>
        public double EndAzimuth { get { return Kind == AxisKind.Line ? Azimuth : AxisMath.NormGon(Azimuth + AxisMath.RadToGon(Length / Radius)); } }

        /// <summary>Punto del elemento a la distancia <paramref name="s"/> de su inicio (0 ≤ s ≤ Length; se admite fuera: prolonga la recta o sigue el círculo).</summary>
        public void PointAt(double s, out double x, out double y, out double azimuthGon)
        {
            double a0 = AxisMath.GonToRad(Azimuth);
            double sa = Math.Sin(a0), ca = Math.Cos(a0);
            if (Kind == AxisKind.Line)
            {
                x = X + s * sa; y = Y + s * ca; azimuthGon = Azimuth;
                return;
            }
            double r = Math.Abs(Radius);
            double phi = s / r; // ángulo recorrido (≥ 0)
            double fwd = r * Math.Sin(phi);
            double lat = r * (1 - Math.Cos(phi));
            double side = Radius > 0 ? 1 : -1; // derecha (+): normal (cos a, -sin a)
            x = X + fwd * sa + side * lat * ca;
            y = Y + fwd * ca - side * lat * sa;
            azimuthGon = AxisMath.NormGon(Azimuth + side * AxisMath.RadToGon(phi));
        }

        public void EndPoint(out double x, out double y) { double a; PointAt(Length, out x, out y, out a); }

        /// <summary>Centro del arco (no válido en las rectas).</summary>
        public void Center(out double cx, out double cy)
        {
            double a0 = AxisMath.GonToRad(Azimuth);
            double r = Math.Abs(Radius);
            double side = Radius > 0 ? 1 : -1;
            cx = X + side * r * Math.Cos(a0);
            cy = Y - side * r * Math.Sin(a0);
        }

        public static AxisElement NewLine(double pk, double x, double y, double azimuthGon, double length)
        {
            return new AxisElement { Kind = AxisKind.Line, Pk = pk, X = x, Y = y, Azimuth = AxisMath.NormGon(azimuthGon), Length = length };
        }

        /// <summary>Clotoide con el radio con signo del extremo curvo: de entrada (curvatura 0 al inicio) o de salida (curvatura 0 al final).</summary>
        public static AxisElement NewClothoid(double pk, double x, double y, double azimuthGon, double length, double a, double signedRadius, bool entering)
        {
            return new AxisElement { Kind = AxisKind.Clothoid, Pk = pk, X = x, Y = y, Azimuth = AxisMath.NormGon(azimuthGon), Length = length, Radius = signedRadius, ClothoidA = a, Entering = entering };
        }

        public static AxisElement NewArc(double pk, double x, double y, double azimuthGon, double length, double signedRadius)
        {
            return new AxisElement { Kind = AxisKind.Arc, Pk = pk, X = x, Y = y, Azimuth = AxisMath.NormGon(azimuthGon), Length = length, Radius = signedRadius };
        }
    }

    /// <summary>Aviso del cálculo de un eje (tangencia, curva que no cabe, vértice coincidente…).</summary>
    public sealed class AxisIssue
    {
        /// <summary>Índice (0…) del vértice de la polilínea al que se refiere; -1 si no procede.</summary>
        public int Vertex = -1;
        /// <summary>PK del punto del aviso; NaN si no procede.</summary>
        public double Pk = double.NaN;
        public double X, Y;
        public string Message;
        public override string ToString() { return Message; }
    }

    /// <summary>Utilidades de ángulos de los ejes: gon ⇄ radianes y azimut desde el Norte en sentido horario.</summary>
    public static class AxisMath
    {
        public static double GonToRad(double gon) { return gon * Math.PI / 200.0; }
        public static double RadToGon(double rad) { return rad * 200.0 / Math.PI; }
        /// <summary>Lleva un ángulo en gon a [0, 400).</summary>
        public static double NormGon(double gon)
        {
            double g = gon % 400.0;
            if (g < 0) g += 400.0;
            if (g >= 400.0) g -= 400.0;
            return g;
        }
        /// <summary>Diferencia a - b llevada a (-200, 200] gon.</summary>
        public static double DiffGon(double a, double b)
        {
            double d = NormGon(a - b);
            if (d > 200.0) d -= 400.0;
            return d;
        }
        /// <summary>Azimut (gon) de la dirección (dx, dy): desde el Norte, horario.</summary>
        public static double AzimuthGon(double dx, double dy) { return NormGon(RadToGon(Math.Atan2(dx, dy))); }
    }
}
