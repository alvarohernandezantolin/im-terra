using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Tipo de elemento de trazado suelto (spec 056): recta, curva circular o clotoide.</summary>
    public enum TraceKind { Line, Arc, Clothoid }

    /// <summary>Error de una construcción de alineaciones (spec 056), con el mensaje de el programa de referencia (<c>alin.msg</c>) cuando lo hay.</summary>
    public sealed class TraceException : Exception
    {
        public TraceException(string message) : base(message) { }
    }

    /// <summary>
    /// Elemento de trazado suelto o encadenado (spec 056, RF-1): recta, curva o clotoide, con el origen, el azimut inicial (gon, desde el
    /// Norte en sentido horario) y la longitud. Los radios llevan signo: + = a derechas (horario), − = a izquierdas, 0 = infinito.
    /// La clotoide va de <see cref="Re"/> a <see cref="Rs"/> con curvatura lineal (A² = 1/|dk/ds|), incluida la clotoide entre dos radios
    /// finitos del mismo signo, que <see cref="AxisElement"/> no tiene.
    /// </summary>
    public sealed class TraceElement
    {
        public TraceKind Kind;
        public double X, Y;
        /// <summary>Azimut al inicio (gon).</summary>
        public double Azimuth;
        public double Length;
        /// <summary>Radio con signo de la curva (m).</summary>
        public double Radius;
        /// <summary>Radios con signo de la clotoide al inicio y al final (0 = infinito).</summary>
        public double Re, Rs;
        /// <summary>Parámetro de la clotoide (m).</summary>
        public double A;
        /// <summary>PK del inicio en la agrupación (0 si está suelto).</summary>
        public double Pk;

        public double EndPk { get { return Pk + Length; } }

        static double K(double r) { return r == 0 ? 0 : 1.0 / r; }

        public static TraceElement NewLine(double x, double y, double azimuthGon, double length)
        {
            return new TraceElement { Kind = TraceKind.Line, X = x, Y = y, Azimuth = AxisMath.NormGon(azimuthGon), Length = length };
        }

        public static TraceElement NewArc(double x, double y, double azimuthGon, double signedRadius, double length)
        {
            return new TraceElement { Kind = TraceKind.Arc, X = x, Y = y, Azimuth = AxisMath.NormGon(azimuthGon), Radius = signedRadius, Length = length };
        }

        /// <summary>Clotoide de <paramref name="re"/> a <paramref name="rs"/> con parámetro A; la longitud es A²·|1/Rs − 1/Re|.</summary>
        public static TraceElement NewClothoid(double x, double y, double azimuthGon, double re, double rs, double a)
        {
            return new TraceElement
            {
                Kind = TraceKind.Clothoid, X = x, Y = y, Azimuth = AxisMath.NormGon(azimuthGon), Re = re, Rs = rs, A = a,
                Length = a * a * Math.Abs(K(rs) - K(re)),
            };
        }

        public TraceElement Clone() { return (TraceElement)MemberwiseClone(); }

        /// <summary>Curvatura con signo a la distancia s (1/m, + a derechas).</summary>
        public double CurvatureAt(double s)
        {
            if (Kind == TraceKind.Line) return 0;
            if (Kind == TraceKind.Arc) return K(Radius);
            double k0 = K(Re), k1 = K(Rs);
            return Length <= 0 ? k0 : k0 + (k1 - k0) * s / Length;
        }

        /// <summary>Radio con signo a la distancia s (0 = infinito).</summary>
        public double RadiusAt(double s) { double k = CurvatureAt(s); return Math.Abs(k) < 1e-15 ? 0 : 1.0 / k; }

        /// <summary>Punto y azimut a la distancia s del inicio (fuera de [0, L] prolonga la recta o sigue el círculo).</summary>
        public void PointAt(double s, out double x, out double y, out double azimuthGon)
        {
            double a0 = AxisMath.GonToRad(Azimuth);
            double sa = Math.Sin(a0), ca = Math.Cos(a0);
            double fwd, lat, turn; // adelante, a la derecha y giro a derechas (rad)
            if (Kind == TraceKind.Line) { fwd = s; lat = 0; turn = 0; }
            else if (Kind == TraceKind.Arc)
            {
                double r = Math.Abs(Radius), phi = s / r, side = Radius > 0 ? 1 : -1;
                fwd = r * Math.Sin(phi); lat = side * r * (1 - Math.Cos(phi)); turn = side * phi;
            }
            else ClothoidLocal(s, out fwd, out lat, out turn);
            // derecha = (cos a, −sin a)
            x = X + fwd * sa + lat * ca;
            y = Y + fwd * ca - lat * sa;
            azimuthGon = AxisMath.NormGon(Azimuth + AxisMath.RadToGon(turn));
        }

        /// <summary>
        /// La clotoide como un tramo de la clotoide base (curvatura 0 en su origen, girando a izquierdas en un sistema matemático):
        /// si |k| crece se recorre hacia delante desde t₀ = A²|k₀|; si decrece, hacia atrás. Devuelve el desplazamiento adelante y a la
        /// derecha respecto al inicio del elemento y el giro a derechas.
        /// </summary>
        void ClothoidLocal(double s, out double fwd, out double right, out double turn)
        {
            double k0 = K(Re), k1 = K(Rs);
            double a = A;
            bool increasing = Math.Abs(k1) > Math.Abs(k0);
            double t0 = a * a * Math.Abs(k0);
            double t = increasing ? t0 + s : t0 - s;
            double px0, py0, px, py;
            ClothoidMath.Local(a, t0, out px0, out py0);
            ClothoidMath.Local(a, Math.Abs(t), out px, out py);
            if (t < 0) { px = -px; py = -py; } // la base es impar: P(−t) = −P(t), con la misma tangente (rumbo par)
            double h0 = ClothoidMath.Theta(a, t0), h = ClothoidMath.Theta(a, t);
            double dir0 = increasing ? h0 : h0 + Math.PI; // rumbo matemático al inicio
            double dx = px - px0, dy = py - py0;
            double c = Math.Cos(-dir0), sn = Math.Sin(-dir0);
            double u = dx * c - dy * sn, v = dx * sn + dy * c; // u adelante, v a la izquierda
            double hd = (increasing ? h : h + Math.PI) - dir0;   // giro a izquierdas
            // hacia delante gira a izquierdas (k < 0); hacia atrás, a derechas (k > 0)
            double natural = increasing ? -1 : 1;
            double sign = Math.Sign(k1 != 0 ? k1 : k0);
            if (sign != natural) { v = -v; hd = -hd; }
            fwd = u; right = -v; turn = -hd;
        }

        public void EndPoint(out double x, out double y) { double a; PointAt(Length, out x, out y, out a); }

        public double EndAzimuth { get { double x, y, a; PointAt(Length, out x, out y, out a); return a; } }

        /// <summary>Centro de la curva (no vale en rectas).</summary>
        public void Center(out double cx, out double cy) { CenterAt(0, out cx, out cy); }

        /// <summary>Centro de curvatura a la distancia s (NaN en las rectas y donde la curvatura es 0).</summary>
        public void CenterAt(double s, out double cx, out double cy)
        {
            double k = CurvatureAt(s);
            double x, y, az;
            PointAt(s, out x, out y, out az);
            if (Math.Abs(k) < 1e-15) { cx = cy = double.NaN; return; }
            double r = 1.0 / k, a = AxisMath.GonToRad(az);
            cx = x + r * Math.Cos(a); cy = y - r * Math.Sin(a);
        }

        /// <summary>Azimut de la cuerda (del origen al final), en gon.</summary>
        public double ChordAzimuth { get { double x, y; EndPoint(out x, out y); return AxisMath.AzimuthGon(x - X, y - Y); } }

        /// <summary>Inversión (*Invertir* de el programa de referencia): origen = final, azimut + 200 gon y radios con el signo cambiado.</summary>
        public TraceElement Reversed()
        {
            double x, y, az;
            PointAt(Length, out x, out y, out az);
            var r = Clone();
            r.X = x; r.Y = y; r.Azimuth = AxisMath.NormGon(az + 200);
            r.Radius = -Radius;
            r.Re = -Rs; r.Rs = -Re;
            return r;
        }

        /// <summary>Vértices de la representación (RF-12): un vértice cada <paramref name="interval"/> m desde el origen y el final.
        /// Rectas: los dos extremos; curvas: el mismo reparto.</summary>
        public List<double[]> Sample(double interval)
        {
            var pts = new List<double[]>();
            if (!(interval > 0)) interval = 1;
            int n = (int)Math.Floor(Length / interval + 1e-9);
            double x, y, a;
            for (int i = 0; i <= n; i++)
            {
                double s = i * interval;
                if (s > Length - 1e-9 && i > 0) break;
                PointAt(s, out x, out y, out a); pts.Add(new[] { x, y });
            }
            PointAt(Length, out x, out y, out a); pts.Add(new[] { x, y });
            return pts;
        }

        /// <summary>
        /// El elemento como <see cref="AxisElement"/>: rectas, curvas y clotoides, también la clotoide entre dos radios finitos (spec 057, P-1:
        /// <see cref="AxisElement.Radius2"/> = radio del extremo menos curvo).
        /// </summary>
        public AxisElement ToAxisElement()
        {
            if (Kind == TraceKind.Line) return AxisElement.NewLine(Pk, X, Y, Azimuth, Length);
            if (Kind == TraceKind.Arc) return AxisElement.NewArc(Pk, X, Y, Azimuth, Length, Radius);
            if (Re == 0) return AxisElement.NewClothoid(Pk, X, Y, Azimuth, Length, A, Rs, true);
            if (Rs == 0) return AxisElement.NewClothoid(Pk, X, Y, Azimuth, Length, A, Re, false);
            bool entering = Math.Abs(K(Rs)) > Math.Abs(K(Re));
            return AxisElement.NewClothoid(Pk, X, Y, Azimuth, Length, A, entering ? Rs : Re, entering, entering ? Re : Rs);
        }

        /// <summary>El elemento de un eje como elemento de trazado (para *Desagrupar* un eje, spec 057).</summary>
        public static TraceElement FromAxisElement(AxisElement e)
        {
            TraceElement t;
            if (e.Kind == AxisKind.Line) t = NewLine(e.X, e.Y, e.Azimuth, e.Length);
            else if (e.Kind == AxisKind.Arc) t = NewArc(e.X, e.Y, e.Azimuth, e.Radius, e.Length);
            else
            {
                double re = e.Entering ? e.Radius2 : e.Radius, rs = e.Entering ? e.Radius : e.Radius2;
                t = new TraceElement { Kind = TraceKind.Clothoid, X = e.X, Y = e.Y, Azimuth = AxisMath.NormGon(e.Azimuth), Re = re, Rs = rs, A = e.ClothoidA, Length = e.Length };
            }
            t.Pk = e.Pk;
            return t;
        }

        public override string ToString()
        {
            var ci = CultureInfo.InvariantCulture;
            if (Kind == TraceKind.Line) return string.Format(ci, "Recta ({0:0.###}, {1:0.###}) Az {2:0.######} L {3:0.###}", X, Y, Azimuth, Length);
            if (Kind == TraceKind.Arc) return string.Format(ci, "Curva ({0:0.###}, {1:0.###}) Az {2:0.######} R {3:0.###} L {4:0.###}", X, Y, Azimuth, Radius, Length);
            return string.Format(ci, "Clotoide ({0:0.###}, {1:0.###}) Az {2:0.######} Re {3:0.###} Rs {4:0.###} A {5:0.###} L {6:0.###}", X, Y, Azimuth, Re, Rs, A, Length);
        }
    }
}
