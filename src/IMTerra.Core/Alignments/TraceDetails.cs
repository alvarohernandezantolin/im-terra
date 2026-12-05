using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una magnitud del cuadro *Detalles* (spec 056, RF-2): un punto (X, Y), una distancia (m) o un ángulo (gon).</summary>
    public sealed class TraceDetail
    {
        public string Name;
        public string Description;
        public bool IsPoint, IsAngle;
        public double X, Y;
        public double Value;
    }

    /// <summary>
    /// *Detalles* de recta, curva y clotoide como los de el programa de referencia (spec 056, RF-2; oráculos de §72):
    /// recta I, F, Az, L; curva Te, Ts, O, V, B, M, R, TeV, VB, D, C, C/2, BM, Ac, Av, Atc;
    /// clotoide Ot, Ts, V, R, A, L, X, Y, X0, Y0, TC, TL, Tau, incR (sobre la clotoide de curvatura 0 a R).
    /// </summary>
    public static class TraceDetails
    {
        static TraceDetail P(string n, string d, double x, double y) { return new TraceDetail { Name = n, Description = d, IsPoint = true, X = x, Y = y }; }
        static TraceDetail D(string n, string d, double v) { return new TraceDetail { Name = n, Description = d, Value = v }; }
        static TraceDetail G(string n, string d, double v) { return new TraceDetail { Name = n, Description = d, Value = v, IsAngle = true }; }

        public static List<TraceDetail> Of(TraceElement e)
        {
            if (e.Kind == TraceKind.Line) return Line(e);
            if (e.Kind == TraceKind.Arc) return Arc(e);
            return Clothoid(e);
        }

        public static TraceDetail Get(IEnumerable<TraceDetail> list, string name) { return list.First(d => d.Name == name); }

        static List<TraceDetail> Line(TraceElement e)
        {
            double fx, fy; e.EndPoint(out fx, out fy);
            return new List<TraceDetail>
            {
                P("I", "Origen", e.X, e.Y), P("F", "Final", fx, fy),
                G("Az", "Azimut", e.Azimuth), D("L", "Longitud", e.Length),
            };
        }

        static List<TraceDetail> Arc(TraceElement e)
        {
            double r = Math.Abs(e.Radius), th = e.Length / r, a0 = AxisMath.GonToRad(e.Azimuth);
            double tsx, tsy; e.EndPoint(out tsx, out tsy);
            double ox, oy; e.Center(out ox, out oy);
            double tev = r * Math.Tan(th / 2);
            double vx = e.X + tev * Math.Sin(a0), vy = e.Y + tev * Math.Cos(a0);
            double mx = (e.X + tsx) / 2, my = (e.Y + tsy) / 2;
            // B: punto medio del arco, en la dirección del centro al punto medio de la cuerda (o del vértice si la cuerda pasa por el centro)
            double bx, by;
            {
                double s = e.Length / 2, az;
                e.PointAt(s, out bx, out by, out az);
            }
            double c = 2 * r * Math.Sin(th / 2);
            double ac = AxisMath.RadToGon(th);
            return new List<TraceDetail>
            {
                P("Te", "Tangente de entrada", e.X, e.Y), P("Ts", "Tangente de salida", tsx, tsy), P("O", "Centro", ox, oy),
                P("V", "Vértice", vx, vy), P("B", "Punto medio del arco", bx, by), P("M", "Punto medio de la cuerda", mx, my),
                D("R", "Radio", r), D("TeV", "Tangente (Te-V)", tev), D("VB", "Bisectriz (V-B)", r * (1 / Math.Cos(th / 2) - 1)),
                D("D", "Desarrollo", e.Length), D("C", "Cuerda", c), D("C/2", "Semicuerda", c / 2), D("BM", "Flecha (B-M)", r * (1 - Math.Cos(th / 2))),
                G("Ac", "Ángulo en el centro", ac), G("Av", "Ángulo en el vértice", 200 - ac), G("Atc", "Ángulo tangente-cuerda", ac / 2),
            };
        }

        static List<TraceDetail> Clothoid(TraceElement e)
        {
            // la clotoide se describe desde su extremo de menor curvatura (Ot): si decrece, se mira invertida
            bool rev = Math.Abs(e.Re) > 0 && (e.Rs == 0 || Math.Abs(e.Rs) > Math.Abs(e.Re));
            var b = rev ? e.Reversed() : e;
            double r = Math.Abs(b.Rs), a = b.A, l = b.Length;
            double r0 = Math.Abs(b.Re);
            double t0 = r0 > 0 ? a * a / r0 : 0, t1 = t0 + l;
            double x0l, y0l, x1l, y1l;
            ClothoidMath.Local(a, t0, out x0l, out y0l);
            ClothoidMath.Local(a, t1, out x1l, out y1l);
            double h0 = ClothoidMath.Theta(a, t0);
            double dx = x1l - x0l, dy = y1l - y0l, cs = Math.Cos(-h0), sn = Math.Sin(-h0);
            double X = dx * cs - dy * sn, Y = dx * sn + dy * cs;
            double tau = ClothoidMath.Theta(a, t1) - h0;
            double X0 = X - r * Math.Sin(tau), Y0 = Y + r * Math.Cos(tau);
            double tl = X - Y / Math.Tan(tau), tc = Y / Math.Sin(tau);
            double az0 = AxisMath.GonToRad(b.Azimuth);
            double vx = b.X + tl * Math.Sin(az0), vy = b.Y + tl * Math.Cos(az0);
            double ex, ey; e.EndPoint(out ex, out ey);
            return new List<TraceDetail>
            {
                P("Ot", "Origen (Te)", e.X, e.Y), P("Ts", "Final", ex, ey), P("V", "Vértice", vx, vy),
                D("R", "Radio", r), D("A", "Parámetro", e.A), D("L", "Longitud", e.Length),
                D("X", "Abscisa del final", X), D("Y", "Ordenada del final", Y), D("X0", "Abscisa del centro", X0), D("Y0", "Ordenada del centro", Y0),
                D("TC", "Tangente corta", tc), D("TL", "Tangente larga", tl), G("Tau", "Ángulo girado", AxisMath.RadToGon(tau)), D("incR", "Retranqueo", Y0 - r),
            };
        }
    }
}
