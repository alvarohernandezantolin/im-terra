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
        /// <summary>
        /// Radio con signo del extremo menos curvo de la clotoide (spec 057, P-1): 0 = infinito, la clotoide de siempre (0 ↔ R); distinto de 0, la
        /// clotoide entre dos radios finitos del mismo signo, con <see cref="Radius"/> en el extremo más curvo. La longitud es A²·|1/Radius − 1/Radius2|.
        /// </summary>
        public double Radius2;

        /// <summary>
        /// Clotoide cortada por el final al recortar el eje (spec 060, D-5): la A y el radio de la clotoide original, que el programa de referencia copia en el nodo final
        /// del .EJE (§76.7). 0 si no procede.
        /// </summary>
        public double EndNodeA, EndNodeRadius;

        /// <summary>true si es una clotoide entre dos radios finitos (<see cref="Radius2"/> ≠ 0).</summary>
        public bool IsBetweenRadii { get { return Kind == AxisKind.Clothoid && Radius2 != 0; } }

        /// <summary>
        /// Radio del extremo menos curvo deducido de la longitud, el parámetro y el radio del extremo más curvo: |1/R2| = |1/R| − L/A² con el signo de R
        /// (0 si sale una clotoide normal, con L = A²/|R|). Lo usan los datos del eje en el dibujo, que no lo guardan.
        /// </summary>
        public static double Radius2From(double radius, double length, double a)
        {
            if (radius == 0 || a <= 0) return 0;
            double k = 1.0 / Math.Abs(radius) - length / (a * a);
            if (k * Math.Abs(radius) < 1e-9) return 0;
            return Math.Sign(radius) / k;
        }

        /// <summary>La clotoide entre radios como elemento de trazado (curvatura lineal de 1/Re a 1/Rs).</summary>
        TraceElement AsTrace()
        {
            double re = Entering ? Radius2 : Radius, rs = Entering ? Radius : Radius2;
            return new TraceElement { Kind = TraceKind.Clothoid, X = X, Y = Y, Azimuth = Azimuth, Re = re, Rs = rs, A = ClothoidA, Length = Length };
        }

        public double EndPk { get { return Pk + Length; } }
        /// <summary>Azimut al final (gon, en [0, 400)).</summary>
        public double EndAzimuth
        {
            get
            {
                if (Kind == AxisKind.Line) return Azimuth;
                if (IsBetweenRadii) return AsTrace().EndAzimuth;
                if (Kind == AxisKind.Clothoid) return AxisMath.NormGon(Azimuth + Math.Sign(Radius) * AxisMath.RadToGon(Length / (2 * Math.Abs(Radius))));
                return AxisMath.NormGon(Azimuth + AxisMath.RadToGon(Length / Radius));
            }
        }

        /// <summary>Radio instantáneo con signo a la distancia s del inicio (0 = infinito: recta, o extremo de curvatura 0 de una clotoide).</summary>
        public double RadiusAt(double s)
        {
            if (Kind == AxisKind.Line) return 0;
            if (Kind == AxisKind.Arc) return Radius;
            if (IsBetweenRadii) return AsTrace().RadiusAt(s);
            double d = Entering ? s : Length - s;
            return d <= 1e-12 ? 0 : Math.Sign(Radius) * ClothoidA * ClothoidA / d;
        }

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
            if (IsBetweenRadii) { AsTrace().PointAt(s, out x, out y, out azimuthGon); return; }
            if (Kind == AxisKind.Clothoid) { ClothoidPoint(s, sa, ca, out x, out y, out azimuthGon); return; }
            double r = Math.Abs(Radius);
            double phi = s / r; // ángulo recorrido (≥ 0)
            double fwd = r * Math.Sin(phi);
            double lat = r * (1 - Math.Cos(phi));
            double side = Radius > 0 ? 1 : -1; // derecha (+): normal (cos a, -sin a)
            x = X + fwd * sa + side * lat * ca;
            y = Y + fwd * ca - side * lat * sa;
            azimuthGon = AxisMath.NormGon(Azimuth + side * AxisMath.RadToGon(phi));
        }

        void ClothoidPoint(double s, double sa, double ca, out double x, out double y, out double azimuthGon)
        {
            double side = Radius > 0 ? 1 : -1;
            double a = ClothoidA;
            double fwd, lat;
            if (Entering)
            {
                ClothoidMath.Local(a, s, out fwd, out lat);
                x = X + fwd * sa + side * lat * ca;
                y = Y + fwd * ca - side * lat * sa;
                azimuthGon = AxisMath.NormGon(Azimuth + side * AxisMath.RadToGon(ClothoidMath.Theta(a, s)));
                return;
            }
            // salida: la de entrada recorrida al revés desde su final (curvatura 0); t = distancia al final
            double tau = ClothoidMath.Theta(a, Length);
            double azEnd = AxisMath.GonToRad(Azimuth) + side * tau;
            double se = Math.Sin(azEnd), ce = Math.Cos(azEnd);
            double lx, ly;
            ClothoidMath.Local(a, Length, out lx, out ly);
            double ex = X - (-lx * se + side * ly * ce), ey = Y - (-lx * ce - side * ly * se);
            double t = Length - s;
            ClothoidMath.Local(a, t, out fwd, out lat);
            x = ex + (-fwd) * se + side * lat * ce;
            y = ey + (-fwd) * ce - side * lat * se;
            azimuthGon = AxisMath.NormGon(AxisMath.RadToGon(azEnd) - side * AxisMath.RadToGon(ClothoidMath.Theta(a, t)));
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
        public static AxisElement NewClothoid(double pk, double x, double y, double azimuthGon, double length, double a, double signedRadius, bool entering, double radius2 = 0)
        {
            return new AxisElement { Kind = AxisKind.Clothoid, Pk = pk, X = x, Y = y, Azimuth = AxisMath.NormGon(azimuthGon), Length = length, Radius = signedRadius, ClothoidA = a, Entering = entering, Radius2 = radius2 };
        }

        /// <summary>Copia del elemento.</summary>
        public AxisElement Clone() { return (AxisElement)MemberwiseClone(); }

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
